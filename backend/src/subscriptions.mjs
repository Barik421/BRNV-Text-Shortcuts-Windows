import {catalog, validPeriod, validSeats} from "./plans.mjs";
const plans = new Set(["Pro", "Business"]);
const states = new Set(["active", "canceled", "revoked"]);
const identifier = /^[A-Za-z0-9._:-]{1,160}$/;
const validId = value => typeof value === "string" && identifier.test(value);
const positive = value => Number.isSafeInteger(value) && value > 0;

// Internal only. The caller verifies the provider and maps its product to a plan.
export async function recordSubscription(db, event, now = Date.now()) {
  const {provider,eventId,subscriptionId,accountId,revision,plan,status,validUntil,period,seats} = event ?? {};
  if (![provider,eventId,subscriptionId,accountId].every(validId) ||
      !positive(revision) || !positive(validUntil) || validUntil > 8640000000000000 ||
      !validPeriod(period) || (plan === "Business" ? !validSeats(seats) : seats !== 1) ||
      !plans.has(plan) || !states.has(status)) throw Error("invalid_subscription");

  const result = await db.prepare(`
    INSERT INTO subscription_events
      (provider,event_id,subscription_id,account_id,revision,plan,status,valid_until,received_at,period,seats)
    VALUES (?,?,?,?,?,?,?,?,?,?,?)
    ON CONFLICT(provider,event_id) DO NOTHING
  `).bind(provider,eventId,subscriptionId,accountId,revision,plan,status,validUntil,now,period,seats).run();
  if (result.meta.changes === 1) return "accepted";

  const same = await db.prepare(`
    SELECT 1 AS replay FROM subscription_events
    WHERE provider=? AND event_id=? AND subscription_id=? AND account_id=?
      AND revision=? AND plan=? AND status=? AND valid_until=? AND period=? AND seats=?
  `).bind(provider,eventId,subscriptionId,accountId,revision,plan,status,validUntil,period,seats).first();
  if (!same) throw Error("event_conflict");
  return "duplicate";
}

// Personal desktop access only. Shared folders always require a current team grant.
export async function desktopAccess(db, accountId, current, now = Date.now()) {
  let {plan, status, validUntil} = current;
  if (plan === "Free") {
    const grace = 3 * 86400000;
    const term = await db.prepare(`SELECT MAX(valid_until) AS expiry FROM effective_terms
      WHERE account_id=? AND plan='Pro' AND status IN ('active','canceled')
      AND valid_until<=? AND valid_until>?`).bind(accountId,now,now-grace).first();
    if (term?.expiry) {
      plan = "Pro";
      status = "grace";
      validUntil = new Date(term.expiry + grace).toISOString();
    }
  }
  return {plan,status,validUntil,limits:catalog[plan].limits,desktopPlatforms:["windows","macos"]};
}

export async function subscription(db, accountId, now = Date.now()) {
  const row = await db.prepare(`
    WITH grants AS (
      SELECT plan,status,valid_until,period FROM service_terms
      WHERE account_id=? AND plan='Pro'
      UNION ALL
      SELECT plan,'trial',expires_at,period FROM active_previews WHERE account_id=? AND plan='Business'
      UNION ALL
      SELECT t.plan,t.status,t.valid_until,t.period FROM team_seats s
      JOIN service_terms t ON t.account_id=s.owner_id
      WHERE s.member_id=? AND t.plan='Business' AND s.slot<=t.seats
    )
    SELECT * FROM grants WHERE valid_until>?
    ORDER BY (plan='Business') DESC, valid_until DESC, (status='active') DESC LIMIT 1
  `).bind(accountId,accountId,accountId,now).first();
  if (!row) return {plan:"Free",status:"free",validUntil:null};
  return {plan:row.plan,status:row.status,period:row.period,validUntil:new Date(row.valid_until).toISOString()};
}

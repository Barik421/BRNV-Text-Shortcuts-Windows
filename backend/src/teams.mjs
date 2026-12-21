import {catalog} from "./plans.mjs";

export async function startTrial(db, id, plan, now = Date.now()) {
  if (plan !== "Pro" && plan !== "Business") return false;
  const { trialDays, trialSeats = 1 } = catalog[plan];
  const result = await db.prepare(`
    INSERT INTO trials(account_id,plan,started_at,valid_until,seats)
    SELECT ?,?,?,?,? WHERE NOT EXISTS (
      SELECT 1 FROM subscription_events WHERE account_id=? AND plan=?
    ) AND NOT EXISTS (
      SELECT 1 FROM team_seats s JOIN effective_terms t ON t.account_id=s.owner_id
      WHERE ?='Pro' AND s.member_id=? AND t.plan='Business'
        AND s.slot<=t.seats AND t.valid_until>?
    ) ON CONFLICT(account_id,plan) DO NOTHING
  `).bind(id,plan,now,now + trialDays * 86400000,trialSeats,id,plan,plan,id,now).run();
  return result.meta.changes === 1;
}

// Multiple Business purchases do not stack. Use the largest active allowance.
export async function team(db, owner, now = Date.now()) {
  const [terms, members] = await db.batch([
    db.prepare(`SELECT seats,period,status,valid_until FROM effective_terms
      WHERE account_id=? AND plan='Business' AND valid_until>? AND seats IS NOT NULL
      ORDER BY seats DESC, valid_until DESC LIMIT 1`).bind(owner,now),
    db.prepare("SELECT s.slot,s.member_id AS memberId,s.invited_email AS email,a.display_name AS displayName FROM team_seats s JOIN accounts a ON a.id=s.member_id WHERE s.owner_id=? ORDER BY s.slot").bind(owner)
  ]);
  const term = terms.results[0];
  const capacity = term?.seats ?? 0;
  return {
    capacity, period: term?.period ?? null, status: term?.status ?? "inactive",
    validUntil: term ? new Date(term.valid_until).toISOString() : null,
    members: members.results.map(m => ({...m, active:m.slot <= capacity}))
  };
}

const uuid = /^[a-f0-9]{8}-[a-f0-9]{4}-4[a-f0-9]{3}-[89ab][a-f0-9]{3}-[a-f0-9]{12}$/;
const account = id => typeof id === "string" && uuid.test(id);

// A single conditional write checks ownership, capacity and the previous holder.
// Removing an assignment remains possible even after the team's term expires.
export async function changeSeat(db, owner, input, now = Date.now()) {
  if (!input || Object.keys(input).some(k => !["slot","previous","memberId"].includes(k)))
    return "invalid_seat";
  const {slot, previous, memberId} = input;
  if (!Number.isSafeInteger(slot) || slot < 1 ||
      (previous !== null && !account(previous)) ||
      (memberId !== null && !account(memberId)) || memberId === previous)
    return "invalid_seat";

  const result = memberId === null
    ? await db.prepare(`DELETE FROM team_seats WHERE owner_id=?1 AND slot=?2 AND member_id=?3
        AND NOT EXISTS (SELECT 1 FROM team_invitations WHERE owner_id=?1 AND slot=?2 AND expires_at>?4)`)
        .bind(owner,slot,previous,now).run()
    : await db.prepare(`
        INSERT INTO team_seats(owner_id,slot,member_id)
        SELECT ?1,?2,?3 WHERE EXISTS (SELECT 1 FROM accounts WHERE id=?3)
          AND EXISTS (SELECT 1 FROM effective_terms
            WHERE account_id=?1 AND plan='Business' AND valid_until>?4 AND seats>=?2)
          AND NOT EXISTS (SELECT 1 FROM team_seats WHERE owner_id=?1 AND member_id=?3)
          AND (SELECT member_id FROM team_seats WHERE owner_id=?1 AND slot=?2) IS ?5
          AND NOT EXISTS (SELECT 1 FROM team_invitations WHERE owner_id=?1 AND slot=?2 AND expires_at>?4)
        ON CONFLICT(owner_id,slot) DO UPDATE SET member_id=excluded.member_id,invited_email=NULL
      `).bind(owner,slot,memberId,now,previous).run();
  return result.meta.changes === 1 ? "updated" : "seat_conflict";
}

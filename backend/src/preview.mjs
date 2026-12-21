import {quote} from "./plans.mjs";

// A client can change an existing enrollment, never create one or extend its deadline.
const eligible = `account_id=?1 AND expires_at>unixepoch('subsec')*1000
  AND NOT EXISTS (SELECT 1 FROM subscription_events WHERE account_id=?1)`;

export async function preview(db,id) {
  const row=await db.prepare(`SELECT revision,plan,period,seats,expires_at FROM plan_previews WHERE ${eligible}`).bind(id).first();
  if (!row) return null;
  return {revision:row.revision,plan:row.plan,period:row.period,seats:row.seats,
    expiresAt:new Date(row.expires_at).toISOString()};
}

export async function switchPlan(db,id,input,prices) {
  if (!input || input.accountId!==id || !Number.isSafeInteger(input.revision) || input.revision<0 ||
      !["Free","Pro","Business"].includes(input.plan) || !Number.isSafeInteger(input.seats) ||
      input.seats<1 || input.seats>2147483647) return false;
  const {plan,period,seats,revision}=input;
  const price=quote(plan,period,seats,prices);
  if (!price || price.currency!==input.currency || price.totalCents!==input.totalCents) return false;
  const capacity=plan==="Business"?seats:0;
  // Do not silently evict staff or invalidate a reserved invitation, even under concurrent edits.
  const result=await db.prepare(`UPDATE plan_previews SET revision=revision+1,plan=?2,period=?3,seats=?4
    WHERE ${eligible} AND revision=?5
    AND NOT EXISTS (SELECT 1 FROM team_seats WHERE owner_id=?1 AND slot>?4)
    AND NOT EXISTS (SELECT 1 FROM team_invitations WHERE owner_id=?1 AND slot>?4
      AND expires_at>unixepoch('subsec')*1000)`).bind(id,plan,period,capacity,revision).run();
  return result.meta.changes===1;
}
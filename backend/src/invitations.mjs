const week = 7 * 86400000;

export function normalizeEmail(value) {
  if (typeof value !== "string" || value.length > 254) return null;
  const email = value.trim().toLowerCase();
  const [local,domain,...extra] = email.split("@");
  if (extra.length || !domain || local.length > 64 || local.includes("..") ||
      !/^[a-z0-9_+'-][a-z0-9._+'-]*$/.test(local) || local.endsWith(".")) return null;
  const labels = domain.split(".");
  return labels.length >= 2 && labels.every(label => /^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$/.test(label))
    ? email : null;
}

export async function invitations(db,owner,email,now=Date.now()) {
  const [sent,inbox] = await db.batch([
    db.prepare(`SELECT id,slot,recipient AS email,expires_at AS expires,mail_status AS mailStatus
      FROM team_invitations WHERE owner_id=? AND expires_at>? ORDER BY slot`).bind(owner,now),
    db.prepare(`SELECT id,sender AS email,expires_at AS expires
      FROM team_invitations WHERE recipient=? AND expires_at>? ORDER BY expires_at DESC`).bind(email,now)
  ]);
  return {sent:sent.results,inbox:inbox.results};
}

export async function invite(db,owner,sender,input,now=Date.now()) {
  const {slot,previous,email}=input??{};
  const recipient=normalizeEmail(email);
  if (!sender || !recipient || sender===recipient || !Number.isSafeInteger(slot) || slot<1 ||
      !(previous===null || typeof previous==="string")) return false;
  const id=crypto.randomUUID();
  const [,result]=await db.batch([
    db.prepare("DELETE FROM team_invitations WHERE owner_id=? AND expires_at<=?").bind(owner,now),
    db.prepare(`
      INSERT INTO team_invitations(id,owner_id,slot,previous,sender,recipient,expires_at)
      SELECT ?1,?2,?3,?4,?5,?6,?7
      WHERE EXISTS (SELECT 1 FROM effective_terms WHERE account_id=?2 AND plan='Business'
        AND seats>=?3 AND valid_until>?8)
      AND (SELECT member_id FROM team_seats WHERE owner_id=?2 AND slot=?3) IS ?4
      AND NOT EXISTS (SELECT 1 FROM team_seats WHERE owner_id=?2 AND invited_email=?6)
      ON CONFLICT DO NOTHING
    `).bind(id,owner,slot,previous,sender,recipient,now+week,now)
  ]);
  return result.meta.changes===1 ? id : false;
}

export async function respond(db,account,email,input,now=Date.now()) {
  const {id,action}=input??{};
  if (typeof id!=="string" || id.length!==36) return false;
  if (action==="cancel" || action==="decline") {
    const field=action==="cancel" ? "owner_id" : "recipient";
    const result=await db.prepare(`DELETE FROM team_invitations WHERE id=? AND ${field}=?`)
      .bind(id,action==="cancel" ? account : email).run();
    return result.meta.changes===1;
  }
  if (action!=="accept" || !email) return false;
  // D1 executes both writes in a single transaction. A pending transfer
  // never removes the previous employee before the recipient accepts.
  const [result]=await db.batch([
    db.prepare(`
      INSERT INTO team_seats(owner_id,slot,member_id,invited_email)
      SELECT i.owner_id,i.slot,?1,i.recipient FROM team_invitations i
      WHERE i.id=?2 AND i.recipient=?3 AND i.expires_at>?4 AND i.owner_id<>?1
        AND EXISTS (SELECT 1 FROM effective_terms WHERE account_id=i.owner_id
          AND plan='Business' AND valid_until>?4 AND seats>=i.slot)
        AND (SELECT member_id FROM team_seats WHERE owner_id=i.owner_id AND slot=i.slot) IS i.previous
        AND NOT EXISTS (SELECT 1 FROM team_seats WHERE owner_id=i.owner_id AND member_id=?1)
      ON CONFLICT(owner_id,slot) DO UPDATE SET member_id=excluded.member_id,invited_email=excluded.invited_email
    `).bind(account,id,email,now),
    db.prepare(`DELETE FROM team_invitations WHERE id=? AND recipient=? AND EXISTS
      (SELECT 1 FROM team_seats s WHERE s.owner_id=team_invitations.owner_id
       AND s.slot=team_invitations.slot AND s.member_id=? AND s.invited_email=team_invitations.recipient)`)
      .bind(id,email,account)
  ]);
  return result.meta.changes===1;
}

import {normalizeEmail} from "./invitations.mjs";

const day = 86400000;

export function mailReady(env) {
  return !!normalizeEmail(env.INVITE_FROM) && !!(env.EMAIL?.send || env.BREVO_API_KEY);
}

// Fixed server-side template. Never pass through arbitrary headers, URLs or content.
async function deliver(env, recipient, language) {
  const from = normalizeEmail(env.INVITE_FROM);
  const subject = language === "uk" ? "Запрошення до команди BRNV Business" : "BRNV Business team invitation";
  const text = language === "uk"
    ? "Вас запрошено до команди BRNV Business. Відкрийте BRNV Text Shortcuts → Профіль, увійдіть через Google з адресою, на яку надійшов лист, і натисніть «Оновити». Перевірте, хто вас запросив, і натисніть «Приєднатися». Запрошення діє 7 днів від створення. Якщо ви не очікували цього листа, проігноруйте його."
    : "You have been invited to a BRNV Business team. Open Profile in BRNV Text Shortcuts, sign in with Google using this email address and select Refresh. Check who invited you, then select Join team. Invitations expire seven days after creation. If you did not expect this invitation, ignore this email.";
  if (env.EMAIL?.send) {
    await env.EMAIL.send({from,to:recipient,subject,text});
    return "accepted";
  }
  const response = await fetch("https://api.brevo.com/v3/smtp/email", {
    method:"POST",redirect:"manual",signal:AbortSignal.timeout(7000),
    headers:{"api-key":env.BREVO_API_KEY,"Content-Type":"application/json"},
    body:JSON.stringify({sender:{name:"BRNV Text Shortcuts",email:from},
      to:[{email:recipient}],subject,textContent:text})
  });
  if (!response.ok) return "failed";
  return (await response.json()).messageId ? "accepted" : "unknown";
}

export async function notify(env, owner, sender, id, language, now=Date.now()) {
  if (!sender || typeof id!=="string" || id.length!==36) return null;
  const db=env.DB;
  const invite=await db.prepare(`SELECT recipient FROM team_invitations
    WHERE id=? AND owner_id=? AND sender=? AND expires_at>?`).bind(id,owner,sender,now).first();
  if (!invite) return null;
  if (!mailReady(env)) return "unconfigured";
  const key=await crypto.subtle.digest("SHA-256",new TextEncoder().encode(invite.recipient));
  const recipientHash=btoa(String.fromCharCode(...new Uint8Array(key)));
  const attempt=crypto.randomUUID();

  // Reserve quota and claim the invitation in one transaction. Replays cannot
  // send duplicate messages, even if a cancellation creates a new reservation.
  const [reservation]=await db.batch([
    db.prepare(`INSERT INTO invite_mail_attempts(id,owner_id,recipient_hash,attempted_at)
      SELECT ?1,?2,?3,?4 WHERE EXISTS (
        SELECT 1 FROM team_invitations i JOIN effective_terms a ON i.owner_id=a.account_id
        WHERE i.id=?5 AND i.owner_id=?2 AND i.expires_at>?4
          AND a.plan='Business' AND a.valid_until>?4 AND a.seats>=i.slot
          AND (i.mail_status IN ('pending','failed') OR
            (i.mail_status IN ('unknown','sending') AND i.attempted_at<=?4-900000)))
      AND NOT EXISTS (SELECT 1 FROM invite_mail_attempts WHERE recipient_hash=?3 AND attempted_at>?4-60000)
      AND (SELECT COUNT(*) FROM invite_mail_attempts WHERE recipient_hash=?3 AND attempted_at>?6)<3
      AND (SELECT COUNT(*) FROM invite_mail_attempts WHERE owner_id=?2 AND attempted_at>?6)<100
      AND (SELECT COUNT(*) FROM invite_mail_attempts WHERE attempted_at>?6)<300
    `).bind(attempt,owner,recipientHash,now,id,now-day),
    db.prepare(`UPDATE team_invitations SET mail_status='sending',attempted_at=?
      WHERE id=? AND EXISTS (SELECT 1 FROM invite_mail_attempts WHERE id=?)`).bind(now,id,attempt)
  ]);
  if (!reservation.meta.changes) return "limited";
  let status;
  try { status=await deliver(env,invite.recipient,language); }
  catch { status="unknown"; }
  await db.prepare("UPDATE team_invitations SET mail_status=? WHERE id=? AND attempted_at=?")
    .bind(status,id,now).run();
  return status;
}

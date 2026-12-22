// An independent random session handle accompanies each verified Google token.
// Never use the analytics ID, a machine fingerprint or the Google token as a handle.
export const idleLimit=90*86400000;

export async function deviceSession(db,account,platform,handle,login) {
  const now=Date.now();
  const bytes=await crypto.subtle.digest("SHA-256",new TextEncoder().encode(handle));
  const digest=btoa(String.fromCharCode(...new Uint8Array(bytes)));
  if(login) {
    await db.prepare(`INSERT OR IGNORE INTO device_sessions(id,account_id,digest,platform,started,seen)
      SELECT ?,?,?,?,?,? WHERE (SELECT count(*) FROM device_sessions WHERE account_id=?)<100`)
      .bind(crypto.randomUUID(),account,digest,platform,now,now,account).run();
  }
  const row=await db.prepare(`SELECT id,seen FROM device_sessions
    WHERE digest=? AND account_id=? AND platform=? AND seen>?`).bind(digest,account,platform,now-idleLimit).first();
  if(!row)return null;
  if(now-row.seen>=60000) {
    const touched=await db.prepare("UPDATE device_sessions SET seen=max(seen,?) WHERE id=?").bind(now,row.id).run();
    if(!touched.meta.changes)return null;
  }
  return row.id;
}

export async function devices(db,account,current) {
  const {results}=await db.prepare(`SELECT id,platform,started,seen FROM device_sessions
    WHERE account_id=? AND seen>? ORDER BY id=? DESC, seen DESC`).bind(account,Date.now()-idleLimit,current).all();
  return results.map(row=>({...row,current:row.id===current}));
}

export async function revokeDevice(db,account,target) {
  if(target==="all") {
    await db.batch([
      db.prepare("DELETE FROM admin_sessions WHERE account_id=?").bind(account),
      db.prepare("DELETE FROM device_sessions WHERE account_id=?").bind(account)
    ]);
    return true;
  }
  if(typeof target!=="string" || !/^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/.test(target))return false;
  const result=await db.prepare("DELETE FROM device_sessions WHERE account_id=? AND id=?").bind(account,target).run();
  return result.meta.changes>0;
}

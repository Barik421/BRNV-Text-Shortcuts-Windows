import {overview} from "./analytics.mjs";
import {published,priceRows,validRates} from "./plans.mjs";
import {subscription} from "./subscriptions.mjs";
import {adminPage} from "./admin-page.mjs";

const cookie="__Host-brnv-admin";
const random=()=>crypto.randomUUID()+crypto.randomUUID();
async function hash(value) {
  const digest=await crypto.subtle.digest("SHA-256",new TextEncoder().encode(value));
  return btoa(String.fromCharCode(...new Uint8Array(digest)));
}
export async function roleFor(db,id) {
  return (await db.prepare("SELECT role FROM admin_roles WHERE account_id=?").bind(id).first())?.role??null;
}
export async function issueTicket(db,id,json,device) {
  if (!await roleFor(db,id)) return json({error:"forbidden"},403);
  const code=random();
  await db.batch([
    db.prepare("DELETE FROM admin_sessions WHERE account_id=? AND kind='ticket'").bind(id),
    db.prepare("INSERT INTO admin_sessions(digest,account_id,kind,expires,device_id) VALUES (?,?,'ticket',?,?)").bind(await hash(code),id,Date.now()+60000,device)
  ]);
  return json({code});
}

const uuid=x=>typeof x==="string" && /^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/.test(x);
const headers={"Cache-Control":"no-store","Referrer-Policy":"no-referrer","X-Frame-Options":"DENY",
  "X-Content-Type-Options":"nosniff","Cross-Origin-Opener-Policy":"same-origin"};
const reply=(data,status=200,extra={})=>Response.json(data,{status,headers:{...headers,...extra}});
const denied=()=>reply({error:"forbidden"},403);
const invalid=()=>reply({error:"invalid"},400);
const conflict=()=>reply({error:"conflict"},409);
const setCookie=(value,seconds)=>({"Set-Cookie":cookie+"="+value+"; Max-Age="+seconds+"; Path=/; Secure; HttpOnly; SameSite=Strict"});
const roleSQL=`SELECT r.account_id AS id,r.role,s.expires FROM admin_sessions s JOIN admin_roles r ON r.account_id=s.account_id
 WHERE s.device_id IS NOT NULL AND s.digest=? AND s.kind='session' AND s.expires>unixepoch('subsec')*1000
 AND NOT EXISTS(SELECT 1 FROM cloud_blocks b WHERE b.account_id=r.account_id)`;

export async function adminRequest(req,db,read,macLoginConfigured=false) {
  const url=new URL(req.url);
  if (url.search) return invalid();
  if (req.method==="GET" && url.pathname==="/admin") {
    const nonce=crypto.randomUUID();
    return new Response(adminPage(nonce),{headers:{...headers,"Content-Type":"text/html; charset=utf-8",
      "Content-Security-Policy":"default-src 'none'; script-src 'nonce-"+nonce+"'; style-src 'nonce-"+nonce+"'; connect-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'"}});
  }
  if (req.method!=="POST" || req.headers.get("Origin")!==url.origin ||
      req.headers.get("X-BRNV-Admin")!=="1") return denied();
  const body=await read(req,4096);
  if (!body || typeof body!=="object") return invalid();
  if (url.pathname==="/admin/login") {
    if (typeof body.code!=="string" || body.code.length!==72) return denied();
    const session=random();
    const result=await db.prepare(`UPDATE admin_sessions SET digest=?,kind='session',expires=?
      WHERE device_id IS NOT NULL AND digest=? AND kind='ticket' AND expires>? AND account_id IN (SELECT account_id FROM admin_roles)`)
      .bind(await hash(session),Date.now()+1800000,await hash(body.code),Date.now()).run();
    return result.meta.changes===1?reply({ok:true},200,setCookie(session,1800)):denied();
  }
  const key=(req.headers.get("Cookie")??"").split(";").map(s=>s.trim()).find(s=>s.startsWith(cookie+"="))?.slice(cookie.length+1);
  if (key?.length!==72) return denied();
  const digest=await hash(key);
  if (url.pathname==="/admin/logout") {
    await db.prepare("DELETE FROM admin_sessions WHERE digest=?").bind(digest).run();
    return reply({ok:true},200,setCookie("",0));
  }
  const actor=await db.prepare(roleSQL).bind(digest).first();
  if (!actor) return denied();
  const owner=actor.role==="owner";
  if (url.pathname==="/admin/change") return change(db,actor,digest,body);
  if (url.pathname!=="/admin/read") return invalid();
  const version=await db.prepare("SELECT coalesce(max(id),0) AS v FROM admin_audit").first("v");
  const base={role:actor.role,self:actor.id,version,expires:actor.expires};
  if (body.page==="home") body.page=owner?"analytics":"users";
  if (body.page==="analytics" && owner) {
    if (![7,30,90].includes(body.days)) return invalid();
    return reply({...base,metrics:{...await overview(db,body.days),macLoginConfigured}});
  }
  if (body.page==="prices" && owner) {
    const rates={};
    for (const region of ["UA","DE","US"]) {
      const c=await published(db,region);
      rates[c.currency]=priceRows(c);
    }
    return reply({...base,rates});
  }
  if (body.page==="audit" && owner) return reply({...base,rows:(await db.prepare(`
    SELECT l.*,a.display_name AS name FROM admin_audit l JOIN accounts a ON a.id=l.actor
    ORDER BY l.id DESC LIMIT 100`).all()).results});
  if (body.page==="detail" && uuid(body.id)) {
    const user=await db.prepare("SELECT * FROM admin_directory WHERE id=?").bind(body.id).first();
    if (!user) return conflict();
    const [seats,invites,terms,manual,trials]=await db.batch([
      db.prepare("SELECT s.slot,s.member_id AS id,a.display_name AS name FROM team_seats s JOIN accounts a ON a.id=s.member_id WHERE s.owner_id=? ORDER BY s.slot"),
      db.prepare("SELECT id,slot,expires_at FROM team_invitations WHERE owner_id=? AND expires_at>unixepoch('subsec')*1000"),
      db.prepare("SELECT plan,status,valid_until,seats,period FROM service_terms WHERE account_id=? AND valid_until>unixepoch('subsec')*1000"),
      db.prepare("SELECT * FROM manual_access WHERE account_id=? AND valid_until>unixepoch('subsec')*1000"),
      db.prepare("SELECT plan,valid_until FROM trials WHERE account_id=?")
    ].map(s=>s.bind(body.id)));
    return reply({...base,user,seats:seats.results,invites:invites.results,terms:terms.results,
      manual:manual.results[0],trials:trials.results,access:await subscription(db,body.id)});
  }
  const filters={users:"1",teams:"(capacity>0 OR assigned>0)",subscriptions:"(pro OR capacity>0 OR member)",roles:"role IS NOT NULL"};
  if (typeof body.page!=="string" || !Object.hasOwn(filters,body.page) || (body.page==="roles" && !owner)) return denied();
  const q=String(body.search??"").trim().toLowerCase().slice(0,100);
  const offset=Number.isSafeInteger(body.offset)&&body.offset>=0?body.offset:0;
  const [stats,rows]=await db.batch([
    db.prepare("SELECT count(*) AS users,count(capacity) AS teams,coalesce(sum(pro),0) AS pro,coalesce(sum(blocked),0) AS blocked FROM admin_directory"),
    db.prepare(`SELECT * FROM admin_directory WHERE ${filters[body.page]} AND
      (instr(lower(coalesce(name,'')),?1)>0 OR instr(id,?1)>0 OR instr(coalesce(name,''),?2)>0)
      ORDER BY created DESC,id LIMIT 26 OFFSET ?3`).bind(q,String(body.search??"").trim().slice(0,100),offset)
  ]);
  return reply({...base,stats:stats.results[0],rows:rows.results.slice(0,25),more:rows.results.length>25});
}

async function change(db,actor,digest,b) {
  const {action,id}=b;
  const owner=actor.role==="owner";
  if (!owner && !(actor.role==="moderator" && action==="block")) return denied();
  if (!Number.isSafeInteger(b.version) || b.version<0) return invalid();
  const statements=[];
  // A concurrent seat move or invitation acceptance must not produce a false audit record.
  function requireMatch(sql,...args) {
    add(`INSERT INTO admin_audit(actor,action,target,detail,created)
      SELECT NULL,'guard','','',0 WHERE NOT EXISTS (${sql})`,...args);
  }
  const add=(sql,...args)=>statements.push(db.prepare(sql).bind(...args));
  let detail="",target=id;
  if (action==="prices") {
    if (!["UAH","USD","EUR"].includes(b.currency) || !validRates(b.rates)) return invalid();
    target=b.currency;
    detail=JSON.stringify(b.rates);
    add("INSERT OR REPLACE INTO price_overrides(currency,rates) VALUES (?,?)",target,detail);
  } else {
    if (!uuid(id) || !(await db.prepare("SELECT 1 FROM accounts WHERE id=?").bind(id).first())) return invalid();
    const role=await roleFor(db,id);
    if (action==="role") {
      if (id===actor.id || role==="owner" || !["staff","moderator","none"].includes(b.role)) return denied();
      if (await db.prepare("SELECT 1 FROM cloud_blocks WHERE account_id=?").bind(id).first()) return conflict();
      detail=b.role;
      add("DELETE FROM admin_sessions WHERE account_id=?",id);
      add("DELETE FROM admin_roles WHERE account_id=? AND role<>'owner'",id);
      if (b.role!=="none") add("INSERT INTO admin_roles VALUES (?,?)",id,b.role);
    } else if (action==="block") {
      if (role || id===actor.id || typeof b.blocked!=="boolean") return denied();
      detail=b.blocked?"on":"off";
      add(b.blocked?"INSERT INTO cloud_blocks VALUES (?)":"DELETE FROM cloud_blocks WHERE account_id=?",id);
    } else if (action==="grant" || action==="revoke") {
      const current=await db.prepare("SELECT * FROM manual_access WHERE account_id=?").bind(id).first();
      let seats=0;
      if (action==="grant") {
        if (!["Pro","Business"].includes(b.plan) || !Number.isInteger(b.days) || b.days<1 || b.days>3650 ||
            !Number.isInteger(b.seats) || (b.plan==="Business" ? b.seats<5 || b.seats>100000 : b.seats!==1)) return invalid();
        seats=b.plan==="Business"?b.seats:0;
        const until=Date.now()+b.days*86400000;
        detail=b.plan+" · "+b.days+" d · "+b.seats;
        add("INSERT OR REPLACE INTO manual_access VALUES (?,?,?,?)",id,b.plan,b.seats,until);
      } else {
        if (!current) return conflict();
        detail=current.plan;
        add("DELETE FROM manual_access WHERE account_id=?",id);
      }
      if (current?.plan==="Business" && current.valid_until>Date.now() && seats<current.seats) {
        // Abort the entire transaction if the new limit would strand a seat.
        add(`INSERT INTO admin_audit(actor,action,target,detail,created)
          SELECT NULL,'guard','','',0 WHERE EXISTS (SELECT 1 FROM team_seats WHERE owner_id=?1 AND slot>?2)
          OR EXISTS (SELECT 1 FROM team_invitations WHERE owner_id=?1 AND slot>?2 AND expires_at>unixepoch('subsec')*1000)`,id,seats);
      }
    } else if (action==="extend") {
      if (!["Pro","Business"].includes(b.plan) || !Number.isInteger(b.days) || b.days<1 || b.days>365) return invalid();
      const trial=await db.prepare(`SELECT 1 FROM trials WHERE account_id=?1 AND plan=?2 AND NOT EXISTS
        (SELECT 1 FROM subscription_events WHERE account_id=?1 AND plan=?2)`).bind(id,b.plan).first();
      if (!trial) return conflict();
      detail=b.plan+" +"+b.days+" d";
      add("UPDATE trials SET valid_until=max(valid_until,?)+? WHERE account_id=? AND plan=?",Date.now(),b.days*86400000,id,b.plan);
    } else if (action==="release") {
      if (!Number.isSafeInteger(b.slot) || !uuid(b.member)) return invalid();
      detail=String(b.slot);
      requireMatch(`SELECT 1 FROM team_seats WHERE owner_id=?1 AND slot=?2 AND member_id=?3
        AND NOT EXISTS (SELECT 1 FROM team_invitations WHERE owner_id=?1 AND slot=?2 AND expires_at>unixepoch('subsec')*1000)`,id,b.slot,b.member);
      add("DELETE FROM team_seats WHERE owner_id=? AND slot=? AND member_id=?",id,b.slot,b.member);
    } else if (action==="cancelInvite" && uuid(b.invite)) {
      requireMatch("SELECT 1 FROM team_invitations WHERE owner_id=? AND id=?",id,b.invite);
      add("DELETE FROM team_invitations WHERE owner_id=? AND id=?",id,b.invite);
    } else return invalid();
  }
  // The audit row is also the optimistic lock. NULL actor rolls back a stale or revoked operation.
  const audit=db.prepare(`INSERT INTO admin_audit(actor,action,target,detail,created)
    VALUES ((SELECT id FROM (${roleSQL}) WHERE id=? AND role=? AND
    (SELECT coalesce(max(id),0) FROM admin_audit)=?),?,?,?,?)`)
    .bind(digest,actor.id,actor.role,b.version,action,target,detail,Date.now());
  try {
    await db.batch([audit,...statements]);
    return reply({ok:true});
  } catch { return conflict(); }
}
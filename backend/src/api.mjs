import {createRemoteJWKSet, errors, jwtVerify} from "jose";
import {desktopAccess, subscription} from "./subscriptions.mjs";
import {catalog, quote} from "./plans.mjs";
import {changeSeat, startTrial, team} from "./teams.mjs";
import {invite, invitations, normalizeEmail, respond} from "./invitations.mjs";
import {mailReady, notify} from "./mail.mjs";

import {shared} from "./shared.mjs";
async function seatInput(request, limit=512) {
  if (request.headers.get("content-type")?.split(";")[0] !== "application/json" || !request.body)
    return null;
  const bytes = new Uint8Array(limit);
  let length = 0;
  for await (const chunk of request.body) {
    if (length + chunk.length > bytes.length) return null;
    bytes.set(chunk, length);
    length += chunk.length;
  }
  try { return JSON.parse(new TextDecoder().decode(bytes.subarray(0,length))); }
  catch { return null; }
}

const googleKeys = createRemoteJWKSet(new URL("https://www.googleapis.com/oauth2/v3/certs"), {
  timeoutDuration: 4000, cooldownDuration: 30000
});
const json = (body,status=200) => Response.json(body,{
  status,headers:{"Cache-Control":"no-store","X-Content-Type-Options":"nosniff"}
});
const unauthorized = () => json({error:"invalid_identity"},401);

async function authenticate(header, audiences, keys) {
  if (!header || header.length > 8192 || !/^Bearer [\w-]+\.[\w-]+\.[\w-]+$/i.test(header)) return null;
  try {
    const {payload} = await jwtVerify(header.slice(7), keys, {
      issuer:["https://accounts.google.com","accounts.google.com"],
      audience:audiences, algorithms:["RS256"], requiredClaims:["sub","exp","iat"],
      maxTokenAge:"1h"
    });
    if (typeof payload.aud !== "string" ||
        (payload.azp !== undefined && !audiences.includes(payload.azp)) ||
        typeof payload.sub !== "string" || !/^[\x21-\x7e]{1,255}$/.test(payload.sub)) return null;
    return {subject:payload.sub,email:payload.email_verified===true ? normalizeEmail(payload.email) : null};
  } catch (error) {
    if (error instanceof errors.JOSEError && !(error instanceof errors.JWKSTimeout)) return null;
    throw error;
  }
}

export function createApi(keys=googleKeys) {
  return async (request, env) => {
    const url = new URL(request.url);
    if (url.protocol !== "https:" && !["localhost","127.0.0.1","[::1]"].includes(url.hostname))
      return json({error:"https_required"},400);
    if (request.method==="GET" && url.pathname==="/health") return json({ok:true});
    const route = request.method + " " + url.pathname;
    if (route === "GET /v1/plans") return json(catalog);
    if (route === "GET /v1/quote") {
      const params = url.searchParams;
      const count = params.get("seats") ?? "1";
      const price = /^[1-9]\d*$/.test(count) && quote(params.get("plan"),params.get("period"),Number(count));
      return price ? json(price) : json({error:"invalid_quote"},400);
    }
    const register = route === "POST /v1/account";
    const update = route === "PUT /v1/team/seat";
    const invitation = ["POST /v1/team/invite","POST /v1/team/respond","POST /v1/team/retry"].includes(route);
    const trial = /^POST \/v1\/trials\/(Pro|Business)$/.exec(route)?.[1];
    const library = route==="GET /v1/shared" || route==="POST /v1/shared";
    if (!library && !register && !trial && !update && !invitation && route !== "GET /v1/team" && route !== "GET /v1/me" && route !== "GET /v1/profile")
      return json({error:"not_found"},404);
    // Workers may expose an empty stream for a POST with Content-Length: 0.
    if (url.search || (!update && !invitation && route!=="POST /v1/shared" && request.body !== null && request.headers.get("content-length") !== "0"))
      return json({error:"unexpected_input"},400);
    const clients=(env.GOOGLE_CLIENT_IDS??"").split(",").map(x=>x.trim()).filter(Boolean);
    if (!clients.length || !env.DB) return json({error:"not_configured"},503);
    try {
      const identity=await authenticate(request.headers.get("Authorization"),clients,keys);
      if (!identity) return unauthorized();
      const {subject,email}=identity;
      const db=env.DB;
      const find=()=>db.prepare("SELECT id,created_at FROM accounts WHERE google_subject=?").bind(subject).first();
      let account=await find();
      if (!account && register) {
        await db.prepare("INSERT INTO accounts (id,google_subject,created_at) VALUES (?,?,?) ON CONFLICT(google_subject) DO NOTHING")
          .bind(crypto.randomUUID(),subject,Date.now()).run();
        account=await find();
      }
      if (!account) return json({error:"account_missing"},404);
      if (library) return await shared(db,account.id,request.method==="GET" ? undefined : await seatInput(request,512000),
        json,request.headers.get("X-BRNV-Shared-Version")==="2");
      if (invitation) {
        const input=await seatInput(request);
        if (route==="POST /v1/team/respond") {
          const ok=await respond(db,account.id,email,input);
          return ok ? json({ok:true}) : json({error:"invitation_conflict"},409);
        }
        const id=route==="POST /v1/team/invite" ? await invite(db,account.id,email,input) : input?.id;
        if (!id) return json({error:"invitation_conflict"},409);
        const mail=await notify(env,account.id,email,id,input?.language);
        if (!mail) return json({error:"invitation_conflict"},409);
        if (route==="POST /v1/team/retry" && mail==="limited") return json({error:"retry_later"},429);
        return json({ok:true,mail});
      }
      if (trial && !await startTrial(db,account.id,trial))
        return json({error:"trial_unavailable"},409);
      if (update) {
        const result = await changeSeat(db,account.id,await seatInput(request));
        if (result !== "updated") return json({error:result},result === "invalid_seat" ? 400 : 409);
      }
      if (update || route === "GET /v1/team" || trial === "Business")
        return json(await team(db,account.id));
      const profile = {
        accountId:account.id, createdAt:new Date(account.created_at).toISOString(),
        subscription:await subscription(db,account.id)
      };
      if (route === "GET /v1/profile") {
        const history = await db.prepare(`
          SELECT plan FROM trials WHERE account_id=?
          UNION SELECT plan FROM subscription_events WHERE account_id=?
        `).bind(account.id,account.id).all();
        const used = new Set(history.results.map(row => row.plan));
        return json({...profile, desktop:await desktopAccess(db,account.id,profile.subscription), catalog, team:await team(db,account.id),email,mailReady:mailReady(env),
          invitations:await invitations(db,account.id,email),
          canTryPro:!used.has("Pro") && profile.subscription.plan==="Free",
          canTryBusiness:!used.has("Business")});
      }
      return json(profile);
    } catch {
      return json({error:"temporarily_unavailable"},503);
    }
  };
}

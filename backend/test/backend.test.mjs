import {desktopClients} from "../src/api.mjs";
import {collect,overview} from "../src/analytics.mjs";
import test, {before,after} from "node:test";
import assert from "node:assert/strict";
import {readFile} from "node:fs/promises";
import {Miniflare,Response} from "miniflare";
import {exportJWK,generateKeyPair,SignJWT} from "jose";
import {desktopAccess,recordSubscription,subscription} from "../src/subscriptions.mjs";
import {changeSeat, startTrial, team} from "../src/teams.mjs";
import {quote} from "../src/plans.mjs";

const {privateKey,publicKey}=await generateKeyPair("RS256");
const jwk={...await exportJWK(publicKey),kid:"fixture",alg:"RS256",use:"sig"};
const now=Math.floor(Date.now()/1000);
const token=(sub,overrides={},key=privateKey)=>new SignJWT({
  sub,iss:"https://accounts.google.com",aud:"windows",iat:now,exp:now+600,...overrides
}).setProtectedHeader({alg:"RS256",kid:"fixture"}).sign(key);

let runtime,db;
const sentMail=[];
before(async()=>{
  const contents=await readFile("dist/worker.js","utf8");
  runtime=new Miniflare({workers:[{config:{
    name:"accounts",compatibilityDate:"2026-01-15",
    manifest:{mainModule:"worker.js",modules:{"worker.js":{type:"esm",contents}}},
    env:{DB:{type:"d1",id:"test"},GOOGLE_CLIENT_IDS:{type:"text",value:"windows"},MACOS_GOOGLE_CLIENT_ID:{type:"text",value:"mac"},
      INVITE_FROM:{type:"text",value:"invite@example.org"},BREVO_API_KEY:{type:"text",value:"fixture"}}
  },dev:{
    unsafeRegisterWorker:false,
    outboundService:{type:"fetcher",handler:async request=>{
      if(request.url==="https://oauth2.googleapis.com/tokeninfo"){
        assert.equal(request.method,"POST");
        const id="438456051592-dmvm744jkdq1ivilq9pae7ou5ocp3ijr.apps.googleusercontent.com";
        const value=request.headers.get("authorization");
        return Response.json({aud:value==="Bearer wrong"?"other":id,sub:"cross-platform",azp:id,
          expires_in:value==="Bearer expired"?0:3600,scope:value==="Bearer drive"?"openid drive.file":"openid email",
          email:"fixture@example.org",email_verified:"true"});
      }
      if(request.url==="https://api.brevo.com/v3/smtp/email"){
        assert.equal(request.headers.get("api-key"),"fixture");
        const mail=await request.json();
        sentMail.push(mail);
        if(mail.to[0].email==="reject@example.org") return new Response(null,{status:403});
        return Response.json({messageId:"fixture"},{status:201});
      }
      assert.equal(request.url,"https://www.googleapis.com/oauth2/v3/certs");
      assert.equal(request.headers.has("authorization"),false);
      return Response.json({keys:[jwk]});
    }}
  }
  }]});
  db=await runtime.getD1Database("DB");
  const sql=await readFile("migrations/0001_accounts.sql","utf8");
  for(const statement of sql.split(/;\s*(?=CREATE |-- Each|-- Order)/).filter(s=>s.trim()))
    await db.prepare(statement).run();
  const teams=await readFile("migrations/0002_teams.sql","utf8");
  for(const statement of teams.split(";").filter(s=>s.trim()))
    await db.prepare(statement).run();
  const invites=await readFile("migrations/0003_invitations.sql","utf8");
  for(const statement of invites.split(";").filter(s=>s.trim()))
    await db.prepare(statement).run();
  const mail=await readFile("migrations/0004_invite_mail.sql","utf8");
  for(const statement of mail.split(";").filter(s=>s.trim()))
    await db.prepare(statement).run();
  await db.prepare((await readFile("migrations/0006_display_name.sql","utf8")).trim()).run();
  await db.prepare((await readFile("migrations/0007_avatar.sql","utf8")).trim()).run();
  const preview=await readFile("migrations/0008_plan_preview.sql","utf8");
  for (const statement of preview.split(";").filter(s=>s.trim())) await db.prepare(statement).run();
  const admin=await readFile("migrations/0009_admin.sql","utf8");
  for (const statement of admin.split(";").filter(s=>s.trim())) await db.prepare(statement).run();
  const analytics=await readFile("migrations/0010_analytics.sql","utf8");
  for (const statement of analytics.split(";").filter(s=>s.trim())) await db.prepare(statement).run();
  await db.prepare("INSERT INTO daily_activity VALUES (1,'windows','a','UA'),(1,'chrome','b','DE')").run();
  const previous=await db.prepare("SELECT * FROM daily_activity ORDER BY platform").all();
  const migration=await readFile("migrations/0011_macos.sql","utf8");
  await db.batch(migration.split(";").filter(s=>s.trim()).map(s=>db.prepare(s)));
  assert.deepEqual((await db.prepare("SELECT * FROM daily_activity ORDER BY platform").all()).results,previous.results);
  await db.prepare("DELETE FROM daily_activity WHERE day=1").run();
  const deviceSql=await readFile("migrations/0012_devices.sql","utf8");
  await db.batch(deviceSql.split(";").filter(s=>s.trim()).map(s=>db.prepare(s)));
  const shared=await readFile("migrations/0005_shared.sql","utf8");
  for(const statement of shared.split(/;\s*(?=CREATE )/)) await db.prepare(statement).run();
});
after(async()=>await runtime?.dispose());
test("shared folders isolate members, guard revisions and revoke access on seat transfer",async()=>{
  const owner=await account("org"), member=await account("staff"), other=await account("other-staff");
  await startTrial(db,owner,"Business");
  await changeSeat(db,owner,{slot:1,previous:null,memberId:member});
  const read=async who=>(await call("/v1/shared",await token(who))).data.folders;
  const write=async (who,body)=>(await call("/v1/shared",await token(who),"POST",
    JSON.stringify({accountId:who==="org"?owner:member,...body}))).status;
  assert.equal(await write("org",{action:"create",name:"Support"}),200);
  const folder=(await read("org"))[0].id;
  const grant=(role,revision)=>write("org",{action:"grant",folder,member,role,revision});
  assert.deepEqual(await read("staff"),[]);
  assert.equal(await grant("use",1),200);
  const item={action:"save",folder,name:"Greeting",trigger:";hi",text:"Welcome!"};
  assert.equal(await write("org",{...item,revision:2}),200);
  const copy=(await read("staff"))[0];
  assert.equal(copy.items[0].text,item.text);
  assert.deepEqual(copy.grants,{});
  assert.equal(await write("staff",{...item,revision:3}),409);
  assert.equal(await grant("edit",2),409);
  assert.equal((await read("staff"))[0].role,"use");
  assert.equal(await grant("edit",3),200);
  assert.equal(await write("staff",{action:"grant",folder,member:other,revision:4,role:"edit"}),409);
  const edit={...item,id:copy.items[0].id,revision:4,text:"Updated"};
  assert.equal(await write("staff",{...edit,text:"⟦clipboard⟧"}),400);
  assert.equal(await write("staff",edit),200);
  assert.equal(await write("org",edit),409);
  assert.equal((await read("org"))[0].items[0].text,"Updated");
  assert.equal(await grant("none",5),200);
  assert.deepEqual(await read("staff"),[]);
  assert.equal(await grant("edit",6),200);
  await changeSeat(db,owner,{slot:1,previous:member,memberId:other});
  assert.deepEqual(await read("staff"),[]);
  assert.deepEqual(await read("other-staff"),[]);
  await changeSeat(db,owner,{slot:1,previous:other,memberId:member});
  assert.deepEqual(await read("staff"),[]);
  assert.equal(await grant("use",7),200);
  assert.equal(await write("staff",{action:"deleteFolder",folder,revision:8}),409);
  assert.equal(await write("staff",{...edit,action:"remove",revision:8}),409);
  assert.equal(await write("org",{action:"create",name:"Temporary"}),200);
  const second=(await read("org")).find(f=>f.id!==folder);
  assert.equal(await write("org",{action:"deleteFolder",folder:second.id,revision:1}),200);
  assert.equal((await read("org")).length,1);
  await db.prepare("UPDATE trials SET valid_until=started_at+1 WHERE account_id=?").bind(owner).run();
  assert.deepEqual(await read("staff"),[]);
  assert.equal(await write("org",{...edit,revision:8}),409);
});
const handles=new Map();
const newHandle=()=>crypto.randomUUID().replaceAll("-","")+crypto.randomUUID().replaceAll("-","");
async function call(path,bearer,method="GET",body,headers={}) {
  const identity=bearer?.split(".").length===3 ? JSON.parse(Buffer.from(bearer.split(".")[1],"base64url")) : {};
  const key=identity.sub+":"+identity.aud;
  if(!handles.has(key))handles.set(key,newHandle());
  headers={"X-BRNV-Device":handles.get(key),...(["/v1/account","/v1/chrome"].includes(path)?{"X-BRNV-Login":"1"}:{}),...headers};
  const res=await runtime.dispatchFetch("https://brnv.test"+path,{
    method,body,headers:bearer?{Authorization:"Bearer "+bearer,"Content-Type":"application/json",...headers}:{}
  });
  assert.equal(res.headers.get("cache-control"),"no-store");
  return {status:res.status,data:await res.json()};
}
async function account(sub){
  const res=await call("/v1/account",await token(sub),"POST");
  assert.equal(res.status,200);
  return res.data.accountId;
}

test("admin sessions, delegation, access grants, team seats, pricing and revocation",async()=>{
  const manager=await account("admin-owner"), helper=await account("admin-helper"), target=await account("admin-target");
  const ticket=async sub=>call("/v1/admin-ticket",await token(sub),"POST");
  assert.equal((await ticket("admin-owner")).status,403);
  await db.prepare("INSERT INTO admin_roles VALUES (?,'owner')").bind(manager).run();
  const post=async(path,data,cookie="",origin="https://brnv.test")=>runtime.dispatchFetch("https://brnv.test/admin/"+path,
    {method:"POST",headers:{origin,cookie,"Content-Type":"application/json","X-BRNV-Admin":"1"},body:JSON.stringify(data)});
  const login=async sub=>{
    const {code}=(await ticket(sub)).data;
    const r=await post("login",{code});
    assert.equal(r.status,200);
    assert.equal((await post("login",{code})).status,403);
    return r.headers.get("set-cookie").split(";")[0];
  };
  const cookie=await login("admin-owner");
  const read=async(page="users",session=cookie)=> (await post("read",{page},session)).json();
  assert.equal((await post("read",{page:"users"})).status,403);
  assert.equal((await post("read",{page:"users"},cookie,"https://other.invalid")).status,403);
  const state=await read();
  assert.equal(state.role,"owner");
  const change=async(body,session=cookie,version)=>
    (await post("change",{id:target,...body,version:version??(await read()).version},session)).status;
  assert.equal(await change({action:"role",id:manager,role:"none"}),403);
  assert.equal(await change({action:"role",id:helper,role:"owner"}),403);
  assert.equal(await change({action:"role",id:helper,role:"staff"}),200);
  const staff=await login("admin-helper");
  const payload={page:"analytics",days:30};
  assert.equal((await post("read",payload,staff)).status,403);
  assert.equal((await post("read",payload)).status,403);
  assert.equal((await post("read",{...payload,days:365},cookie)).status,400);
  const metrics=(await (await post("read",payload,cookie)).json()).metrics;
  assert.equal(metrics.macLoginConfigured,true);
  assert.equal(metrics.daily.length,30);
  assert.equal(metrics.daily[0].active,null);
  assert.deepEqual(metrics.revenue,[]);
  assert.equal((await read("teams",staff)).role,"staff");
  assert.equal(await change({action:"block",blocked:true},staff),403);
  assert.equal(await change({action:"role",id:helper,role:"moderator"}),200);
  assert.equal((await post("read",{page:"users"},staff)).status,403);
  const mod=await login("admin-helper");
  assert.equal(await change({action:"block",id:manager,blocked:true},mod),403);
  assert.equal(await change({action:"block",blocked:true},mod),200);
  assert.equal((await call("/v1/profile",await token("admin-target"))).status,403);
  assert.equal(await change({action:"block",blocked:false},mod),200);
  const grant={action:"grant",plan:"Pro",days:7,seats:1};
  assert.equal(await change(grant,mod),403);
  assert.equal(await change(grant,cookie,state.version),409);
  assert.equal(await change(grant),200);
  assert.equal((await subscription(db,target)).plan,"Pro");
  assert.equal(await change({...grant,plan:"Business",seats:8}),200);
  assert.equal((await team(db,target)).capacity,8);
  await changeSeat(db,target,{slot:7,previous:null,memberId:helper});
  assert.equal(await change({action:"revoke"}),409);
  const beforeRelease=(await read()).version;
  assert.equal(await change({action:"release",slot:7,member:manager}),409);
  assert.equal((await read()).version,beforeRelease);
  assert.equal(await change({action:"release",slot:7,member:helper}),200);
  assert.equal(await change({action:"revoke"}),200);
  assert.equal((await team(db,target)).capacity,0);
  assert.equal(await change({action:"role",id:helper,role:"none"}),200);
  assert.equal((await post("read",{page:"users"},mod)).status,403);
  await startTrial(db,target,"Pro");
  const original=Date.parse((await subscription(db,target)).validUntil);
  assert.equal(await change({action:"extend",plan:"Pro",days:7}),200);
  assert.equal(Date.parse((await subscription(db,target)).validUntil),original+7*86400000);
  const rates=(await read("prices")).rates.EUR;
  rates[0]=[425,4000];
  assert.equal(await change({action:"prices",currency:"EUR",rates}),200);
  assert.equal((await call("/v1/plans","x","GET",undefined,{"X-BRNV-Market":"DE"})).data.Pro.monthly,425);
  await db.prepare("DELETE FROM price_overrides").run();
  assert.ok((await read("audit")).rows.length>5);
  const alternate={"X-BRNV-Device":newHandle()};
  const adminToken=await token("admin-owner");
  await call("/v1/account",adminToken,"POST",undefined,alternate);
  const extra=(await call("/v1/admin-ticket",adminToken,"POST",undefined,alternate)).data;
  const session=(await post("login",extra)).headers.get("set-cookie").split(";")[0];
  const info=(await call("/v1/profile",adminToken)).data;
  assert.equal((await call("/v1/devices/revoke",adminToken,"POST",JSON.stringify({
    accountId:info.accountId,target:info.devices.find(d=>!d.current).id}))).status,200);
  assert.equal((await post("read",{page:"users"},session)).status,403);
  assert.equal((await post("read",{page:"users"},cookie)).status,200);
  assert.equal((await post("logout",{},cookie)).status,200);
  assert.equal((await post("read",{page:"users"},cookie)).status,403);
});

if (process.env.BRNV_ADMIN_UI==="1") test("admin dashboard in isolated Chrome",async()=>{
  const {createRequire}=await import("node:module");
  const {chromium}=createRequire(import.meta.url)("playwright");
  const auth=await token("admin-owner");
  const code=(await call("/v1/admin-ticket",auth,"POST")).data.code;
  const browser=await chromium.launch({channel:"chrome",headless:true});
  try {
    const page=await browser.newPage({viewport:{width:1280,height:830}});
    page.setDefaultTimeout(5000);
    page.on("pageerror",err=>console.error(err.name));
    await page.route("**/*",async route=>{
      const req=route.request();
      if(!req.url().startsWith("https://brnv.test/admin"))return route.abort();
      const res=await runtime.dispatchFetch(req.url(),{method:req.method(),headers:await req.allHeaders(),body:req.postData()});
      await route.fulfill({status:res.status,headers:Object.fromEntries(res.headers),body:await res.text()});
    });
    await page.goto("https://brnv.test/admin#"+code);
    await page.getByRole("heading",{name:"Аналітика"}).waitFor();
    await page.locator("svg.trend").first().waitFor();
    await page.getByText("macOS",{exact:true}).waitFor();
    if(process.env.BRNV_ADMIN_SCREENSHOT==="1") await page.screenshot({path:"../artifacts/admin-analytics.png",fullPage:true});
    for(const period of [7,90]){
      await page.setViewportSize({width:390,height:844});
      await page.getByText(period+" днів",{exact:true}).click();
      await page.locator(".chosen").getByText(period+" днів",{exact:true}).or(page.locator("button.chosen",{hasText:period+" днів"})).first().waitFor();
      assert.ok(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
    }
    await page.setViewportSize({width:1280,height:830});
    await page.getByText("Користувачі",{exact:true}).first().click();
    await page.getByRole("heading",{name:"Користувачі"}).waitFor();
    assert.equal(page.url(),"https://brnv.test/admin");
    if(process.env.BRNV_ADMIN_SCREENSHOT==="1") await page.screenshot({path:"../artifacts/admin-users.png"});
    await page.getByText("Відкрити →").first().click();
    await page.getByText("Надати доступ").click();
    await page.getByText("Скасувати",{exact:true}).click();
    await page.getByText("Тарифи",{exact:true}).click();
    await page.getByText("Зберегти ціни").waitFor();
    if(process.env.BRNV_ADMIN_SCREENSHOT==="1") await page.screenshot({path:"../artifacts/admin-prices.png"});
    await page.setViewportSize({width:390,height:844});
    assert.ok(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
    await page.getByText("Вийти",{exact:true}).click();
    await page.getByText("Увійдіть через програму для комп’ютера").waitFor();
  } finally {await browser.close()}
});

test("operator preview switches plans, protects assignments and expires without changing trials",async()=>{
  const id=await account("switch-owner"), staff=await account("switch-staff");
  const auth=await token("switch-owner"), outsider=await token("switch-staff");
  const read=async()=> (await call("/v1/profile",auth)).data;
  const put=async(plan,revision,seats=1,period="monthly",extra={},who=auth)=>{
    const {currency,totalCents}=quote(plan,period,seats)??{};
    return (await call("/v1/profile/plan",who,"PUT",
      JSON.stringify({accountId:id,plan,period,seats,revision,currency,totalCents,...extra}))).status;
  };
  await startTrial(db,id,"Pro");
  assert.equal(await put("Business",0,5),409);
  const end=Date.now()+86400000;
  await db.prepare("INSERT INTO plan_previews(account_id,expires_at) VALUES (?,?)").bind(id,end).run();
  assert.equal((await read()).subscription.plan,"Pro");
  assert.equal(await put("Business",0,5,"monthly",{},outsider),409);
  assert.equal(await put("Business",0,4),409);
  assert.equal(await put("Business",0,5,"monthly",{totalCents:0}),409);
  assert.equal(await put("Business",0,5),200);
  assert.equal((await read()).desktop.plan,"Business");
  assert.equal(await put("Pro",0),409);
  assert.equal(await put("Business",1,99,"yearly"),200);
  const updated=await read();
  assert.equal(updated.team.capacity,99);
  assert.equal(updated.team.period,"yearly");
  assert.equal(updated.preview.expiresAt,new Date(end).toISOString());
  await changeSeat(db,id,{slot:99,previous:null,memberId:staff});
  assert.equal((await subscription(db,staff)).plan,"Business");
  assert.equal(await put("Business",2,5),409);
  assert.equal(await put("Free",2),409);
  await changeSeat(db,id,{slot:99,previous:staff,memberId:null});
  await db.prepare("INSERT INTO team_invitations(id,owner_id,slot,sender,recipient,expires_at) VALUES (?,?,7,?,?,?)")
    .bind(crypto.randomUUID(),id,"owner@example.org","staff@example.org",end).run();
  assert.equal(await put("Business",2,5),409);
  await db.prepare("DELETE FROM team_invitations WHERE owner_id=?").bind(id).run();
  assert.equal(await put("Business",2,5),200);
  assert.equal(await put("Pro",3),200);
  assert.equal((await read()).team.capacity,0);
  assert.equal(await put("Free",4),200);
  assert.equal((await read()).desktop.plan,"Free");
  await db.prepare("UPDATE plan_previews SET expires_at=1 WHERE account_id=?").bind(id).run();
  assert.equal(await put("Pro",5),409);
  assert.equal((await read()).preview,null);
  assert.equal((await read()).desktop.plan,"Pro");
});

test("verified Google name initializes an empty profile and never replaces an alias",async()=>{
  const sub="profile-default";
  const accountId=await account(sub);
  const auth=await token(sub,{name:"  Олена Тест  "});
  const later=await token(sub,{name:"New Google Name"});
  const profile=async bearer=>(await call("/v1/profile",bearer)).data;
  const save=async displayName=>call("/v1/profile/name",later,"PUT",JSON.stringify({accountId,displayName}));
  assert.equal((await profile(auth)).displayName,"Олена Тест");
  assert.equal((await save("  Luna 🎧 ")).status,200);
  assert.equal((await call("/v1/account",later,"POST")).status,200);
  assert.equal((await profile(later)).displayName,"Luna 🎧");
  assert.equal((await profile(auth)).displayName,"Luna 🎧");
  assert.equal((await save("")).status,200);
  assert.equal((await profile(later)).displayName,"New Google Name");
  await account("fallback-name");
  const fallback=await token("fallback-name",{name:"bad\u202ename",given_name:"A".repeat(39)+"🎧"});
  assert.equal((await profile(fallback)).displayName,"A".repeat(39));
});

test("Chrome gets the same account, trial and seat without team or billing authority",async()=>{
  const read=async()=> (await call("/v1/chrome","valid","POST")).data;
  for (const bad of [null,"wrong","expired","drive"])
    assert.equal((await call("/v1/chrome",bad,"POST")).status,401);
  const chrome=await read();
  assert.equal(chrome.grant.limits.activeShortcuts,40);
  const id=await account("cross-platform");
  assert.equal(chrome.accountId,id);
  const picture="https://lh3.googleusercontent.com/fixture";
  const auth=await token("cross-platform",{picture});
  const photo=(avatar,accountId=id)=>call("/v1/profile/avatar",auth,"PUT",JSON.stringify({accountId,avatar}));
  const image=await readFile("test/thumbnail.base64","utf8");
  assert.equal((await photo("invalid")).status,400);
  assert.equal((await photo(image,"wrong")).status,400);
  assert.equal((await photo(image)).status,200);
  assert.equal((await read()).avatar,image);
  assert.equal((await call("/v1/profile",auth)).data.googlePicture,null);
  assert.equal((await photo(null)).status,200);
  assert.equal((await call("/v1/profile",auth)).data.googlePicture,picture);
  const rename=(displayName,accountId=id)=>call("/v1/profile/name",auth,"PUT",JSON.stringify({displayName,accountId}));
  assert.equal((await rename("  Max 🎧  ")).status,200);
  assert.equal((await rename("x".repeat(41))).status,400);
  assert.equal((await rename("other","wrong")).status,400);
  assert.equal((await read()).displayName,"Max 🎧");
  const ua=path=>call(path,auth,"GET",undefined,{"X-BRNV-Market":"UA"});
  const profile=(await ua("/v1/profile")).data;
  assert.equal(profile.displayName,"Max 🎧");
  assert.equal(profile.catalog.currency,"UAH");
  assert.equal(profile.catalog.Pro.monthly,18000);
  assert.equal((await ua("/v1/plans")).data.Pro.yearly,150000);
  assert.equal((await ua("/v1/quote?plan=Business&period=monthly&seats=20")).data.totalCents,19*25000+22500);
  assert.equal((await call("/v1/plans")).data.Pro.monthly,399);
  assert.equal(profile.catalog.Business.tiers[0].yearly,229900);
  for(const [region,currency] of [["DE","EUR"],["BG","EUR"],["PL","USD"],["US","USD"]]){
    const plans=(await call("/v1/plans",auth,"GET",undefined,{"X-BRNV-Market":region})).data;
    assert.equal(plans.currency,currency);
    assert.equal(plans.Pro.monthly,399);
    assert.equal(plans.Business.tiers[0].yearly,4999);
  }
  assert.equal((await call("/v1/trials/Pro","valid","POST")).status,401);
  await startTrial(db,id,"Pro");
  assert.equal((await read()).grant.plan,"Pro");
  const owner=await account("chrome-team");
  await startTrial(db,owner,"Business");
  await changeSeat(db,owner,{slot:1,previous:null,memberId:id});
  assert.equal((await read()).grant.plan,"Business");
  const member=(await team(db,owner)).members[0];
  assert.equal(member.displayName,"Max 🎧");
  assert.equal(member.avatar,undefined);
  assert.equal((await rename("")).status,200);
  assert.equal((await read()).displayName,null);
  await changeSeat(db,owner,{slot:1,previous:id,memberId:null});
  assert.equal((await read()).grant.plan,"Pro");
});

test("team templates round trip with safe UTF-16 formatting and legacy isolation",async()=>{
  const owner=await account("format-owner"),staff=await account("format-staff");
  await startTrial(db,owner,"Business");
  await changeSeat(db,owner,{slot:1,previous:null,memberId:staff});
  const send=async(accountId,body,modern=true)=>call("/v1/shared",await token(accountId===owner?"format-owner":"format-staff"),
    body?"POST":"GET",body?JSON.stringify({accountId,...body}):undefined,modern?{"X-BRNV-Shared-Version":"2"}:{});
  const read=async(actor,modern=true)=>(await send(actor,null,modern)).data.folders[0];
  await send(owner,{action:"create",name:"Team"});
  const folder=(await read(owner)).id;
  assert.equal((await send(owner,{action:"grant",folder,member:staff,role:"use",revision:1})).status,200);
  const text="🙂 ⟦?Status|!s|OK=Approved|No=Denied⟧ ⟦date⟧";
  const span={start:3,length:9,style:7,align:1};
  const save={action:"save",name:"Status",trigger:";status",folder,revision:2,text,formatting:[span]};
  for (const bad of [{start:1},{start:19},{style:16},{align:3},{length:0}])
    assert.equal((await send(owner,{...save,formatting:[{...span,...bad}]})).status,400);
  for (const invalid of ["⟦clipboard⟧","⟦?x⟧","⟦?x|!s|bad⟧","⟦?x|!t|⟦clipboard⟧⟧"])
    assert.equal((await send(owner,{...save,text:invalid,formatting:[]})).status,400);
  assert.equal((await send(owner,save)).status,200);
  const item=(await read(staff)).items[0];
  assert.equal(item.text,text);
  assert.deepEqual(item.formatting,[span]);
  assert.deepEqual((await read(staff,false)).items,[]);
  const edit={...save,id:item.id,revision:3,text:"Hello ⟦name⟧",formatting:[{...span,start:0,length:5}]};
  assert.equal((await send(staff,edit)).status,409);
  assert.equal((await send(owner,{...edit,text:"legacy",formatting:undefined},false)).status,409);
  await send(owner,{action:"grant",folder,member:staff,role:"edit",revision:3});
  assert.equal((await send(staff,{...edit,revision:4})).status,200);
  const copy=(await read(owner)).items[0];
  assert.deepEqual(copy.formatting,edit.formatting);
  assert.equal(copy.text,edit.text);
});

test("login is idempotent and isolates identities across clients",async()=>{
  const idToken=await token("one",{email:"fixture@example.invalid",plan:"Pro"});
  assert.equal((await call("/v1/me",idToken)).status,404);
  const a=await account("one");
  const b=await call("/v1/account",await token("one",{aud:"mac"}),"POST");
  assert.equal(b.data.accountId,a);
  assert.notEqual(await account("two"),a);
  const me=await call("/v1/me",idToken);
  assert.equal(me.data.accountId,a);
  assert.deepEqual(Object.keys(me.data).sort(),["accountId","createdAt","subscription"]);
  assert.deepEqual(me.data.subscription,{plan:"Free",status:"free",validUntil:null});
  const concurrent=await Promise.all([account("parallel"),account("parallel")]);
  assert.equal(concurrent[0],concurrent[1]);
});

test("wrong audience, issuer, signature, presenter, missing or expired identity fail closed",async()=>{
  const wrong=(await generateKeyPair("RS256")).privateKey;
  for(const bearer of [null,"invalid",await token("a",{},wrong),await token("a",{iss:"elsewhere"}),
    await token("a",{aud:"mac",azp:"windows"}),await token("a",{aud:"other"}),await token("a",{azp:"other"}),await token("a",{exp:now-1}),await token("")])
    assert.equal((await call("/v1/account",bearer,"POST")).status,401);
});

test("public clients cannot send billing events or request another account",async()=>{
  const bearer=await token("two");
  assert.equal((await call("/v1/account",bearer,"POST",'{"plan":"Business"}')).status,400);
  assert.equal((await call("/v1/me?account=one",bearer)).status,400);
  assert.equal((await call("/v1/billing",bearer,"POST")).status,404);
});

const snapshot=(accountId,revision,changes={})=>({
  accountId,revision,provider:"fixture",eventId:"event-"+revision,subscriptionId:"subscription",
  plan:"Pro",period:"monthly",seats:1,status:"active",validUntil:Date.now()+3600000,...changes
});
test("cancellation preserves remaining time, revocation is immediate, late events cannot resurrect",async()=>{
  const id=await account("paying");
  const active=snapshot(id,1);
  assert.equal(await recordSubscription(db,active),"accepted");
  assert.equal(await recordSubscription(db,active),"duplicate");
  assert.equal((await call("/v1/me",await token("paying"))).data.subscription.plan,"Pro");
  await assert.rejects(recordSubscription(db,{...active,plan:"Business"}));
  await assert.rejects(recordSubscription(db,snapshot(await account("other"),2)));
  await assert.rejects(recordSubscription(db,snapshot(id,2,{plan:"admin"})));
  const cancel=snapshot(id,3,{status:"canceled"});
  await recordSubscription(db,cancel);
  assert.equal((await subscription(db,id)).status,"canceled");
  assert.equal((await subscription(db,id,cancel.validUntil)).plan,"Free");
  const free = await subscription(db,id,cancel.validUntil);
  assert.equal((await desktopAccess(db,id,free,cancel.validUntil)).status,"grace");
  assert.equal((await desktopAccess(db,id,free,cancel.validUntil+3*86400000)).plan,"Free");
  await recordSubscription(db,snapshot(id,5,{status:"revoked"}));
  assert.equal((await desktopAccess(db,id,free,cancel.validUntil)).plan,"Free");
  await recordSubscription(db,snapshot(id,4));
  assert.equal((await subscription(db,id)).plan,"Free");
  assert.equal((await subscription(db,await account("other"))).plan,"Free");
});

test("Business takes precedence until its term ends",async()=>{
  const id=await account("multiple");
  await recordSubscription(db,snapshot(id,6,{subscriptionId:"personal"}));
  const business=snapshot(id,7,{plan:"Business",seats:5,subscriptionId:"team",validUntil:Date.now()+60000});
  await recordSubscription(db,business);
  assert.equal((await subscription(db,id)).plan,"Pro");
  assert.equal(await changeSeat(db,id,{slot:1,previous:null,memberId:id}),"updated");
  assert.equal((await subscription(db,id)).plan,"Business");
  assert.equal((await subscription(db,id,business.validUntil)).plan,"Pro");
});

test("public quotes use marginal cents for each period",async()=>{
  const plans = (await call("/v1/plans")).data;
  assert.equal(plans.Business.minimumSeats,5);
  assert.deepEqual(plans.Free.limits,{activeShortcuts:40,folders:5,expansions:null,advanced:false});
  assert.equal(plans.Pro.limits.activeShortcuts,null);
  assert.deepEqual(plans.Business.limits,plans.Pro.limits);
  assert.equal(quote("Pro","monthly").totalCents,399);
  assert.equal(quote("Pro","yearly").totalCents,3499);
  assert.equal(quote("Free","monthly").totalCents,0);
  for(const [period,prices] of [["monthly",[549,499,449,399]],["yearly",[4999,4499,3999,3499]]]){
    let total=0;
    for(let i=1;i<=101;i++){
      total+=prices[i<20?0:i<50?1:i<100?2:3];
      if(i>=5) assert.equal(quote("Business",period,i).totalCents,total);
    }
  }
  const route="/v1/quote?plan=Business&period=monthly&seats=";
  assert.equal((await call(route+"20")).data.totalCents,10930);
  for(const n of ["4","0","1.5","1e5","-7","9007199254740991"])
    assert.equal((await call(route+n)).status,400);
});

test("Pro starts once across concurrent requests and expires exactly at 14 days",async()=>{
  const id=await account("trial");
  const auth=await token("trial");
  const start=()=>call("/v1/trials/Pro",auth,"POST");
  const results=await Promise.all([start(),start()]);
  assert.deepEqual(results.map(r=>r.status).sort(),[200,409]);
  const row=await db.prepare("SELECT * FROM trials WHERE account_id=?").bind(id).first();
  assert.equal(row.valid_until-row.started_at,14*86400000);
  assert.equal((await subscription(db,id,row.valid_until-1)).status,"trial");
  assert.equal((await subscription(db,id,row.valid_until)).plan,"Free");
  assert.equal((await desktopAccess(db,id,await subscription(db,id,row.valid_until),row.valid_until)).plan,"Free");
  assert.equal(await startTrial(db,id,"Pro",row.valid_until+1),false);
  assert.equal((await call("/v1/trials/Business",null,"POST")).status,401);
});

test("Business owner manages five trial seats, transfer is atomic and owner-scoped",async()=>{
  const owner=await account("owner");
  const auth=await token("owner");
  const member=await account("employee");
  const other=await account("successor");
  const trial=await call("/v1/trials/Business",auth,"POST");
  assert.equal(trial.data.capacity,5);
  assert.equal((await call("/v1/trials/Business",auth,"POST")).status,409);
  const end=Date.parse(trial.data.validUntil);
  const row=await db.prepare("SELECT started_at FROM trials WHERE account_id=?").bind(owner).first();
  assert.equal(end-row.started_at,30*86400000);
  assert.equal((await subscription(db,owner)).plan,"Free");
  const put=(slot,memberId,previous=null,bearer=auth)=>
    call("/v1/team/seat",bearer,"PUT",JSON.stringify({slot,memberId,previous}));
  assert.equal((await put(6,member)).status,409);
  assert.equal((await put(5,member)).status,200);
  assert.equal((await put(1,member)).status,409);
  assert.equal((await put(5,other,member,await token("employee"))).status,409);
  assert.equal((await call("/v1/me",await token("employee"))).data.subscription.plan,"Business");
  assert.equal(await startTrial(db,member,"Pro"),false);
  assert.equal((await put(5,other,member)).status,200);
  assert.equal((await put(5,null,member)).status,409);
  assert.equal((await subscription(db,member)).plan,"Free");
  assert.equal((await subscription(db,other,end-1)).plan,"Business");
  assert.equal((await subscription(db,other,end)).plan,"Free");
  assert.equal((await team(db,owner,end)).capacity,0);
  assert.equal((await put(5,null,other)).status,200);
  const race=await Promise.all([put(1,member),put(1,other)]);
  assert.deepEqual(race.map(r=>r.status).sort(),[200,409]);
  assert.equal((await call("/v1/team",auth)).data.members.length,1);
});

test("downsizing and revocation immediately remove access without reviving Business trial",async()=>{
  const owner=await account("company");
  const member=await account("agent");
  await startTrial(db,owner,"Business");
  const paid=snapshot(owner,10,{plan:"Business",period:"yearly",seats:20,subscriptionId:"org"});
  await assert.rejects(recordSubscription(db,{...paid,seats:4}));
  await recordSubscription(db,paid);
  assert.equal(await changeSeat(db,owner,{slot:20,previous:null,memberId:member}),"updated");
  assert.equal((await subscription(db,member)).status,"active");
  assert.equal((await subscription(db,member)).period,"yearly");
  await recordSubscription(db,{...paid,eventId:"less",revision:11,seats:5});
  assert.equal((await subscription(db,member)).plan,"Free");
  await recordSubscription(db,{...paid,eventId:"refund",revision:12,status:"revoked"});
  assert.equal((await team(db,owner)).capacity,0);
  assert.equal(await startTrial(db,owner,"Business"),false);
});

test("profile separates personal access, owned seats and remaining trials",async()=>{
  assert.equal((await call("/v1/profile")).status,401);
  const auth=await token("dashboard");
  const owner=await account("dashboard");
  const read=async()=> (await call("/v1/profile",auth)).data;
  const initial=await read();
  assert.equal(initial.accountId,owner);
  assert.equal(initial.desktop.limits.activeShortcuts,40);
  assert.equal(initial.desktop.limits.folders,5);
  assert.equal(initial.canTryPro,true);
  assert.equal(initial.canTryBusiness,true);
  assert.equal(initial.catalog.Pro.trialDays,14);
  await call("/v1/trials/Pro",auth,"POST");
  await call("/v1/trials/Business",auth,"POST");
  const active=await read();
  assert.equal(active.subscription.plan,"Pro");
  assert.equal(active.desktop.limits.advanced,true);
  assert.equal(active.desktop.plan,"Pro");
  assert.equal(active.team.capacity,5);
  assert.deepEqual(active.team.members,[]);
  assert.equal(active.canTryBusiness,false);
  assert.equal(active.canTryPro,false);
});

test("verified email invitations reserve seats and require explicit acceptance",async()=>{
  const auth=async(name,verified=true)=>token(name,{email:name+"@example.org",email_verified:verified});
  const owner=await account("manager"), employee=await account("joiner");
  const manager=await auth("manager"), worker=await auth("joiner"), wrong=await auth("outsider");
  await account("outsider");
  const profile=async(t)=>(await call("/v1/profile",t)).data;
  const send=(t,slot=1,previous=null,email="JOINER@example.org")=>
    call("/v1/team/invite",t,"POST",JSON.stringify({email,slot,previous}));
  const reply=(t,id,action)=>call("/v1/team/respond",t,"POST",JSON.stringify({id,action}));
  assert.equal((await send(manager)).status,409);
  await startTrial(db,owner,"Business");
  assert.equal((await send(await auth("manager",false))).status,409);
  assert.equal((await send(manager,1,null,"bad\r\n@example.org")).status,409);
  assert.equal((await send(manager,6)).status,409);
  assert.equal((await send(manager)).status,200);
  assert.equal((await send(manager,2)).status,409);
  assert.equal((await send(manager,1,null,"outsider@example.org")).status,409);
  assert.equal(await changeSeat(db,owner,{slot:1,previous:null,memberId:owner}),"seat_conflict");
  assert.equal((await profile(worker)).subscription.plan,"Free");
  const [inv]=(await profile(worker)).invitations.inbox;
  assert.equal(inv.email,"manager@example.org");
  assert.deepEqual((await profile(wrong)).invitations.inbox,[]);
  for(const t of [wrong,await auth("joiner",false),await token("joiner")])
    assert.equal((await reply(t,inv.id,"accept")).status,409);
  assert.equal((await reply(worker,inv.id,"cancel")).status,409);
  const race=await Promise.all([reply(worker,inv.id,"accept"),reply(worker,inv.id,"accept")]);
  assert.deepEqual(race.map(r=>r.status).sort(),[200,409]);
  assert.equal((await profile(worker)).subscription.plan,"Business");
  assert.equal((await profile(manager)).team.members[0].email,"joiner@example.org");
  for (const action of ["cancel","decline","expiry","accept"]) {
    assert.equal((await send(manager,1,employee,"outsider@example.org")).status,200);
    const [{id}]=(await profile(manager)).invitations.sent;
    assert.equal((await profile(worker)).subscription.plan,"Business");
    if (action==="expiry") await db.prepare("UPDATE team_invitations SET expires_at=1 WHERE id=?").bind(id).run();
    else assert.equal((await reply(action==="cancel"?manager:wrong,id,action)).status,200);
    assert.equal((await reply(wrong,id,"accept")).status,409);
  }
  assert.equal((await profile(worker)).subscription.plan,"Free");
  assert.equal((await profile(wrong)).subscription.plan,"Business");
});

test("automatic delivery is single-use, bounded, and independent from the inbox",async()=>{
  const owner=await account("mail-owner");
  await startTrial(db,owner,"Business");
  const auth=await token("mail-owner",{email:"owner@example.org",email_verified:true});
  const invite=(slot,email)=>call("/v1/team/invite",auth,"POST",JSON.stringify({
    slot,email,previous:null,language:"uk",subject:"user supplied subject",text:"user supplied body"
  }));
  const read=async()=> (await call("/v1/profile",auth)).data.invitations.sent;
  const before=sentMail.length;
  const results=await Promise.all([invite(1,"notify@example.org"),invite(1,"notify@example.org")]);
  assert.deepEqual(results.map(r=>r.status).sort(),[200,409]);
  assert.equal(sentMail.length,before+1);
  const mail=sentMail.at(-1);
  assert.deepEqual(mail.to,[{email:"notify@example.org"}]);
  assert.equal(mail.sender.email,"invite@example.org");
  assert.match(mail.subject,/BRNV Business/);
  assert.ok(!JSON.stringify(mail).includes("user supplied"));
  const [reservation]=await read();
  assert.equal(reservation.mailStatus,"accepted");
  assert.equal((await call("/v1/team/retry",auth,"POST",JSON.stringify({id:reservation.id}))).status,429);
  assert.equal(sentMail.length,before+1);
  assert.equal((await invite(2,"reject@example.org")).data.mail,"failed");
  assert.equal((await read())[1].mailStatus,"failed");
  assert.equal((await call("/v1/team/retry",await token("other"),"POST",JSON.stringify({id:reservation.id}))).status,409);
});

test("public activity accepts only minimal reports and counts distinct installations",async()=>{
  const send=body=>runtime.dispatchFetch("https://brnv.test/v1/activity",{method:"POST",
    headers:{"Content-Type":"application/json"},body:JSON.stringify(body)});
  const input={platform:"windows",installation:crypto.randomUUID().replaceAll("-","")};
  assert.equal((await send({...input,text:"private"})).status,400);
  assert.equal((await send({...input,installation:"bad"})).status,400);
  assert.equal((await send(input)).status,200);
  assert.equal((await send(input)).status,200);
  const time=Date.now();
  await collect(db,{},input,time-86400000);
  const chrome=()=>collect(db,{cf:{country:"UA"}},{platform:"chrome",installation:crypto.randomUUID().replaceAll("-","")},time);
  await chrome();await chrome();
  assert.deepEqual((await overview(db,7,time)).regions,[]);
  await chrome();
  const data=await overview(db,7,time);
  const buyer=await account("analytics-customer");
  await db.prepare("INSERT INTO settled_payments VALUES ('test','sale',?,'Pro',?,'UAH',15000),('test','credit',?,'Pro',?,'UAH',-500)")
    .bind(buyer,time,buyer,time).run();
  const receipts=await overview(db,30,time);
  assert.equal(receipts.converted,1);
  assert.equal(receipts.revenue[0].month,14500);
  assert.equal(receipts.revenue[0].year,14500);
  assert.equal(data.today,4);
  assert.equal(data.week,4);
  assert.equal(data.month,4);
  assert.equal(data.windows,1);
  assert.equal(data.chrome,3);
  assert.equal(data.regions[0].n,3);
  assert.equal((await send({...input,platform:"ios"})).status,400);
  const mac={...input,platform:"macos"};
  assert.equal((await send(mac)).status,200);
  assert.equal((await send(mac)).status,200);
  const withMac=await overview(db,7);
  assert.equal(withMac.macos,1);
  assert.equal(withMac.active,5);
  assert.equal(withMac.active,withMac.windows+withMac.chrome+withMac.macos);
  assert.ok(!JSON.stringify(data).includes(input.installation));
  assert.notEqual((await db.prepare("SELECT installation FROM daily_activity WHERE platform='windows'").first()).installation,input.installation);
});

test("Windows and macOS share a trial, paid Pro, and one revocable Business seat",async()=>{
  const id=await account("cross-device");
  const win=await token("cross-device"),mac=await token("cross-device",{aud:"mac",azp:"mac"});
  assert.equal((await call("/v1/account",mac,"POST")).status,200);
  const check=async plan=>{
    const a=(await call("/v1/profile",win)).data;
    const b=(await call("/v1/profile",mac)).data;
    assert.equal(a.platform,"windows");
    assert.equal(b.platform,"macos");
    assert.equal(b.accountId,id);
    assert.deepEqual(a.desktop,b.desktop);
    assert.deepEqual(b.desktop.desktopPlatforms,["windows","macos"]);
    assert.equal(b.desktop.plan,plan);
  };
  await check("Free");
  assert.equal((await call("/v1/trials/Pro",mac,"POST")).status,200);
  assert.equal((await call("/v1/trials/Pro",win,"POST")).status,409);
  await check("Pro");
  await recordSubscription(db,snapshot(id,800,{subscriptionId:"cross",validUntil:Date.now()+30*86400000}));
  await check("Pro");
  assert.equal((await call("/v1/profile",mac)).data.desktop.status,"active");
  const owner=await account("mac-team");
  await startTrial(db,owner,"Business");
  assert.equal(await changeSeat(db,owner,{slot:1,previous:null,memberId:id}),"updated");
  await check("Business");
  assert.equal(await db.prepare("SELECT count(*) FROM team_seats WHERE member_id=?").bind(id).first("count(*)"),1);
  assert.equal(await changeSeat(db,owner,{slot:1,previous:id,memberId:null}),"updated");
  await check("Pro");
});

test("macOS login stays off without a dedicated OAuth client",()=>{
  for (const value of [undefined,"","windows","mac,other"]) {
    const clients=desktopClients({GOOGLE_CLIENT_IDS:"windows",MACOS_GOOGLE_CLIENT_ID:value});
    assert.deepEqual([...clients],[["windows","windows"]]);
  }
});

test("devices are isolated by account and platform, revoked sessions cannot renew",async()=>{
  const sub="devices", id=await account(sub),auth=await token(sub);
  const laptop={"X-BRNV-Device":newHandle()};
  const profile=async headers=>(await call("/v1/profile",auth,"GET",undefined,headers)).data;
  const revoke=(target,headers)=>call("/v1/devices/revoke",auth,"POST",JSON.stringify({accountId:id,target}),headers);
  assert.equal((await call("/v1/account",auth,"POST",undefined,laptop)).status,200);
  const rows=(await profile()).devices;
  assert.equal(rows.length,2);
  assert.ok(rows[0].current && !rows[1].current && rows[0].seen>=rows[0].started);
  assert.ok(!JSON.stringify(rows).includes(laptop["X-BRNV-Device"]));
  assert.equal((await profile(laptop)).devices[0].id,rows[1].id);
  await account("foreign");
  const other=(await call("/v1/profile",await token("foreign"))).data.devices[0];
  assert.equal((await revoke(other.id)).status,409);
  assert.equal((await call("/v1/profile",await token(sub,{aud:"mac"}),"GET",undefined,laptop)).status,410);
  assert.equal((await revoke(rows[1].id)).status,200);
  assert.equal((await call("/v1/shared",auth,"GET",undefined,laptop)).status,410);
  assert.equal((await profile()).devices.length,1);
  assert.equal((await revoke("all")).status,200);
  assert.equal((await call("/v1/profile",auth)).status,410);
  assert.equal((await call("/v1/profile",await token("foreign"))).status,200);
  assert.equal((await call("/v1/account",auth,"POST",undefined,{"X-BRNV-Device":""})).status,410);
});
test("Chrome background refresh cannot recreate a deleted session",async()=>{
  await account("cross-platform");
  assert.equal((await call("/v1/chrome","valid","POST")).status,200);
  const auth=await token("cross-platform");
  const row=(await call("/v1/profile",auth)).data;
  const target=row.devices.find(d=>d.platform==="chrome").id;
  const extra={"X-BRNV-Device":newHandle()};
  await call("/v1/account",auth,"POST",undefined,extra);
  const additional=(await call("/v1/profile",auth,"GET",undefined,extra)).data.devices[0];
  const chromeEnd=account=>call("/v1/chrome","valid","POST",undefined,{
    "X-BRNV-Account":account,"X-BRNV-Login":"0","X-BRNV-Logout":additional.id});
  assert.equal((await chromeEnd("mismatch")).status,400);
  assert.equal((await chromeEnd(row.accountId)).status,200);
  assert.equal((await call("/v1/profile",auth,"GET",undefined,extra)).status,410);
  assert.equal((await call("/v1/devices/revoke",auth,"POST",JSON.stringify({accountId:row.accountId,target}))).status,200);
  assert.equal((await call("/v1/chrome","valid","POST",undefined,{"X-BRNV-Login":"0"})).status,410);
});

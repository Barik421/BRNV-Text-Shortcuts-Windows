import test from "node:test";
import assert from "node:assert/strict";
import {sync} from "./library-sync.mjs";

test("discovery, first merge, remote edit, repeat, deletion and concurrent edit", async t => {
  const files = [];
  t.mock.method(globalThis,"fetch",async (address,options) => {
    const url = new URL(address);
    if (url.pathname.endsWith("/about")) return Response.json({user:{permissionId:"account"}});
    if (options.method === "POST") {
      const [metadata,doc] = options.body.split("\r\n").filter(x => x.startsWith("{")).map(x => JSON.parse(x));
      const id = "file"+files.length;
      files.push({id,properties:metadata.properties,doc});
      return Response.json({id});
    }
    if (url.pathname.endsWith("/files")) {
      assert.match(url.searchParams.get("q"),/brnvLibraryV1/);
      return Response.json({files:files.map(({id,properties}) => ({id,properties}))});
    }
    return Response.json(files.find(x => x.id === url.pathname.split("/").pop()).doc);
  });
  const folder = {id:crypto.randomUUID(),name:"Support"};
  const shortcut = {id:crypto.randomUUID(),name:"Hello",trigger:";hello",aliases:[";hi",";привіт"],content:"Hello ⟦name⟧ 🙂 ⟦date⟧",folderId:folder.id,enabled:true};
  let win = await sync("test",{folders:[folder],shortcuts:[shortcut]});
  let chrome = await sync("test",{folders:[],shortcuts:[]});
  assert.deepEqual(chrome,win);
  assert.deepEqual(chrome.data.shortcuts[0].aliases, shortcut.aliases);
  assert.equal(chrome.data.shortcuts[0].content, "Hello ⟦name⟧ 🙂 ⟦date⟧");
  chrome.data.shortcuts[0].content = "Сума ⟦amount⟧ о ⟦time⟧";
  chrome = await sync("test",chrome.data,chrome.state);
  const stale = structuredClone(win);
  win = await sync("test",win.data,win.state);
  assert.deepEqual(win,chrome);
  await sync("test",win.data,win.state);
  assert.equal(files.length,2);
  stale.data.shortcuts[0].content = "Different edit";
  await assert.rejects(sync("test",stale.data,stale.state),/conflict/);
  chrome = await sync("test",{folders:[],shortcuts:[]},chrome.state);
  assert.deepEqual(await sync("test",win.data,win.state),chrome);
  await assert.rejects(sync("test",win.data,{...win.state,account:"other"}),/account/);
  const withFolder = name => ({folders:[{id:crypto.randomUUID(),name}],shortcuts:[]});
  const [a,b] = await Promise.all(["Windows","Chrome"].map(name => sync("test",withFolder(name),chrome.state)));
  const merged = await sync("test",a.data,a.state);
  assert.deepEqual(merged.data.folders.map(f=>f.name).sort(),["Chrome","Windows"]);
  assert.deepEqual(await sync("test",b.data,b.state),merged);
  const change = name => ({...merged.data,folders:merged.data.folders.map((f,i)=>i?f:{...f,name})});
  const [c,d] = await Promise.all(["First","Second"].map(name=>sync("test",change(name),merged.state)));
  const count = files.length;
  for (const client of [c,d]) await assert.rejects(sync("test",client.data,client.state),/conflict/);
  assert.equal(files.length,count);
  let detail;
  try { await sync("test",c.data,c.state); } catch(e) {detail=e.detail;}
  assert.equal(detail.origin,"branches");
  const resolved=await sync("test",c.data,c.state,undefined,[{detail,side:"right"}]);
  assert.deepEqual(await sync("test",d.data,d.state),resolved);
});

test("keeping both versions requires a unique trigger and a decision matching the displayed versions",async()=>{
  const {merge,normalize}=await import("./library-sync.mjs");
  const id=crypto.randomUUID();
  const lib=content=>normalize({folders:[],shortcuts:[{id,name:"Reply",content,trigger:";hi",folderId:null,enabled:true}]});
  const args=[lib("before"),lib("windows"),lib("chrome")];
  let detail; try{merge(...args)}catch(e){detail=e.detail}
  const choice={detail,side:"both",trigger:";bye",copyId:crypto.randomUUID()};
  assert.deepEqual(merge(...args,[choice]).shortcuts.map(x=>x.content).sort(),["chrome","windows"]);
  assert.throws(()=>merge(...args,[{...choice,trigger:";hi2"}]),/conflict/);
  assert.throws(()=>merge(args[0],args[1],lib("changed again"),[choice]),/conflict/);
});

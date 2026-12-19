// Identical protocol module in the local Chrome and Windows test builds.
const tag = "brnvLibraryV1";
const guid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/;
const empty = { folders: [], shortcuts: [] };
function check(ok, error = "invalid") { if (!ok) throw new Error(error); }
export function desktopOnly(row) {
  return !!row.formatting?.length || /⟦(?:name|amount|date|time|cursor|clipboard|\?[^⟦⟧]+)⟧/.test(row.content);
}

export function styles(row) {
  if (row.formatting === undefined) return [];
  check(Array.isArray(row.formatting));
  const text = row.content.replace(/⟦\?([^|⟦⟧]+)\|[^⟦⟧]*⟧/g,"⟦?$1⟧");
  let end = 0;
  return row.formatting.map(({start,length,style,align}) => {
    check([start,length,style,align].every(Number.isSafeInteger) && start >= end &&
      length > 0 && start + length <= text.length && style >= 0 && style <= 15 && align >= 0 && align <= 2 &&
      !/[\uDC00-\uDFFF]/.test(text[start]) && !/[\uD800-\uDBFF]/.test(text[start+length-1]));
    end = start + length;
    return {start,length,style,align};
  });
}

export function normalize(data) {
  const rows = (items, convert) => {
    check(Array.isArray(items));
    const result = items.map(x => { check(x && guid.test(x.id)); return convert(x); }).sort((a,b) => a.id.localeCompare(b.id));
    check(new Set(result.map(x => x.id)).size === result.length);
    return result;
  };
  const name = s => { check(typeof s === "string" && s.trim()); return s; };
  const folders = rows(data.folders, x => ({id:x.id, name:name(x.name)}));
  const folderIds = new Set(folders.map(x => x.id));
  const shortcuts = rows(data.shortcuts, x => {
    check(typeof x.enabled === "boolean" && (x.folderId === null || folderIds.has(x.folderId)));
    const aliases = x.aliases ?? [];
    check(Array.isArray(aliases));
    for (const trigger of [x.trigger, ...aliases])
      check(typeof trigger === "string" && trigger.length >= 2 && trigger.length <= 64 && !/[\s\p{Cc}]/u.test(trigger));
    const formatting = styles(x);
    return {id:x.id,name:name(x.name),trigger:x.trigger,content:name(x.content),folderId:x.folderId,enabled:x.enabled,
      ...(aliases.length ? {aliases} : {}), ...(formatting.length ? {formatting} : {})};
  });
  const triggers = shortcuts.flatMap(x => [x.trigger, ...(x.aliases ?? [])]).sort();
  check(!triggers.some((t,i) => i && t.startsWith(triggers[i-1])), "conflict");
  return {folders, shortcuts};
}
const equal = (a,b) => JSON.stringify(a) === JSON.stringify(b);
export function merge(base, local, remote, decisions = [], origin = "local") {
  const result = {};
  for (const kind of ["folders","shortcuts"]) {
    const maps = [base,local,remote].map(x => new Map(x[kind].map(row => [row.id,row])));
    result[kind] = [];
    for (const id of new Set(maps.flatMap(m => [...m.keys()]))) {
      const [old,left,right] = maps.map(m => m.get(id));
      if (!equal(left,old) && !equal(right,old) && !equal(left,right)) {
        const detail = {kind,id,origin,old:old??null,left:left??null,right:right??null};
        const choice = decisions.find(d => equal(d.detail,detail));
        if (!choice) throw Object.assign(new Error("conflict"),{detail});
        check(["left","right","both"].includes(choice.side),"conflict");
        if (choice.side === "both") {
          check(kind==="shortcuts" && left && right && guid.test(choice.copyId) && !maps.some(m=>m.has(choice.copyId)),"conflict");
          result[kind].push({...right,id:choice.copyId,trigger:choice.trigger,aliases:[]});
        }
        const selected = choice.side==="right" ? right : left;
        if (selected) result[kind].push(selected);
        continue;
      }
      const row = equal(left,old) ? right : left;
      if (row) result[kind].push(row);
    }
  }
  return normalize(result);
}
export async function sync(token, local, state, validate = () => {}, decisions = [], plainClient = false) {
  local = normalize(local);
  const root = "https://www.googleapis.com/drive/v3/";
  async function json(url, options = {}) {
    const response = await fetch(url,{...options,headers:{...options.headers,Authorization:"Bearer "+token},redirect:"error",cache:"no-store",credentials:"omit",signal:AbortSignal.timeout(30000)});
    check(response.ok, "drive");
    const reader = response.body.getReader(), chunks = [];
    let bytes = 0;
    try {
      for (;;) {
        const {value,done} = await reader.read(); if (done) break;
        bytes += value.length; check(bytes <= 20000000);
        chunks.push(value);
      }
    } finally { await reader.cancel(); }
    return JSON.parse(await new Blob(chunks).text());
  }
  const account = (await json(root+"about?fields=user(permissionId)")).user.permissionId;
  check(typeof account === "string" && account.length && (!state || state.account === account),"account");
  const files = [];
  let page;
  do {
    const query = new URLSearchParams({q:"trashed = false and 'me' in owners and properties has { key='brnvLibraryV1' and value='revision' }",fields:"nextPageToken,incompleteSearch,files(id,properties)",spaces:"drive",pageSize:"1000"});
    if (page) query.set("pageToken",page);
    const batch = await json(root+"files?"+query);
    check(!batch.incompleteSearch && Array.isArray(batch.files));
    files.push(...batch.files); page = batch.nextPageToken;
  } while (page);
  const links = x => [x.properties.parentRevision,x.properties.mergeParent].filter(p => p && p !== "root");
  const parents = new Set(files.flatMap(links));
  const heads = files.filter(x => !parents.has(x.id)).sort((a,b) => a.id.localeCompare(b.id));
  check(!files.length || heads.length >= 1 && heads.length <= 2,"conflict");
  let head = heads[0]?.id || null;
  const byId = new Map(files.map(x => [x.id,x]));
  function ancestry(id) {
    const seen = new Set(), pending = id ? [id] : [];
    while (pending.length) {
      const current = pending.pop();
      if (seen.has(current)) continue;
      check(byId.has(current),"conflict");
      seen.add(current); pending.push(...links(byId.get(current)));
    }
    return seen;
  }
  const left = ancestry(head), right = ancestry(heads[1]?.id);
  const history = new Set([...left,...right]);
  check(history.size === files.length && (!state || history.has(state.head)), "conflict");
  async function read(id) {
    if (!id) return empty;
    const doc = await json(root+"files/"+encodeURIComponent(id)+"?alt=media");
    check([1,2].includes(doc.schema) && doc.account === account);
    return normalize(doc);
  }
  let remote = await read(head);
  const base = state?.head === head ? remote : await read(state?.head);
  if (heads[1]) {
    const common = [...left].filter(id => right.has(id));
    const older = new Set(common.flatMap(id => links(byId.get(id))));
    const bases = common.filter(id => !older.has(id));
    const other = await read(heads[1].id);
    if (!equal(remote,other)) {
      check(bases.length <= 1,"conflict");
      remote = merge(await read(bases[0]),remote,other,decisions,"branches");
    }
  }
  if (plainClient) {
    // Chrome stores only plain rows. Absence of a desktop row is not a deletion.
    const rows = new Map(local.shortcuts.map(x => [x.id,x]));
    const folders = new Set(local.folders.map(f => f.id));
    for (const row of base.shortcuts.filter(desktopOnly)) {
      const legacy = rows.get(row.id);
      check(!legacy || equal(legacy,row),"conflict");
      rows.set(row.id, folders.has(row.folderId) ? row : {...row,folderId:null});
    }
    local = {...local,shortcuts:[...rows.values()]};
  }
  const data = merge(base,local,remote,decisions);
  validate(data);
  if (!head || heads[1] || !equal(data,remote)) {
    const metadata = {name:"BRNV Library.json",mimeType:"application/json",properties:{[tag]:"revision",parentRevision:head || "root"}};
    if (heads[1]) metadata.properties.mergeParent = heads[1].id;
    const boundary = "brnv"+crypto.randomUUID();
    const part = v => "--"+boundary+"\r\nContent-Type: application/json; charset=UTF-8\r\n\r\n"+JSON.stringify(v)+"\r\n";
    const body = part(metadata)+part({schema:2,account,...data})+"--"+boundary+"--\r\n";
    check(new TextEncoder().encode(body).length <= 20000000);
    const created = await json("https://www.googleapis.com/upload/drive/v3/files?uploadType=multipart&fields=id",{method:"POST",headers:{"Content-Type":"multipart/related; boundary="+boundary},body});
    head = created.id; check(typeof head === "string" && head.length);
    check(equal(await read(head),data),"drive");
  }
  return {data,state:{account,head}};
}

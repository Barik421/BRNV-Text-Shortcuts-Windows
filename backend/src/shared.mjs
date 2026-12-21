const valid = (s,max) => typeof s === "string" && s.trim().length > 0 && s.length <= max && !s.includes("\0");
const active = "SELECT 1 FROM effective_terms WHERE account_id=?1 AND plan='Business' AND valid_until>unixepoch('subsec')*1000 AND seats";

// Match Windows' displayed template. Format ranges count UTF-16 units, excluding packed field definitions.
function sharedBody(text, formatting) {
  if (!Array.isArray(formatting) || formatting.length>4096) return null;
  const fields=new Map();
  let visible="", offset=0;
  for (const token of text.matchAll(/⟦([^⟦⟧]*)⟧/gu)) {
    const literal=text.slice(offset,token.index);
    if (/[⟦⟧]/.test(literal)) return null;
    visible+=literal;
    offset=token.index+token[0].length;
    if (["name","amount","time","date","cursor"].includes(token[1])) {
      visible+=token[0];
      continue;
    }
    const [key,kind,...parts]=token[1].split("|");
    if (!key.startsWith("?") || !key.slice(1).trim() || /[\r\n]/.test(key) ||
        !/^[!-][ts]$/.test(kind??"") || !parts.length ||
        (fields.has(key) && fields.get(key)!==token[0])) return null;
    fields.set(key,token[0]);
    if (kind[1]==="t") {
      if (parts.length!==1) return null;
    } else {
      const labels=new Set();
      for (const part of parts) {
        const index=part.indexOf("=");
        const label=part.slice(0,index).toUpperCase();
        if (index<1 || !label.trim() || labels.has(label)) return null;
        labels.add(label);
      }
    }
    visible+="⟦"+key+"⟧";
  }
  if (/[⟦⟧]/.test(text.slice(offset))) return null;
  visible+=text.slice(offset);
  let end=0;
  const spans=[];
  for(const span of formatting) {
    const {start,length,style,align}=span??{};
    if (![start,length,style,align].every(Number.isSafeInteger) || start<end || length<=0 ||
        start+length>visible.length || style<0 || style>15 || align<0 || align>2 ||
        /[\uDC00-\uDFFF]/.test(visible[start]) || /[\uD800-\uDBFF]/.test(visible[start+length-1])) return null;
    end=start+length;
    spans.push({start,length,style,align});
  }
  return spans;
}

export async function shared(db, actor, input, json, modern=false) {
  const invalid = () => json({error:"invalid_shared"},400);
  const conflict = () => json({error:"stale_or_denied"},409);
  if (input === undefined) {
    const {results} = await db.prepare(`
      SELECT f.id,f.name,f.revision,f.items,a.role,
        CASE WHEN a.role='owner' THEN (SELECT json_group_object(member,role) FROM shared_grants WHERE folder=f.id) ELSE '{}' END AS grants
      FROM shared_access a JOIN shared_folders f ON f.id=a.id
      WHERE a.actor=? ORDER BY f.name,f.id`).bind(actor).all();
    return json({accountId:actor,version:modern?2:1,folders:results.map(f=>({...f,
      items:JSON.parse(f.items).filter(i=>!i.version || (modern && i.version===2)),grants:JSON.parse(f.grants)}))});
  }
  if (!input || input.accountId !== actor) return invalid();
  const {action,folder,revision,member,role,id,name,trigger,text} = input;
  if (action==="create" && valid(name,100)) {
    const result=await db.prepare(`INSERT INTO shared_folders(owner,id,name)
      SELECT ?1,?2,?3 WHERE EXISTS (${active}>0)`).bind(actor,crypto.randomUUID(),name.trim()).run();
    return result.meta.changes ? json({ok:true}) : conflict();
  }
  if (!valid(folder,36) || !Number.isSafeInteger(revision)) return invalid();
  if (action==="grant" && valid(member,36) && member!==actor && ["none","use","edit"].includes(role)) {
    // The second statement depends on the successful compare-and-swap in the same D1 transaction.
    const [result]=await db.batch([
      db.prepare(`UPDATE shared_folders SET revision=revision+1 WHERE owner=?1 AND id=?2 AND revision=?3
        AND EXISTS (SELECT 1 FROM team_seats WHERE owner_id=?1 AND member_id=?4 AND EXISTS (${active}>=slot))`)
        .bind(actor,folder,revision,member),
      role==="none" ? db.prepare("DELETE FROM shared_grants WHERE folder=? AND member=? AND changes()=1").bind(folder,member)
        : db.prepare(`INSERT INTO shared_grants(owner,folder,member,role) SELECT ?,?,?,? WHERE changes()=1
          ON CONFLICT(folder,member) DO UPDATE SET role=excluded.role`).bind(actor,folder,member,role)
    ]);
    return result.meta.changes ? json({ok:true}) : conflict();
  }
  if (action==="deleteFolder") {
    const result=await db.prepare(`DELETE FROM shared_folders WHERE owner=?1 AND id=?2 AND revision=?3
      AND EXISTS (${active}>0)`).bind(actor,folder,revision).run();
    return result.meta.changes ? json({ok:true}) : conflict();
  }
  if (!["save","remove"].includes(action)) return invalid();
  const guard = "id=?1 AND revision=?2 AND EXISTS (SELECT 1 FROM shared_access WHERE id=?1 AND actor=?3 AND role IN ('owner','edit'))";
  const row=await db.prepare("SELECT items FROM shared_folders WHERE "+guard).bind(folder,revision,actor).first();
  if (!row) return conflict();
  const items=JSON.parse(row.items);
  const index=items.findIndex(i=>i.id===id);
  if (id!=null && index<0) return conflict();
  if (items[index]?.version && (!modern || items[index].version!==2)) return conflict();
  if (action==="remove") {
    if(index<0) return invalid();
    items.splice(index,1);
  } else {
    if (!valid(name,100) || !valid(trigger,64) || trigger.length<2 || /[\s\p{C}]/u.test(trigger) ||
        !valid(text,32000)) return invalid();
    if (!modern && (input.formatting!==undefined || /[⟦⟧]/.test(text))) return invalid();
    const formatting=sharedBody(text,modern ? input.formatting : []);
    if (!formatting) return invalid();
    if (items.some(i=>i.id!==id && i.trigger===trigger)) return invalid();
    const extra=formatting.length || text.includes("⟦") ? {version:2,formatting} : {};
    items[index<0 ? items.length : index]={id:id??crypto.randomUUID(),name:name.trim(),trigger,text,...extra};
  }
  const data=JSON.stringify(items);
  if(new TextEncoder().encode(data).length>1000000) return invalid();
  const result=await db.prepare("UPDATE shared_folders SET items=?4,revision=revision+1 WHERE "+guard)
    .bind(folder,revision,actor,data).run();
  return result.meta.changes ? json({ok:true}) : conflict();
}

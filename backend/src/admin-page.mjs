import {dashboardCSS,dashboardScript} from "./dashboard.mjs";
export function adminPage(nonce) {
  return `<!doctype html><html lang="uk"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>BRNV · Адміністрування</title>
<style nonce="${nonce}">
:root{color-scheme:dark;--bg:#11141b;--panel:#1b202b;--line:#313948;--muted:#a9b5cb;--ink:#f4f6fb;--accent:#ff676d;--tint:#3a232c}
[hidden]{display:none!important}*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--ink);font:14px/1.5 "Segoe UI",system-ui,sans-serif}
button,input,select{font:inherit;color:inherit;padding:10px 14px;border:1px solid var(--line);border-radius:11px;background:var(--panel);min-width:0}
button{cursor:pointer;font-weight:600;transition:background .15s,border .15s}button:hover{border-color:var(--accent)}
button:disabled{opacity:.5;cursor:default}input:focus,button:focus-visible,select:focus{outline:2px solid var(--accent);outline-offset:2px}
.primary{background:var(--accent);color:#251317;border-color:transparent}.danger{color:#ff8589}
header,.row,.spread,nav,.tools{display:flex;align-items:center;gap:12px;flex-wrap:wrap}
header,.spread{justify-content:space-between}header{padding:18px 5%;border-bottom:1px solid var(--line);background:#171b24}
strong{font-size:19px;letter-spacing:-.4px}.logo{background:var(--tint);color:var(--accent);border-radius:12px;padding:8px 13px;font:700 21px Georgia}
small,.muted,label{color:var(--muted);font-size:13px}small{display:block;overflow-wrap:anywhere}
main{width:min(1160px,92%);margin:28px auto 80px}h1{font-size:29px;letter-spacing:-.7px;margin:22px 0}h2{font-size:18px;margin:0 0 15px}
nav{gap:6px;border-bottom:1px solid var(--line);padding-bottom:18px}nav button{background:transparent;color:var(--muted);border-color:transparent}
nav .chosen,.chosen{background:var(--tint);color:#ff9095;border-color:#72323d}
.metrics{display:grid;grid-template-columns:repeat(4,1fr);gap:14px;margin:12px 0 24px}
.box,dialog{border-radius:17px;border:1px solid var(--line);background:var(--panel);padding:20px;min-width:0}
.metrics b{display:block;font-size:28px;margin-top:8px}.metrics .box:first-child{border-top:2px solid var(--accent)}
.table{overflow:auto;padding:0;margin:16px 0}table{width:100%;border-collapse:collapse;text-align:left;white-space:nowrap}td,th{padding:14px 18px;border-bottom:1px solid var(--line)}
tr:last-child td{border-bottom:0}th{font-size:12px;color:var(--muted);font-weight:600;background:#202632}
td button,.tools input,select,.box input{background:#121721}td button{padding:7px 12px}.tag{display:inline-block;background:#163931;color:#62e1bb;padding:4px 10px;border-radius:20px;font-size:12px;font-weight:600}
.dim{background:#2c3546;color:#c5d3eb}.warn{background:var(--tint);color:#ff9599}.item{padding:14px 0;border-top:1px solid var(--line)}
.stack{display:grid;gap:16px}.box p{color:var(--muted)}.tools input{width:min(330px,100%)}.tools{gap:8px}
label{display:grid;gap:5px}label input,label select{color:var(--ink);width:155px}dialog{max-width:min(460px,94%);color:var(--ink);box-shadow:0 18px 80px #0008}
dialog::backdrop{background:#090c13b8}#msg{position:fixed;bottom:18px;left:50%;transform:translateX(-50%);background:#30394a;color:white;padding:12px 20px;border-radius:12px;max-width:92%}#msg:empty{display:none}
.lock{max-width:480px;margin:14vh auto;padding:32px}.lock h1{font-size:22px}.money{max-width:150px}.empty{text-align:center;padding:40px;color:var(--muted)}
@media(max-width:700px){.metrics{grid-template-columns:1fr 1fr}.box:not(.table){padding:14px}td,th{padding:11px}.row,nav{gap:7px}nav button{padding:8px}main{margin-top:16px}h1{font-size:23px}header{padding:12px}.money{width:98px}}
${dashboardCSS}
</style>
<header><div class="row"><span class="logo">T</span><strong>BRNV</strong><span class="muted">/ Адміністрування</span></div><div class="row" id="account"></div></header>
<main id="root"></main><dialog id="dialog"></dialog><div id="msg" role="status"></div>
<script nonce="${nonce}">
const root=document.querySelector('#root'),account=document.querySelector('#account'),dialog=document.querySelector('#dialog');
const labels={analytics:'Аналітика',users:'Користувачі',teams:'Команди',subscriptions:'Підписки',prices:'Тарифи',roles:'Працівники',audit:'Журнал дій'};
const roles={owner:'Власник',staff:'Працівник',moderator:'Модератор',none:'Без доступу'};
const events={grant:'Надано доступ',revoke:'Відкликано доступ',extend:'Продовжено пробний період',release:'Звільнено місце',cancelInvite:'Скасовано запрошення',prices:'Оновлено ціни',block:'Хмарний доступ',role:'Змінено роль'};
let page='home',days=30,search='',offset=0,currency='UAH',seq=0,timer,lockTimer;
const el=(tag,text,cls)=>{const n=document.createElement(tag);if(text!=null)n.textContent=text;if(cls)n.className=cls;return n};
const group=(cls,...nodes)=>{const g=el('div',null,cls);g.append(...nodes);return g};
const btn=(name,action,cls)=>{const b=el('button',name,cls);b.onclick=action;return b};
const date=n=>new Date(n).toLocaleDateString('uk-UA');
const field=(name,input)=>{const l=el('label',name);l.append(input);return l};
function number(value,min=1,max=3650){const n=el('input');n.required=true;n.type='number';n.min=min;n.max=max;n.value=value;return n}
function options(labels,current){const n=el('select');for(const [v,t] of Object.entries(labels))n.add(new Option(t,v));n.value=current;return n}
function toast(text){const msg=document.querySelector('#msg');msg.textContent=text;clearTimeout(timer);timer=setTimeout(()=>msg.textContent='',5500)}
function lock(){clearTimeout(lockTimer);seq++;dialog.close();account.replaceChildren();root.replaceChildren(group('box lock',el('span','BRNV','tag dim'),el('h1','Увійдіть через програму для комп’ютера'),el('p','Відкрийте Профіль → Адмінпанель у програмі BRNV Text Shortcuts. Доступ мають лише уповноважені акаунти.')))}
async function api(action,body={}){
 const r=await fetch('/admin/'+action,{method:'POST',headers:{'Content-Type':'application/json','X-BRNV-Admin':'1'},body:JSON.stringify(body)});
 if(r.status===403){lock();throw Error('Доступ відсутній або сеанс завершено.')}
 if(!r.ok)throw Error(r.status===409?'Дані змінилися або місця зайняті. Оновіть сторінку.':r.status===400?'Перевірте введені значення.':'Сервіс тимчасово недоступний.');
 return r.json()
}
function table(columns,rows){
 const t=el('table'),h=t.createTHead().insertRow(),body=t.createTBody();
 columns.forEach(x=>h.append(el('th',x)));
 for(const row of rows){const tr=body.insertRow();row.forEach(x=>tr.insertCell().append(x??'—'))}
 return group('box table',rows.length?t:el('div','Записів немає','empty'))
}
function confirmChange(text,params,d,back){
 dialog.replaceChildren(el('h2','Підтвердити зміни?'),el('p',text),group('row',
 btn('Скасувати',()=>dialog.close()),btn('Підтвердити',async e=>{
 e.target.disabled=true;
 try{await api('change',{...params,version:d.version});dialog.close();toast('Зміни збережено');await load(back)}
 catch(err){dialog.close();toast(err.message)}
 },'primary')));dialog.showModal()
}
async function load(id){
 const request=++seq;
 try{
 const d=await api('read',{page:id?'detail':page,search,offset,id,days});
 if(request!==seq)return;
 clearTimeout(lockTimer);lockTimer=setTimeout(lock,Math.max(0,d.expires-Date.now()));
 const owner=d.role==='owner';
 if(page==='home')page=owner?'analytics':'users';
 account.replaceChildren(el('span',roles[d.role],'tag dim'),btn('Вийти',async()=>{try{await api('logout');lock()}catch(e){toast(e.message)}}));
 const nav=el('nav');
 for(const [key,name] of Object.entries(labels)){
 if(!owner && ['analytics','prices','roles','audit'].includes(key))continue;
 nav.append(btn(name,()=>{page=key;search='';offset=0;load()},key===page?'chosen':''))
 }
 root.replaceChildren(nav);
 if(id){detail(d);return}
 root.append(group('spread',el('h1',labels[page]),btn('Оновити',()=>load())));
 if(page==='analytics'){dashboard(d.metrics);return}
 if(page==='prices'){pricing(d);return}
 if(page==='audit'){root.append(table(['Час','Хто','Дія','Об’єкт','Деталі'],d.rows.map(r=>[new Date(r.created).toLocaleString('uk-UA'),r.name||r.actor,events[r.action],r.target,roles[r.detail]||r.detail])));return}
 if(page==='users')root.append(group('metrics',...Object.entries({users:'Акаунти',pro:'Особистий Pro',teams:'Команди Business',blocked:'Призупинено'}).map(([k,v])=>group('box',el('span',v,'muted'),el('b',d.stats[k])))));
 if(page==='roles')root.append(el('p','Призначайте ролі в картці користувача. Працівник може переглядати дані. Модератор також може призупиняти хмарний доступ.','muted'));
 const input=el('input');input.placeholder='Ім’я або ID профілю';input.value=search;input.type='search';
 const find=()=>{search=input.value.trim();offset=0;load()};
 input.onkeydown=e=>{if(e.key==='Enter')find()};
 root.append(group('tools',input,btn('Знайти',find,'primary'),btn('Скинути',()=>{search='';offset=0;load()})));
 root.append(table(['Акаунт','Доступ','Місця','Реєстрація',''],d.rows.map(u=>[
 group('',el('b',u.name||'Без імені'),el('small',u.id)),
 group('row',el('span',u.member||u.pilot?'Business':u.pro?'Pro':'Free','tag '+(u.member||u.pro||u.pilot?'':'dim')),u.blocked?el('span','Пауза','tag warn'):u.role?el('span',roles[u.role],'tag dim'):''),
 u.capacity||u.assigned?u.assigned+' / '+(u.capacity||0):'—',date(u.created),btn('Відкрити →',()=>load(u.id))])));
 const prev=btn('← Назад',()=>{offset-=25;load()}),next=btn('Далі →',()=>{offset+=25;load()});prev.disabled=!offset;next.disabled=!d.more;
 if(offset||d.more)root.append(group('spread',prev,el('span',String(1+offset)+'–'+(offset+d.rows.length),'muted'),next))
 }catch(err){toast(err.message)}
}
function detail(d){
 const u=d.user,owner=d.role==='owner',name=u.name||u.id;
 const ask=(text,action,params={})=>confirmChange(text+' · '+name+' ('+u.id+')',{action,id:u.id,...params},d,u.id);
 const stack=group('stack');
 root.append(el('br'),btn('← '+labels[page],()=>load()),group('spread',el('h1',u.name||'Без імені'),el('span',d.access.plan,'tag')),stack);
 const info=group('box',el('h2','Профіль'),el('small',u.id+' · '+date(u.created)),el('p',u.blocked?'Хмарний доступ призупинено':'Хмарний доступ активний'));
 if(!u.role && d.role!=='staff'){
 const label=u.blocked?'Відновити хмарний доступ':'Призупинити хмарний доступ';
 info.append(btn(label,()=>ask(label+'? Локальні дані й Google Drive не зміняться.','block',{blocked:!u.blocked}),'danger'))
 }
 if(owner && u.id!==d.self && !u.blocked){
 const role=options({none:roles.none,staff:roles.staff,moderator:roles.moderator},u.role||'none');
 info.append(el('p','Персонал · працівник переглядає дані, модератор також керує хмарним доступом.'),group('row',role,btn('Зберегти роль',()=>ask('Доступ до адмінпанелі · '+roles[role.value],'role',{role:role.value}))))
 }
 stack.append(info);
 const access=group('box',el('h2','Підписки та доступ'));
 const statuses={trial:'Тест',active:'Активний',canceled:'Скасовано'};
 for(const t of d.terms)access.append(el('p',t.plan+' · '+(statuses[t.status]||t.status)+' · до '+date(t.valid_until)+(t.plan==='Business'?' · місць '+t.seats:'')));
 if(!d.terms.length)access.append(el('p','Власних активних підписок немає.'));
 if(owner){
 const plan=options({Pro:'Pro',Business:'Business'},d.manual?.plan||'Pro'),days=number(30),seats=number(d.manual?.plan==='Business'?d.manual.seats:5,5,100000);
 const seatField=field('Місць',seats);
 plan.onchange=()=>seatField.hidden=plan.value!=='Business';plan.onchange();
 access.append(el('p','Безоплатний доступ діє з сьогоднішнього дня. Нова видача замінить попередню ручну. Business дає власнику керування місцями. Для особистого використання призначте собі місце.'),
 group('row',field('Тариф',plan),field('Днів',days),seatField,btn('Надати доступ',()=>{
 if(!days.reportValidity()||plan.value==='Business'&&!seats.reportValidity())return;
 const qty=plan.value==='Business'?Number(seats.value):1;
 ask('Надати '+plan.value+' на '+days.value+' дн. · місць '+qty,'grant',{plan:plan.value,seats:qty,days:Number(days.value)})
 },'primary')));
 if(d.manual)access.append(el('br'),btn('Відкликати ручний доступ',()=>ask('Відкликати '+d.manual.plan+'? Інші права збережуться.','revoke'),'danger'));
 for(const t of d.trials){
 const extra=number(7,1,365);
 access.append(group('row item',el('b',t.plan+' · пробний до '+date(t.valid_until)),field('Додати днів',extra),btn('Продовжити',()=>ask('Продовжити '+t.plan+' на '+extra.value+' дн.','extend',{plan:t.plan,days:Number(extra.value)}))))
 }
 }
 stack.append(access);
 const members=group('box',el('h2','Команда · '+u.assigned+' / '+(u.capacity||0)));
 for(const s of d.seats)members.append(group('spread item',el('span','#'+s.slot+' · '+(s.name||s.id)),btn('Профіль',()=>load(s.id)),owner?btn('Звільнити місце',()=>ask('Звільнити місце №'+s.slot+'? Працівник втратить доступ до команди.','release',{slot:s.slot,member:s.id}),'danger'):''));
 for(const i of d.invites)members.append(group('spread item',el('span','#'+i.slot+' · Запрошення до '+date(i.expires_at)),owner?btn('Скасувати запрошення',()=>ask('Скасувати запрошення на місце №'+i.slot+'?','cancelInvite',{invite:i.id})):''));
 if(u.capacity||u.assigned||d.invites.length)stack.append(members)
}
function pricing(d){
 const inputs=[];
 root.append(group('row',...Object.keys(d.rates).map(c=>btn(c,()=>{currency=c;load()},c===currency?'chosen':''))));
 root.append(el('p','Вартість за один період. Для Business вказано ціну кожного місця в діапазоні. Оплата вимкнена.','muted'));
 const rows=d.rates[currency].map((r,i)=>{
 const pair=r.map(v=>{const f=number(v/100,0.01,1000000);f.required=true;f.step='0.01';f.className='money';return f});
 inputs.push(pair);
 return [['Pro','Business · 1–19','Business · 20–49','Business · 50–99','Business · 100+'][i],...pair]
 });
 root.append(table(['Тариф','Місяць · '+currency,'Рік · '+currency],rows),el('p','Мінімум 5 місць. Зі збільшенням команди ціна місця не може зростати.','muted'),btn('Зберегти ціни',()=>{
 if(!inputs.flat().every(i=>i.reportValidity()))return;
 const rates=inputs.map(pair=>pair.map(i=>Math.round(Number(i.value)*100)));
 confirmChange('Оновити ціни '+currency+' для всіх користувачів цього регіону?',{action:'prices',currency,rates},d)
 },'primary'))
}
${dashboardScript}
(async()=>{
 const code=location.hash.slice(1);
 history.replaceState(null,'','/admin');
 try{if(code)await api('login',{code});await load()}catch(e){lock();toast(e.message)}
})();
</script></html>`;
}
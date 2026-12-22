export const dashboardCSS=`
.dash{display:grid;gap:16px;min-width:0}.dash .metrics{margin:0}.dash .metrics b{font-size:30px;font-variant-numeric:tabular-nums}
.dash .box{background:linear-gradient(125deg,#202632,#191e28);overflow:hidden}
.dash h2{margin:0 0 6px}.dash .metrics .box:first-child{background:linear-gradient(120deg,#38222c,#1c202b)}
.dash .metrics .box:first-child b{color:#ff8589}.dash .measure{margin:14px 0 0}
.pair{display:grid;grid-template-columns:1fr 1fr;gap:16px;min-width:0}.trend{width:100%;display:block;touch-action:pan-y;cursor:crosshair}
.trend text{font:12px "Segoe UI",sans-serif;fill:var(--muted)}.trend:focus-visible{outline:2px solid var(--accent)}
.switch{gap:4px;padding:4px;background:var(--bg);border:1px solid var(--line);border-radius:14px}
.switch button{padding:7px 12px;border-color:transparent}.switch button:not(.chosen){background:none;color:var(--muted)}
.dash .tag{font-variant-numeric:tabular-nums}.measure svg{display:block;width:100%;margin-top:7px}
.dash .muted{line-height:1.55}.dash .amount{font-size:23px;margin:12px 0 4px;display:block}
.dash .foot{font-size:12px;color:var(--muted);margin:14px 0 0}.dash .note{border-left:3px solid #ff676d;padding:4px 12px}
@media(max-width:850px){.pair{grid-template-columns:1fr}.dash .metrics{grid-template-columns:repeat(2,minmax(0,1fr))}}
`;
export const dashboardScript=`
function dashboard(m){
 const fmt=n=>n.toLocaleString('uk-UA');
 const pct=(n,total)=>total?(100*n/total).toLocaleString('uk-UA',{maximumFractionDigits:1})+'%':'—';
 const sub=t=>el('div',t,'muted');
 const panel=(name,...nodes)=>group('box',el('h2',name),...nodes);
 const metric=(title,n,note)=>group('box',sub(title),el('b',fmt(n)),el('small',note));
 const dayLabel=n=>new Date(n*86400000).toLocaleDateString('uk-UA',{day:'numeric',month:'short',timeZone:'UTC'});
 const bg='#343d50',red='#ff737a',blue='#89afff',mint='#55d8bb';
 const svg=(tag,attrs={})=>{const n=document.createElementNS('http://www.w3.org/2000/svg',tag);for(const [k,v] of Object.entries(attrs))n.setAttribute(k,v);return n};
 function bar(label,n,total,color){
   const track=svg('svg',{height:7,'aria-hidden':true});
   track.append(svg('rect',{width:'100%',height:7,rx:4,fill:bg}),svg('rect',{width:(total?100*n/total:0)+'%',height:7,rx:4,fill:color}));
   return group('measure',group('spread',el('span',label),el('b',fmt(n)+'  ·  '+pct(n,total))),track)
 }
 const daily=m.daily,created=daily.reduce((sum,d)=>sum+d.registered,0);
 const periods=group('row switch',...[7,30,90].map(n=>btn(n+' днів',()=>{days=n;load()},days===n?'chosen':'')));
 const dash=group('dash',group('spread',sub('Оновлено '+new Date(m.now).toLocaleString('uk-UA',{timeZone:'UTC'})+' UTC · сьогоднішній день ще триває'),periods),
   group('metrics',metric('Активні сьогодні',m.today,'Інсталяції за день'),metric('За 7 днів',m.week,'Активні інсталяції'),metric('За 30 днів',m.month,'Активні інсталяції'),metric('Акаунти',m.accounts,'+'+fmt(created)+' за '+days+' днів')),
   el('div','Активність — щонайменше одна успішна вставка. Враховано лише інсталяції зі згодою, зокрема без реєстрації. Windows, macOS і Chrome однієї людини рахуються окремо.','muted note'));
 root.append(dash);
 function chart(key,title,color,total,caption){
   const readout=el('span','','tag dim');
   const box=group('box',group('spread',el('h2',title),readout),el('b',fmt(total),'amount'),sub(caption));
   const width=520,height=210,left=40,right=width-20,base=174;
   const plot=svg('svg',{viewBox:'0 0 '+width+' '+height,class:'trend',role:'img',tabindex:0,'aria-label':title+' за днями. Стрілки перемикають дату.'});
   const max=Math.max(2,Math.ceil(Math.max(...daily.map(d=>d[key]||0))/2)*2);
   const x=i=>left+i*(right-left)/(daily.length-1),y=v=>base-v*(base-20)/max;
   function label(a,b,t,anchor){const n=svg('text',{x:a,y:b,'text-anchor':anchor});n.textContent=t;plot.append(n)}
   for(let j=0;j<=2;j++){const v=max*j/2;plot.append(svg('line',{x1:left,x2:right,y1:y(v),y2:y(v),stroke:bg}));label(left-6,y(v)+4,fmt(v),'end')}
   for(let j=0;j<=3;j++){const i=Math.round((daily.length-1)*j/3);label(x(i),198,dayLabel(daily[i].day),j===0?'start':j===3?'end':'middle')}
   const first=daily.findIndex(d=>d[key]!=null);
   if(first>=0){
     const path=daily.slice(first).map((d,i)=>(i?'L':'M')+x(i+first)+' '+y(d[key])).join(' ');
     plot.append(svg('path',{d:path+' L'+right+' '+base+' L'+x(first)+' '+base+'Z',fill:color,opacity:.11}),
       svg('path',{d:path,stroke:color,'stroke-width':3,fill:'none','stroke-linejoin':'round'}));
     if(days===7)daily.forEach((d,i)=>{if(d[key]!=null)plot.append(svg('circle',{cx:x(i),cy:y(d[key]),r:3,fill:color}))})
   }
   const guide=svg('line',{y1:15,y2:base,stroke:color,'stroke-dasharray':'4 4',opacity:.65});
   const point=svg('circle',{r:5,stroke:'#151922','stroke-width':2,fill:color});plot.append(guide,point);
   let pos=daily.length-1;
   function show(i){pos=Math.min(daily.length-1,Math.max(0,i));const d=daily[pos],v=d[key];
     guide.setAttribute('x1',x(pos));guide.setAttribute('x2',x(pos));point.setAttribute('cx',x(pos));point.setAttribute('cy',y(v||0));point.setAttribute('opacity',v==null?0:1);
     readout.textContent=dayLabel(d.day)+' · '+(v==null?'немає даних':fmt(v))}
   plot.onpointermove=e=>{const r=plot.getBoundingClientRect();show(Math.round(((e.clientX-r.left)*width/r.width-left)/(right-left)*(daily.length-1)))};
   plot.onkeydown=e=>{if(['ArrowLeft','ArrowRight'].includes(e.key)){e.preventDefault();show(pos+(e.key==='ArrowRight'?1:-1))}};
   show(pos);box.append(plot);
   if(key==='active')box.append(el('div','Початок обліку · '+dayLabel(m.firstDay)+' Дні без обліку залишено порожніми.','foot'));
   else box.append(el('div','Нові акаунти за днями. Наведіть курсор або використайте стрілки.','foot'));
   return box
 }
 dash.append(group('pair',chart('active','Активні інсталяції',red,m.active,'Унікальні за вибраний період'),chart('registered','Реєстрації',blue,created,'Нові акаунти за вибраний період')));
 const platforms=panel('Платформи',sub('За '+days+' днів'),bar('Windows',m.windows,m.active,red),bar('macOS',m.macos,m.active,mint),bar('Chrome',m.chrome,m.active,blue));
 if(!m.macLoginConfigured)platforms.append(el('p','Вхід із macOS ще не налаштовано.','foot'));
 if(!m.active)platforms.append(el('p','Ще немає даних від активних інсталяцій.','foot'));
 const geo=panel('Географія',sub('Остання відома країна кожної інсталяції за період'));
 const names=new Intl.DisplayNames(['uk'],{type:'region'});
 for(const r of m.regions)geo.append(bar(names.of(r.country),r.n,m.active,mint));
 const rest=m.active-m.regions.reduce((s,r)=>s+r.n,0);
 if(rest)geo.append(bar('Інші та невизначені',rest,m.active,'#8e98b5'));
 geo.append(el('p','Країну показуємо окремо від 3 інсталяцій.','foot'));
 dash.append(group('pair',platforms,geo));
 const plans=panel('Доступ акаунтів',sub('Поточний стан · один основний тариф на акаунт'));
 for(const [key,name,c] of [['free','Free','#9caac5'],['trial','Pro · пробний',blue],['manual','Pro · надано вручну','#c5a5ff'],['paid','Pro · платний',mint],['business','Business · власники й учасники',red]])plans.append(bar(name,m.plans[key]||0,m.accounts,c));
 const sales=panel('Покупки та дохід',sub('Чинні платні підписки без пробного й ручного доступу'));
 for(const [k,n] of [['Платний Pro',m.paid.Pro||0],['Платний Business',m.paid.Business||0],['Команди з доступом Business',m.teams]])sales.append(group('spread item',el('span',k),el('b',fmt(n))));
 if(!m.revenue.length)sales.append(el('p','Оплату не підключено. Дохід і конверсія в покупку Pro поки недоступні.','muted note'));
 else {
   sales.append(group('spread item',el('span','Акаунти, що купили Pro за весь час'),el('b',fmt(m.converted)+' · '+pct(m.converted,m.accounts))));
   for(const r of m.revenue)for(const [k,title] of [['month','За поточний місяць'],['year','За поточний рік']])sales.append(group('spread item',el('span',title),el('b',(r[k]/100).toLocaleString('uk-UA',{style:'currency',currency:r.currency}))));
 }
 dash.append(group('pair',plans,sales))
}
`;
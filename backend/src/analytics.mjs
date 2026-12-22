const DAY=86400000;
export const retentionDays=90;

// No identity, client clock, client country, shortcut details or arbitrary properties.
export async function collect(db,request,input,now=Date.now()) {
  if (!input || Object.keys(input).length!==2 || !["windows","chrome","macos"].includes(input.platform) ||
      typeof input.installation!=="string" || !/^[0-9a-f]{12}4[0-9a-f]{3}[89ab][0-9a-f]{15}$/.test(input.installation))
    return false;
  const code=request.cf?.country;
  const country=typeof code==="string" && /^[A-Z]{2}$/.test(code) && code!=="XX" ? code : "ZZ";
  const digest=await crypto.subtle.digest("SHA-256",new TextEncoder().encode(input.platform+":"+input.installation));
  await db.prepare("INSERT OR IGNORE INTO daily_activity(day,platform,installation,country) VALUES (?,?,?,?)")
    .bind(Math.floor(now/DAY),input.platform,btoa(String.fromCharCode(...new Uint8Array(digest))),country).run();
  return true;
}

export async function overview(db,days,now=Date.now()) {
  const end=Math.floor(now/DAY),start=end-days+1;
  const month=new Date(now).toISOString().slice(0,7);
  const year=month.slice(0,4);
  const [activity,series,regions,signups,plans,paid,finance,totals]=await db.batch([
    db.prepare(`SELECT count(DISTINCT CASE WHEN day=?1 THEN installation END) AS today,
      count(DISTINCT CASE WHEN day>=?1-6 THEN installation END) AS week,
      count(DISTINCT CASE WHEN day>=?1-29 THEN installation END) AS month,
      count(DISTINCT CASE WHEN day>=?2 THEN installation END) AS active,
      count(DISTINCT CASE WHEN day>=?2 AND platform='chrome' THEN installation END) AS chrome,
      count(DISTINCT CASE WHEN day>=?2 AND platform='macos' THEN installation END) AS macos,
      count(DISTINCT CASE WHEN day>=?2 AND platform='windows' THEN installation END) AS windows
      FROM daily_activity WHERE day BETWEEN ?3 AND ?1`).bind(end,start,Math.min(start,end-29)),
    db.prepare(`SELECT day,count(*) AS active FROM daily_activity WHERE day BETWEEN ? AND ? GROUP BY day`).bind(start,end),
    db.prepare(`WITH latest AS (
      SELECT country,row_number() OVER (PARTITION BY installation ORDER BY day DESC) AS position
      FROM daily_activity WHERE day BETWEEN ? AND ?)
      SELECT country,count(*) AS n FROM latest WHERE position=1 AND country<>'ZZ'
      GROUP BY country HAVING count(*)>=3 ORDER BY n DESC,country LIMIT 7`).bind(start,end),
    db.prepare(`SELECT CAST(created_at/86400000 AS INTEGER) AS day,count(*) AS registered
      FROM accounts WHERE created_at>=? AND created_at<=? GROUP BY 1`).bind(start*DAY,now),
    db.prepare(`WITH kinds AS (SELECT CASE
      WHEN d.member OR d.capacity>0 THEN 'business'
      WHEN EXISTS (SELECT 1 FROM access_terms WHERE account_id=d.id AND plan='Pro'
        AND status IN ('active','canceled') AND valid_until>?1) THEN 'paid'
      WHEN EXISTS (SELECT 1 FROM manual_access WHERE account_id=d.id AND plan='Pro' AND valid_until>?1) THEN 'manual'
      WHEN d.pro THEN 'trial' ELSE 'free' END AS kind FROM admin_directory d)
      SELECT kind,count(*) AS n FROM kinds GROUP BY kind`).bind(now),
    db.prepare(`SELECT plan,count(DISTINCT account_id) AS n FROM access_terms
      WHERE status IN ('active','canceled') AND valid_until>? GROUP BY plan`).bind(now),
    db.prepare(`SELECT currency,
      sum(CASE WHEN settled_at>=?1 THEN amount_cents ELSE 0 END) AS month,
      sum(CASE WHEN settled_at>=?2 THEN amount_cents ELSE 0 END) AS year
      FROM settled_payments WHERE settled_at<=?3 GROUP BY currency ORDER BY currency`)
      .bind(Date.parse(month+"-01T00:00:00Z"),Date.parse(year+"-01-01T00:00:00Z"),now),
    db.prepare(`SELECT count(*) AS accounts,(SELECT day FROM activity_start LIMIT 1) AS firstDay,
      count(CASE WHEN capacity>0 THEN 1 END) AS teams,
      count(CASE WHEN EXISTS (SELECT 1 FROM settled_payments p WHERE p.account_id=d.id
        AND p.plan='Pro' AND p.amount_cents>0 AND p.settled_at<=?1) THEN 1 END) AS converted
      FROM admin_directory d`).bind(now)
  ]);
  const daily=Array.from({length:days},(_,i)=>({day:start+i,registered:0,active:start+i<totals.results[0].firstDay ? null : 0}));
  for (const row of [...series.results,...signups.results]) Object.assign(daily[row.day-start],row);
  const counts=rows=>Object.fromEntries(rows.map(r=>[r.kind??r.plan,r.n]));
  return {...totals.results[0],...activity.results[0],daily,regions:regions.results,
    plans:counts(plans.results),paid:counts(paid.results),revenue:finance.results,now};
}
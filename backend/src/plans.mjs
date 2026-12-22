// Amounts use hundredths of the catalog currency per seat for the whole period.
const personal = { activeShortcuts:null, folders:null, expansions:null, advanced:true };
export const catalog = {
  currency: "USD",
  Free: { limits:{activeShortcuts:40, folders:5, expansions:null, advanced:false}, monthly: 0, yearly: 0 },
  Pro: { limits:personal, monthly: 399, yearly: 3499, trialDays: 14 },
  Business: {
    limits:personal, minimumSeats: 5, trialDays: 30, trialSeats: 5,
    tiers: [
      { from: 1, monthly: 549, yearly: 4999 },
      { from: 20, monthly: 499, yearly: 4499 },
      { from: 50, monthly: 449, yearly: 3999 },
      { from: 100, monthly: 399, yearly: 3499 }
    ]
  }
};

export const validPeriod = period => period === "monthly" || period === "yearly";
export const validSeats = seats => Number.isSafeInteger(seats) &&
  seats >= catalog.Business.minimumSeats &&
  seats <= Math.floor(Number.MAX_SAFE_INTEGER / catalog.Business.tiers[0].yearly);

// Only a pricing preview. Future checkout must verify the billing market independently.
const euroArea = new Set("AT BE BG HR CY EE FI FR DE GR IE IT LV LT LU MT NL PT SK SI ES".split(" "));
const ukraine = {
  ...catalog, currency:"UAH",
  Pro:{...catalog.Pro,monthly:18000,yearly:150000},
  Business:{...catalog.Business,tiers:[
    {from:1,monthly:25000,yearly:229900},
    {from:20,monthly:22500,yearly:207000},
    {from:50,monthly:20500,yearly:184000},
    {from:100,monthly:18000,yearly:150000}
  ]}
};
export function catalogFor(region) {
  if (region==="UA") return ukraine;
  return euroArea.has(region) ? {...catalog,currency:"EUR"} : catalog;
}
// Overrides only replace prices. Plan capabilities and volume boundaries stay server-owned.
export function priceRows(catalog) {
  return [catalog.Pro,...catalog.Business.tiers].map(t=>[t.monthly,t.yearly]);
}
export function validRates(rows) {
  return Array.isArray(rows) && rows.length===5 && rows.every((r,i)=>
    Array.isArray(r) && r.length===2 && r.every(n=>Number.isSafeInteger(n) && n>0 && n<=100000000)
    && r[1]>=r[0] && r[1]<=12*r[0] && (i<2 || r.every((n,j)=>n<=rows[i-1][j])));
}
export async function published(db,region) {
  const base=catalogFor(region);
  const row=await db.prepare("SELECT rates FROM price_overrides WHERE currency=?").bind(base.currency).first();
  if (!row) return base;
  const rates=JSON.parse(row.rates);
  if (!validRates(rates)) throw Error("invalid_catalog");
  const apply=(item,i)=>({...item,monthly:rates[i][0],yearly:rates[i][1]});
  return {...base,Pro:apply(base.Pro,0),Business:{...base.Business,
    tiers:base.Business.tiers.map((t,i)=>apply(t,i+1))}};
}

export function quote(plan, period, seats = 1, prices = catalog) {
  if (!validPeriod(period)) return null;
  const lines = [];
  if (plan === "Business" && validSeats(seats)) {
    const tiers = prices.Business.tiers;
    for (const [i, tier] of tiers.entries()) {
      if (tier.from > seats) break;
      const end = Math.min(seats, (tiers[i + 1]?.from ?? Infinity) - 1);
      lines.push({ quantity: end - tier.from + 1, unitCents: tier[period] });
    }
  } else if ((plan === "Pro" || plan === "Free") && seats === 1) {
    lines.push({ quantity: 1, unitCents: prices[plan][period] });
  } else return null;
  const totalCents = lines.reduce((sum, line) => sum + line.quantity * line.unitCents, 0);
  if (!Number.isSafeInteger(totalCents)) return null;
  return { plan, period, seats, currency: prices.currency, lines, totalCents };
}

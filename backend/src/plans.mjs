// All amounts are USD cents per seat for the entire indicated period.
const personal = { activeShortcuts:null, folders:null, expansions:null, advanced:true };
export const catalog = {
  currency: "USD",
  Free: { limits:{activeShortcuts:30, folders:5, expansions:null, advanced:false}, monthly: 0, yearly: 0 },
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

export function quote(plan, period, seats = 1) {
  if (!validPeriod(period)) return null;
  const lines = [];
  if (plan === "Business" && validSeats(seats)) {
    const tiers = catalog.Business.tiers;
    for (const [i, tier] of tiers.entries()) {
      if (tier.from > seats) break;
      const end = Math.min(seats, (tiers[i + 1]?.from ?? Infinity) - 1);
      lines.push({ quantity: end - tier.from + 1, unitCents: tier[period] });
    }
  } else if ((plan === "Pro" || plan === "Free") && seats === 1) {
    lines.push({ quantity: 1, unitCents: catalog[plan][period] });
  } else return null;
  const totalCents = lines.reduce((sum, line) => sum + line.quantity * line.unitCents, 0);
  return { plan, period, seats, currency: catalog.currency, lines, totalCents };
}

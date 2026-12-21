-- Enrollment is operator-only. Switches never extend the fixed deadline.
CREATE TABLE plan_previews (
  account_id TEXT PRIMARY KEY REFERENCES accounts(id),
  expires_at INTEGER NOT NULL,
  revision INTEGER NOT NULL DEFAULT 0,
  plan TEXT CHECK (plan IN ('Free','Pro','Business')),
  period TEXT CHECK (period IN ('monthly','yearly')),
  seats INTEGER NOT NULL DEFAULT 0 CHECK (seats>=0)
) STRICT;

CREATE VIEW active_previews AS
SELECT p.* FROM plan_previews p
WHERE p.expires_at > unixepoch('subsec')*1000 AND p.plan IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM subscription_events e WHERE e.account_id=p.account_id);

-- Keep the provider ledger and trials intact. An expired preview disappears without a cron job.
CREATE VIEW effective_terms AS
SELECT t.* FROM access_terms t WHERE NOT EXISTS (
  SELECT 1 FROM active_previews p WHERE p.account_id=t.account_id
)
UNION ALL
SELECT account_id,plan,'trial',expires_at,seats,period FROM active_previews WHERE plan<>'Free';
-- Activity has no account foreign key. UTC epoch days only, no event timestamps.
CREATE TABLE daily_activity (
 day INTEGER NOT NULL,
 platform TEXT NOT NULL CHECK(platform IN ('windows','chrome')),
 installation TEXT NOT NULL,
 country TEXT NOT NULL,
 PRIMARY KEY(day,platform,installation)
) STRICT, WITHOUT ROWID;

CREATE TABLE activity_start (day INTEGER NOT NULL) STRICT;
INSERT INTO activity_start VALUES (CAST(unixepoch()/86400 AS INTEGER));

CREATE INDEX registrations_by_day ON accounts(created_at);

-- Future verified settlement feed only. Subscription state and catalog quotes are not payments.
CREATE TABLE settled_payments (
 provider TEXT NOT NULL,
 event_id TEXT NOT NULL,
 account_id TEXT NOT NULL REFERENCES accounts(id),
 plan TEXT NOT NULL CHECK(plan IN ('Pro','Business')),
 settled_at INTEGER NOT NULL,
 currency TEXT NOT NULL CHECK(currency IN ('UAH','EUR','USD')),
 amount_cents INTEGER NOT NULL CHECK(amount_cents<>0),
 PRIMARY KEY(provider,event_id)
) STRICT, WITHOUT ROWID;
CREATE INDEX payments_by_time ON settled_payments(settled_at);
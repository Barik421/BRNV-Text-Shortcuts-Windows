ALTER TABLE subscription_events ADD COLUMN period TEXT CHECK(period IN ('monthly','yearly'));
ALTER TABLE subscription_events ADD COLUMN seats INTEGER CHECK(seats > 0);

CREATE TABLE trials (
    account_id TEXT NOT NULL REFERENCES accounts(id),
    plan TEXT NOT NULL CHECK(plan IN ('Pro','Business')),
    started_at INTEGER NOT NULL,
    valid_until INTEGER NOT NULL CHECK(valid_until > started_at),
    seats INTEGER NOT NULL CHECK(seats > 0),
    PRIMARY KEY(account_id,plan)
) STRICT;

-- One organization per owner. The owner's account ID identifies the organization.
CREATE TABLE team_seats (
    owner_id TEXT NOT NULL REFERENCES accounts(id),
    slot INTEGER NOT NULL CHECK(slot > 0),
    member_id TEXT NOT NULL REFERENCES accounts(id),
    PRIMARY KEY(owner_id,slot),
    UNIQUE(owner_id,member_id)
) STRICT;

CREATE INDEX member_teams ON team_seats(member_id);

-- Only the newest provider revision can grant access. A real subscription
-- permanently replaces the trial for that plan, including after revocation.
CREATE VIEW access_terms AS
SELECT e.account_id,e.plan,e.status,e.valid_until,e.seats,e.period
FROM subscription_events e
WHERE e.status <> 'revoked' AND NOT EXISTS (
    SELECT 1 FROM subscription_events newer
    WHERE newer.provider=e.provider AND newer.subscription_id=e.subscription_id
      AND newer.revision>e.revision
)
UNION ALL
SELECT t.account_id,t.plan,'trial',t.valid_until,t.seats,NULL FROM trials t
WHERE NOT EXISTS (
    SELECT 1 FROM subscription_events e WHERE e.account_id=t.account_id AND e.plan=t.plan
);

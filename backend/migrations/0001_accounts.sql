CREATE TABLE accounts (
    id TEXT PRIMARY KEY NOT NULL,
    google_subject TEXT NOT NULL UNIQUE,
    created_at INTEGER NOT NULL
) STRICT;

-- Each accepted revision is a complete snapshot of one provider subscription.
-- Order by provider revision, never by arrival time.
CREATE TABLE subscription_events (
    provider TEXT NOT NULL,
    event_id TEXT NOT NULL,
    subscription_id TEXT NOT NULL,
    account_id TEXT NOT NULL REFERENCES accounts(id),
    revision INTEGER NOT NULL CHECK (revision > 0),
    plan TEXT NOT NULL CHECK (plan IN ('Pro','Business')),
    status TEXT NOT NULL CHECK (status IN ('active','canceled','revoked')),
    valid_until INTEGER NOT NULL CHECK (valid_until > 0),
    received_at INTEGER NOT NULL,
    PRIMARY KEY(provider,event_id),
    UNIQUE(provider,subscription_id,revision)
) STRICT;

CREATE INDEX account_subscriptions ON subscription_events(account_id,provider,subscription_id,revision DESC);

CREATE TRIGGER subscription_owner BEFORE INSERT ON subscription_events
WHEN EXISTS (
  SELECT 1 FROM subscription_events
  WHERE provider = NEW.provider AND subscription_id = NEW.subscription_id
    AND account_id <> NEW.account_id
)
BEGIN
  SELECT RAISE(ABORT,'owner_conflict');
END;

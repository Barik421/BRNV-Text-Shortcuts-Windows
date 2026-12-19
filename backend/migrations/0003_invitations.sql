ALTER TABLE team_seats ADD COLUMN invited_email TEXT;

CREATE TABLE team_invitations (
    id TEXT NOT NULL PRIMARY KEY,
    owner_id TEXT NOT NULL REFERENCES accounts(id),
    slot INTEGER NOT NULL CHECK(slot > 0),
    previous TEXT REFERENCES accounts(id),
    sender TEXT NOT NULL,
    recipient TEXT NOT NULL,
    expires_at INTEGER NOT NULL,
    UNIQUE(owner_id,slot),
    UNIQUE(owner_id,recipient)
) STRICT;

CREATE INDEX invitation_inbox ON team_invitations(recipient,expires_at);
CREATE INDEX invitation_expiry ON team_invitations(expires_at);

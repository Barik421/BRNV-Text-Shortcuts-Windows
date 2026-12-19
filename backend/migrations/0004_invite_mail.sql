ALTER TABLE team_invitations ADD COLUMN mail_status TEXT NOT NULL DEFAULT 'pending'
    CHECK (mail_status IN ('pending','sending','accepted','failed','unknown'));
ALTER TABLE team_invitations ADD COLUMN attempted_at INTEGER;

-- Keep short-lived counters independent of cancellation and re-invitation.
CREATE TABLE invite_mail_attempts (
    id TEXT NOT NULL PRIMARY KEY,
    owner_id TEXT NOT NULL REFERENCES accounts(id),
    recipient_hash TEXT NOT NULL,
    attempted_at INTEGER NOT NULL
) STRICT;
CREATE INDEX mail_by_owner ON invite_mail_attempts(owner_id,attempted_at);
CREATE INDEX mail_by_recipient ON invite_mail_attempts(recipient_hash,attempted_at);
CREATE INDEX mail_by_time ON invite_mail_attempts(attempted_at);

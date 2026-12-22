-- Bootstrap the single owner out of band by verified account ID.
CREATE TABLE admin_roles (
 account_id TEXT PRIMARY KEY REFERENCES accounts(id),
 role TEXT NOT NULL CHECK(role IN ('owner','staff','moderator'))
) STRICT;
CREATE UNIQUE INDEX one_admin_owner ON admin_roles(role) WHERE role='owner';

CREATE TABLE admin_sessions (
 digest TEXT PRIMARY KEY,
 account_id TEXT NOT NULL REFERENCES admin_roles(account_id) ON DELETE CASCADE,
 kind TEXT NOT NULL CHECK(kind IN ('ticket','session')),
 expires INTEGER NOT NULL
) STRICT;
CREATE INDEX admin_expiry ON admin_sessions(expires);

CREATE TABLE admin_audit (
 id INTEGER PRIMARY KEY,
 actor TEXT NOT NULL REFERENCES accounts(id),
 action TEXT NOT NULL,
 target TEXT NOT NULL,
 detail TEXT NOT NULL,
 created INTEGER NOT NULL
) STRICT;

CREATE TABLE cloud_blocks (account_id TEXT PRIMARY KEY REFERENCES accounts(id)) STRICT;
CREATE TABLE manual_access (
 account_id TEXT PRIMARY KEY REFERENCES accounts(id),
 plan TEXT NOT NULL CHECK(plan IN ('Pro','Business')),
 seats INTEGER NOT NULL CHECK(seats>0),
 valid_until INTEGER NOT NULL
) STRICT;

CREATE TABLE price_overrides (
 currency TEXT PRIMARY KEY CHECK(currency IN ('UAH','USD','EUR')),
 rates TEXT NOT NULL
) STRICT;

CREATE VIEW service_terms AS SELECT * FROM effective_terms
UNION ALL SELECT account_id,plan,'active',valid_until,seats,NULL FROM manual_access;

CREATE VIEW admin_directory AS
SELECT a.id,a.display_name AS name,a.created_at AS created,r.role,
 EXISTS(SELECT 1 FROM cloud_blocks b WHERE b.account_id=a.id) AS blocked,
 (SELECT max(seats) FROM service_terms WHERE account_id=a.id AND plan='Business'
   AND valid_until>unixepoch('subsec')*1000) AS capacity,
 (SELECT count(*) FROM team_seats WHERE owner_id=a.id) AS assigned,
 EXISTS(SELECT 1 FROM service_terms WHERE account_id=a.id AND plan='Pro'
   AND valid_until>unixepoch('subsec')*1000) AS pro,
 EXISTS(SELECT 1 FROM team_seats s JOIN service_terms t ON s.owner_id=t.account_id
   WHERE s.member_id=a.id AND t.plan='Business' AND s.slot<=t.seats AND t.valid_until>unixepoch('subsec')*1000) AS member,
 EXISTS(SELECT 1 FROM active_previews p WHERE p.account_id=a.id AND p.plan='Business') AS pilot
FROM accounts a LEFT JOIN admin_roles r ON r.account_id=a.id;
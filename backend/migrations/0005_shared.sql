CREATE TABLE shared_folders (
  id TEXT PRIMARY KEY,
  owner TEXT NOT NULL REFERENCES accounts(id),
  name TEXT NOT NULL,
  revision INTEGER NOT NULL DEFAULT 1,
  items TEXT NOT NULL DEFAULT '[]',
  UNIQUE(owner,id)
) STRICT;

CREATE TABLE shared_grants (
  owner TEXT NOT NULL,
  folder TEXT NOT NULL,
  member TEXT NOT NULL,
  role TEXT NOT NULL CHECK(role IN ('use','edit')),
  PRIMARY KEY(folder,member),
  FOREIGN KEY(owner,folder) REFERENCES shared_folders(owner,id) ON DELETE CASCADE,
  FOREIGN KEY(owner,member) REFERENCES team_seats(owner_id,member_id) ON DELETE CASCADE
) STRICT;

CREATE INDEX shared_member ON shared_grants(member,owner);

CREATE TRIGGER revoke_shared BEFORE UPDATE OF member_id ON team_seats
WHEN OLD.member_id <> NEW.member_id
BEGIN
  DELETE FROM shared_grants WHERE owner=OLD.owner_id AND member=OLD.member_id;
END;

CREATE VIEW shared_access AS
SELECT f.id,f.owner AS actor,'owner' AS role FROM shared_folders f
WHERE EXISTS (SELECT 1 FROM access_terms t WHERE t.account_id=f.owner AND t.plan='Business'
  AND t.valid_until>unixepoch('subsec')*1000 AND t.seats>0)
UNION ALL
SELECT g.folder,g.member,g.role FROM shared_grants g
JOIN team_seats s ON s.owner_id=g.owner AND s.member_id=g.member
WHERE g.member<>g.owner AND EXISTS (SELECT 1 FROM access_terms t WHERE t.account_id=g.owner
  AND t.plan='Business' AND t.valid_until>unixepoch('subsec')*1000 AND t.seats>=s.slot);

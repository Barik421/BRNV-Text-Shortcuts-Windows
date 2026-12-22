CREATE TABLE device_sessions (
 id TEXT PRIMARY KEY,
 account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
 digest TEXT NOT NULL UNIQUE,
 platform TEXT NOT NULL CHECK(platform IN ('windows','macos','chrome')),
 started INTEGER NOT NULL,
 seen INTEGER NOT NULL
) STRICT;
CREATE INDEX devices_by_account ON device_sessions(account_id,seen);
ALTER TABLE admin_sessions ADD COLUMN device_id TEXT REFERENCES device_sessions(id) ON DELETE CASCADE;
CREATE INDEX admin_by_device ON admin_sessions(device_id);

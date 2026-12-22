-- Execute together as one migration. Preserve every platform-specific digest and UTC day.
CREATE TABLE activity_new (
 day INTEGER NOT NULL,
 platform TEXT NOT NULL CHECK(platform IN ('windows','chrome','macos')),
 installation TEXT NOT NULL,
 country TEXT NOT NULL,
 PRIMARY KEY(day,platform,installation)
) STRICT, WITHOUT ROWID;
INSERT INTO activity_new(day,platform,installation,country)
 SELECT day,platform,installation,country FROM daily_activity;
DROP TABLE daily_activity;
ALTER TABLE activity_new RENAME TO daily_activity;

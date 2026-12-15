-- One small table holds everything:
--   key = 'doc'      -> the shared settings document (json + version counter)
--   key = 'dev:<id>' -> one row per PC that sent a heartbeat (json = {id, name, appliedVer}, updated = last seen ms)
CREATE TABLE IF NOT EXISTS settings (
  key     TEXT PRIMARY KEY,
  json    TEXT NOT NULL DEFAULT '',
  ver     INTEGER NOT NULL DEFAULT 0,
  updated INTEGER NOT NULL DEFAULT 0
);
INSERT OR IGNORE INTO settings (key, json, ver, updated) VALUES ('doc', '', 0, 0);

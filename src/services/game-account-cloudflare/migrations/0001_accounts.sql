-- Additive initialization: never delete an existing account or saved game.
CREATE TABLE IF NOT EXISTS accounts (
  id TEXT PRIMARY KEY, provider TEXT NOT NULL, subject TEXT NOT NULL,
  UNIQUE(provider, subject)
);
CREATE TABLE IF NOT EXISTS sessions (
  token_hash TEXT PRIMARY KEY,
  account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
  expires INTEGER NOT NULL
);
CREATE INDEX IF NOT EXISTS sessions_expires ON sessions(expires);
CREATE TABLE IF NOT EXISTS saves (
  account_id TEXT PRIMARY KEY REFERENCES accounts(id) ON DELETE CASCADE,
  revision INTEGER NOT NULL CHECK(revision > 0), archive TEXT NOT NULL, updated INTEGER NOT NULL
);
CREATE TABLE IF NOT EXISTS save_history (
  account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
  revision INTEGER NOT NULL, archive TEXT NOT NULL, updated INTEGER NOT NULL,
  PRIMARY KEY(account_id, revision)
);
CREATE TABLE IF NOT EXISTS login_requests (
  id TEXT PRIMARY KEY, poll_hash TEXT NOT NULL, provider TEXT NOT NULL,
  status TEXT NOT NULL DEFAULT 'waiting', expires INTEGER NOT NULL,
  state_hash TEXT, browser_hash TEXT, verifier TEXT,
  account_id TEXT REFERENCES accounts(id) ON DELETE CASCADE
);
CREATE INDEX IF NOT EXISTS login_requests_expires ON login_requests(expires);
CREATE TABLE IF NOT EXISTS rate_limits (
  bucket TEXT PRIMARY KEY, hits INTEGER NOT NULL, expires INTEGER NOT NULL
);
CREATE INDEX IF NOT EXISTS rate_limits_expires ON rate_limits(expires);
CREATE TABLE IF NOT EXISTS coupon_redemptions (
  account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
  code TEXT NOT NULL, request_id TEXT NOT NULL, revision INTEGER NOT NULL,
  pocket_money INTEGER NOT NULL, gear_stones INTEGER NOT NULL, claimed_at INTEGER NOT NULL,
  operation_id TEXT NOT NULL,
  PRIMARY KEY(account_id, code), UNIQUE(account_id, request_id)
);

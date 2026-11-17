import { createHash } from 'node:crypto';

const WALLET_KEY = 'StudentRaiser.Knowledge.PermanentProgression';
const LONG_MAX = 9223372036854775807n;
export const welcomeCoupon = Object.freeze({ code: 'WELCOME10000', pocketMoney: 10000, gearStones: 500 });

// Keep redemption records outside the client-uploaded save, so restoring/reinstalling cannot reset them.
export function createCouponStore(db, { now, validateArchive, fail }) {
  db.exec(`CREATE TABLE IF NOT EXISTS coupon_redemptions(
    account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE,
    code TEXT NOT NULL, request_id TEXT NOT NULL, revision INTEGER NOT NULL,
    pocket_money INTEGER NOT NULL, gear_stones INTEGER NOT NULL, claimed_at INTEGER NOT NULL,
    PRIMARY KEY(account_id,code), UNIQUE(account_id,request_id));`);

  function addReward(archive, updated) {
    const payload = validateArchive(archive);
    const entry = payload.entries.find(item => item.key === WALLET_KEY && item.kind === 'string');
    if (!entry) fail(400, 'coupon_wallet_missing');
    let wallet;
    try {
      // Preserve every numeric token, including long balances above JavaScript's safe integer range.
      wallet = JSON.parse(entry.text, (key, value, context) => typeof value === 'number' ? JSON.rawJSON(context.source) : value);
    } catch { fail(400, 'coupon_invalid_wallet'); }
    if (!wallet || Array.isArray(wallet) || typeof wallet !== 'object') fail(400, 'coupon_invalid_wallet');
    function integer(value) {
      if (value === undefined) return 0n;
      if (!JSON.isRawJSON(value) || !/^\d+$/.test(value.rawJSON)) fail(400, 'coupon_invalid_wallet');
      const number = BigInt(value.rawJSON);
      if (number > LONG_MAX) fail(400, 'coupon_invalid_wallet');
      return number;
    }
    if (integer(wallet.saveVersion) > 13n) fail(400, 'coupon_wallet_version');
    const money = integer(wallet.pocketMoney) + BigInt(welcomeCoupon.pocketMoney);
    const stones = integer(wallet.gearStones) + BigInt(welcomeCoupon.gearStones);
    if (money > LONG_MAX || stones > LONG_MAX) fail(400, 'coupon_wallet_full');
    wallet.pocketMoney = JSON.rawJSON(money.toString());
    wallet.gearStones = JSON.rawJSON(stones.toString());
    entry.text = JSON.stringify(wallet);
    payload.savedAt = updated;
    const encoded = JSON.stringify(payload);
    const result = JSON.stringify({ format: 'student-raiser-save', version: 1, payload: encoded,
      checksum: createHash('sha256').update(encoded).digest('hex') });
    validateArchive(result);
    return result;
  }

  return {
    redeem(accountId, input) {
      const code = typeof input.code === 'string' && input.code.length <= 64 ? input.code.trim().toUpperCase() : '';
      if (code !== welcomeCoupon.code) fail(400, 'coupon_invalid');
      if (!Number.isSafeInteger(input.expectedRevision) || input.expectedRevision < 0) fail(400, 'invalid_revision');
      if (typeof input.requestId !== 'string' || !/^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(input.requestId))
        fail(400, 'coupon_invalid_request');
      validateArchive(input.archive);
      db.exec('BEGIN IMMEDIATE');
      try {
        const current = db.prepare('SELECT revision,archive,updated FROM saves WHERE account_id=?').get(accountId);
        const previous = db.prepare('SELECT * FROM coupon_redemptions WHERE account_id=? AND code=?').get(accountId, code);
        if (previous) {
          if (previous.request_id !== input.requestId) fail(409, 'coupon_already_redeemed');
          if (current?.revision !== previous.revision) fail(409, 'save_conflict');
          // A lost HTTP response can be retried with the same request ID, without granting again.
          db.exec('COMMIT');
          return { status: 'redeemed', code, pocketMoney: previous.pocket_money, gearStones: previous.gear_stones,
            ...current, replayed: true };
        }
        if ((current?.revision ?? 0) !== input.expectedRevision) fail(409, 'save_conflict');
        if (!Number.isSafeInteger(input.expectedRevision + 1)) fail(400, 'invalid_revision');
        const revision = input.expectedRevision + 1;
        const updated = now();
        const archive = addReward(input.archive, updated);
        if (current) db.prepare('INSERT OR IGNORE INTO save_history VALUES(?,?,?,?)')
          .run(accountId, current.revision, current.archive, current.updated);
        db.prepare('INSERT INTO saves VALUES(?,?,?,?) ON CONFLICT(account_id) DO UPDATE SET revision=excluded.revision,archive=excluded.archive,updated=excluded.updated')
          .run(accountId, revision, archive, updated);
        db.prepare('INSERT INTO coupon_redemptions VALUES(?,?,?,?,?,?,?)').run(accountId, code, input.requestId, revision,
          welcomeCoupon.pocketMoney, welcomeCoupon.gearStones, updated);
        db.prepare('DELETE FROM save_history WHERE account_id=? AND revision < ?').run(accountId, revision - 10);
        db.exec('COMMIT');
        return { status: 'redeemed', code, pocketMoney: welcomeCoupon.pocketMoney, gearStones: welcomeCoupon.gearStones,
          revision, updated, archive, replayed: false };
      } catch (error) { db.exec('ROLLBACK'); throw error; }
    },
  };
}

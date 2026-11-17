import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createHash, randomUUID } from 'node:crypto';
import { once } from 'node:events';
import { DatabaseSync } from 'node:sqlite';
import { mkdtempSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { createAccountServer, validateArchive } from '../server.mjs';

const walletKey = 'StudentRaiser.Knowledge.PermanentProgression';
function archive(wallet = { saveVersion: 13, pocketMoney: 123, gearStones: 7 }, extra = []) {
  const payload = JSON.stringify({ profileId: randomUUID(), savedAt: Date.now(), entries: [
    { key: walletKey, kind: 'string', text: typeof wallet === 'string' ? wallet : JSON.stringify(wallet) }, ...extra,
  ] });
  return JSON.stringify({ format: 'student-raiser-save', version: 1, payload,
    checksum: createHash('sha256').update(payload).digest('hex') });
}
const walletOf = value => JSON.parse(validateArchive(value).entries.find(entry => entry.key === walletKey).text);
async function fixture(t, options = {}) {
  const service = createAccountServer({ baseUrl: 'http://127.0.0.1:8787', databasePath: ':memory:',
    providers: { google: { clientId: 'test', clientSecret: 'test', authorize: 'https://test.invalid/authorize',
      token: 'https://test.invalid/token', user: 'https://test.invalid/user', subject: data => data.sub } },
    fetcher: async (url, init) => url.endsWith('/token')
      ? Response.json({ access_token: new URLSearchParams(init.body).get('code') })
      : Response.json({ sub: init.headers.Authorization.slice(7) }), ...options });
  service.listen(0, '127.0.0.1'); await once(service, 'listening');
  let closed = false;
  async function close() { if (!closed) { closed = true; service.closeAllConnections(); await new Promise(resolve => service.close(resolve)); } }
  t.after(close);
  async function request(path, token, body, method = body ? 'POST' : 'GET', headers = {}) {
    return fetch(`http://127.0.0.1:${service.address().port}` + path, { method, redirect: 'manual', headers: {
      ...(token ? { Authorization: 'Bearer ' + token } : {}), ...(body ? { 'Content-Type': 'application/json' } : {}), ...headers,
    }, ...(body ? { body: JSON.stringify(body) } : {}) });
  }
  async function login(subject = 'account-a') {
    const start = await (await request('/v1/login/start', null, { provider: 'google' })).json();
    const redirect = await request(new URL(start.authorizeUrl).pathname);
    const state = new URL(redirect.headers.get('location')).searchParams.get('state');
    const callback = await request('/oauth/google/callback?' + new URLSearchParams({ state, code: subject }), null, null, 'GET',
      { Cookie: redirect.headers.get('set-cookie').split(';')[0] });
    assert.equal(callback.status, 200);
    const result = await (await request('/v1/login/poll', null, { requestId: start.requestId, pollToken: start.pollToken })).json();
    assert.equal(result.status, 'complete'); return result;
  }
  const redeem = (token, input) => request('/v1/coupons/redeem', token, input);
  return { request, login, redeem, close };
}
const input = (save = archive(), revision = 0) => ({ code: 'WELCOME10000', requestId: randomUUID(), expectedRevision: revision, archive: save });

test('WELCOME10000 grants exact rewards to authenticated accounts and preserves all other progress', async t => {
  const f = await fixture(t); const account = await f.login();
  const original = archive({ saveVersion: 13, pocketMoney: 900, gearStones: 12, studentMoveSpeedTicks: 220,
    studentFocusLevel: 678, extraStudentTicks: [1, 2, 3, 4], extraEquipmentLevels: [5, 6], retainedAttackBonus: 1.23456789012345 },
    [{ key: 'StudentRaiser.FrameRate', kind: 'int', number: 60 }]);
  assert.equal((await f.redeem(null, input(original))).status, 401);
  const response = await f.redeem(account.accessToken, { ...input(original), pocketMoney: 999999, gearStones: 888888 });
  assert.equal(response.status, 200);
  const result = await response.json();
  assert.deepEqual([result.code, result.pocketMoney, result.gearStones, result.revision], ['WELCOME10000', 10000, 500, 1]);
  const actual = walletOf(result.archive); const expected = walletOf(original);
  expected.pocketMoney += 10000; expected.gearStones += 500;
  assert.deepEqual(actual, expected);
  assert.deepEqual(validateArchive(result.archive).entries[1], validateArchive(original).entries[1]);
  const cloud = await (await f.request('/v1/save', account.accessToken)).json();
  assert.equal(cloud.archive, result.archive);
});

test('same request retries without a second grant; another session for that account cannot redeem again', async t => {
  const f = await fixture(t); const a = await f.login(); const b = await f.login();
  assert.equal(a.accountId, b.accountId);
  const claim = { ...input(), code: ' welcome10000 ' };
  const first = await (await f.redeem(a.accessToken, claim)).json();
  const replay = await f.redeem(b.accessToken, claim);
  assert.equal(replay.status, 200);
  const second = await replay.json();
  assert.equal(second.replayed, true); assert.equal(second.archive, first.archive); assert.equal(second.revision, first.revision);
  const duplicate = await f.redeem(b.accessToken, input(first.archive, first.revision));
  assert.equal(duplicate.status, 409); assert.equal((await duplicate.json()).error, 'coupon_already_redeemed');
});

test('different accounts can each redeem once, while simultaneous submissions grant only once', async t => {
  const f = await fixture(t); const a = await f.login(); const b = await f.login('account-b');
  const [one, two] = await Promise.all([f.redeem(a.accessToken, input()), f.redeem(a.accessToken, input())]);
  assert.deepEqual([one.status, two.status].sort(), [200, 409]);
  assert.equal((await f.redeem(b.accessToken, input())).status, 200);
  const save = await (await f.request('/v1/save', a.accessToken)).json();
  assert.equal(save.revision, 1); assert.equal(walletOf(save.archive).pocketMoney, 10123);
});

test('stale revisions do not consume a coupon; current unsent local progress receives the reward', async t => {
  const f = await fixture(t); const a = await f.login();
  await f.request('/v1/save', a.accessToken, { expectedRevision: 0, archive: archive() }, 'PUT');
  const fresh = archive({ saveVersion: 13, pocketMoney: 888, gearStones: 99 });
  const claim = input(fresh);
  assert.equal((await f.redeem(a.accessToken, claim)).status, 409);
  claim.expectedRevision = 1;
  const result = await (await f.redeem(a.accessToken, claim)).json();
  assert.equal(result.revision, 2); assert.equal(walletOf(result.archive).pocketMoney, 10888);
  assert.equal(walletOf(result.archive).gearStones, 599);
});

test('replaying a receipt after later gameplay saves cannot roll progress back', async t => {
  const f = await fixture(t); const a = await f.login(); const claim = input();
  await f.redeem(a.accessToken, claim);
  const newer = archive({ saveVersion: 13, pocketMoney: 88888, gearStones: 40 });
  await f.request('/v1/save', a.accessToken, { expectedRevision: 1, archive: newer }, 'PUT');
  const response = await f.redeem(a.accessToken, claim);
  assert.equal(response.status, 409); assert.equal((await response.json()).error, 'save_conflict');
  assert.equal((await (await f.request('/v1/save', a.accessToken)).json()).archive, newer);
});

test('large long balances and unrelated numeric tokens are preserved exactly', async t => {
  const f = await fixture(t); const a = await f.login();
  const original = '{"saveVersion":13,"pocketMoney":9007199254740993,"gearStones":9007199254740995,"unknownLong":9223372036854775807,"coefficient":1.2345678901234567,"values":[9223372036854775806,1e-40]}';
  const response = await f.redeem(a.accessToken, input(archive(original)));
  assert.equal(response.status, 200);
  const text = validateArchive((await response.json()).archive).entries[0].text;
  assert.equal(text, original.replace('9007199254740993', '9007199254750993').replace('9007199254740995', '9007199254741495'));
});

test('overflow rejects the whole grant and leaves the account eligible', async t => {
  const f = await fixture(t); const a = await f.login();
  const claim = input(archive('{"saveVersion":13,"pocketMoney":9223372036854775800,"gearStones":0}'));
  const response = await f.redeem(a.accessToken, claim);
  assert.equal(response.status, 400); assert.equal((await response.json()).error, 'coupon_wallet_full');
  assert.equal((await (await f.request('/v1/save', a.accessToken)).json()).hasSave, false);
  claim.archive = archive(); assert.equal((await f.redeem(a.accessToken, claim)).status, 200);
});

test('invalid code, malformed wallet, invalid request and corrupted saves never consume eligibility', async t => {
  const f = await fixture(t); const a = await f.login();
  for (const change of [
    { code: 'WRONG' }, { code: 'x'.repeat(65) }, { requestId: '' }, { expectedRevision: -1 }, { expectedRevision: 1.5 },
    { archive: 'broken' }, { archive: archive('null') }, { archive: archive('[]') },
    { archive: archive('{"saveVersion":14,"pocketMoney":0}') },
    { archive: archive('{"saveVersion":13,"pocketMoney":-1}') },
    { archive: archive('{"saveVersion":13,"pocketMoney":"100"}') },
  ]) assert.equal((await f.redeem(a.accessToken, { ...input(), ...change })).status, 400);
  assert.equal((await f.redeem(a.accessToken, input())).status, 200);
});

test('redemption and reward roll back together on a database write failure', async t => {
  const directory = mkdtempSync(join(tmpdir(), 'student-raiser-coupon-rollback-'));
  const databasePath = join(directory, 'accounts.sqlite');
  const f = await fixture(t, { databasePath }); const a = await f.login();
  const db = new DatabaseSync(databasePath); t.after(() => db.close());
  db.exec("CREATE TRIGGER reject_coupon BEFORE INSERT ON coupon_redemptions BEGIN SELECT RAISE(ABORT, 'test rollback'); END;");
  const claim = input(); assert.equal((await f.redeem(a.accessToken, claim)).status, 500);
  assert.equal((await (await f.request('/v1/save', a.accessToken)).json()).hasSave, false);
  assert.equal(db.prepare('SELECT count(*) AS count FROM coupon_redemptions').get().count, 0);
  db.exec('DROP TRIGGER reject_coupon');
  assert.equal((await f.redeem(a.accessToken, claim)).status, 200);
});

test('restarting the server and restoring an old save cannot reset account redemption history', async t => {
  const directory = mkdtempSync(join(tmpdir(), 'student-raiser-coupon-persistence-'));
  const databasePath = join(directory, 'accounts.sqlite');
  const first = await fixture(t, { databasePath }); const a = await first.login(); const old = archive();
  assert.equal((await first.redeem(a.accessToken, input(old))).status, 200);
  await first.close();
  const second = await fixture(t, { databasePath }); const again = await second.login();
  assert.equal(again.accountId, a.accountId);
  assert.equal((await second.request('/v1/save', again.accessToken, { expectedRevision: 1, archive: old }, 'PUT')).status, 200);
  const response = await second.redeem(again.accessToken, input(old, 2));
  assert.equal(response.status, 409); assert.equal((await response.json()).error, 'coupon_already_redeemed');
});

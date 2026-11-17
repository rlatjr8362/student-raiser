import { test } from 'node:test';
import assert from 'node:assert/strict';
import { DatabaseSync } from 'node:sqlite';
import { createHash, randomUUID } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { createWorker, validateArchive } from '../src/worker.mjs';
import { welcomeCoupon } from '../../game-account/coupons.mjs';

const base = 'https://student-raiser-login.rlatjr8362.workers.dev';
const hash = value => createHash('sha256').update(value).digest('hex');
function archive(money = '123', extra = '') {
  const payload = JSON.stringify({ profileId: randomUUID(), savedAt: Date.now(), entries: [{
    key: 'StudentRaiser.Knowledge.PermanentProgression', kind: 'string',
    text: '{"saveVersion":13,"pocketMoney":' + money + ',"gearStones":7' + extra + '}',
  }] });
  return JSON.stringify({ format: 'student-raiser-save', version: 1, payload, checksum: hash(payload) });
}

// D1's asynchronous boundary backed by real SQLite. batch() is atomic and has no await inside its transaction.
class D1 {
  constructor() { this.sqlite = new DatabaseSync(':memory:'); this.sqlite.exec(readFileSync(new URL('../migrations/0001_accounts.sql', import.meta.url), 'utf8')); }
  withSession() { return this; }
  prepare(sql) {
    const prepared = this.sqlite.prepare(sql);
    function statement(values = []) {
      return {
        bind: (...parameters) => statement(parameters),
        first: async () => prepared.get(...values) ?? null,
        run: async () => ({ success: true, meta: { changes: Number(prepared.run(...values).changes) } }),
        execute: () => ({ success: true, meta: { changes: Number(prepared.run(...values).changes) } }),
      };
    }
    return statement();
  }
  async batch(statements) {
    this.sqlite.exec('BEGIN IMMEDIATE');
    try { const result = statements.map(stmt => stmt.execute()); this.sqlite.exec('COMMIT'); return result; }
    catch (error) { this.sqlite.exec('ROLLBACK'); throw error; }
  }
}

function fixture(t, override = {}) {
  const db = new D1(); t.after(() => db.sqlite.close());
  let time = Date.now(); const exchanges = [];
  const env = { DB: db, PUBLIC_BASE_URL: base, ALLOWED_ORIGINS: 'https://game.example.test' };
  for (const name of ['GOOGLE', 'KAKAO', 'NAVER']) { env[name + '_CLIENT_ID'] = 'test-id'; env[name + '_CLIENT_SECRET'] = 'test-secret'; }
  const fetcher = async (url, init) => {
    if (url.includes('token')) {
      const params = new URLSearchParams(init.body); exchanges.push(params);
      return params.get('code') === 'bad' ? Response.json({ error: 'invalid_grant' }, { status: 400 }) : Response.json({ access_token: params.get('code') });
    }
    const subject = init.headers.Authorization.slice(7);
    if (url.includes('googleapis')) return Response.json({ sub: subject });
    if (url.includes('kakao')) return Response.json({ id: Number(subject) });
    return Response.json({ resultcode: '00', response: { id: subject } });
  };
  const worker = createWorker({ fetcher, now: () => time, ...override });
  async function request(path, { token, body, headers = {}, method = body ? 'POST' : 'GET', service = worker, config = env } = {}) {
    return service.fetch(new Request(base + path, { method, headers: {
      ...(body ? { 'Content-Type': 'application/json' } : {}), ...(token ? { Authorization: 'Bearer ' + token } : {}), ...headers,
    }, ...(body ? { body: JSON.stringify(body) } : {}) }), config, {});
  }
  async function begin(provider = 'google') {
    const reply = await request('/v1/login/start', { body: { provider } }); assert.equal(reply.status, 200);
    const start = await reply.json(); const redirect = await request(new URL(start.authorizeUrl).pathname);
    assert.equal(redirect.status, 302); const target = new URL(redirect.headers.get('Location'));
    return { ...start, provider, state: target.searchParams.get('state'), target, cookie: redirect.headers.get('Set-Cookie').split(';')[0] };
  }
  async function callback(start, subject = 'user-one', extra = {}) {
    return request('/oauth/' + (extra.provider ?? start.provider) + '/callback?' + new URLSearchParams({ state: extra.state ?? start.state, code: subject }),
      { headers: { Cookie: extra.cookie ?? start.cookie }, service: extra.service ?? worker });
  }
  async function poll(start, options = {}) { return request('/v1/login/poll', { body: { requestId: start.requestId, pollToken: start.pollToken }, ...options }); }
  async function login(provider = 'google', subject = 'user-one') {
    const start = await begin(provider); assert.equal((await callback(start, subject)).status, 200);
    const reply = await poll(start); assert.equal(reply.status, 200); return { ...await reply.json(), start };
  }
  return { db, env, worker, request, begin, callback, poll, login, exchanges, fetcher, advance: value => { time += value; } };
}

test('health distinguishes missing binding/schema; only configured providers are enabled', async t => {
  const f = fixture(t);
  assert.equal((await f.request('/health')).status, 200);
  assert.equal((await f.request('/health', { config: {} })).status, 503);
  assert.deepEqual(await (await f.request('/v1/providers', { config: { DB: f.db } })).json(), { google: false, kakao: false, naver: false });
  assert.equal((await f.request('/v1/login/start', { body: { provider: 'google' }, config: { DB: f.db } })).status, 400);
});

test('Google, Kakao and Naver map stable, isolated accounts and enforce PKCE', async t => {
  const f = fixture(t); const a = await f.login(), again = await f.login();
  const kakao = await f.login('kakao', '12345'), naver = await f.login('naver', 'user-one');
  assert.equal(a.accountId, again.accountId);
  assert.equal(new Set([a.accountId, kakao.accountId, naver.accountId]).size, 3);
  assert.equal(createHash('sha256').update(f.exchanges[0].get('code_verifier')).digest('base64url'), a.start.target.searchParams.get('code_challenge'));
  assert.equal((await f.poll(a.start)).status, 404);
  assert.equal((await f.request('/v1/session', { token: a.accessToken })).status, 200);
  assert.equal((await f.request('/v1/logout', { token: a.accessToken, body: {} })).status, 200);
  assert.equal((await f.request('/v1/session', { token: a.accessToken })).status, 401);
});

test('state, browser and provider binding reject forged/replayed callbacks', async t => {
  const f = fixture(t); const pending = await f.begin();
  assert.equal((await f.callback(pending, 'user', { state: pending.state + 'x' })).status, 400);
  assert.equal((await f.callback(pending, 'user', { cookie: 'wrong=none' })).status, 400);
  assert.equal((await f.callback(pending, 'user', { provider: 'naver' })).status, 400);
  assert.equal((await f.callback(pending)).status, 200);
  assert.equal((await f.callback(pending)).status, 400);
  const responses = await Promise.all([f.poll(pending), f.poll(pending)]);
  assert.deepEqual(responses.map(x => x.status).sort(), [200, 404]);
});

test('login state and app sessions survive separate Worker instances without storing bearer tokens', async t => {
  const f = fixture(t); const pending = await f.begin();
  const next = createWorker({ fetcher: f.fetcher });
  assert.equal((await f.callback(pending, 'persistent-user', { service: next })).status, 200);
  const response = await f.poll(pending, { service: createWorker() }); const result = await response.json();
  assert.equal(response.status, 200);
  assert.equal((await f.request('/v1/session', { token: result.accessToken, service: createWorker() })).status, 200);
  const rows = f.db.sqlite.prepare('SELECT * FROM sessions').all();
  assert.equal(rows[0].token_hash, hash(result.accessToken));
  assert.equal(JSON.stringify(rows).includes(result.accessToken), false);
  assert.equal(f.db.sqlite.prepare('SELECT COUNT(*) AS n FROM login_requests').get().n, 0);
});

test('a second device reads the same account save; stale concurrent writes never replace a newer revision', async t => {
  const f = fixture(t); const first = await f.login(), second = await f.login(), other = await f.login('google', 'other');
  const saved = archive('123456');
  assert.equal((await f.request('/v1/save', { method: 'PUT', body: { expectedRevision: 0, archive: saved } })).status, 401);
  assert.equal((await f.request('/v1/save', { method: 'PUT', token: first.accessToken, body: { expectedRevision: 0, archive: saved } })).status, 200);
  assert.equal((await (await f.request('/v1/save', { token: second.accessToken, service: createWorker() })).json()).archive, saved);
  assert.equal((await (await f.request('/v1/save', { token: other.accessToken })).json()).hasSave, false);
  const responses = await Promise.all(['1', '2'].map(money => f.request('/v1/save', { method: 'PUT', token: first.accessToken, body: { expectedRevision: 1, archive: archive(money) } })));
  assert.deepEqual(responses.map(x => x.status).sort(), [200, 409]);
  assert.equal((await (await f.request('/v1/save', { token: second.accessToken })).json()).revision, 2);
  assert.equal(f.db.sqlite.prepare('SELECT COUNT(*) AS n FROM save_history').get().n, 1);
});

test('D1 batch failure rolls back both the live save and history', async t => {
  const f = fixture(t); const user = await f.login();
  await f.request('/v1/save', { method: 'PUT', token: user.accessToken, body: { expectedRevision: 0, archive: archive() } });
  f.db.sqlite.exec("CREATE TRIGGER fail_write BEFORE UPDATE ON saves BEGIN SELECT RAISE(ABORT,'test rollback'); END;");
  assert.equal((await f.request('/v1/save', { method: 'PUT', token: user.accessToken, body: { expectedRevision: 1, archive: archive('999') } })).status, 503);
  assert.equal(f.db.sqlite.prepare('SELECT revision FROM saves').get().revision, 1);
  assert.equal(f.db.sqlite.prepare('SELECT COUNT(*) AS n FROM save_history').get().n, 0);
});

test('coupons remain once-per-account across devices, retries, save restore and concurrent requests', async t => {
  const f = fixture(t); const a = await f.login(), b = await f.login(); const saved = archive(); const requestId = randomUUID();
  const input = { code: ' welcome10000 ', expectedRevision: 0, archive: saved, requestId };
  const response = await f.request('/v1/coupons/redeem', { token: a.accessToken, body: input });
  assert.equal(response.status, 200); const result = await response.json();
  assert.equal(result.pocketMoney, welcomeCoupon.pocketMoney); assert.equal(result.gearStones, welcomeCoupon.gearStones);
  assert.equal(JSON.parse(JSON.parse(result.archive).payload).entries[0].text.includes('10123'), true);
  const replay = await f.request('/v1/coupons/redeem', { token: b.accessToken, body: input });
  assert.equal(replay.status, 200); assert.equal((await replay.json()).replayed, true);
  assert.equal((await f.request('/v1/coupons/redeem', { token: b.accessToken, body: { ...input, requestId: randomUUID() } })).status, 409);
  await f.request('/v1/save', { token: a.accessToken, method: 'PUT', body: { expectedRevision: 1, archive: saved } });
  assert.equal((await f.request('/v1/coupons/redeem', { token: b.accessToken, body: input })).status, 409);
  const c = await f.login('google', 'concurrent-coupon-user');
  const concurrent = await Promise.all([1, 2].map(() => f.request('/v1/coupons/redeem', { token: c.accessToken, body: { ...input, requestId: randomUUID() } })));
  assert.deepEqual(concurrent.map(x => x.status).sort(), [200, 409]);
  assert.equal(f.db.sqlite.prepare('SELECT COUNT(*) AS n FROM coupon_redemptions').get().n, 2);
});

test('coupon reward keeps long values and unknown wallet numbers exact', async t => {
  const f = fixture(t); const user = await f.login();
  const saved = archive('9007199254740993', ',"unknownCounter":9007199254740995,"ratio":1.2500');
  const reply = await f.request('/v1/coupons/redeem', { token: user.accessToken,
    body: { code: 'WELCOME10000', requestId: randomUUID(), expectedRevision: 0, archive: saved } });
  assert.equal(reply.status, 200); const result = await reply.json();
  const wallet = JSON.parse(JSON.parse(result.archive).payload).entries[0].text;
  assert.match(wallet, /"pocketMoney":9007199254750993/); assert.match(wallet, /"unknownCounter":9007199254740995/); assert.match(wallet, /"ratio":1.2500/);
});

test('CORS, expiry, rate limits and corrupt saves are enforced without leaking provider secrets', async t => {
  const f = fixture(t);
  assert.equal((await f.request('/v1/providers', { headers: { Origin: 'https://untrusted.example.test' } })).status, 403);
  const cors = await f.request('/v1/providers', { headers: { Origin: 'https://game.example.test' } });
  assert.equal(cors.headers.get('Access-Control-Allow-Origin'), 'https://game.example.test');
  assert.equal(cors.headers.get('Cache-Control'), 'no-store');
  const pending = await f.begin(); f.advance(300001);
  assert.equal((await f.callback(pending)).status, 400);
  const user = await f.login(); f.advance(31 * 24 * 60 * 60 * 1000);
  assert.equal((await f.request('/v1/session', { token: user.accessToken })).status, 401);
  for (let i = 0; i < 31; i++) await f.request('/v1/login/start', { body: { provider: 'google' } });
  assert.equal((await f.request('/v1/login/start', { body: { provider: 'google' } })).status, 429);
  const bad = JSON.parse(archive()); bad.checksum = 'wrong';
  await assert.rejects(validateArchive(JSON.stringify(bad)), /invalid_save/);
});

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createHash, randomUUID } from 'node:crypto';
import { once } from 'node:events';
import { mkdtempSync, rmSync, realpathSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve, sep } from 'node:path';
import { createAccountServer, providersFromEnv, validateArchive } from '../server.mjs';

const hash = text => createHash('sha256').update(text).digest('hex');
function archive(money = 123, extra = []) {
  const payload = JSON.stringify({ profileId: randomUUID(), savedAt: Date.now(), entries: [
    { key: 'StudentRaiser.Knowledge.PermanentProgression', kind: 'string', text: JSON.stringify({ saveVersion: 13, pocketMoney: money }) }, ...extra,
  ] });
  return JSON.stringify({ format: 'student-raiser-save', version: 1, payload, checksum: hash(payload) });
}

async function fixture(t, options = {}) {
  const providers = providersFromEnv(Object.fromEntries(['GOOGLE', 'KAKAO', 'NAVER'].flatMap(name => [[name + '_CLIENT_ID', 'test-id'], [name + '_CLIENT_SECRET', 'test-secret']])));
  const exchanges = [];
  const fetcher = async (url, init) => {
    if (url.includes('token')) {
      const parameters = new URLSearchParams(init.body);
      exchanges.push({ url, parameters });
      if (parameters.get('code') === 'bad-code') return Response.json({ error: 'invalid_grant' }, { status: 400 });
      return Response.json({ access_token: parameters.get('code') });
    }
    const subject = init.headers.Authorization.slice(7);
    if (url.includes('googleapis')) return Response.json({ sub: subject, email: 'same@example.test' });
    if (url.includes('kakao')) return Response.json({ id: Number(subject) });
    return Response.json({ resultcode: '00', response: { id: subject } });
  };
  const service = createAccountServer({ baseUrl: 'http://127.0.0.1:8787', databasePath: ':memory:',
    origins: ['https://game.example.test'], providers, fetcher, ...options });
  service.listen(0, '127.0.0.1');
  await once(service, 'listening');
  let closed = false;
  async function close() {
    if (closed) return;
    closed = true;
    service.closeAllConnections();
    await new Promise(resolve => service.close(resolve));
  }
  t.after(close);
  const origin = `http://127.0.0.1:${service.address().port}`;
  async function request(path, { token, body, headers = {}, method = body ? 'POST' : 'GET' } = {}) {
    return fetch(origin + path, { method, redirect: 'manual', headers: {
      ...(body ? { 'Content-Type': 'application/json' } : {}), ...(token ? { Authorization: 'Bearer ' + token } : {}), ...headers,
    }, ...(body ? { body: JSON.stringify(body) } : {}) });
  }
  async function begin(provider = 'google') {
    const start = await request('/v1/login/start', { body: { provider } });
    assert.equal(start.status, 200);
    const challenge = await start.json();
    const redirect = await request(new URL(challenge.authorizeUrl).pathname);
    assert.equal(redirect.status, 302);
    const authorize = new URL(redirect.headers.get('location'));
    return { ...challenge, state: authorize.searchParams.get('state'), cookie: redirect.headers.get('set-cookie').split(';')[0], authorize, provider };
  }
  async function callback(login, code = 'google-user-1', overrides = {}) {
    return request(`/oauth/${overrides.provider ?? login.provider}/callback?` + new URLSearchParams({ state: overrides.state ?? login.state, code }),
      { headers: { Cookie: overrides.cookie ?? login.cookie } });
  }
  async function login(provider = 'google', subject = 'google-user-1') {
    const challenge = await begin(provider);
    assert.equal((await callback(challenge, subject)).status, 200);
    const poll = await request('/v1/login/poll', { body: { requestId: challenge.requestId, pollToken: challenge.pollToken } });
    assert.equal(poll.status, 200);
    const result = await poll.json();
    assert.equal(result.status, 'complete');
    return { ...result, challenge };
  }
  return { request, begin, callback, login, exchanges, close };
}

test('unconfigured providers stay unavailable; production requires HTTPS and exact origins', async t => {
  const f = await fixture(t, { providers: providersFromEnv({}) });
  assert.deepEqual(await (await f.request('/v1/providers')).json(), { google: false, kakao: false, naver: false });
  assert.equal((await f.request('/v1/login/start', { body: { provider: 'google' } })).status, 400);
  assert.throws(() => createAccountServer({ baseUrl: 'http://example.test', databasePath: ':memory:' }), /HTTPS/);
  assert.throws(() => createAccountServer({ origins: ['https://example.test/path'], databasePath: ':memory:' }), /exact/);
});

test('all three providers produce stable, isolated accounts and one-time app sessions', async t => {
  const f = await fixture(t);
  const google = await f.login();
  const again = await f.login();
  assert.equal(google.accountId, again.accountId);
  const different = await f.login('google', 'different-user');
  const kakao = await f.login('kakao', '123456');
  const naver = await f.login('naver', 'google-user-1');
  assert.equal(new Set([google.accountId, different.accountId, kakao.accountId, naver.accountId]).size, 4);
  assert.notEqual(google.accessToken, again.accessToken);
  assert.equal((await f.request('/v1/login/poll', { body: { requestId: google.challenge.requestId, pollToken: google.challenge.pollToken } })).status, 404);
  assert.equal((await f.request('/v1/session', { token: google.accessToken })).status, 200);
  assert.equal((await f.request('/v1/session')).status, 401);
  const googleExchange = f.exchanges[0].parameters;
  assert.equal(createHash('sha256').update(googleExchange.get('code_verifier')).digest('base64url'), google.challenge.authorize.searchParams.get('code_challenge'));
  assert.equal(googleExchange.get('redirect_uri'), 'http://127.0.0.1:8787/oauth/google/callback');
  assert.equal((await f.request('/v1/logout', { token: google.accessToken, body: {} })).status, 200);
  assert.equal((await f.request('/v1/session', { token: google.accessToken })).status, 401);
});

test('state, browser binding, provider binding, cancellation, bad tokens and callback replay are enforced', async t => {
  const f = await fixture(t);
  const login = await f.begin();
  assert.equal((await f.callback(login, 'x', { state: login.state + 'wrong' })).status, 400);
  assert.equal((await f.callback(login, 'x', { cookie: 'invalid=none' })).status, 400);
  assert.equal((await f.callback(login, 'x', { provider: 'naver' })).status, 400);
  assert.equal((await f.request('/v1/login/poll', { body: { requestId: login.requestId, pollToken: 'wrong' } })).status, 404);
  assert.equal((await f.callback(login)).status, 200);
  assert.equal((await f.callback(login)).status, 400);
  const cancelled = await f.begin('kakao');
  assert.equal((await f.request('/oauth/kakao/callback?' + new URLSearchParams({ state: cancelled.state, error: 'access_denied' }), { headers: { Cookie: cancelled.cookie } })).status, 200);
  assert.equal((await (await f.request('/v1/login/poll', { body: { requestId: cancelled.requestId, pollToken: cancelled.pollToken } })).json()).status, 'cancelled');
  const failed = await f.begin('naver');
  assert.equal((await f.callback(failed, 'bad-code')).status, 502);
});

test('cloud saves require authentication, isolate users and reject stale concurrent writes', async t => {
  const f = await fixture(t);
  const a = await f.login(); const b = await f.login('google', 'another-user');
  const saved = archive(98765);
  assert.equal((await f.request('/v1/save', { method: 'PUT', body: { expectedRevision: 0, archive: saved } })).status, 401);
  assert.deepEqual(await (await f.request('/v1/save', { token: a.accessToken })).json(), { hasSave: false, revision: 0 });
  assert.equal((await f.request('/v1/save', { token: a.accessToken, method: 'PUT', body: { expectedRevision: 0, archive: saved } })).status, 200);
  assert.equal((await (await f.request('/v1/save', { token: a.accessToken })).json()).archive, saved);
  assert.equal((await (await f.request('/v1/save', { token: b.accessToken })).json()).hasSave, false);
  const writes = await Promise.all([1, 2].map(n => f.request('/v1/save', { token: a.accessToken, method: 'PUT', body: { expectedRevision: 1, archive: archive(n) } })));
  assert.deepEqual(writes.map(r => r.status).sort(), [200, 409]);
  assert.equal((await (await f.request('/v1/save', { token: a.accessToken })).json()).revision, 2);
});

test('archive validation rejects corruption, future envelopes, token injection, duplicate and wrong typed keys', () => {
  assert.equal(validateArchive(archive()).entries.length, 1);
  const bad = JSON.parse(archive()); bad.checksum = 'wrong';
  assert.throws(() => validateArchive(JSON.stringify(bad)), /invalid_save/);
  const future = JSON.parse(archive()); future.version = 9;
  assert.throws(() => validateArchive(JSON.stringify(future)), /invalid_save/);
  for (const entries of [
    [{ key: 'StudentRaiser.Account.Token', kind: 'string', text: 'secret' }],
    [{ key: 'StudentRaiser.Knowledge.PermanentProgression', kind: 'string', text: '{}' }],
    [{ key: 'StudentRaiser.FrameRate', kind: 'string', text: '60' }],
    [{ key: 'StudentRaiser.FrameRate', kind: 'int', number: 1.5 }],
  ]) assert.throws(() => validateArchive(archive(1, entries)), /invalid_save/);
  assert.throws(() => validateArchive('x'.repeat(524289)), /invalid_save/);
});

test('CORS is exact, failures do not leak secrets, login and sessions expire', async t => {
  let time = Date.now();
  const f = await fixture(t, { now: () => time });
  assert.equal((await f.request('/v1/providers', { headers: { Origin: 'https://evil.example.test' } })).status, 403);
  const allowed = await f.request('/v1/providers', { headers: { Origin: 'https://game.example.test' } });
  assert.equal(allowed.headers.get('access-control-allow-origin'), 'https://game.example.test');
  assert.equal(allowed.headers.get('cache-control'), 'no-store');
  const pending = await f.begin();
  time += 300001;
  assert.equal((await f.callback(pending)).status, 400);
  const account = await f.login();
  time += 31 * 24 * 60 * 60 * 1000;
  assert.equal((await f.request('/v1/session', { token: account.accessToken })).status, 401);
});

test('SQLite keeps progress and accounts across service instances', async t => {
  const directory = mkdtempSync(join(tmpdir(), 'student-raiser-account-tests-'));
  t.after(() => {
    const target = realpathSync(directory);
    assert.ok(target.startsWith(resolve(tmpdir()) + sep) && target.includes('student-raiser-account-tests-'));
    rmSync(target, { recursive: true, force: true });
  });
  const databasePath = join(directory, 'accounts.sqlite');
  const first = await fixture(t, { databasePath });
  const account = await first.login();
  const saved = archive(777);
  await first.request('/v1/save', { token: account.accessToken, method: 'PUT', body: { expectedRevision: 0, archive: saved } });
  await first.close();
  const second = await fixture(t, { databasePath });
  const again = await second.login();
  assert.equal(again.accountId, account.accountId);
  assert.equal((await (await second.request('/v1/save', { token: again.accessToken })).json()).archive, saved);
  await second.close();
});

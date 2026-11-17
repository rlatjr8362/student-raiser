// Cloudflare Workers + D1. No local files, process memory sessions, or paid service bindings.
const DEFAULT_BASE = 'https://student-raiser-login.rlatjr8362.workers.dev';
const DEFAULT_ORIGINS = 'https://student-raiser-encyclopedia-rd9lqd.rlatjr8362.chatgpt.site';
const MAX_BYTES = 524288;
const LOGIN_TTL = 300000;
const SESSION_TTL = 30 * 24 * 60 * 60 * 1000;
const TOKEN = /^[A-Za-z0-9_-]{43}$/;
const UUID = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i;
const WALLET = 'StudentRaiser.Knowledge.PermanentProgression';
const encoder = new TextEncoder();
const stringKeys = [WALLET, 'StudentRaiser.Knowledge.AutoEnhance', 'StudentRaiser.Knowledge.Challenges',
  'StudentRaiser.Knowledge.Difficulty', 'StudentRaiser.Knowledge.StartingLoadoutV1', 'StudentRaiser.Knowledge.UpgradePriority'];
const intKeys = ['StudentRaiser.Knowledge.CombatBuild', 'StudentRaiser.Knowledge.AutoSkillSelection',
  'StudentRaiser.CombatAudioMuted', 'StudentRaiser.CombatAudioAttenuation', 'StudentRaiser.MusicMuted',
  'StudentRaiser.MusicAttenuation', 'StudentRaiser.UseOriginalCombatEffects.SelectedV1', 'StudentRaiser.HideMonsterHealthBars',
  'StudentRaiser.NotebookOpening.ApprovedSeenV1', 'StudentRaiser.FrameRate', 'StudentRaiser.Joystick.Fixed',
  'StudentRaiser.Joystick.X', 'StudentRaiser.Joystick.Y'];

class ApiError extends Error {
  constructor(status, code) { super(code); this.status = status; this.code = code; }
}
function fail(status, code) { throw new ApiError(status, code); }
async function digest(value) { return new Uint8Array(await crypto.subtle.digest('SHA-256', encoder.encode(value))); }
async function hash(value) { return Array.from(await digest(value), n => n.toString(16).padStart(2, '0')).join(''); }
function base64url(bytes) { return btoa(String.fromCharCode(...bytes)).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, ''); }
function secret() { return base64url(crypto.getRandomValues(new Uint8Array(32))); }
function json(value, status = 200) { return new Response(JSON.stringify(value), { status, headers: { 'Content-Type': 'application/json; charset=utf-8' } }); }
function page(message, status = 200) {
  return new Response('<!doctype html><html lang="ko"><meta charset="utf-8"><meta name="viewport" content="width=device-width">'
    + '<title>수험생 키우기 로그인</title><body><h1>수험생 키우기</h1><p>' + message
    + '</p><p>게임으로 돌아가 주세요. 이 창은 닫아도 됩니다.</p></body></html>', { status, headers: { 'Content-Type': 'text/html; charset=utf-8' } });
}

export async function validateArchive(archive) {
  if (typeof archive !== 'string' || encoder.encode(archive).length > MAX_BYTES) fail(400, 'invalid_save');
  let outer, payload;
  try { outer = JSON.parse(archive); payload = JSON.parse(outer.payload); } catch { fail(400, 'invalid_save'); }
  if (outer.format !== 'student-raiser-save' || outer.version !== 1 || typeof outer.payload !== 'string'
      || outer.checksum !== await hash(outer.payload) || !UUID.test(payload?.profileId)
      || !Number.isSafeInteger(payload.savedAt) || payload.savedAt < 0 || !Array.isArray(payload.entries)
      || payload.entries.length > stringKeys.length + intKeys.length) fail(400, 'invalid_save');
  const seen = new Set();
  for (const entry of payload.entries) {
    if (!entry || seen.has(entry.key)) fail(400, 'invalid_save');
    seen.add(entry.key);
    if (entry.kind === 'string' && stringKeys.includes(entry.key)) {
      if (typeof entry.text !== 'string' || entry.text.length > 262144) fail(400, 'invalid_save');
    } else if (entry.kind !== 'int' || !intKeys.includes(entry.key) || !Number.isInteger(entry.number)
        || entry.number < -2147483648 || entry.number > 2147483647) fail(400, 'invalid_save');
  }
  return payload;
}

function providers(env) {
  return {
    google: { clientId: env.GOOGLE_CLIENT_ID, clientSecret: env.GOOGLE_CLIENT_SECRET,
      authorize: 'https://accounts.google.com/o/oauth2/v2/auth', token: 'https://oauth2.googleapis.com/token',
      user: 'https://openidconnect.googleapis.com/v1/userinfo', scope: 'openid', pkce: true,
      subject: data => typeof data.sub === 'string' && data.sub },
    kakao: { clientId: env.KAKAO_CLIENT_ID, clientSecret: env.KAKAO_CLIENT_SECRET,
      authorize: 'https://kauth.kakao.com/oauth/authorize', token: 'https://kauth.kakao.com/oauth/token',
      user: 'https://kapi.kakao.com/v2/user/me', subject: data => Number.isSafeInteger(data.id) && data.id > 0 && String(data.id) },
    naver: { clientId: env.NAVER_CLIENT_ID, clientSecret: env.NAVER_CLIENT_SECRET,
      authorize: 'https://nid.naver.com/oauth2.0/authorize', token: 'https://nid.naver.com/oauth2.0/token',
      user: 'https://openapi.naver.com/v1/nid/me', subject: data => data.resultcode === '00' && typeof data.response?.id === 'string' && data.response.id },
  };
}
function baseUrl(env) {
  const url = new URL(env.PUBLIC_BASE_URL || DEFAULT_BASE);
  if (url.protocol !== 'https:' || url.pathname !== '/' || url.search || url.hash || url.username || url.password)
    fail(503, 'server_url_not_configured');
  return url.origin;
}
function binding(env) {
  if (!env.DB?.prepare) fail(503, 'database_binding_missing');
  // Starting at the primary preserves revision checks even if read replicas are enabled later.
  return env.DB.withSession ? env.DB.withSession('first-primary') : env.DB;
}
function statement(db, sql, ...values) { const stmt = db.prepare(sql); return values.length ? stmt.bind(...values) : stmt; }
function cookieName(id) { return 'sr_login_' + id; }
function cookie(request, name) { return (request.headers.get('Cookie') || '').split(';').map(x => x.trim()).find(x => x.startsWith(name + '='))?.slice(name.length + 1); }
function validRevision(value) { if (!Number.isSafeInteger(value) || value < 0 || value >= Number.MAX_SAFE_INTEGER) fail(400, 'invalid_revision'); }
async function input(request) {
  if (!(request.headers.get('Content-Type') || '').startsWith('application/json')) fail(415, 'json_required');
  const reader = request.body?.getReader(); const parts = []; let size = 0;
  if (!reader) fail(400, 'invalid_json');
  for (;;) {
    const { value, done } = await reader.read(); if (done) break;
    size += value.length;
    if (size > MAX_BYTES * 2 + 4096) { await reader.cancel(); fail(413, 'too_large'); }
    parts.push(value);
  }
  const bytes = new Uint8Array(size); let offset = 0;
  for (const part of parts) { bytes.set(part, offset); offset += part.length; }
  try {
    const value = JSON.parse(new TextDecoder().decode(bytes));
    if (!value || typeof value !== 'object' || Array.isArray(value)) fail(400, 'invalid_json');
    return value;
  } catch { fail(400, 'invalid_json'); }
}

// Conditional statements in a D1 batch form one transaction. Stale writes change zero rows.
function historyStatement(db, account, expected, extra = '1', extraValues = []) {
  return statement(db, `INSERT OR IGNORE INTO save_history(account_id,revision,archive,updated)
    SELECT account_id,revision,archive,updated FROM saves WHERE account_id=? AND revision=? AND (${extra})`, account, expected, ...extraValues);
}
function writeStatement(db, account, expected, archive, updated, extra = '1', extraValues = []) {
  return statement(db, `INSERT INTO saves(account_id,revision,archive,updated)
    SELECT ?,?,?,? WHERE COALESCE((SELECT revision FROM saves WHERE account_id=?),0)=? AND (${extra})
    ON CONFLICT(account_id) DO UPDATE SET revision=excluded.revision,archive=excluded.archive,updated=excluded.updated
    WHERE saves.revision=?`, account, expected + 1, archive, updated, account, expected, ...extraValues, expected);
}
function pruneStatement(db, account, revision) {
  return statement(db, 'DELETE FROM save_history WHERE account_id=? AND revision < ?', account, revision - 10);
}

async function couponArchive(archive, updated) {
  const payload = await validateArchive(archive);
  const entry = payload.entries.find(x => x.key === WALLET && x.kind === 'string');
  if (!entry) fail(400, 'coupon_wallet_missing');
  let wallet;
  try { wallet = JSON.parse(entry.text, (key, value, context) => typeof value === 'number' ? JSON.rawJSON(context.source) : value); }
  catch { fail(400, 'coupon_invalid_wallet'); }
  if (!wallet || typeof wallet !== 'object' || Array.isArray(wallet)) fail(400, 'coupon_invalid_wallet');
  const longMax = 9223372036854775807n;
  function integer(value) {
    if (value === undefined) return 0n;
    if (!JSON.isRawJSON(value) || !/^\d+$/.test(value.rawJSON)) fail(400, 'coupon_invalid_wallet');
    const number = BigInt(value.rawJSON); if (number > longMax) fail(400, 'coupon_invalid_wallet'); return number;
  }
  if (integer(wallet.saveVersion) > 13n) fail(400, 'coupon_wallet_version');
  const money = integer(wallet.pocketMoney) + 10000n, stones = integer(wallet.gearStones) + 500n;
  if (money > longMax || stones > longMax) fail(400, 'coupon_wallet_full');
  wallet.pocketMoney = JSON.rawJSON(money.toString()); wallet.gearStones = JSON.rawJSON(stones.toString());
  entry.text = JSON.stringify(wallet); payload.savedAt = updated;
  const encoded = JSON.stringify(payload);
  return JSON.stringify({ format: 'student-raiser-save', version: 1, payload: encoded, checksum: await hash(encoded) });
}

export function createWorker(options = {}) {
  const now = options.now || Date.now;
  const fetcher = options.fetcher || globalThis.fetch;
  async function session(request, db) {
    const token = /^Bearer ([A-Za-z0-9_-]{43})$/.exec(request.headers.get('Authorization') || '')?.[1];
    const account = token && await statement(db, `SELECT a.id,a.provider FROM sessions s JOIN accounts a ON a.id=s.account_id
      WHERE s.token_hash=? AND s.expires>?`, await hash(token), now()).first();
    if (!account) fail(401, 'unauthorized'); return account;
  }
  async function rate(request, db, scope, limit) {
    const minute = Math.floor(now() / 60000);
    const peer = request.headers.get('CF-Connecting-IP') || 'local';
    const bucket = scope + ':' + minute + ':' + await hash(peer);
    const result = await statement(db, `INSERT INTO rate_limits(bucket,hits,expires) VALUES(?,1,?)
      ON CONFLICT(bucket) DO UPDATE SET hits=hits+1 RETURNING hits`, bucket, (minute + 2) * 60000).first();
    if (result.hits > limit) fail(429, 'rate_limited');
  }
  async function cleanup(db) {
    await db.batch(['login_requests', 'sessions', 'rate_limits'].map(table =>
      statement(db, `DELETE FROM ${table} WHERE expires <= ?`, now())));
  }
  async function route(request, env, ctx, headers) {
    const url = new URL(request.url), base = baseUrl(env), all = providers(env);
    const enabled = name => Object.hasOwn(all, name) && !!all[name].clientId && !!all[name].clientSecret;
    if (request.method === 'OPTIONS') return new Response(null, { status: 204 });
    if (request.method === 'GET' && url.pathname === '/')
      return json({ service: 'student-raiser-account', databaseBinding: !!env.DB, next: '/health' });
    const db = binding(env);
    if (request.method === 'GET' && url.pathname === '/health') {
      await statement(db, 'SELECT id FROM accounts LIMIT 1').first();
      return json({ ok: true, service: 'student-raiser-account', database: 'connected' });
    }
    if (request.method === 'GET' && url.pathname === '/v1/providers')
      return json({ google: enabled('google'), kakao: enabled('kakao'), naver: enabled('naver') });
    if (request.method === 'POST' && url.pathname === '/v1/login/start') {
      await rate(request, db, 'login-start', 30);
      const body = await input(request); if (!enabled(body.provider)) fail(400, 'provider_unavailable');
      await cleanup(db);
      const id = secret(), pollToken = secret();
      await statement(db, 'INSERT INTO login_requests(id,poll_hash,provider,expires) VALUES(?,?,?,?)',
        id, await hash(pollToken), body.provider, now() + LOGIN_TTL).run();
      return json({ requestId: id, pollToken, authorizeUrl: base + '/login/' + id, expiresIn: 300 });
    }
    if (request.method === 'GET' && url.pathname.startsWith('/login/')) {
      await rate(request, db, 'login-browser', 120);
      const id = url.pathname.slice(7); if (!TOKEN.test(id)) fail(410, 'login_expired');
      const state = secret(), browser = secret(), verifier = secret();
      const pending = await statement(db, `UPDATE login_requests SET state_hash=?,browser_hash=?,verifier=?
        WHERE id=? AND status='waiting' AND state_hash IS NULL AND expires>? RETURNING provider`,
        await hash(state), await hash(browser), verifier, id, now()).first();
      if (!pending || !enabled(pending.provider)) fail(410, 'login_expired');
      const provider = all[pending.provider], target = new URL(provider.authorize);
      target.search = new URLSearchParams({ client_id: provider.clientId, response_type: 'code',
        redirect_uri: base + '/oauth/' + pending.provider + '/callback', state: id + '.' + state,
        ...(provider.scope ? { scope: provider.scope } : {}),
        ...(provider.pkce ? { code_challenge: base64url(await digest(verifier)), code_challenge_method: 'S256' } : {}) }).toString();
      headers.set('Set-Cookie', `${cookieName(id)}=${browser}; HttpOnly; Secure; SameSite=Lax; Path=/oauth/${pending.provider}/callback; Max-Age=300`);
      return new Response(null, { status: 302, headers: { Location: target.href } });
    }
    const callback = /^\/oauth\/(google|kakao|naver)\/callback$/.exec(url.pathname);
    if (request.method === 'GET' && callback) {
      await rate(request, db, 'login-callback', 120);
      const parts = (url.searchParams.get('state') || '').split('.');
      const [id, state] = parts, browser = id && cookie(request, cookieName(id));
      if (parts.length !== 2 || !TOKEN.test(id) || !TOKEN.test(state) || !TOKEN.test(browser || '')) fail(400, 'invalid_state');
      const pending = await statement(db, `UPDATE login_requests SET status='processing' WHERE id=? AND provider=?
        AND status='waiting' AND state_hash=? AND browser_hash=? AND expires>? RETURNING *`,
        id, callback[1], await hash(state), await hash(browser), now()).first();
      if (!pending) fail(400, 'invalid_state');
      headers.set('Set-Cookie', `${cookieName(id)}=; HttpOnly; Secure; SameSite=Lax; Path=/oauth/${pending.provider}/callback; Max-Age=0`);
      if (url.searchParams.has('error') || !url.searchParams.get('code')) {
        await statement(db, "UPDATE login_requests SET status='cancelled',verifier=NULL WHERE id=?", id).run();
        return page('로그인이 취소됐어요. 게임 기록은 그대로 유지됩니다.');
      }
      try {
        const provider = all[pending.provider];
        const exchange = new URLSearchParams({ grant_type: 'authorization_code', code: url.searchParams.get('code'),
          client_id: provider.clientId, client_secret: provider.clientSecret,
          redirect_uri: base + '/oauth/' + pending.provider + '/callback', state: id + '.' + state,
          ...(provider.pkce ? { code_verifier: pending.verifier } : {}) });
        const tokenReply = await fetcher(provider.token, { method: 'POST', body: exchange,
          headers: { 'Content-Type': 'application/x-www-form-urlencoded' }, signal: AbortSignal.timeout(15000) });
        const token = await tokenReply.json();
        if (!tokenReply.ok || token.error || typeof token.access_token !== 'string') throw Error('exchange_failed');
        const profileReply = await fetcher(provider.user, { headers: { Authorization: 'Bearer ' + token.access_token }, signal: AbortSignal.timeout(15000) });
        const subject = provider.subject(await profileReply.json());
        if (!profileReply.ok || !subject || subject.length > 255 || pending.expires <= now()) throw Error('profile_failed');
        await db.batch([
          statement(db, 'INSERT OR IGNORE INTO accounts(id,provider,subject) VALUES(?,?,?)', crypto.randomUUID(), pending.provider, subject),
          statement(db, `UPDATE login_requests SET status='complete',verifier=NULL,
            account_id=(SELECT id FROM accounts WHERE provider=? AND subject=?) WHERE id=? AND status='processing' AND expires>?`,
            pending.provider, subject, id, now()),
        ]);
        return page('로그인됐어요. 게임에서 이어 할 기록을 확인해 주세요.');
      } catch {
        await statement(db, "UPDATE login_requests SET status='failed',verifier=NULL WHERE id=?", id).run();
        return page('로그인을 완료하지 못했어요. 게임에서 다시 시도해 주세요.', 502);
      }
    }
    if (request.method === 'POST' && url.pathname === '/v1/login/poll') {
      await rate(request, db, 'login-poll', 240);
      const body = await input(request);
      if (!TOKEN.test(body.requestId || '') || !TOKEN.test(body.pollToken || '')) fail(404, 'login_not_found');
      const pollHash = await hash(body.pollToken);
      const pending = await statement(db, 'SELECT * FROM login_requests WHERE id=? AND poll_hash=?', body.requestId, pollHash).first();
      if (!pending) fail(404, 'login_not_found');
      if (pending.expires <= now()) fail(410, 'login_expired');
      if (pending.status !== 'complete') return json({ status: pending.status });
      const accessToken = secret(), tokenHash = await hash(accessToken), expiresAt = now() + SESSION_TTL;
      // D1 stores only hashes. Mint and deliver an app token once at poll time, never in a URL or a pending row.
      const result = await db.batch([
        statement(db, `INSERT INTO sessions(token_hash,account_id,expires) SELECT ?,account_id,?
          FROM login_requests WHERE id=? AND poll_hash=? AND status='complete' AND expires>?`,
          tokenHash, expiresAt, body.requestId, pollHash, now()),
        statement(db, "DELETE FROM login_requests WHERE id=? AND poll_hash=? AND status='complete'", body.requestId, pollHash),
      ]);
      if (result[0].meta.changes !== 1) fail(404, 'login_not_found');
      return json({ status: 'complete', accessToken, accountId: pending.account_id, provider: pending.provider, expiresAt });
    }
    if (request.method === 'GET' && url.pathname === '/v1/session') return json(await session(request, db));
    if (request.method === 'POST' && url.pathname === '/v1/logout') {
      await session(request, db);
      await statement(db, 'DELETE FROM sessions WHERE token_hash=?', await hash(request.headers.get('Authorization').slice(7))).run();
      return json({ ok: true });
    }
    if (request.method === 'GET' && url.pathname === '/v1/save') {
      const account = await session(request, db);
      const save = await statement(db, 'SELECT revision,archive,updated FROM saves WHERE account_id=?', account.id).first();
      return json(save ? { hasSave: true, ...save } : { hasSave: false, revision: 0 });
    }
    if (request.method === 'PUT' && url.pathname === '/v1/save') {
      const account = await session(request, db); await rate(request, db, 'save', 240);
      const body = await input(request); validRevision(body.expectedRevision); await validateArchive(body.archive);
      const updated = now(), revision = body.expectedRevision + 1;
      const result = await db.batch([historyStatement(db, account.id, body.expectedRevision),
        writeStatement(db, account.id, body.expectedRevision, body.archive, updated), pruneStatement(db, account.id, revision)]);
      if (result[1].meta.changes !== 1) fail(409, 'save_conflict');
      return json({ revision, updated });
    }
    if (request.method === 'POST' && url.pathname === '/v1/coupons/redeem') {
      const account = await session(request, db); await rate(request, db, 'coupon', 30);
      const body = await input(request), code = typeof body.code === 'string' && body.code.length <= 64 ? body.code.trim().toUpperCase() : '';
      if (code !== 'WELCOME10000') fail(400, 'coupon_invalid');
      validRevision(body.expectedRevision); if (!UUID.test(body.requestId || '')) fail(400, 'coupon_invalid_request');
      await validateArchive(body.archive);
      const existing = await statement(db, 'SELECT * FROM coupon_redemptions WHERE account_id=? AND code=?', account.id, code).first();
      if (existing) return await replayCoupon(db, account.id, existing, body.requestId);
      const updated = now(), revision = body.expectedRevision + 1, operation = crypto.randomUUID();
      const archive = await couponArchive(body.archive, updated);
      const gate = 'EXISTS(SELECT 1 FROM coupon_redemptions WHERE account_id=? AND code=? AND operation_id=?)';
      const gateValues = [account.id, code, operation];
      const result = await db.batch([
        statement(db, `INSERT INTO coupon_redemptions(account_id,code,request_id,revision,pocket_money,gear_stones,claimed_at,operation_id)
          SELECT ?,?,?,?,?,?,?,? WHERE NOT EXISTS(SELECT 1 FROM coupon_redemptions WHERE account_id=? AND code=?)
          AND COALESCE((SELECT revision FROM saves WHERE account_id=?),0)=?`,
          account.id, code, body.requestId, revision, 10000, 500, updated, operation, account.id, code, account.id, body.expectedRevision),
        historyStatement(db, account.id, body.expectedRevision, gate, gateValues),
        writeStatement(db, account.id, body.expectedRevision, archive, updated, gate, gateValues),
        pruneStatement(db, account.id, revision),
      ]);
      if (result[2].meta.changes !== 1) {
        const previous = await statement(db, 'SELECT * FROM coupon_redemptions WHERE account_id=? AND code=?', account.id, code).first();
        if (previous) return await replayCoupon(db, account.id, previous, body.requestId);
        fail(409, 'save_conflict');
      }
      return json({ status: 'redeemed', code, pocketMoney: 10000, gearStones: 500, revision, updated, archive, replayed: false });
    }
    fail(404, 'not_found');
  }
  async function replayCoupon(db, account, receipt, requestId) {
    if (receipt.request_id !== requestId) fail(409, 'coupon_already_redeemed');
    const save = await statement(db, 'SELECT revision,archive,updated FROM saves WHERE account_id=?', account).first();
    if (save?.revision !== receipt.revision) fail(409, 'save_conflict');
    return json({ status: 'redeemed', code: receipt.code, pocketMoney: receipt.pocket_money, gearStones: receipt.gear_stones, ...save, replayed: true });
  }
  return {
    async fetch(request, env, ctx) {
      const headers = new Headers({ 'Cache-Control': 'no-store', 'Referrer-Policy': 'no-referrer',
        'X-Content-Type-Options': 'nosniff',
        'Content-Security-Policy': "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'" });
      let response;
      try {
        const origin = request.headers.get('Origin');
        if (origin) {
          const allowed = (env.ALLOWED_ORIGINS ?? DEFAULT_ORIGINS).split(',').map(x => x.trim()).filter(Boolean);
          if (!allowed.includes(origin)) fail(403, 'origin_not_allowed');
          headers.set('Access-Control-Allow-Origin', origin); headers.set('Vary', 'Origin');
          headers.set('Access-Control-Allow-Methods', 'GET, POST, PUT, OPTIONS');
          headers.set('Access-Control-Allow-Headers', 'Authorization, Content-Type');
        }
        response = await route(request, env, ctx, headers);
      } catch (error) {
        // Do not return SQL, request URLs, authorization headers or provider responses to clients or logs.
        response = json({ error: error instanceof ApiError ? error.code : 'database_or_server_unavailable' }, error instanceof ApiError ? error.status : 503);
      }
      const result = new Response(response.body, response);
      for (const [key, value] of headers) result.headers.set(key, value);
      return result;
    },
    async scheduled(event, env) { await cleanup(binding(env)); },
  };
}

export default createWorker();

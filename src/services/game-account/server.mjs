import { createServer } from 'node:http';
import { randomBytes, randomUUID, createHash } from 'node:crypto';
import { DatabaseSync } from 'node:sqlite';
import { mkdirSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { createCouponStore } from './coupons.mjs';

const MAX_BYTES = 524288;
const TTL_LOGIN = 5 * 60 * 1000;
const TTL_SESSION = 30 * 24 * 60 * 60 * 1000;
const hash = value => createHash('sha256').update(value).digest('hex');
const secret = () => randomBytes(32).toString('base64url');
const stringKeys = [
  'StudentRaiser.Knowledge.PermanentProgression', 'StudentRaiser.Knowledge.AutoEnhance',
  'StudentRaiser.Knowledge.Challenges', 'StudentRaiser.Knowledge.Difficulty',
  'StudentRaiser.Knowledge.StartingLoadoutV1', 'StudentRaiser.Knowledge.UpgradePriority',
];
const intKeys = [
  'StudentRaiser.Knowledge.CombatBuild', 'StudentRaiser.Knowledge.AutoSkillSelection',
  'StudentRaiser.CombatAudioMuted', 'StudentRaiser.CombatAudioAttenuation',
  'StudentRaiser.MusicMuted', 'StudentRaiser.MusicAttenuation',
  'StudentRaiser.UseOriginalCombatEffects.SelectedV1', 'StudentRaiser.HideMonsterHealthBars',
  'StudentRaiser.NotebookOpening.ApprovedSeenV1', 'StudentRaiser.FrameRate',
  'StudentRaiser.Joystick.Fixed', 'StudentRaiser.Joystick.X', 'StudentRaiser.Joystick.Y',
];

export function validateArchive(archive) {
  if (typeof archive !== 'string' || Buffer.byteLength(archive) > MAX_BYTES) throw new ApiError(400, 'invalid_save');
  let outer, payload;
  try { outer = JSON.parse(archive); payload = JSON.parse(outer.payload); }
  catch { throw new ApiError(400, 'invalid_save'); }
  if (outer.format !== 'student-raiser-save' || outer.version !== 1 || outer.checksum !== hash(outer.payload)
      || !/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(payload.profileId)
      || !Number.isSafeInteger(payload.savedAt) || payload.savedAt < 0 || !Array.isArray(payload.entries)
      || payload.entries.length > stringKeys.length + intKeys.length) throw new ApiError(400, 'invalid_save');
  const seen = new Set();
  for (const entry of payload.entries) {
    if (!entry || seen.has(entry.key)) throw new ApiError(400, 'invalid_save');
    seen.add(entry.key);
    if (entry.kind === 'string' && stringKeys.includes(entry.key)) {
      if (typeof entry.text !== 'string' || entry.text.length > 262144) throw new ApiError(400, 'invalid_save');
    } else if (entry.kind !== 'int' || !intKeys.includes(entry.key) || !Number.isInteger(entry.number)
        || entry.number < -2147483648 || entry.number > 2147483647) throw new ApiError(400, 'invalid_save');
  }
  return payload;
}

class ApiError extends Error {
  constructor(status, code) { super(code); this.status = status; this.code = code; }
}

export function providersFromEnv(env = process.env) {
  return {
    google: { clientId: env.GOOGLE_CLIENT_ID, clientSecret: env.GOOGLE_CLIENT_SECRET,
      authorize: 'https://accounts.google.com/o/oauth2/v2/auth', token: 'https://oauth2.googleapis.com/token',
      user: 'https://openidconnect.googleapis.com/v1/userinfo', scope: 'openid', pkce: true,
      subject: data => typeof data.sub === 'string' && data.sub },
    kakao: { clientId: env.KAKAO_CLIENT_ID, clientSecret: env.KAKAO_CLIENT_SECRET,
      authorize: 'https://kauth.kakao.com/oauth/authorize', token: 'https://kauth.kakao.com/oauth/token',
      user: 'https://kapi.kakao.com/v2/user/me', scope: '',
      subject: data => Number.isSafeInteger(data.id) && data.id > 0 && String(data.id) },
    naver: { clientId: env.NAVER_CLIENT_ID, clientSecret: env.NAVER_CLIENT_SECRET,
      authorize: 'https://nid.naver.com/oauth2.0/authorize', token: 'https://nid.naver.com/oauth2.0/token',
      user: 'https://openapi.naver.com/v1/nid/me', scope: '',
      subject: data => data.resultcode === '00' && typeof data.response?.id === 'string' && data.response.id },
  };
}

export function createAccountServer(options = {}) {
  const base = new URL(options.baseUrl ?? process.env.PUBLIC_BASE_URL ?? 'http://127.0.0.1:8787');
  if (base.pathname !== '/' || base.search || base.hash || base.username || base.password
      || (base.protocol !== 'https:' && !(base.protocol === 'http:' && ['127.0.0.1', 'localhost', '[::1]'].includes(base.hostname))))
    throw new Error('PUBLIC_BASE_URL must be an HTTPS origin (HTTP loopback is allowed for local tests).');
  const origins = new Set(options.origins ?? (process.env.ALLOWED_ORIGINS ?? '').split(',').filter(Boolean));
  for (const origin of origins) if (new URL(origin).origin !== origin || origin === '*') throw new Error('Use exact ALLOWED_ORIGINS.');
  const path = options.databasePath ?? process.env.DATABASE_PATH ?? './data/accounts.sqlite';
  if (path !== ':memory:') mkdirSync(dirname(resolve(path)), { recursive: true });
  const db = new DatabaseSync(path);
  db.exec(`PRAGMA journal_mode=WAL; PRAGMA foreign_keys=ON; PRAGMA busy_timeout=5000;
    CREATE TABLE IF NOT EXISTS accounts(id TEXT PRIMARY KEY, provider TEXT NOT NULL, subject TEXT NOT NULL, UNIQUE(provider, subject));
    CREATE TABLE IF NOT EXISTS sessions(token_hash TEXT PRIMARY KEY, account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE, expires INTEGER NOT NULL);
    CREATE TABLE IF NOT EXISTS saves(account_id TEXT PRIMARY KEY REFERENCES accounts(id) ON DELETE CASCADE, revision INTEGER NOT NULL, archive TEXT NOT NULL, updated INTEGER NOT NULL);
    CREATE TABLE IF NOT EXISTS save_history(account_id TEXT NOT NULL REFERENCES accounts(id) ON DELETE CASCADE, revision INTEGER NOT NULL, archive TEXT NOT NULL, updated INTEGER NOT NULL, PRIMARY KEY(account_id, revision));`);
  const providers = options.providers ?? providersFromEnv();
  const fetcher = options.fetcher ?? fetch;
  const now = options.now ?? Date.now;
  const coupons = createCouponStore(db, { now, validateArchive,
    fail: (status, code) => { throw new ApiError(status, code); } });
  const requests = new Map();
  const rates = new Map();
  const enabled = name => Object.hasOwn(providers, name) && !!providers[name].clientId && !!providers[name].clientSecret;
  const cleanup = () => {
    for (const [key, value] of requests) if (value.expires < now()) requests.delete(key);
    for (const [key, value] of rates) if (value.until < now()) rates.delete(key);
    db.prepare('DELETE FROM sessions WHERE expires < ?').run(now());
  };
  const timer = setInterval(cleanup, 60000);
  timer.unref();

  function rate(req, limit) {
    // Use the actual peer, not an untrusted X-Forwarded-For value. Put a rate limiter at the HTTPS proxy too.
    const key = req.socket.remoteAddress + ':' + new URL(req.url, base).pathname;
    const value = rates.get(key);
    if (!value || value.until < now()) rates.set(key, { count: 1, until: now() + 60000 });
    else if (++value.count > limit) throw new ApiError(429, 'rate_limited');
  }
  function session(req) {
    const token = /^Bearer ([A-Za-z0-9_-]{43})$/.exec(req.headers.authorization ?? '')?.[1];
    const row = token && db.prepare('SELECT a.id, a.provider FROM sessions s JOIN accounts a ON a.id=s.account_id WHERE s.token_hash=? AND s.expires>?').get(hash(token), now());
    if (!row) throw new ApiError(401, 'unauthorized');
    return row;
  }
  async function body(req) {
    if (!(req.headers['content-type'] ?? '').startsWith('application/json')) throw new ApiError(415, 'json_required');
    let size = 0; const chunks = [];
    for await (const chunk of req) {
      size += chunk.length;
      if (size > MAX_BYTES * 2 + 4096) throw new ApiError(413, 'too_large');
      chunks.push(chunk);
    }
    try { const result = JSON.parse(Buffer.concat(chunks).toString()); if (!result || Array.isArray(result) || typeof result !== 'object') throw 0; return result; }
    catch { throw new ApiError(400, 'invalid_json'); }
  }
  function json(res, status, value) { res.writeHead(status, { 'Content-Type': 'application/json; charset=utf-8' }); res.end(JSON.stringify(value)); }
  function page(res, status, message) {
    res.writeHead(status, { 'Content-Type': 'text/html; charset=utf-8' });
    res.end(`<!doctype html><html lang="ko"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>수험생 키우기 로그인</title><body><h1>수험생 키우기</h1><p>${message}</p><p>게임으로 돌아가 주세요. 이 창은 닫아도 됩니다.</p></body></html>`);
  }
  function cookieName(id) { return 'sr_login_' + id; }
  function cookie(req, name) { return (req.headers.cookie ?? '').split(';').map(x => x.trim()).find(x => x.startsWith(name + '='))?.slice(name.length + 1); }

  const server = createServer(async (req, res) => {
    res.setHeader('Cache-Control', 'no-store');
    res.setHeader('Referrer-Policy', 'no-referrer');
    res.setHeader('X-Content-Type-Options', 'nosniff');
    res.setHeader('Content-Security-Policy', "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'");
    try {
      const origin = req.headers.origin;
      if (origin) {
        if (!origins.has(origin)) throw new ApiError(403, 'origin_not_allowed');
        res.setHeader('Access-Control-Allow-Origin', origin);
        res.setHeader('Vary', 'Origin');
        res.setHeader('Access-Control-Allow-Methods', 'GET, POST, PUT, OPTIONS');
        res.setHeader('Access-Control-Allow-Headers', 'Authorization, Content-Type');
      }
      if (req.method === 'OPTIONS') { res.writeHead(204); res.end(); return; }
      const url = new URL(req.url, base);
      if (req.method === 'GET' && url.pathname === '/v1/providers')
        return json(res, 200, { google: enabled('google'), kakao: enabled('kakao'), naver: enabled('naver') });
      if (req.method === 'POST' && url.pathname === '/v1/login/start') {
        rate(req, 30); cleanup();
        const input = await body(req);
        if (!enabled(input.provider)) throw new ApiError(400, 'provider_unavailable');
        if (requests.size >= 5000) throw new ApiError(503, 'busy');
        const id = secret(); const pollToken = secret();
        requests.set(id, { provider: input.provider, pollHash: hash(pollToken), expires: now() + TTL_LOGIN, status: 'waiting' });
        return json(res, 200, { requestId: id, pollToken, authorizeUrl: new URL('/login/' + id, base).href, expiresIn: 300 });
      }
      if (req.method === 'GET' && url.pathname.startsWith('/login/')) {
        rate(req, 120);
        const id = url.pathname.slice('/login/'.length); const login = requests.get(id);
        if (!login || login.expires <= now() || login.status !== 'waiting' || login.state) throw new ApiError(410, 'login_expired');
        login.state = secret(); login.verifier = secret();
        const browserSecret = secret(); login.browserHash = hash(browserSecret);
        const provider = providers[login.provider];
        const target = new URL(provider.authorize);
        target.search = new URLSearchParams({ response_type: 'code', client_id: provider.clientId,
          redirect_uri: new URL('/oauth/' + login.provider + '/callback', base).href, state: id + '.' + login.state,
          ...(provider.scope ? { scope: provider.scope } : {}),
          ...(provider.pkce ? { code_challenge: createHash('sha256').update(login.verifier).digest('base64url'), code_challenge_method: 'S256' } : {}),
        }).toString();
        res.setHeader('Set-Cookie', `${cookieName(id)}=${browserSecret}; HttpOnly; SameSite=Lax; Path=/oauth/${login.provider}/callback; Max-Age=300${base.protocol === 'https:' ? '; Secure' : ''}`);
        res.writeHead(302, { Location: target.href }); res.end(); return;
      }
      const callback = /^\/oauth\/(google|kakao|naver)\/callback$/.exec(url.pathname);
      if (req.method === 'GET' && callback) {
        rate(req, 120);
        const [id, state] = (url.searchParams.get('state') ?? '').split('.');
        const login = requests.get(id);
        const browserSecret = id && cookie(req, cookieName(id));
        if (!login || login.expires <= now() || login.status !== 'waiting' || !login.state || login.state !== state
            || login.provider !== callback[1] || !browserSecret || hash(browserSecret) !== login.browserHash)
          throw new ApiError(400, 'invalid_state');
        login.status = 'processing'; // Claim this callback before the first await: replay cannot mint a second session.
        res.setHeader('Set-Cookie', `${cookieName(id)}=; HttpOnly; SameSite=Lax; Path=/oauth/${login.provider}/callback; Max-Age=0${base.protocol === 'https:' ? '; Secure' : ''}`);
        if (url.searchParams.has('error') || !url.searchParams.get('code')) {
          login.status = 'cancelled'; return page(res, 200, '로그인이 취소됐어요. 게임 기록은 그대로 유지됩니다.');
        }
        try {
          const provider = providers[login.provider];
          const exchange = new URLSearchParams({ grant_type: 'authorization_code', code: url.searchParams.get('code'),
            client_id: provider.clientId, client_secret: provider.clientSecret,
            redirect_uri: new URL('/oauth/' + login.provider + '/callback', base).href, state: id + '.' + state,
            ...(provider.pkce ? { code_verifier: login.verifier } : {}),
          });
          const tokenReply = await fetcher(provider.token, { method: 'POST', body: exchange,
            headers: { 'Content-Type': 'application/x-www-form-urlencoded' }, signal: AbortSignal.timeout(15000) });
          const token = await tokenReply.json();
          if (!tokenReply.ok || typeof token.access_token !== 'string' || token.error) throw new Error('exchange_failed');
          const profileReply = await fetcher(provider.user, { headers: { Authorization: 'Bearer ' + token.access_token }, signal: AbortSignal.timeout(15000) });
          const subject = provider.subject(await profileReply.json());
          if (!profileReply.ok || !subject || subject.length > 255) throw new Error('profile_failed');
          if (login.expires <= now() || requests.get(id) !== login) throw new Error('login_expired');
          db.prepare('INSERT OR IGNORE INTO accounts(id,provider,subject) VALUES(?,?,?)').run(randomUUID(), login.provider, subject);
          const account = db.prepare('SELECT id,provider FROM accounts WHERE provider=? AND subject=?').get(login.provider, subject);
          const accessToken = secret();
          db.prepare('INSERT INTO sessions(token_hash,account_id,expires) VALUES(?,?,?)').run(hash(accessToken), account.id, now() + TTL_SESSION);
          login.result = { accessToken, accountId: account.id, provider: account.provider, expiresAt: now() + TTL_SESSION };
          login.status = 'complete';
          return page(res, 200, '로그인됐어요. 게임에서 이어 할 기록을 확인해 주세요.');
        } catch {
          login.status = 'failed'; return page(res, 502, '로그인을 완료하지 못했어요. 게임에서 다시 시도해 주세요.');
        }
      }
      if (req.method === 'POST' && url.pathname === '/v1/login/poll') {
        rate(req, 240);
        const input = await body(req); const login = requests.get(input.requestId);
        if (!login || typeof input.pollToken !== 'string' || hash(input.pollToken) !== login.pollHash) throw new ApiError(404, 'login_not_found');
        if (login.expires <= now()) { requests.delete(input.requestId); throw new ApiError(410, 'login_expired'); }
        if (login.status === 'complete') {
          requests.delete(input.requestId); return json(res, 200, { status: 'complete', ...login.result });
        }
        return json(res, 200, { status: login.status });
      }
      if (req.method === 'GET' && url.pathname === '/v1/session') return json(res, 200, session(req));
      if (req.method === 'POST' && url.pathname === '/v1/coupons/redeem') {
        rate(req, 30);
        const account = session(req);
        return json(res, 200, coupons.redeem(account.id, await body(req)));
      }
      if (req.method === 'POST' && url.pathname === '/v1/logout') {
        session(req); db.prepare('DELETE FROM sessions WHERE token_hash=?').run(hash(req.headers.authorization.slice(7)));
        return json(res, 200, { ok: true });
      }
      if (url.pathname === '/v1/save' && req.method === 'GET') {
        const account = session(req);
        const save = db.prepare('SELECT revision,archive,updated FROM saves WHERE account_id=?').get(account.id);
        return json(res, 200, save ? { hasSave: true, ...save } : { hasSave: false, revision: 0 });
      }
      if (url.pathname === '/v1/save' && req.method === 'PUT') {
        rate(req, 240);
        const account = session(req); const input = await body(req);
        if (!Number.isSafeInteger(input.expectedRevision) || input.expectedRevision < 0) throw new ApiError(400, 'invalid_revision');
        validateArchive(input.archive);
        // Synchronous SQLite transaction keeps compare-and-swap atomic across concurrent requests.
        db.exec('BEGIN IMMEDIATE');
        try {
          const current = db.prepare('SELECT revision,archive,updated FROM saves WHERE account_id=?').get(account.id);
          if ((current?.revision ?? 0) !== input.expectedRevision) throw new ApiError(409, 'save_conflict');
          if (current) db.prepare('INSERT OR IGNORE INTO save_history VALUES(?,?,?,?)').run(account.id, current.revision, current.archive, current.updated);
          const revision = input.expectedRevision + 1; const updated = now();
          db.prepare('INSERT INTO saves VALUES(?,?,?,?) ON CONFLICT(account_id) DO UPDATE SET revision=excluded.revision,archive=excluded.archive,updated=excluded.updated').run(account.id, revision, input.archive, updated);
          db.prepare('DELETE FROM save_history WHERE account_id=? AND revision < ?').run(account.id, revision - 10);
          db.exec('COMMIT'); return json(res, 200, { revision, updated });
        } catch (error) { db.exec('ROLLBACK'); throw error; }
      }
      throw new ApiError(404, 'not_found');
    } catch (error) {
      // Never print request URLs, authorization headers, provider responses or secrets.
      if (!res.headersSent) json(res, error instanceof ApiError ? error.status : 500,
        { error: error instanceof ApiError ? error.code : 'internal_error' });
      else res.end();
    }
  });
  server.requestTimeout = 20000;
  server.headersTimeout = 10000;
  server.on('close', () => { clearInterval(timer); db.close(); });
  return server;
}

if (process.argv[1] && import.meta.url === pathToFileURL(resolve(process.argv[1])).href) {
  const server = createAccountServer();
  server.listen(Number(process.env.PORT ?? 8787), process.env.HOST ?? '127.0.0.1', () => {
    console.log('Student Raiser account service listening. Provider credentials are never logged.');
  });
  for (const signal of ['SIGTERM', 'SIGINT']) process.on(signal, () => server.close());
}

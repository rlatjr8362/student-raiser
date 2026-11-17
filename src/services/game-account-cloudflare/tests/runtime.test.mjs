import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { createHash, randomBytes, randomUUID } from 'node:crypto';
import { Miniflare, convertV4MiniflareOptions } from 'miniflare';

test('real Workers runtime + D1 executes cross-device saves, compare-and-swap and lossless coupon transactions', async t => {
  const base = 'https://student-raiser-login.rlatjr8362.workers.dev';
  const mf = new Miniflare(convertV4MiniflareOptions({ modules: true, scriptPath: fileURLToPath(new URL('../src/worker.mjs', import.meta.url)),
    compatibilityDate: '2026-11-12', d1Databases: ['DB'], bindings: { PUBLIC_BASE_URL: base } }));
  t.after(() => mf.dispose());
  const db = await mf.getD1Database('DB');
  const schema = readFileSync(new URL('../migrations/0001_accounts.sql', import.meta.url), 'utf8');
  await db.batch(schema.split(';').map(sql => sql.trim()).filter(Boolean).map(sql => db.prepare(sql)));
  const account = randomUUID(), tokenA = randomBytes(32).toString('base64url'), tokenB = randomBytes(32).toString('base64url');
  const hash = value => createHash('sha256').update(value).digest('hex');
  await db.prepare('INSERT INTO accounts(id,provider,subject) VALUES(?,?,?)').bind(account, 'google', 'local-runtime-test').run();
  for (const token of [tokenA, tokenB]) await db.prepare('INSERT INTO sessions(token_hash,account_id,expires) VALUES(?,?,?)')
    .bind(hash(token), account, Date.now() + 600000).run();
  function archive(money) {
    const payload = JSON.stringify({ profileId: randomUUID(), savedAt: Date.now(), entries: [{
      key: 'StudentRaiser.Knowledge.PermanentProgression', kind: 'string',
      text: '{"saveVersion":13,"pocketMoney":' + money + ',"gearStones":1,"unknownLong":9007199254740997}',
    }] });
    return JSON.stringify({ format: 'student-raiser-save', version: 1, payload, checksum: hash(payload) });
  }
  async function request(path, token, body, method = body ? 'POST' : 'GET') {
    return mf.dispatchFetch(base + path, { method, headers: { Authorization: 'Bearer ' + token,
      ...(body ? { 'Content-Type': 'application/json' } : {}) }, ...(body ? { body: JSON.stringify(body) } : {}) });
  }
  assert.equal((await request('/health', tokenA)).status, 200);
  const saved = archive('9007199254740993');
  assert.equal((await request('/v1/save', tokenA, { expectedRevision: 0, archive: saved }, 'PUT')).status, 200);
  assert.equal((await (await request('/v1/save', tokenB)).json()).archive, saved);
  const writes = await Promise.all(['1', '2'].map(value => request('/v1/save', tokenA, { expectedRevision: 1, archive: archive(value) }, 'PUT')));
  assert.deepEqual(writes.map(reply => reply.status).sort(), [200, 409]);
  const body = { code: 'WELCOME10000', requestId: randomUUID(), expectedRevision: 2, archive: saved };
  const couponReply = await request('/v1/coupons/redeem', tokenB, body);
  assert.equal(couponReply.status, 200); const coupon = await couponReply.json();
  const wallet = JSON.parse(JSON.parse(coupon.archive).payload).entries[0].text;
  assert.match(wallet, /"pocketMoney":9007199254750993/);
  assert.match(wallet, /"unknownLong":9007199254740997/);
  assert.equal((await (await request('/v1/coupons/redeem', tokenA, body)).json()).replayed, true);
  assert.equal((await request('/v1/coupons/redeem', tokenA, { ...body, requestId: randomUUID() })).status, 409);
  assert.equal((await (await request('/v1/save', tokenA)).json()).revision, 3);
});

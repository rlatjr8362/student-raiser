import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import vm from 'node:vm';

test('web bridge keeps progress at a stable origin key, rotates backups and keeps sessions separate', () => {
  const values = new Map(); const sessions = new Map(); const heap = new Map();
  const storage = map => ({ getItem: key => map.get(key) ?? null, setItem: (key, value) => map.set(key, value) });
  const context = {
    LibraryManager: { library: {} }, mergeInto: (target, values) => Object.assign(target, values),
    localStorage: storage(values), sessionStorage: storage(sessions),
    UTF8ToString: pointer => heap.get(pointer), stringToUTF8: (text, pointer) => heap.set(pointer, text),
    lengthBytesUTF8: text => Buffer.byteLength(text), _malloc: () => heap.size + 1,
  };
  vm.runInNewContext(readFileSync(new URL('../../../StudentRaiser/Assets/Plugins/WebGL/StudentRaiserAccounts.jslib', import.meta.url), 'utf8'), context);
  const bridge = context.LibraryManager.library;
  heap.set(100, '첫 번째 기록'); bridge.SRAccountArchiveWrite(100);
  heap.set(101, '두 번째 기록'); bridge.SRAccountArchiveWrite(101);
  assert.equal(heap.get(bridge.SRAccountArchiveRead(0)), '두 번째 기록');
  assert.equal(heap.get(bridge.SRAccountArchiveRead(1)), '첫 번째 기록');
  assert.equal([...values.keys()].every(key => !key.includes('/play')), true);
  heap.set(102, 'sensitive-session'); bridge.SRAccountSessionWrite(102);
  assert.equal(heap.get(bridge.SRAccountSessionRead()), 'sensitive-session');
  assert.equal([...values.values()].includes('sensitive-session'), false);
  context.localStorage = { getItem() { throw Error('blocked'); }, setItem() { throw Error('blocked'); } };
  assert.doesNotThrow(() => bridge.SRAccountArchiveWrite(100));
  assert.equal(heap.get(bridge.SRAccountArchiveRead(0)), '');
});

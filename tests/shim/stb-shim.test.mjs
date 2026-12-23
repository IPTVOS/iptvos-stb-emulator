// Tests for src/IptvOs.StbEmulator.Core/Shim/stb-shim.js in a minimal fake
// browser. Run with: node --test tests/shim
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { createHash } from 'node:crypto';
import vm from 'node:vm';

const SHIM = readFileSync(new URL('../../src/IptvOs.StbEmulator.Core/Shim/stb-shim.js', import.meta.url), 'utf8');

// Example values only; no real device.
const CONFIG = {
  mac: '00:1A:79:00:00:01', serial: 'ABCDEF0123456', model: 'MAG250', modelExt: 'MAG250',
  imageVersion: '218', imageVersionCurrent: '0.2.18-250', imageDesc: 'IPTV OS STB Emulator 0.1.0',
  vendor: 'IPTV OS', hardwareVersion: '1.7-BD-00', uid: 'f'.repeat(64),
  apiVersion: 'JS API version: 343; STB API version: 343; Player Engine version: 0x0',
  lang: 'en', timezone: 'Europe/Berlin', tvsystem: '720p-50', graphicres: '1280', width: 1280, height: 720, volume: 70,
  origins: ['https://portal.example']
};

// A top window on another origin: reading its location throws, as in a browser.
function crossOriginTop(origin = 'https://other.example') {
  const w = { gSTB: undefined };
  Object.defineProperty(w, 'location', { get() { throw new Error('SecurityError: blocked a frame with origin ' + origin); } });
  return w;
}

function browser({ config = CONFIG, top = null, withWebview = true, href = 'https://portal.example/c/', origin = new URL(href).origin } = {}) {
  const posted = [];
  const listeners = [];
  const dispatched = [];
  const storage = new Map();
  const docListeners = {};
  class KeyboardEvent {
    constructor(type, init) { this.type = type; Object.assign(this, init); }
  }
  const body = { dispatchEvent: (e) => { dispatched.push(e); return true; } };
  const window = {
    KeyboardEvent,
    location: { href, origin, reload() {} },
    history: { back() {}, forward() {} },
    localStorage: {
      get length() { return storage.size; },
      key: (i) => [...storage.keys()][i] ?? null,
      getItem: (k) => (storage.has(k) ? storage.get(k) : null),
      setItem: (k, v) => storage.set(k, String(v)),
      removeItem: (k) => storage.delete(k)
    },
    document: {
      activeElement: null, body, documentElement: body, title: 'Portal',
      addEventListener: (t, fn) => { (docListeners[t] ||= []).push(fn); },
      createEvent: () => ({ initEvent() {} })
    },
    Date, JSON, Math, Object, Array, String, Number, parseInt, isNaN, unescape, encodeURIComponent
  };
  window.window = window;
  window.top = top || window;
  if (withWebview) {
    window.chrome = {
      webview: {
        postMessage: (m) => posted.push(JSON.parse(JSON.stringify(m))),
        addEventListener: (t, fn) => { if (t === 'message') listeners.push(fn); }
      }
    };
  }
  const code = SHIM.replace('/*__IPTVOS_CONFIG__*/null', JSON.stringify(config));
  vm.runInNewContext(code, window);
  return {
    window, posted, dispatched, storage,
    send: (data) => listeners.forEach((fn) => fn({ data })),
    fire: (t) => (docListeners[t] || []).forEach((fn) => fn())
  };
}

test('defines the box objects before page scripts', () => {
  const { window } = browser();
  for (const n of ['gSTB', 'stbStorage', 'stbEvent', 'stbWebWindow', 'stbWindowMgr', 'stbDownloadManager', 'stbUpdate', 'timeShift', 'pvrManager']) {
    assert.equal(typeof window[n], 'object', n);
  }
  assert.equal(typeof window.stbEvent.onEvent, 'function');
});

test('device getters answer from the profile', () => {
  const { window: { gSTB } } = browser();
  assert.equal(gSTB.GetDeviceMacAddress(), '00:1A:79:00:00:01');
  assert.equal(gSTB.GetDeviceSerialNumber(), 'ABCDEF0123456');
  assert.equal(gSTB.GetDeviceModel(), 'MAG250');
  assert.equal(gSTB.GetDeviceModelExt(), 'MAG250');
  assert.equal(gSTB.GetDeviceImageVersion(), '218');
  assert.equal(gSTB.GetDeviceVersionHardware(), '1.7-BD-00');
  assert.equal(gSTB.GetUID(), 'f'.repeat(64));
  assert.match(gSTB.Version(), /^JS API version: \d+; STB API version: \d+; Player Engine version: 0x/);
  assert.equal(gSTB.RDir('SerialNumber'), 'ABCDEF0123456');
  assert.equal(gSTB.RDir('Model'), 'MAG250');
  assert.equal(gSTB.RDir('getenv timezone_conf'), 'Europe/Berlin');
});

test('GetUID with salts is SHA-256 of the seed and salts', () => {
  const { window: { gSTB } } = browser();
  const expected = createHash('sha256').update('f'.repeat(64) + ':a:bé').digest('hex');
  assert.equal(gSTB.GetUID('a', 'bé'), expected);
});

test('GetEnv answers in the documented shape', () => {
  const { window: { gSTB } } = browser();
  const r = JSON.parse(gSTB.GetEnv('{"varList":["tvsystem","unknown"]}'));
  assert.deepEqual(r, { result: { tvsystem: '720p-50', unknown: '' }, errMsg: '', errCode: 0 });
  assert.equal(gSTB.SetEnv('{"unknown":"x"}'), true);
  assert.equal(JSON.parse(gSTB.GetEnv('{"varList":["unknown"]}')).result.unknown, 'x');
  assert.deepEqual(JSON.parse(gSTB.GetEnv('not json')).result, {});
});

test('player commands go to the host', () => {
  const { window: { gSTB }, posted } = browser();
  gSTB.InitPlayer();
  gSTB.Play('ffmpeg http://portal.example/live/u/t/1.ts');
  gSTB.SetViewport(480, 270, 760, 96);
  gSTB.SetPIG(1, -1, 0, 0);
  gSTB.SetVolume(150);
  gSTB.SetMute(1);
  gSTB.Pause();
  gSTB.Continue();
  gSTB.SetPosTime(30);
  gSTB.Stop();
  const calls = posted.filter((m) => m.t === 'call').map((m) => [m.m, ...m.a]);
  assert.deepEqual(calls, [
    ['InitPlayer'],
    ['Play', 'ffmpeg http://portal.example/live/u/t/1.ts', ''],
    ['SetViewport', 480, 270, 760, 96],
    ['SetPIG', 1, -1, 0, 0],
    ['SetVolume', 100],
    ['SetMute', 1],
    ['Pause'], ['Continue'],
    ['SetPosTime', 30],
    ['Stop']
  ]);
  assert.equal(gSTB.GetVolume(), 100);
  assert.equal(gSTB.GetMute(), 1);
  assert.equal(gSTB.GetPIG(), true);
});

test('PlaySolution joins solution and url', () => {
  const { window: { gSTB }, posted } = browser();
  gSTB.PlaySolution('ffrt', 'http://portal.example/a.ts');
  assert.equal(posted.find((m) => m.m === 'Play').a[0], 'ffrt http://portal.example/a.ts');
});

test('state from the host feeds the getters; position runs while playing', async () => {
  const { window: { gSTB }, send } = browser();
  gSTB.Play('auto http://portal.example/movie.mp4');
  send({ t: 'state', playing: true, paused: false, position: 10, duration: 100, volume: 40, mute: 0, videoInfo: '{frameRate:25000}' });
  assert.equal(gSTB.GetMediaLen(), 100);
  assert.equal(gSTB.GetMediaLenEx(), 100000);
  assert.equal(gSTB.GetVolume(), 40);
  assert.equal(gSTB.GetVideoInfo(), '{frameRate:25000}');
  assert.equal(gSTB.IsPlaying(), true);
  await new Promise((r) => setTimeout(r, 120));
  const ms = gSTB.GetPosTimeEx();
  assert.ok(ms >= 10100 && ms < 11000, 'position advances: ' + ms);
  assert.equal(gSTB.GetPosTime(), 10);
  assert.equal(gSTB.GetPosPercent(), 10);
  gSTB.Pause();
  const paused = gSTB.GetPosTimeEx();
  await new Promise((r) => setTimeout(r, 60));
  assert.equal(gSTB.GetPosTimeEx(), paused);
  assert.equal(gSTB.IsPlaying(), false);
  gSTB.Stop();
  assert.equal(gSTB.GetPosTime(), 0);
});

test('events reach whatever stbEvent the portal installed', () => {
  const { window, send } = browser();
  const seen = [];
  window.stbEvent = { event: 0, onEvent: (code, info) => seen.push([code, info]) };
  send({ t: 'event', code: 4, info: '{}' });
  send({ t: 'event', code: 1, info: '{}' });
  assert.deepEqual(seen, [[4, '{}'], [1, '{}']]);
  assert.equal(window.stbEvent.event, 1);
});

test('a throwing portal handler is reported, not fatal', () => {
  const { window, send, posted } = browser();
  window.stbEvent = { onEvent: () => { throw new Error('boom'); } };
  send({ t: 'event', code: 4 });
  const err = posted.find((m) => m.t === 'error');
  assert.equal(err.message, 'boom');
});

test('remote keys arrive as keydown/keyup with box key codes', () => {
  const { send, dispatched } = browser();
  send({ t: 'key', keyCode: 89, key: 'y', code: 'KeyY', ctrl: false, alt: true, shift: false });
  assert.deepEqual(dispatched.map((e) => e.type), ['keydown', 'keyup']);
  assert.equal(dispatched[0].keyCode, 89);
  assert.equal(dispatched[0].which, 89);
  assert.equal(dispatched[0].altKey, true);
  assert.equal(dispatched[0].bubbles, true);
});

test('every documented method exists and returns a neutral value', () => {
  const { window, posted } = browser();
  const g = window.gSTB;
  for (const n of ['SetCASType', 'GetStorageInfo', 'SetAudioPID', 'SetSubtitles', 'ShowVirtualKeyboard', 'GetLedIndicatorState']) {
    assert.equal(typeof g[n], 'function', n);
  }
  assert.equal(g.GetStorageInfo('{}'), '');
  assert.equal(g.GetBrightness(), 0);
  assert.equal(g.IsFileExist('/x'), false);
  assert.equal(g.GetSubtitlePIDs(), '[]');
  assert.equal(JSON.stringify(window.stbDownloadManager.GetQueueInfo()), '[]');
  assert.equal(window.stbWindowMgr.windowInit('{}'), 0);
  assert.equal(window.stbWebWindow.windowId(), 1);
  assert.equal(window.stbWebWindow.getCurrentUrl(), 'https://portal.example/c/');
  g.SetCASType(1); g.SetCASType(2);
  assert.deepEqual(posted.filter((m) => m.t === 'stub' && m.m === 'SetCASType'), [{ t: 'stub', ns: 'gSTB', m: 'SetCASType' }]);
});

test('the catalog covers the Phase 1 API', () => {
  const { window: { gSTB } } = browser();
  const needed = ['Play', 'Stop', 'Pause', 'Continue', 'SetViewport', 'SetPIG', 'GetDeviceMacAddress', 'GetDeviceSerialNumber',
    'GetDeviceModel', 'GetDeviceImageVersion', 'SetVolume', 'GetVolume', 'SetMute', 'GetPosTime', 'SetPosTime', 'GetMediaLen'];
  for (const n of needed) assert.equal(typeof gSTB[n], 'function', n);
  assert.ok(Object.keys(gSTB).length > 200, 'documented methods: ' + Object.keys(gSTB).length);
});

test('stbStorage keeps its own keys in localStorage', () => {
  const { window: { stbStorage }, storage } = browser();
  storage.set('other', 'x');
  stbStorage.setItem('a', 1);
  stbStorage.setItem('b', 'two');
  assert.equal(stbStorage.getItem('a'), '1');
  assert.equal(stbStorage.getItem('missing'), null);
  assert.equal(stbStorage.length, 2);
  assert.equal(stbStorage.key(1), 'b');
  stbStorage.removeItem('a');
  assert.equal(stbStorage.length, 1);
  stbStorage.clear();
  assert.equal(stbStorage.length, 0);
  assert.equal(storage.get('other'), 'x');
});

test('a same-origin frame shares the top document objects', () => {
  const top = browser();
  const frame = browser({ top: top.window });
  assert.equal(frame.window.gSTB, top.window.gSTB);
  assert.equal(frame.window.stbStorage, top.window.stbStorage);
  assert.equal(typeof frame.window.stbEvent.onEvent, 'function');
});

test('runs twice without redefining', () => {
  const b = browser();
  const g = b.window.gSTB;
  vm.runInNewContext(SHIM.replace('/*__IPTVOS_CONFIG__*/null', JSON.stringify(CONFIG)), b.window);
  assert.equal(b.window.gSTB, g);
});

test('works without the WebView2 bridge (plain browser)', () => {
  const { window: { gSTB } } = browser({ withWebview: false });
  gSTB.Play('auto http://portal.example/a.ts');
  assert.equal(gSTB.GetDeviceModel(), 'MAG250');
});

test('ready is posted on DOMContentLoaded', () => {
  const b = browser();
  b.fire('DOMContentLoaded');
  assert.deepEqual(b.posted.at(-1), { t: 'ready', url: 'https://portal.example/c/', title: 'Portal' });
});

const BOX_OBJECTS = ['gSTB', 'stbStorage', 'stbEvent', 'stbWebWindow', 'stbWindowMgr', 'stbDownloadManager', 'stbUpdate', 'timeShift', 'pvrManager'];

test('a cross-origin frame in the portal gets no box API and no identity', () => {
  const top = browser();
  const ad = browser({ href: 'https://ads.example/banner.html', top: crossOriginTop('https://portal.example') });
  for (const n of BOX_OBJECTS) assert.equal(ad.window[n], undefined, n);
  assert.deepEqual(ad.posted, []);
  assert.equal(top.window.gSTB.GetDeviceMacAddress(), CONFIG.mac);
});

test('a page on another origin (a link the portal opened) gets no box API', () => {
  const page = browser({ href: 'https://elsewhere.example/' });
  for (const n of BOX_OBJECTS) assert.equal(page.window[n], undefined, n);
  page.fire('DOMContentLoaded');
  assert.deepEqual(page.posted, []);
});

test('a portal-origin frame under a page on another origin gets no box API', () => {
  const frame = browser({ top: crossOriginTop('https://elsewhere.example') });
  assert.equal(frame.window.gSTB, undefined);
});

test('origins are compared exactly: scheme, host and port', () => {
  for (const href of ['http://portal.example/c/', 'https://portal.example:8443/c/', 'https://sub.portal.example/c/', 'https://portal.example.evil.example/']) {
    assert.equal(browser({ href }).window.gSTB, undefined, href);
  }
  assert.equal(typeof browser({ href: 'https://PORTAL.example/c/' }).window.gSTB, 'object');
});

test('a document with an opaque origin (sandboxed frame, data: URL) gets no box API', () => {
  const b = browser({ config: { ...CONFIG, origins: ['null'] }, href: 'data:text/html,x', origin: 'null' });
  assert.equal(b.window.gSTB, undefined);
});

test('no trusted origins (or none in the config) means no box API anywhere', () => {
  assert.equal(browser({ config: { ...CONFIG, origins: [] } }).window.gSTB, undefined);
  const { origins, ...withoutOrigins } = CONFIG;
  assert.equal(browser({ config: withoutOrigins }).window.gSTB, undefined);
});

test('a second trusted origin (LoadURL target) gets the box API', () => {
  const b = browser({ config: { ...CONFIG, origins: ['https://portal.example', 'https://second.example'] }, href: 'https://second.example/app/' });
  assert.equal(b.window.gSTB.GetDeviceMacAddress(), CONFIG.mac);
});

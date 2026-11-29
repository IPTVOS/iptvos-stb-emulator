/* IPTV OS STB Emulator – box API for portal pages.
 *
 * Written for this project from Infomir's public JavaScript API documentation
 * (soft.infomir.com/stbapi/JS/v343) and observed portal behaviour. It contains
 * no code from Infomir firmware, Ministra or other emulators.
 *
 * The host installs this script with
 * CoreWebView2.AddScriptToExecuteOnDocumentCreated, so it runs before any
 * script of the document, in the top document and in every frame. The host
 * replaces the CONFIG placeholder at the end with the active profile (JSON),
 * including the origins that may use the box (CONFIG.origins).
 *
 * Getters answer synchronously from a state object; commands go to the host
 * with chrome.webview.postMessage; the host sends state, player events and
 * remote keys back as web messages.
 */
(function (CONFIG, window) {
  'use strict';

  if (!CONFIG || (window.gSTB && window.gSTB.__iptvos)) return;

  // Only the portal gets a box. A document on another origin (an ad or widget
  // frame, a page a link opened) and a frame whose top document is on another
  // origin get nothing, so they cannot read the MAC, serial or device ID.
  // This is decided before anything else in CONFIG is read.
  function trustedDocument() {
    var own;
    try { own = String(window.location.origin || '').toLowerCase(); } catch (e) { return false; }
    var origins = CONFIG.origins;
    if (!own || own === 'null' || !origins || typeof origins.indexOf !== 'function' || origins.indexOf(own) < 0) return false;
    if (window.top === window) return true;
    try { return String(window.top.location.origin || '').toLowerCase() === own; } catch (e) { return false; }
  }
  if (!trustedDocument()) return;

  var document = window.document;
  var webview = window.chrome && window.chrome.webview;

  // A frame on the same origin uses the objects of the top document: there
  // is one box, one player and one state.
  var topWin = null;
  try { topWin = window.top !== window && window.top.gSTB && window.top.gSTB.__iptvos ? window.top : null; } catch (e) { topWin = null; }
  if (topWin) {
    ['gSTB', 'stbStorage', 'stbWebWindow', 'stbWindowMgr', 'stbDownloadManager', 'stbUpdate', 'timeShift', 'pvrManager']
      .forEach(function (n) { window[n] = topWin[n]; });
    if (!window.stbEvent) window.stbEvent = { event: 0, onEvent: function () {} };
    return;
  }

  // ------------------------------------------------------------ host link
  function post(msg) {
    if (!webview) return;
    try { webview.postMessage(msg); } catch (e) { /* host gone */ }
  }
  function call(name, args) { post({ t: 'call', m: name, a: Array.prototype.slice.call(args || []) }); }

  var stubsReported = {};
  function reportStub(ns, name) {
    var k = ns + '.' + name;
    if (stubsReported[k]) return;
    stubsReported[k] = true;
    post({ t: 'stub', ns: ns, m: name });
  }

  // ---------------------------------------------------------------- state
  var S = {
    playing: false, paused: false, position: 0, duration: 0, stamp: 0, speed: 1,
    volume: clampInt(CONFIG.volume, 0, 100, 100), mute: 0,
    fullscreen: true, topWin: 0, videoInfo: '', audioPids: '[]', subtitlePids: '[]',
    aspect: 0, alpha: 255, loop: false
  };
  function now() { return Date.now(); }
  function clampInt(v, lo, hi, def) {
    v = parseInt(v, 10);
    if (isNaN(v)) return def;
    return Math.min(hi, Math.max(lo, v));
  }
  function position() {
    if (!S.playing) return 0;
    if (S.paused || !S.stamp) return S.position;
    var p = S.position + (now() - S.stamp) / 1000 * S.speed;
    return S.duration > 0 ? Math.min(p, S.duration) : p;
  }

  // --------------------------------------------------------------- events
  function dispatchEvent(code, info) {
    var ev = window.stbEvent;
    if (!ev) return;
    try { ev.event = code; } catch (e) { /* frozen */ }
    if (typeof ev.onEvent === 'function') {
      try { ev.onEvent(code, info || '{}'); } catch (e2) { post({ t: 'error', where: 'stbEvent.onEvent', message: String(e2 && e2.message || e2) }); }
    }
  }

  function dispatchKey(k) {
    var target = document.activeElement || document.body || document.documentElement;
    if (!target) return;
    ['keydown', 'keyup'].forEach(function (type) {
      var e;
      try {
        e = new window.KeyboardEvent(type, {
          key: k.key || '', code: k.code || '', bubbles: true, cancelable: true,
          ctrlKey: !!k.ctrl, altKey: !!k.alt, shiftKey: !!k.shift
        });
      } catch (ex) {
        e = document.createEvent('Event');
        e.initEvent(type, true, true);
        e.ctrlKey = !!k.ctrl; e.altKey = !!k.alt; e.shiftKey = !!k.shift; e.key = k.key || '';
      }
      // KeyboardEvent ignores keyCode/which in its init dictionary; portals read them.
      try {
        Object.defineProperty(e, 'keyCode', { get: function () { return k.keyCode; } });
        Object.defineProperty(e, 'which', { get: function () { return k.keyCode; } });
        Object.defineProperty(e, 'charCode', { get: function () { return 0; } });
      } catch (ex2) { /* read-only in this engine */ }
      target.dispatchEvent(e);
    });
  }

  function onHostMessage(m) {
    if (!m || typeof m !== 'object') return;
    if (m.t === 'state') {
      if ('playing' in m) S.playing = !!m.playing;
      if ('paused' in m) S.paused = !!m.paused;
      if ('position' in m) { S.position = +m.position || 0; S.stamp = now(); }
      if ('duration' in m) S.duration = +m.duration || 0;
      if ('volume' in m) S.volume = clampInt(m.volume, 0, 100, S.volume);
      if ('mute' in m) S.mute = m.mute ? 1 : 0;
      if ('videoInfo' in m) S.videoInfo = String(m.videoInfo || '');
      if ('audioPids' in m) S.audioPids = String(m.audioPids || '[]');
    } else if (m.t === 'event') {
      if (m.code === 1) { S.playing = S.loop; S.paused = false; }
      if (m.code === 5) { S.playing = false; }
      dispatchEvent(m.code, m.info);
    } else if (m.t === 'key') {
      dispatchKey(m);
    }
  }
  if (webview && webview.addEventListener) {
    webview.addEventListener('message', function (e) { onHostMessage(e.data); });
  }

  // ------------------------------------------------------------- SHA-256
  // For gSTB.GetUID(salt1, salt2), which has to answer synchronously.
  function sha256Hex(str) {
    var K = [
      0x428a2f98, 0x71374491, 0xb5c0fbcf, 0xe9b5dba5, 0x3956c25b, 0x59f111f1, 0x923f82a4, 0xab1c5ed5,
      0xd807aa98, 0x12835b01, 0x243185be, 0x550c7dc3, 0x72be5d74, 0x80deb1fe, 0x9bdc06a7, 0xc19bf174,
      0xe49b69c1, 0xefbe4786, 0x0fc19dc6, 0x240ca1cc, 0x2de92c6f, 0x4a7484aa, 0x5cb0a9dc, 0x76f988da,
      0x983e5152, 0xa831c66d, 0xb00327c8, 0xbf597fc7, 0xc6e00bf3, 0xd5a79147, 0x06ca6351, 0x14292967,
      0x27b70a85, 0x2e1b2138, 0x4d2c6dfc, 0x53380d13, 0x650a7354, 0x766a0abb, 0x81c2c92e, 0x92722c85,
      0xa2bfe8a1, 0xa81a664b, 0xc24b8b70, 0xc76c51a3, 0xd192e819, 0xd6990624, 0xf40e3585, 0x106aa070,
      0x19a4c116, 0x1e376c08, 0x2748774c, 0x34b0bcb5, 0x391c0cb3, 0x4ed8aa4a, 0x5b9cca4f, 0x682e6ff3,
      0x748f82ee, 0x78a5636f, 0x84c87814, 0x8cc70208, 0x90befffa, 0xa4506ceb, 0xbef9a3f7, 0xc67178f2
    ];
    var H = [0x6a09e667, 0xbb67ae85, 0x3c6ef372, 0xa54ff53a, 0x510e527f, 0x9b05688c, 0x1f83d9ab, 0x5be0cd19];
    var bytes = [], i, j;
    var utf8 = unescape(encodeURIComponent(str));
    for (i = 0; i < utf8.length; i++) bytes.push(utf8.charCodeAt(i));
    var bitLen = bytes.length * 8;
    bytes.push(0x80);
    while (bytes.length % 64 !== 56) bytes.push(0);
    var hi = Math.floor(bitLen / 0x100000000), lo = bitLen >>> 0;
    bytes.push((hi >>> 24) & 255, (hi >>> 16) & 255, (hi >>> 8) & 255, hi & 255, (lo >>> 24) & 255, (lo >>> 16) & 255, (lo >>> 8) & 255, lo & 255);
    function rotr(x, n) { return (x >>> n) | (x << (32 - n)); }
    var w = new Array(64);
    for (i = 0; i < bytes.length; i += 64) {
      for (j = 0; j < 16; j++) w[j] = (bytes[i + j * 4] << 24) | (bytes[i + j * 4 + 1] << 16) | (bytes[i + j * 4 + 2] << 8) | bytes[i + j * 4 + 3];
      for (j = 16; j < 64; j++) {
        var s0 = rotr(w[j - 15], 7) ^ rotr(w[j - 15], 18) ^ (w[j - 15] >>> 3);
        var s1 = rotr(w[j - 2], 17) ^ rotr(w[j - 2], 19) ^ (w[j - 2] >>> 10);
        w[j] = (w[j - 16] + s0 + w[j - 7] + s1) | 0;
      }
      var a = H[0], b = H[1], c = H[2], d = H[3], e = H[4], f = H[5], g = H[6], h = H[7];
      for (j = 0; j < 64; j++) {
        var t1 = (h + (rotr(e, 6) ^ rotr(e, 11) ^ rotr(e, 25)) + ((e & f) ^ (~e & g)) + K[j] + w[j]) | 0;
        var t2 = ((rotr(a, 2) ^ rotr(a, 13) ^ rotr(a, 22)) + ((a & b) ^ (a & c) ^ (b & c))) | 0;
        h = g; g = f; f = e; e = (d + t1) | 0; d = c; c = b; b = a; a = (t1 + t2) | 0;
      }
      H[0] = (H[0] + a) | 0; H[1] = (H[1] + b) | 0; H[2] = (H[2] + c) | 0; H[3] = (H[3] + d) | 0;
      H[4] = (H[4] + e) | 0; H[5] = (H[5] + f) | 0; H[6] = (H[6] + g) | 0; H[7] = (H[7] + h) | 0;
    }
    var out = '';
    for (i = 0; i < 8; i++) out += ('00000000' + (H[i] >>> 0).toString(16)).slice(-8);
    return out;
  }

  // ------------------------------------------------- documented API names
  // Every method of Infomir's public API for these objects, with the type it
  // returns (s string, n number, b boolean, a array, o object, v nothing).
  // Methods without an implementation below return a neutral value of that
  // type, so a portal never fails on a missing method.
  var CATALOG = {
    gSTB: [
      'ClearStatistics:v CloseWebWindow:v Continue:v Debug:v DeinitPlayer:v DeleteAllCookies:v',
      'EnableJavaScriptInterrupt:v EnableMulticastProxy:v EnableSetCookieFrom:v',
      'EnableSpatialNavigation:v EnableAppButton:v EnableServiceButton:v EnableVKButton:v',
      'EnableTvButton:v ExecAction:v ExtProtocolCommand:s ForceHDMItoDVI:v Get3DConversionMode:n',
      'GetAlphaLevel:n GetAspect:n GetAudioPID:n GetAudioPIDs:s GetAudioPIDsEx:s GetBrightness:n',
      'GetBufferLoad:n GetContrast:n GetDeviceActiveBank:s GetDefaultUpdateUrl:s GetDeviceImageDesc:s',
      'GetDeviceImageVersion:s GetDeviceImageVersionCurrent:s GetDeviceMacAddress:s GetDeviceModel:s',
      'GetDeviceModelExt:s GetDeviceSerialNumber:s GetDeviceVendor:s GetDeviceVersionHardware:s',
      'GetEnv:s GetExtProtocolList:s GetHDMIConnectionState:n GetHLSInfo:s GetLanLinkStatus:b',
      'GetMediaLen:n GetMediaLenEx:n GetMetadataInfo:s GetMicVolume:n GetMute:n GetNetworkGateways:s',
      'GetNetworkNameServers:s GetNetworkWifiMac:s GetPIG:b GetPosPercent:n GetPosPercentEx:n',
      'GetPosTime:n GetPosTimeEx:n GetPppoeIp:s GetPppoeLinkStatus:b GetSaturation:n GetSmbGroups:s',
      'GetSmbServers:s GetSmbShares:s GetSpeed:n GetStandByStatus:b GetStatistics:s GetStorageInfo:s',
      'GetSubtitlePID:n GetSubtitlePIDs:s GetSystemPaths:s GetTeletextPID:n GetTeletextPIDs:s',
      'GetTransparentColor:n GetVideoInfo:s GetVolume:n GetWepKey128ByPassPhrase:s',
      'GetWepKey64ByPassPhrase:s GetWifiGroups:s GetWifiLinkStatus:b GetWifiLinkStatusEx:s',
      'GetWinAlphaLevel:n HideVirtualKeyboard:v IgnoreUpdates:v InitPlayer:v IsFileExist:b',
      'IsFolderExist:b IsFileUTF8Encoded:b IsInternalPortalActive:b IsPlaying:b',
      'IsVirtualKeyboardActive:b IsVirtualKeyboardActiveEx:b ListDir:s LoadCASIniFile:v',
      'LoadExternalSubtitles:v LoadURL:v LoadUserData:s Pause:v Play:v PlaySolution:v RDir:s ReadCFG:s',
      'ResetUserFs:v Rotate:v SaveUserData:v SendEventToPortal:v ServiceControl:s Set3DConversionMode:v',
      'SetAdditionalCasParam:v SetAlphaLevel:v SetAspect:v SetAudioLangs:v SetAudioOperationalMode:v',
      'SetAudioPID:v SetAutoFrameRate:v SetBrightness:v SetBufferSize:v SetCASDescrambling:v',
      'SetCASParam:v SetCASType:v SetupWebCAS:n SetWebCASLogging:v SetCheckSSLCertificate:v',
      'SetChromaKey:v SetComponentMode:v SetContrast:v SetCustomHeader:v SetDefaultFlicker:v SetDRC:v',
      'SetEnv:b SetFlicker:v SetHDMIAudioOut:v SetInternalPortalActive:v SetListFilesExt:v SetLoop:v',
      'SetMicVolume:v SetMode:v SetMulticastProxyURL:v SetMute:v SetNativeStringMode:v SetDisplayMode:b',
      'SetObjectCacheCapacities:v SetPCRModeEnabled:v SetPIG:v SetPixmapCacheSize:v SetPosPercent:v',
      'SetPosPercentEx:v SetPosTime:v SetPosTimeEx:v SetSaturation:v SetScreenSaverTime:v',
      'SetScreenSaverInitAttr:v SetSettingsInitAttr:v SetAutoPowerDownInitAttr:v SetAutoPowerDownTime:v',
      'SetSpeed:v SetStereoMode:v SetSubtitleLangs:v SetSubtitlePID:v SetSubtitles:v',
      'SetSubtitlesColor:v SetSubtitlesEncoding:v SetSubtitlesFont:v SetSubtitlesOffs:v',
      'SetSubtitlesSize:v SetSyncCorrection:v SetSyncOffsetCorrection:v SetSyslogLevel:v SetTeletext:v',
      'SetTeletextPID:v SetTopWin:v GetTopWin:n SetTransparentColor:v SetupRTSP:v SetupSPdif:v',
      'SetUserFlickerControl:v SetVideoControl:v SetVideoState:v SetViewport:v SetViewportEx:v',
      'SetVolume:v SetWebMode:v SetWebProxy:v ResetWebProxy:v SetWinAlphaLevel:v SetWinMode:v',
      'ShowSubtitle:v ShowVideoImmediately:v ShowVirtualKeyboard:v StandBy:v StartLocalCfg:v Step:v',
      'Stop:v Version:s WriteCFG:v WritePrefs:v GetInputLang:s SetInputLang:v SetUiLang:v',
      'SetLedIndicatorMode:v SetLedIndicatorLevels:v GetLedIndicatorState:s SetTeletextViewport:v',
      'TeletextCommand:v TeletextShow:v TeletextTransparency:v GetForceTtxSubCharset:o',
      'ForceTtxSubCharset:o GetDefaultTtxSubCharset:o DefaultTtxSubCharset:o GetDefaultTtxCharset:o',
      'DefaultTtxCharset:o GetForceTtxCharset:o ForceTtxCharset:o SetWakeUpSources:b GetWakeUpSources:a',
      'SaveFile:b SetNetRcStatus:v ConfigNetRc:b GetUID:s GetPlayerOption:s SetPlayerOption:n',
      'ResetPlayerOptions:n'
    ].join(' '),
    stbWebWindow: [
      'windowId:n messageSend:v messageBroadcast:v close:v SendVirtualKeypress:v SetFullScreenMode:v',
      'SetZoomFactor:v getCurrentUrl:s NavigateBack:v NavigateForward:v ReloadDocument:v StopLoading:v',
      'FocusTopWindow:v FocusMiddleWindow:v'
    ].join(' '),
    stbWindowMgr: [
      'hideWindow:v IsScreenSaverWindowExist:b openWebCfgPortal:v SetFocusedInputText:v',
      'setVirtualMouseMode:v windowInit:n windowAttr:b windowInfo:s windowShow:b windowHide:b',
      'windowClose:b windowLoad:b windowActive:n windowList:s setBookmarkImplUrl:v',
      'openDownloadManager:v GetFocusedInputInfo:s addBrowserBookmark:v closeWebWindow:v closeWindow:b',
      'getCurrWebUrl:s getCurrentTitle:s InitWebWindow:v setWebFaceInitAttr:v initWebWindow:v',
      'IsWebVkWindowExist:b IsWebWindowExist:b LoadUrl:v openMediaPlayer:v openWebFavorites:v',
      'openWebFace:n raiseWebWindow:v raiseWebFaceWindow:v resizeWebWindow:v SetVirtualKeyboardCoord:v',
      'showBrowserBookmarks:v showPortalWindow:v VkSetFocus:v setVirtualKeyboardInitAttr:v',
      'getVirtualKeyboardImplUrl:s'
    ].join(' '),
    stbDownloadManager: [
      'AddJob:b AddMeasureJob:b AdjustJobPriority:v AdjustJobPriorityV2:v DeleteJob:b GetMeasureInfo:a',
      'GetQueueInfo:a InvalidateCatalog:v PlayDownloadedMedia:v RestoreJobs:v StartJob:b StopJob:b'
    ].join(' '),
    stbUpdate: [
      'GetFlashBankCount:n getActiveBank:n getImageDateStr:s getImageDescStr:s getImageVersionStr:s',
      'getPercents:n getStatus:n getStatusStr:s startAutoUpdate:v setAutoUpdateInitAttr:v startCheck:v',
      'startUpdate:v'
    ].join(' '),
    timeShift: [
      'SetTimeShiftFolder:v SetMaxDuration:v EnterTimeShift:v ExitTimeShift:v ExitTimeShiftAndSave:v',
      'ExitTimeShiftAndSaveDuration:v SetSlidingMode:v'
    ].join(' '),
    pvrManager: [
      'ChangeEndTime:n CreateTask:s GetAllTasks:a GetTasksByIDs:a GetTaskByID:o RemoveTask:v',
      'SetMaxRecordingCnt:v'
    ].join(' ')
  };

  function neutral(type, name) {
    switch (type) {
      case 's': return /PIDs(Ex)?$|List$/.test(name) ? '[]' : '';
      case 'n': return 0;
      case 'b': return false;
      case 'a': return [];
      case 'o': return {};
      default: return undefined;
    }
  }
  function withStubs(ns, obj) {
    CATALOG[ns].split(' ').forEach(function (entry) {
      var p = entry.split(':'), name = p[0], type = p[1];
      if (typeof obj[name] === 'function') return;
      obj[name] = function () { reportStub(ns, name); return neutral(type, name); };
    });
    return obj;
  }

  // ----------------------------------------------------------------- gSTB
  var env = {
    timezone_conf: CONFIG.timezone || '',
    tvsystem: CONFIG.tvsystem || '',
    graphicres: CONFIG.graphicres || '',
    language: CONFIG.lang || 'en',
    lang_audiotracks: '',
    lang_subtitles: '',
    wifi_off: 1
  };
  function envValue(n) { return Object.prototype.hasOwnProperty.call(env, n) ? env[n] : ''; }

  function viewport(w, h, x, y) {
    S.fullscreen = false;
    call('SetViewport', [w | 0, h | 0, x | 0, y | 0]);
  }

  var gSTB = {
    __iptvos: true,

    // player
    InitPlayer: function () { call('InitPlayer'); },
    DeinitPlayer: function () { S.playing = false; call('Stop'); },
    Play: function (playStr, proxyParams) {
      S.playing = true; S.paused = false; S.position = 0; S.duration = 0; S.stamp = 0; S.videoInfo = '';
      call('Play', [String(playStr == null ? '' : playStr), proxyParams == null ? '' : String(proxyParams)]);
    },
    PlaySolution: function (solution, url) { gSTB.Play(String(solution || 'auto') + ' ' + String(url || '')); },
    Stop: function () { S.playing = false; S.paused = false; S.position = 0; S.duration = 0; call('Stop'); },
    Pause: function () { if (S.playing) { S.position = position(); S.stamp = now(); S.paused = true; } call('Pause'); },
    Continue: function () { if (S.playing) { S.stamp = now(); S.paused = false; } call('Continue'); },
    IsPlaying: function () { return S.playing && !S.paused; },
    SetLoop: function (loop) { S.loop = !!+loop; call('SetLoop', [S.loop ? 1 : 0]); },
    SetSpeed: function (speed) { call('SetSpeed', [+speed || 1]); },
    GetSpeed: function () { return 1; },

    // position
    GetPosTime: function () { return Math.floor(position()); },
    GetPosTimeEx: function () { return Math.floor(position() * 1000); },
    GetMediaLen: function () { return Math.floor(S.duration); },
    GetMediaLenEx: function () { return Math.floor(S.duration * 1000); },
    GetPosPercent: function () { return S.duration > 0 ? Math.floor(position() / S.duration * 100) : 0; },
    GetPosPercentEx: function () { return S.duration > 0 ? Math.floor(position() / S.duration * 10000) : 0; },
    SetPosTime: function (t) {
      t = Math.max(0, +t || 0);
      S.position = t; S.stamp = now();
      call('SetPosTime', [t]);
    },
    SetPosTimeEx: function (ms) { gSTB.SetPosTime((+ms || 0) / 1000); },
    SetPosPercent: function (p) { if (S.duration > 0) gSTB.SetPosTime(S.duration * Math.max(0, Math.min(100, +p || 0)) / 100); },
    SetPosPercentEx: function (p) { if (S.duration > 0) gSTB.SetPosTime(S.duration * Math.max(0, Math.min(10000, +p || 0)) / 10000); },

    // video window
    SetViewport: function (sizeX, sizeY, offsetX, offsetY) { viewport(sizeX, sizeY, offsetX, offsetY); },
    SetViewportEx: function (xSize, ySize, xPos, yPos) { viewport(xSize, ySize, xPos, yPos); },
    SetPIG: function (state, scale, offsetX, offsetY) {
      state = parseInt(state, 10);
      S.fullscreen = state === 1;
      call('SetPIG', [state | 0, +scale || 0, offsetX | 0, offsetY | 0]);
    },
    GetPIG: function () { return S.fullscreen; },
    SetTopWin: function (n) { S.topWin = n | 0; },
    GetTopWin: function () { return S.topWin; },
    SetAspect: function (a) { S.aspect = a | 0; call('SetAspect', [S.aspect]); },
    GetAspect: function () { return S.aspect; },
    SetAlphaLevel: function (a) { S.alpha = a | 0; },
    GetAlphaLevel: function () { return S.alpha; },
    GetVideoInfo: function () { return S.videoInfo; },

    // sound
    SetVolume: function (v) { S.volume = clampInt(v, 0, 100, S.volume); call('SetVolume', [S.volume]); },
    GetVolume: function () { return S.volume; },
    SetMute: function (m) { S.mute = +m ? 1 : 0; call('SetMute', [S.mute]); },
    GetMute: function () { return S.mute; },
    GetAudioPIDs: function () { return S.audioPids; },
    GetAudioPIDsEx: function () { return S.audioPids; },

    // device
    GetDeviceMacAddress: function () { return CONFIG.mac; },
    GetDeviceSerialNumber: function () { return CONFIG.serial; },
    GetDeviceModel: function () { return CONFIG.model; },
    GetDeviceModelExt: function () { return CONFIG.modelExt; },
    GetDeviceImageVersion: function () { return CONFIG.imageVersion; },
    GetDeviceImageVersionCurrent: function () { return CONFIG.imageVersionCurrent; },
    GetDeviceImageDesc: function () { return CONFIG.imageDesc; },
    GetDeviceVendor: function () { return CONFIG.vendor; },
    GetDeviceVersionHardware: function () { return CONFIG.hardwareVersion; },
    GetUID: function (salt1, salt2) {
      if (salt1 === undefined && salt2 === undefined) return CONFIG.uid;
      return sha256Hex(CONFIG.uid + ':' + String(salt1 == null ? '' : salt1) + ':' + String(salt2 == null ? '' : salt2));
    },
    Version: function () { return CONFIG.apiVersion; },
    GetLanLinkStatus: function () { return true; },
    GetWifiLinkStatus: function () { return false; },
    GetStandByStatus: function () { return false; },
    GetHDMIConnectionState: function () { return 1; },
    GetInputLang: function () { return CONFIG.lang; },
    GetEnv: function (json) {
      var names = [];
      try { names = JSON.parse(json).varList || []; } catch (e) { names = []; }
      var result = {};
      for (var i = 0; i < names.length; i++) result[names[i]] = envValue(names[i]);
      return JSON.stringify({ result: result, errMsg: '', errCode: 0 });
    },
    SetEnv: function (json) {
      try {
        var o = JSON.parse(json);
        for (var k in o) if (Object.prototype.hasOwnProperty.call(o, k)) env[k] = String(o[k]);
        return true;
      } catch (e) { return false; }
    },
    RDir: function (value) {
      var v = String(value == null ? '' : value).replace(/^\s+|\s+$/g, '');
      switch (v) {
        case 'SerialNumber': return CONFIG.serial;
        case 'MACAddress': return CONFIG.mac;
        case 'HardwareVersion': return CONFIG.hardwareVersion;
        case 'Vendor': return CONFIG.vendor;
        case 'Model': return CONFIG.model;
        case 'ImageVersion': return CONFIG.imageVersion;
        case 'ImageDescription': return CONFIG.imageDesc;
        case 'ImageDate': return '';
        case 'IPAddress': return '';
        default:
          if (v.indexOf('getenv ') === 0) return String(envValue(v.slice(7)));
          reportStub('gSTB', 'RDir(' + v.split(' ')[0] + ')');
          return '';
      }
    },

    // misc the host cares about
    LoadURL: function (url) { call('LoadURL', [String(url || '')]); },
    ExecAction: function (action) { call('ExecAction', [String(action || '')]); },
    Debug: function (text) { post({ t: 'log', text: String(text) }); },
    StandBy: function (mode) { call('StandBy', [!!mode]); }
  };
  withStubs('gSTB', gSTB);

  // ------------------------------------------------------------ stbStorage
  var STORE = 'iptvos.stbStorage.';
  function ls() { try { return window.localStorage; } catch (e) { return null; } }
  function storeKeys() {
    var s = ls(), out = [];
    if (!s) return out;
    for (var i = 0; i < s.length; i++) { var k = s.key(i); if (k && k.indexOf(STORE) === 0) out.push(k.slice(STORE.length)); }
    return out;
  }
  var stbStorage = {
    getItem: function (k) { var s = ls(); var v = s ? s.getItem(STORE + k) : null; return v === null ? null : v; },
    setItem: function (k, v) { var s = ls(); if (s) s.setItem(STORE + k, String(v)); },
    removeItem: function (k) { var s = ls(); if (s) s.removeItem(STORE + k); },
    clear: function () { var s = ls(); if (!s) return; storeKeys().forEach(function (k) { s.removeItem(STORE + k); }); },
    key: function (i) { var k = storeKeys()[i | 0]; return k === undefined ? null : k; }
  };
  Object.defineProperty(stbStorage, 'length', { get: function () { return storeKeys().length; } });

  // ---------------------------------------------------------- other objects
  var stbWebWindow = withStubs('stbWebWindow', {
    windowId: function () { return 1; },
    getCurrentUrl: function () { return String(window.location.href); },
    ReloadDocument: function () { window.location.reload(); },
    NavigateBack: function () { window.history.back(); },
    NavigateForward: function () { window.history.forward(); }
  });

  window.gSTB = gSTB;
  window.stbStorage = stbStorage;
  window.stbWebWindow = stbWebWindow;
  window.stbWindowMgr = withStubs('stbWindowMgr', {});
  window.stbDownloadManager = withStubs('stbDownloadManager', {});
  window.stbUpdate = withStubs('stbUpdate', {
    getImageVersionStr: function () { return CONFIG.imageVersionCurrent; },
    getImageDescStr: function () { return CONFIG.imageDesc; }
  });
  window.timeShift = withStubs('timeShift', {});
  window.pvrManager = withStubs('pvrManager', {});
  // Portals usually replace stbEvent with their own object; events are
  // always delivered to whatever window.stbEvent is at that moment.
  window.stbEvent = {
    event: 0,
    onEvent: function () {},
    onMessage: function () {},
    onBroadcastMessage: function () {},
    onWebBrowserProgress: function () {},
    onWindowActivated: function () {},
    onMediaAvailable: function () {},
    onScreenSaverActivation: function () {},
    onNetworkStateChange: function () {},
    onLanguageChange: function () {},
    onStandBy: function () {}
  };

  if (document && document.addEventListener) {
    document.addEventListener('DOMContentLoaded', function () {
      post({ t: 'ready', url: String(window.location.href), title: String(document.title || '') });
    });
  }
})(/*__IPTVOS_CONFIG__*/null, window);

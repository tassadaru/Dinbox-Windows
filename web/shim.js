// Dinbox for Windows: the Android box's side of the Dinbox portal, inside Edge WebView2.
//
// The Dinbox portal (Microimpuls Smarty) runs as a web page. On the Android box the app gives that page an
// object named AndroidApp (CallSub plus a few direct methods) and plays the video on a layer under the
// transparent page. This script gives the page the same AndroidApp and draws the video under the page itself:
//   - with the browser's own player (hls.js for HLS, mpegts.js for MPEG-TS, <video> for the rest), or
//   - with VLC in Dinbox.exe, whose frames arrive through shared memory and are drawn on a <canvas>,
//     for streams the browser can't play (MPEG-2, AC-3, UDP...) or when the user chooses VLC.
// Replies and events go back to the page the way the Android app sends them: onAppCallback(id,'value'),
// onVideoStart(n), onVideoBufferingBegin(), onAppKeyEvent(code), and so on.
// The browser keeps its own identity (user agent): the portal is told it runs on the Android box by setting
// Device.deviceKind, the value its own Device.getDeviceKind() returns first. Dinbox.exe doesn't run this
// script at all on a server's check or error page (HTTP 4xx/5xx, such as "Verify you are human").
(function () {
  'use strict';
  if (window.__dinbox) return;
  var wv = window.chrome && window.chrome.webview;
  if (!wv || window.top !== window) return;

  var D = window.__dinbox = { version: 1 };
  var libs = window.__dinboxLibs || {};   // hls.js and mpegts.js, injected just before this script
  var Hls = libs.Hls || null, mpegts = libs.mpegts || null;
  try { delete window.__dinboxLibs; } catch (e) { }
  var prefs = { player: 'auto', volume: 100, fullscreen: false, debug: false };
  var ASPECTS = ['RESIZE_MODE_FIT', 'RESIZE_MODE_ZOOM', 'RESIZE_MODE_FILL', 'RESIZE_MODE_16_9', 'RESIZE_MODE_FIXED_4_3'];

  function post(o) { try { wv.postMessage(o); } catch (e) { } }
  function log(m) { post({ t: 'log', m: String(m) }); }
  D.log = log;

  // The portal's engine starts with `var Device = {...}` and asks Device.getDeviceKind(), which answers
  // Device.deviceKind when it is set and reads the user agent otherwise. Set it as Device appears.
  function markDevice(v) {
    if (v && typeof v === 'object' && !v.deviceKind) { v.deviceKind = 'android_stb'; log('portal device: android_stb'); }
  }
  if (Object.getOwnPropertyDescriptor(window, 'Device')) markDevice(window.Device);
  else {
    try {
      Object.defineProperty(window, 'Device', {
        configurable: true, enumerable: true,
        get: function () { return undefined; },
        set: function (v) {
          markDevice(v);
          Object.defineProperty(window, 'Device', { value: v, writable: true, configurable: true, enumerable: true });
        }
      });
    } catch (e) { log('Device hook failed: ' + e); }
  }
  window.addEventListener('load', function () {
    setTimeout(function () { var d = window.Device; if (d && d.deviceKind) log('portal device kind: ' + d.deviceKind); }, 3000);
  });

  // Calls a function of the page the way the Android app does with loadUrl("javascript:name(args)").
  function fire(name, args) {
    var target = window, parts = name.split('.'), f;
    for (var i = 0; i < parts.length - 1 && target; i++) target = target[parts[i]];
    f = target && target[parts[parts.length - 1]];
    if (typeof f !== 'function') return false;
    try { f.apply(target, args || []); } catch (e) { log(name + ' threw: ' + (e && e.stack || e)); }
    return true;
  }
  D.fire = fire;

  function later(fn) { setTimeout(fn, 0); }

  // The Android app writes the callback id straight into the script: onAppCallback(<id>,'<value>').
  function callbackId(id) {
    if (id == null) return id;
    if (/^-?\d+(\.\d+)?$/.test(String(id))) return Number(id);
    try { return (0, eval)(String(id)); } catch (e) { return id; }
  }
  function reply(id, value) {
    later(function () { fire('onAppCallback', [callbackId(id), value == null ? '' : String(value)]); });
  }

  // ------------------------------------------------------------------ screen and video layer

  // The size the portal is told (Screen in DeviceInfo): the page in physical pixels, as on Android.
  var screenW = 0, screenH = 0;
  function measureScreen() {
    var dpr = window.devicePixelRatio || 1;
    var w = window.innerWidth || (screen && screen.width) || 1280, h = window.innerHeight || (screen && screen.height) || 720;
    screenW = Math.round(w * dpr); screenH = Math.round(h * dpr);
  }

  var box, inner, video, canvas, smoothEl, ctx, layerStyle = { x: 0, y: 0, w: 1, h: 1, top: false };
  // Only real changes: every style write makes the browser recompute the page's styles.
  function css(el, props) {
    for (var k in props) {
      if (el.style.getPropertyValue(k) !== String(props[k]) || el.style.getPropertyPriority(k) !== 'important') el.style.setProperty(k, props[k], 'important');
    }
  }

  function ensureLayer() {
    if (box && box.isConnected) return true;
    var root = document.documentElement;
    if (!root) return false;
    if (!box) {
      box = document.createElement('div');
      box.id = 'dinbox-video-layer';
      inner = document.createElement('div');
      video = document.createElement('video');
      canvas = document.createElement('canvas');
      smoothEl = document.createElement('canvas');
      css(box, { position: 'fixed', margin: '0', padding: '0', border: '0', overflow: 'hidden', background: '#000', 'pointer-events': 'none', display: 'none', 'box-sizing': 'border-box', transform: 'none', opacity: '1' });
      css(inner, { position: 'absolute', margin: '0', padding: '0', border: '0', overflow: 'hidden' });
      [video, smoothEl, canvas].forEach(function (el) {
        css(el, { position: 'absolute', left: '0', top: '0', width: '100%', height: '100%', margin: '0', padding: '0', border: '0', background: 'transparent', 'object-fit': 'contain', display: 'none', 'max-width': 'none', 'max-height': 'none', transform: 'none', opacity: '1', visibility: 'visible' });
      });
      video.setAttribute('playsinline', '');
      video.autoplay = true;
      video.controls = false;
      inner.appendChild(video);
      inner.appendChild(canvas);
      inner.appendChild(smoothEl);   // over the video while smooth motion draws it (never shown with VLC's canvas)
      box.appendChild(inner);
      ctx = canvas.getContext('2d', { alpha: false, desynchronized: true });
      hookVideo();
    }
    root.appendChild(box);
    applyLayer();
    return true;
  }

  function applyLayer() {
    if (!box) return;
    css(box, {
      left: (layerStyle.x * 100) + '%', top: (layerStyle.y * 100) + '%',
      width: (layerStyle.w * 100) + '%', height: (layerStyle.h * 100) + '%',
      'z-index': layerStyle.top ? '2147483647' : '-2147483647'
    });
    applyAspect();
  }

  function showLayer(on) {
    if (!ensureLayer()) return;
    css(box, { display: on ? 'block' : 'none' });
    if (on) applyAspect();
  }

  function setBounds(a) {
    var x = parseFloat(a[0]), y = parseFloat(a[1]), w = parseFloat(a[2]), h = parseFloat(a[3]);
    if (!(isFinite(x) && isFinite(y) && isFinite(w) && isFinite(h))) return;
    if (!screenW) measureScreen();
    if (x < 0 && y < 0) { layerStyle.x = 0; layerStyle.y = 0; layerStyle.w = 1; layerStyle.h = 1; }   // as Android: full screen
    else if (x < 0 || y < 0 || w < 0 || h < 0) return;
    else {
      layerStyle.x = Math.round(x) / screenW; layerStyle.y = Math.round(y) / screenH;
      layerStyle.w = Math.round(w) / screenW; layerStyle.h = Math.round(h) / screenH;
    }
    applyLayer();
  }
  function fullBounds() { layerStyle.x = 0; layerStyle.y = 0; layerStyle.w = 1; layerStyle.h = 1; applyLayer(); }

  // Aspect modes are fix12's (Dinbox Reborn): FIT is the default.
  var aspect = 'RESIZE_MODE_FIT';
  function setAspect(m) {
    m = String(m || '');
    if (m === 'RESIZE_MODE_FIXED_WIDTH' || m === 'RESIZE_MODE_FIXED_HEIGHT') m = 'RESIZE_MODE_FIT';
    if (m === 'RESIZE_MODE_4_3') m = 'RESIZE_MODE_FIXED_4_3';
    if (ASPECTS.indexOf(m) < 0) return;
    aspect = m;
    applyAspect();
  }
  function applyAspect() {
    if (!box) return;
    var bw = box.clientWidth, bh = box.clientHeight, r = aspect === 'RESIZE_MODE_16_9' ? 16 / 9 : aspect === 'RESIZE_MODE_FIXED_4_3' ? 4 / 3 : 0;
    var fit = aspect === 'RESIZE_MODE_ZOOM' ? 'cover' : aspect === 'RESIZE_MODE_FILL' || r ? 'fill' : 'contain';
    if (r && bw && bh) {
      var w = bw, h = bw / r;
      if (h > bh) { h = bh; w = bh * r; }
      css(inner, { left: Math.round((bw - w) / 2) + 'px', top: Math.round((bh - h) / 2) + 'px', width: Math.round(w) + 'px', height: Math.round(h) + 'px' });
    } else {
      css(inner, { left: '0', top: '0', width: '100%', height: '100%' });
    }
    css(video, { 'object-fit': fit });
    css(smoothEl, { 'object-fit': fit });
    // VLC's canvas: placed by the video's real shape (non-square pixels, decoder padding), not its pixel size.
    var iw = inner.clientWidth || bw, ih = inner.clientHeight || bh, dar = canvasShape();
    if (!dar || fit === 'fill') css(canvas, { left: '0', top: '0', width: '100%', height: '100%', 'object-fit': 'fill' });
    else {
      var cw = iw, ch = iw / dar;
      if (fit === 'contain' ? ch > ih : ch < ih) { ch = ih; cw = ih * dar; }
      css(canvas, { left: Math.round((iw - cw) / 2) + 'px', top: Math.round((ih - ch) / 2) + 'px', width: Math.round(cw) + 'px', height: Math.round(ch) + 'px', 'object-fit': 'fill' });
    }
  }
  // The portal's saved picture shape (Device.settingsArray, read from SettingsGet("settings")).
  function portalAspectSetting() {
    try {
      var st = window.Device && window.Device.settingsArray;
      if (!st || typeof st !== 'object' || !('aspectRatioMode' in st)) return null;
      var per = st.aspectRatioModePerChannel;
      return { global: String(st.aspectRatioMode || ''), perChannel: !!(per && typeof per === 'object' && Object.keys(per).length) };
    } catch (e) { return null; }
  }
  var vlcShape = 0;
  function canvasShape() {
    if (vlcShape) return vlcShape;
    if (!canvas || !canvas.width || !canvas.height) return 0;
    var d = canvas.width / canvas.height;
    return Math.abs(d / (16 / 9) - 1) < 0.03 ? 16 / 9 : d;   // until VLC knows: 1280x736 is 16:9 with padding
  }
  // The page's own size (its viewport meta: width=1280, height=720 for the portal) and how wide it sees itself:
  // Dinbox.exe scales the page to the window from these, as the Android box scales it to the TV.
  var viewportTimer = 0;
  function reportViewport() {
    var m = document.querySelector('meta[name="viewport" i]'), c = m ? m.getAttribute('content') || '' : '';
    var w = /(?:^|[,;\s])width\s*=\s*(\d+)/i.exec(c), h = /(?:^|[,;\s])height\s*=\s*(\d+)/i.exec(c);
    if (w) post({ t: 'viewport', w: +w[1], h: h ? +h[1] : 0, iw: window.innerWidth, ih: window.innerHeight });
  }
  document.addEventListener('DOMContentLoaded', reportViewport);
  window.addEventListener('resize', function () {
    applyAspect();
    clearTimeout(viewportTimer);
    viewportTimer = setTimeout(reportViewport, 500);
  });

  // ------------------------------------------------------------------ player

  var gen = 0, cur = null, errorRun = 0, lastStop = false;
  var remembered = {};   // streams that needed VLC this session

  function keyOf(url) { return String(url).split('?')[0]; }

  // hls.js and mpegts.js read the stream through Dinbox.exe's relay, which adds the headers browsers need
  // to play video from another site (the provider's servers don't send them). <video> doesn't need them.
  function relay(url) {
    if (!prefs.relay || !/^https?:\/\//i.test(url)) return url;
    var b = btoa(unescape(encodeURIComponent(url))).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
    var name = (url.split('#')[0].split('?')[0].split('/').pop() || '').replace(/[^A-Za-z0-9._-]/g, '').slice(-40);
    return prefs.relay + b + '/' + (name || 'stream');
  }

  function enginesFor(url) {
    var u = String(url).toLowerCase(), path = u.split('#')[0].split('?')[0];
    var hlsOk = !!(Hls && Hls.isSupported()), tsOk = !!(mpegts && mpegts.isSupported && mpegts.isSupported());
    if (/\.m3u8?$/.test(path) || u.indexOf('m3u8') >= 0) return hlsOk ? ['hls'] : ['native'];
    if (/\.(ts|mts|m2ts|mpegts|mpg|mpeg)$/.test(path) || /\/(mpegts|udp|rtp)\b/.test(path)) return tsOk ? ['mpegts'] : [];
    if (/\.flv$/.test(path)) return tsOk ? ['flv'] : [];
    if (/\.(mp4|m4v|webm|mov|mp3|aac|m4a|ogg|oga|opus|wav)$/.test(path)) return ['native'];
    var list = [];
    if (hlsOk) list.push('hls');
    if (tsOk) list.push('mpegts');
    list.push('native');
    return list;
  }

  function load(url) {
    clearTimeout(pictureTimer);   // a picture kept by a stop just before (the portal stops, then loads the next channel)
    if (cur && cur.started && cur.engine && cur.engine !== 'vlc') keepPicture('channel change');
    stopAll(false, true);
    url = url == null ? '' : String(url);
    if (!url) return;
    newStream();
    lastPositionMs = 0;
    var my = { gen: ++gen, url: url, engine: null, list: [], started: false, buffering: true, recovered: false, timer: 0, dur: 0, pos: 0, posAt: 0, paused: false, tried: [] };
    cur = my;
    ensureLayer();
    showLayer(true);
    fire('onVideoBufferingBegin');
    var scheme = (url.match(/^([a-z][a-z0-9+.-]*):/i) || [])[1];
    scheme = scheme ? scheme.toLowerCase() : '';
    var webOk = (scheme === 'http' || scheme === 'https') && prefs.player !== 'vlc' && !(prefs.player === 'auto' && remembered[keyOf(url)]);
    if (webOk) {
      my.list = enginesFor(url);
      if (my.list.length) { nextWeb(); return; }
    }
    if (prefs.player === 'web') { failed('This stream needs VLC (player set to web only)'); return; }
    startVlc(remembered[keyOf(url)] ? 'remembered' : prefs.player === 'vlc' ? 'VLC chosen' : 'not a web stream');
  }

  function armWatchdog(ms, what) {
    clearTimeout(cur.timer);
    var my = cur;
    my.timer = setTimeout(function () { if (cur === my && !my.started) webFail(what + ': no picture after ' + (ms / 1000) + ' s'); }, ms);
  }

  function nextWeb() {
    var my = cur;
    var engine = my.list.shift();
    if (!engine) { webExhausted(); return; }
    my.engine = engine; my.recovered = false; my.tried.push(engine);
    log('play ' + engine + ': ' + safeUrl(my.url));
    try {
      if (engine === 'hls') startHls(my);
      else if (engine === 'mpegts' || engine === 'flv') startMpegts(my, engine);
      else startNative(my);
    } catch (e) { webFail(engine + ' failed to start: ' + e); return; }
    armWatchdog(engine === 'native' ? 12000 : 15000, engine);
  }

  function webFail(reason) {
    var my = cur;
    if (!my || my.engine === 'vlc') return;
    if (rcStreamFailed(my, reason)) return;   // a stream that was playing: reconnect (see "a stream that stops")
    log('web player: ' + reason);
    destroyWeb(my);
    if (my.started) {   // was playing: try the same engine once more, then VLC
      my.started = false;
      if (!my.restarted) { my.restarted = true; my.list.unshift(my.engine); }
    }
    if (my.list.length) { nextWeb(); return; }
    webExhausted(reason);
  }

  function webExhausted(reason) {
    if (prefs.player === 'web') { failed(reason || 'The web player could not play this stream'); return; }
    remembered[keyOf(cur.url)] = true;
    startVlc(reason || 'web player could not play it');
  }

  // --- the connection's speed and the video quality
  // Every piece of video that comes in is a little speed test (bytes over time, through the relay's parallel
  // connections). The result is kept between channels and starts. A channel with several qualities then starts
  // at the best one the measured speed carries (hls.js would start at a low one and climb), and keeps adapting;
  // or, with F12 > "Always the highest video quality", at the highest one, and stays there.
  var speed = { bps: 0, logged: false };
  try { speed.bps = +localStorage.getItem('dinbox.speed') || 0; } catch (e) { }
  function measured(bytes, ms) {
    if (bytes < 150000 || ms <= 0) return;
    measuredBps(bytes * 8 * 1000 / ms);
  }
  function measuredBps(bps) {
    speed.bps = speed.bps ? speed.bps * 0.7 + bps * 0.3 : bps;
    try { localStorage.setItem('dinbox.speed', String(Math.round(speed.bps))); } catch (e) { }
    post({ t: 'speed', bps: Math.round(speed.bps) });
    if (!speed.logged) { speed.logged = true; log('download speed: ' + mbit(speed.bps) + ' (measured while playing)'); }
  }
  function mbit(bps) { return (bps / 1e6).toFixed(bps < 1e7 ? 1 : 0) + ' Mbit/s'; }
  function levelName(l) { return (l.height ? l.height + 'p' : '?') + ' ' + mbit(l.bitrate || 0); }
  D.testPrefs = function (o) { for (var k in o) prefs[k] = o[k]; };
  D.speedBps = function (v) { if (v !== undefined) { speed.bps = v; try { localStorage.setItem('dinbox.speed', String(v)); } catch (e) { } } return speed.bps; };

  // --- browser engines
  function startHls(my) {
    // A bigger cushion against a slow route (a VPN): up to 60 s of video ahead, and live channels play about
    // 30 s behind live (5 pieces of 6 s) instead of 18 s, so a slow minute empties the cushion, not the screen.
    // The reserve (see reserveTick): live channels may fall up to about 65 s behind live, so the buffer may hold
    // 90 s (and enough bytes for 4K). While the provider cuts the stream (HTTP 402, 25-55 s every 2 hours), the
    // playlist and pieces are asked again for as long as the reserve lasts, instead of failing at once.
    var cutRetry = { maxNumRetry: 200, retryDelayMs: 1000, maxRetryDelayMs: 2000, backoff: 'linear', shouldRetry: function (rcfg, count, timeout, resp) { return cutShouldRetry(my, count, timeout, resp); } };
    var policy = function (ttfb, load) { return { default: { maxTimeToFirstByteMs: ttfb, maxLoadTimeMs: load, timeoutRetry: cutRetry, errorRetry: cutRetry } }; };
    var Base = Hls.DefaultConfig.loader;
    // playlists go to the fresh link's token once the reconnect code found one during a cut (the buffer stays)
    var TokenLoader = class extends Base { load(context, config, callbacks) { context.url = swapToken(my, context.url); return super.load(context, config, callbacks); } };
    var hls = new Hls({
      enableWorker: true, lowLatencyMode: false, backBufferLength: 30, maxBufferLength: 90, maxMaxBufferLength: 120, maxBufferSize: 400 * 1000 * 1000,
      liveSyncDurationCount: 5, liveDurationInfinity: true, capLevelToPlayerSize: false, maxLiveSyncPlaybackRate: 1,
      abrEwmaDefaultEstimate: speed.bps ? speed.bps * 0.8 : 5e6,
      manifestLoadingMaxRetry: 2, startFragPrefetch: true, pLoader: TokenLoader,
      playlistLoadPolicy: policy(10000, 20000), fragLoadPolicy: policy(10000, 120000)
    });
    my.hls = hls;
    hls.on(Hls.Events.LEVEL_LOADED, function (ev, d) {
      if (cur === my && my.cut) cutOver(my);
      if (d && d.details) my.live = !!d.details.live;
      if (my.windowLogged || !d || !d.details || !d.details.live) return;
      my.windowLogged = true;
      var behind = Math.min(5 * d.details.targetduration, d.details.totalduration);   // the provider's list may hold less
      log('live playlist: ' + Math.round(d.details.totalduration) + ' s of pieces of ' + d.details.targetduration + ' s; playing about ' + Math.round(behind) + ' s behind live');
    });
    hls.on(Hls.Events.ERROR, function (ev, d) {
      if (cur !== my || !d || !d.fatal) return;
      var codec = /Codec|Incompatible/i.test(String(d.details));
      if (d.type === Hls.ErrorTypes.MEDIA_ERROR && !codec && !my.recovered) { my.recovered = true; try { hls.recoverMediaError(); } catch (e) { } return; }
      webFail('hls ' + d.type + ' ' + d.details + (d.response && d.response.code ? ' HTTP ' + d.response.code : '') + (d.error ? ' ' + d.error.message : ''));
    });
    hls.on(Hls.Events.MANIFEST_PARSED, function () {
      if (cur !== my) return;
      var levels = hls.levels || [];
      if (levels.length > 1) {
        var order = levels.map(function (l, i) { return i; }).sort(function (a, b) { return (levels[a].bitrate || 0) - (levels[b].bitrate || 0); });
        var top = order[order.length - 1], pick = order[0], why;
        if (prefs.quality === 'highest') { pick = top; why = 'the highest (F12 setting)'; }
        else if (speed.bps) {
          order.forEach(function (i) { if ((levels[i].bitrate || 0) <= speed.bps * 0.8) pick = i; });
          why = 'the best for the measured ' + mbit(speed.bps);
        } else { pick = top; why = 'the highest to start (no speed measured yet; it adapts)'; }
        hls.startLevel = pick;
        if (prefs.quality === 'highest') hls.currentLevel = pick;   // and stays there
        log('qualities: ' + order.slice().reverse().map(function (i) { return levelName(levels[i]); }).join(', ') + '; starting at ' + levelName(levels[pick]) + ', ' + why);
      }
      tryPlay(my);
    });
    hls.on(Hls.Events.FRAG_LOADED, function (ev, d) {
      // the stream's real bitrate: the piece's size over how long it plays
      try { if (cur === my && d.frag.duration > 0) { var b = d.frag.stats.loaded || d.frag.stats.total || 0; if (b) statsInfo.rate = statsInfo.rate ? statsInfo.rate * 0.6 + b * 8 / d.frag.duration * 0.4 : b * 8 / d.frag.duration; } } catch (e) { }
      // through the relay, the relay reports the network's real speed (netspeed); pieces it fetched ahead come
      // from memory and would look far faster than the network
      if (prefs.relay) return;
      try { var st = d.frag.stats; measured(st.loaded || st.total || 0, st.loading.end - st.loading.start); } catch (e) { }
    });
    hls.on(Hls.Events.LEVEL_SWITCHED, function (ev, d) {
      if (cur !== my || !hls.levels || !hls.levels[d.level] || my.levelShown === d.level) return;
      if (my.levelShown !== undefined) log('quality: ' + levelName(hls.levels[d.level]) + (prefs.quality === 'highest' ? '' : ' (adapting to the speed)'));
      statsSwitch(my.levelShown === undefined ? null : hls.levels[my.levelShown], hls.levels[d.level]);
      my.levelShown = d.level;
    });
    hls.on(Hls.Events.AUDIO_TRACKS_UPDATED, function () {
      if (cur !== my) return;
      // after a reconnect, the sound language chosen before
      if (my.audioPick) {
        var tracks = hls.audioTracks || [], want = my.audioPick, at = -1;
        tracks.forEach(function (t, i) { if (at < 0 && (t.name || '') === want.name && (t.lang || '') === want.lang) at = i; });
        if (at < 0) tracks.forEach(function (t, i) { if (at < 0 && want.lang && t.lang === want.lang) at = i; });
        if (at >= 0 && hls.audioTrack !== at) { hls.audioTrack = at; log('sound: kept the chosen language (' + (want.lang || want.name) + ')'); }
      }
      if (my.started) reportTracksSoon();
    });
    hls.on(Hls.Events.SUBTITLE_TRACKS_UPDATED, function () { if (cur === my && my.started) reportTracksSoon(); });
    showEl('video');
    my.src = relay(my.url);
    hls.loadSource(my.src);
    hls.attachMedia(video);
  }

  // mpegts.js drops video it can't decode (MPEG-2...) and plays the sound alone. Its stream table (PMT) shows
  // such video first, so those channels go to VLC straight away.
  var UNPLAYABLE_TS_VIDEO = { 1: 'MPEG-1', 2: 'MPEG-2', 16: 'MPEG-4 Part 2', 66: 'AVS', 128: 'MPEG-2 (DigiCipher)', 209: 'Dirac', 234: 'VC-1' };
  var tsLogHooked = false;
  function hookTsLog() {
    if (tsLogHooked || !mpegts || !mpegts.LoggingControl) return;
    tsLogHooked = true;
    try { var L = mpegts.LoggingControl; L.enableVerbose = false; L.enableDebug = false; L.enableInfo = false; } catch (e) { }
    mpegts.LoggingControl.addLogListener(function (level, msg) {
      var i = String(msg).indexOf('Parsed first PMT: ');
      var my = cur;
      if (i < 0 || !my || !my.ts) return;
      try {
        var types = JSON.parse(String(msg).slice(i + 18)).pid_stream_type || {}, bad = [];
        for (var pid in types) if (UNPLAYABLE_TS_VIDEO[types[pid]] && bad.indexOf(UNPLAYABLE_TS_VIDEO[types[pid]]) < 0) bad.push(UNPLAYABLE_TS_VIDEO[types[pid]]);
        if (bad.length) later(function () { if (cur === my && my.ts) webFail('the browser can\'t play ' + bad.join(', ') + ' video'); });
      } catch (e) { }
    });
  }

  function startMpegts(my, type) {
    hookTsLog();
    my.src = relay(my.url);
    var p = mpegts.createPlayer({ type: type === 'flv' ? 'flv' : 'mpegts', isLive: true, url: my.src },
      { enableWorker: false, lazyLoad: false, liveBufferLatencyChasing: true, liveBufferLatencyMaxLatency: 6, liveBufferLatencyMinRemain: 1.5, autoCleanupSourceBuffer: true });
    my.ts = p;
    p.on(mpegts.Events.ERROR, function (type, detail, info) {
      if (cur !== my) return;
      webFail('mpegts ' + type + ' ' + detail + (info && info.msg ? ' ' + info.msg : '') + (info && info.code ? ' ' + info.code : ''));
    });
    showEl('video');
    p.attachMediaElement(video);
    p.load();
    tryPlay(my);
  }

  function startNative(my) {
    showEl('video');
    my.src = my.url;
    video.src = my.url;
    tryPlay(my);
  }

  function tryPlay(my) {
    var r;
    try { r = video.play(); } catch (e) { }
    if (r && r.catch) r.catch(function (e) { if (cur === my && e && e.name !== 'AbortError') log('play(): ' + e); });
  }

  function destroyWeb(my) {
    if (my.hls) { try { my.hls.destroy(); } catch (e) { } my.hls = null; }
    if (my.ts) { try { my.ts.pause(); my.ts.unload(); my.ts.detachMediaElement(); my.ts.destroy(); } catch (e) { } my.ts = null; }
    if (video) {
      try { video.pause(); } catch (e) { }
      video.removeAttribute('src');
      try { video.load(); } catch (e) { }
    }
    clearTimeout(my.timer);
  }

  // Smoothness, for memory.csv: frames the browser decoded and dropped, frames shown late (a frame stays on
  // screen clearly longer than the film's frame time), the film's frame rate and the screen's refresh rate.
  // holds: how many screen refreshes each film frame stayed up. A 24 fps film on a 60 Hz screen alternates
  // 2 and 3 (even); anything else (1, or 4 and more) is an uneven frame, which shows as stutter.
  var smooth = { late: 0, last: 0, lastMedia: 0, fps: 0, rafs: 0, hz: 0, hzSince: 0, shownAt: 0, holds: [0, 0, 0, 0, 0], uneven: 0, durs: [], posted: 0 };
  // smooth motion's state (see below)
  var sm = { on: false, gl: null, failed: false, frames: [], offs: [], lat: [], refr: [], lastRaf: 0, checked: 0, lastFrameAt: 0,
             delay: 0, drawn: '', shown: false, why: 'not started', draws: 0, blends: 0, misses: 0, probe: null };
  function newStream() { statsInfo.rate = 0; statsInfo.changes = []; statsInfo.flashUntil = 0; smOff(''); sm.heavy = false; sm.after = null; drops.at = 0; drops.base = 0; drops.bad = 0; smooth.decoded = 0; smooth.fps = 0; smooth.durs = []; smooth.steady = false; smooth.posted = 0; smooth.last = 0; smooth.shownAt = 0; }
  function median(list) { var a = list.slice().sort(function (x, y) { return x - y; }); return a[a.length >> 1]; }
  function watchFrames() {
    if (!video.requestVideoFrameCallback) return;
    video.requestVideoFrameCallback(function frame(now, md) {
      var at = md.expectedDisplayTime || now;
      if (smooth.shownAt && smooth.hz && smooth.fps) {
        var refreshes = Math.round((at - smooth.shownAt) * smooth.hz / 1000), even = smooth.hz / smooth.fps;
        smooth.holds[refreshes >= 4 ? 4 : refreshes < 1 ? 1 : refreshes]++;
        if (refreshes < Math.floor(even) || refreshes > Math.ceil(even)) smooth.uneven++;
      }
      smooth.shownAt = at;
      if (smooth.last && md.mediaTime > smooth.lastMedia) {
        var shown = now - smooth.last, filmMs = (md.mediaTime - smooth.lastMedia) * 1000;
        if (filmMs < 200) {
          // The film's frame rate: the median frame duration of the last 48 frames (exact for a film,
          // steady while the stream starts).
          smooth.durs.push(filmMs);
          if (smooth.durs.length > 96) smooth.durs.shift();
          var recent = smooth.durs.slice(-48), older = smooth.durs.length >= 96 ? smooth.durs.slice(0, 48) : null;
          var mRecent = median(recent);
          smooth.fps = 1000 / mRecent;
          // Frames the browser drops never reach this callback, so the durations above can be doubled (a 50 fps
          // channel read as 25): the decoded frames per second of film tell the real rate.
          if (smooth.decoded > smooth.fps * 1.3) smooth.fps = smooth.decoded;
          // steady: the last two stretches of 48 frames have the same frame duration (within 0.5 %)
          smooth.steady = !!(older && Math.abs(median(older) - mRecent) / mRecent < 0.005);
          if (shown > filmMs * 1.75 + 4) smooth.late++;
        }
      }
      smooth.last = now; smooth.lastMedia = md.mediaTime;
      sm.lastFrameAt = now;
      if (sm.on) smFrame(now, md);
      // The film's frame rate, once steady (2 s of frames), so that Dinbox.exe can match the screen to it.
      if (cur && cur.engine !== 'vlc' && smooth.fps && smooth.steady && Math.abs(smooth.fps - smooth.posted) / smooth.fps > 0.01) {
        smooth.posted = smooth.fps;
        post({ t: 'fps', fps: Math.round(smooth.fps * 1000) / 1000, engine: cur.engine });
      }
      video.requestVideoFrameCallback(frame);
    });
  }
  (function countRefresh(t) {
    if (sm.lastRaf && t > sm.lastRaf) { sm.refr.push(t - sm.lastRaf); if (sm.refr.length > 120) sm.refr.shift(); }
    sm.lastRaf = t;
    if (t - sm.checked > 1000) { sm.checked = t; smCheck(); }
    if (sm.on) smDraw(t);
    smooth.rafs++;
    if (!smooth.hzSince) smooth.hzSince = t;
    else if (t - smooth.hzSince >= 2000) { smooth.hz = Math.round(smooth.rafs * 1000 / (t - smooth.hzSince)); smooth.rafs = 0; smooth.hzSince = t; }
    requestAnimationFrame(countRefresh);
  })(0);

  // ------------------------------------------------------------------ smooth motion
  // A 24 fps film on a 60 Hz screen: each frame stays up for 2 refreshes, then 3, then 2... (judder), whatever
  // the decoder. When the screen can't be set to a multiple of the film's rate, Dinbox draws the film itself,
  // one picture per refresh: a refresh during which the film changes frame shows both frames, mixed by how much
  // of that refresh each covers (what madVR calls smooth motion). Motion then moves at an even pace.
  // The picture runs about two refreshes behind the sound (some 35 ms), less than the eye notices.
  function smPeriod() {
    if (sm.refr.length < 30) return 0;
    var a = sm.refr.slice().sort(function (x, y) { return x - y; });
    return a[a.length >> 1];
  }
  function smWhyNot() {
    if (prefs.smooth === false) return 'off in the menu';
    if (!cur || !cur.started || !cur.engine || cur.engine === 'vlc' || !video || video.style.display === 'none') return 'no film';
    if (sm.failed) return 'no WebGL';
    if (sm.heavy) return 'too heavy for this stream';
    // a 4K picture copied and mixed 50 or 60 times a second is too much for the browser (seen: 20 frames a
    // second dropped), so above 2560x1600 the player shows the film itself
    if (video.videoWidth * video.videoHeight > 2560 * 1600) return 'the picture is too big to redraw (' + video.videoWidth + 'x' + video.videoHeight + ')';
    var R = smPeriod();
    if (!R || !smooth.steady || !smooth.fps) return 'measuring';
    var hz = 1000 / R, ratio = hz / smooth.fps;
    if (smooth.fps > hz * 0.97) return 'film ' + smooth.fps.toFixed(3) + ' fps is not slower than the screen (' + hz.toFixed(2) + ' Hz)';
    if (Math.abs(ratio - Math.round(ratio)) < 0.03) return 'the screen (' + hz.toFixed(2) + ' Hz) suits the film (' + smooth.fps.toFixed(3) + ' fps)';
    return '';
  }
  // Every second: the frames the browser player decodes and drops. Dropped frames go in the log (once per 10 s
  // while it happens). If it drops frames while smooth motion draws the film (a 4K channel, say), smooth motion
  // is too heavy for that stream: off for it, and the log says how many it drops without.
  var drops = { at: 0, d: 0, n: 0, media: 0, logAt: 0, logD: 0, logN: 0, base: 0, bad: 0 };
  function watchDrops() {
    var q = video && cur && cur.started && cur.engine && cur.engine !== 'vlc' && video.getVideoPlaybackQuality ? video.getVideoPlaybackQuality() : null;
    if (!q) { drops.at = 0; return; }
    var now = performance.now(), media = video.currentTime;
    if (!drops.at || q.totalVideoFrames < drops.n) { drops.at = drops.logAt = now; drops.d = drops.logD = q.droppedVideoFrames; drops.n = drops.logN = q.totalVideoFrames; drops.media = media; return; }
    var dt = now - drops.at;
    if (dt < 3000) return;
    var dropped = q.droppedVideoFrames - drops.d, decoded = q.totalVideoFrames - drops.n, filmSec = media - drops.media;
    if (filmSec > 2 && filmSec < dt / 1000 * 1.5 && !video.paused) smooth.decoded = decoded > 0 ? snapRate(decoded / filmSec) : 0;
    // Smooth motion is to blame when the player drops clearly more with it than it did before it (two windows of
    // 3 s in a row, not counting the first after it came on).
    var share = decoded > 0 ? dropped / decoded : 0;
    if (!sm.on) { drops.base = share; drops.bad = 0; }
    else if (now - sm.onAt < 3500) drops.bad = 0;
    else drops.bad = dropped > 2 && share > 0.05 && share > (drops.base || 0) * 2 + 0.03 ? drops.bad + 1 : 0;
    if (sm.on && drops.bad >= 2) {
      sm.heavy = true;
      sm.after = { at: now, d: q.droppedVideoFrames, n: q.totalVideoFrames };
      smOff('the browser player drops frames with it (' + Math.round(dropped * 1000 / dt) + ' a second at ' + video.videoWidth + 'x' + video.videoHeight + ')');
    } else if (sm.after && now - sm.after.at >= 5000) {
      log('without smooth motion: ' + Math.round((q.droppedVideoFrames - sm.after.d) * 1000 / (now - sm.after.at)) + ' dropped frames a second of ' + Math.round((q.totalVideoFrames - sm.after.n) * 1000 / (now - sm.after.at)));
      sm.after = null;
    }
    drops.at = now; drops.d = q.droppedVideoFrames; drops.n = q.totalVideoFrames; drops.media = media;
    if (now - drops.logAt >= 10000) {
      var lost = q.droppedVideoFrames - drops.logD;
      if (lost > 0) log('the browser player dropped ' + lost + ' of ' + (q.totalVideoFrames - drops.logN) + ' frames in ' + Math.round((now - drops.logAt) / 1000) + ' s (' + video.videoWidth + 'x' + video.videoHeight + ', smooth motion ' + (sm.on ? 'on' : 'off') + ')');
      drops.logAt = now; drops.logD = q.droppedVideoFrames; drops.logN = q.totalVideoFrames;
    }
  }
  function snapRate(r) {
    var rates = [23.976, 24, 25, 29.97, 30, 47.952, 48, 50, 59.94, 60, 100, 119.88, 120];
    for (var i = 0; i < rates.length; i++) if (Math.abs(r / rates[i] - 1) < 0.01) return rates[i];
    return Math.round(r * 1000) / 1000;
  }
  function smCheck() {
    watchDrops();
    var why = smWhyNot();
    if (!why && !sm.on) smOn();
    else if (why && sm.on) smOff(why);
    else if (why && why !== sm.why && why !== 'measuring' && why !== 'no film') { sm.why = why; log('smooth motion not needed: ' + why); }
  }
  function smInit() {
    if (sm.gl) return true;
    var gl = null;
    try { gl = smoothEl.getContext('webgl', { alpha: false, antialias: false, depth: false, stencil: false, preserveDrawingBuffer: false, powerPreference: 'high-performance' }); } catch (e) { }
    if (!gl) { sm.failed = true; log('smooth motion: no WebGL'); return false; }
    function shader(type, src) { var x = gl.createShader(type); gl.shaderSource(x, src); gl.compileShader(x); return x; }
    var prog = gl.createProgram();
    gl.attachShader(prog, shader(gl.VERTEX_SHADER, 'attribute vec2 p;varying vec2 uv;void main(){uv=vec2(p.x*.5+.5,.5-p.y*.5);gl_Position=vec4(p,0.,1.);}'));
    gl.attachShader(prog, shader(gl.FRAGMENT_SHADER, 'precision highp float;uniform sampler2D a,b;uniform float w;varying vec2 uv;void main(){gl_FragColor=mix(texture2D(a,uv),texture2D(b,uv),w);}'));
    gl.linkProgram(prog);
    if (!gl.getProgramParameter(prog, gl.LINK_STATUS)) { sm.failed = true; log('smooth motion: shader failed'); return false; }
    gl.useProgram(prog);
    gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer());
    gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 1, -1, -1, 1, 1, 1]), gl.STATIC_DRAW);
    var p = gl.getAttribLocation(prog, 'p');
    gl.enableVertexAttribArray(p);
    gl.vertexAttribPointer(p, 2, gl.FLOAT, false, 0, 0);
    gl.uniform1i(gl.getUniformLocation(prog, 'a'), 0);
    gl.uniform1i(gl.getUniformLocation(prog, 'b'), 1);
    sm.w = gl.getUniformLocation(prog, 'w');
    smoothEl.addEventListener('webglcontextlost', function (e) { e.preventDefault(); sm.gl = null; sm.failed = true; smOff('WebGL was lost'); });
    sm.gl = gl;
    return true;
  }
  function smOn() {
    if (!smInit()) return;
    var R = smPeriod();
    sm.on = true; sm.onAt = performance.now(); sm.frames = []; sm.offs = []; sm.lat = []; sm.drawn = ''; sm.shown = false;
    sm.delay = 2 * R + 2;
    sm.why = '';
    log('smooth motion on: film ' + smooth.fps.toFixed(3) + ' fps on a ' + (1000 / R).toFixed(2) + ' Hz screen (' + (1000 / R / smooth.fps).toFixed(2) + ' refreshes per frame)');
  }
  function smOff(why) {
    if (!sm.on) { if (why) sm.why = why; return; }
    sm.on = false;
    if (smoothEl) css(smoothEl, { display: 'none' });
    if (sm.gl) sm.frames.forEach(function (f) { sm.gl.deleteTexture(f.tex); });
    sm.frames = [];
    sm.why = why || 'stopped';
    log('smooth motion off' + (why ? ': ' + why : '') + ' (' + sm.draws + ' pictures, ' + sm.blends + ' mixed, ' + sm.misses + ' late frames, delay ' + Math.round(sm.delay) + ' ms)');
  }
  function smRestart() { sm.offs = []; sm.lat = []; }   // a pause, a seek or a stall moves the film's clock
  function smFrame(now, md) {
    var gl = sm.gl;
    if (!gl) return;
    var m = md.mediaTime * 1000, E = md.expectedDisplayTime || now, last = sm.frames[sm.frames.length - 1];
    if (last && (m <= last.m || m - last.m > 1000)) { sm.frames.forEach(function (f) { gl.deleteTexture(f.tex); }); sm.frames = []; smRestart(); }
    var w = video.videoWidth, h = video.videoHeight;
    if (!w || !h) return;
    if (smoothEl.width !== w || smoothEl.height !== h) { smoothEl.width = w; smoothEl.height = h; gl.viewport(0, 0, w, h); sm.drawn = ''; }
    var tex = sm.frames.length >= 4 ? sm.frames.shift().tex : gl.createTexture();
    gl.activeTexture(gl.TEXTURE0);
    gl.bindTexture(gl.TEXTURE_2D, tex);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
    try { gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, video); }
    catch (e) { gl.deleteTexture(tex); sm.failed = true; smOff('the film cannot be drawn (' + e.name + ')'); return; }
    sm.frames.push({ m: m, tex: tex });
    // The film's clock: when a frame was due (its media time plus an offset). A frame is shown at the first
    // refresh after it is due, so the smallest offset of the last 48 frames is the clock's.
    var off = E - m, c = sm.offs.length ? Math.min.apply(null, sm.offs) : off;
    if (off > c + 100) smRestart();   // the film stood still (a stall without events)
    sm.offs.push(off); if (sm.offs.length > 48) sm.offs.shift();
    sm.lat.push(E - now); if (sm.lat.length > 48) sm.lat.shift();
  }
  function smDraw(t) {
    var gl = sm.gl, f = sm.frames, n = f.length;
    if (!gl || !n || !sm.offs.length) return;
    var R = smPeriod() || 16.7, F = 1000 / (smooth.fps || 24);
    var lat = sm.lat.slice().sort(function (x, y) { return x - y; })[sm.lat.length >> 1];
    var c = Math.min.apply(null, sm.offs);
    // This refresh will be on screen at t + lat and covers the film from a to a + R (media time, delayed).
    var a = t + lat - sm.delay - c, b = a + R, i = n - 1;
    while (i > 0 && f[i].m > a) i--;
    var A = f[i], B = f[i + 1], w = 0;
    if (a < f[0].m) { A = f[0]; B = null; }
    else if (B && B.m < b) w = Math.min(1, (b - B.m) / R);
    else if (!B && b > A.m + F + 1 && !video.paused && !(cur && cur.buffering) && t - sm.lastFrameAt < 3 * F) {
      // the next frame is not here yet: draw a little later in the film's time from now on
      sm.misses++;
      if (sm.delay < 4 * R) { sm.delay += R / 4; if (sm.misses % 4 === 1) log('smooth motion: delay ' + Math.round(sm.delay) + ' ms'); }
    }
    if (w > 0.98) { A = B; B = null; w = 0; }
    else if (w < 0.02) { B = null; w = 0; }
    var key = A.m + '|' + (B ? B.m + '|' + w.toFixed(2) : '');
    if (key === sm.drawn) return;
    sm.drawn = key;
    gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, A.tex);
    gl.activeTexture(gl.TEXTURE1); gl.bindTexture(gl.TEXTURE_2D, B ? B.tex : A.tex);
    gl.uniform1f(sm.w, w);
    gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
    sm.draws++; if (B) sm.blends++;
    if (sm.probe) { var px = new Uint8Array(4); gl.readPixels(smoothEl.width >> 1, smoothEl.height >> 1, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, px); sm.probe(px, w); sm.probe = null; }
    if (!sm.shown) { sm.shown = true; css(smoothEl, { display: 'block' }); }
  }
  D.smoothState = function () {
    return { on: sm.on, why: sm.why, draws: sm.draws, blends: sm.blends, misses: sm.misses, delay: Math.round(sm.delay), period: smPeriod(), fps: smooth.fps, shown: !!(smoothEl && smoothEl.style.display === 'block') };
  };
  D.smoothProbe = function (cb) { sm.probe = cb; };

  function hookVideo() {
    ['pause', 'play', 'seeking', 'waiting', 'ratechange'].forEach(function (ev) { video.addEventListener(ev, smRestart); });
    watchFrames();
    video.addEventListener('playing', function () { if (cur && cur.engine !== 'vlc' && cur.engine) started(cur, isFinite(video.duration) ? video.duration : 0); });
    video.addEventListener('waiting', function () { if (cur && cur.engine !== 'vlc' && cur.started) buffering(cur, true); });
    video.addEventListener('ended', function () { if (cur && cur.engine !== 'vlc' && cur.started) completed(cur); });
    video.addEventListener('error', function () {
      if (!cur || cur.engine === 'vlc' || !cur.engine || !video.error) return;
      if (cur.engine === 'native' || !cur.started) webFail('video error ' + video.error.code + ' ' + (video.error.message || ''));
    });
  }

  function showEl(which) {
    if (!ensureLayer()) return;
    css(video, { display: which === 'video' ? 'block' : 'none' });
    css(canvas, { display: which === 'canvas' ? 'block' : 'none' });
    if (which !== 'video') smOff('');
  }

  // --- common player events, sent to the portal as the Android app sends them
  function started(my, durationSeconds) {
    if (cur !== my) return;
    clearTimeout(my.timer);
    if (rc.active && rc.my === my) { my.buffering = false; fire('onVideoBufferingEnd'); rcRecovered(); return; }
    rcStallClear();
    if (!my.started) {
      my.started = true; my.buffering = false; errorRun = 0;
      clearTimeout(pictureTimer);
      setTimeout(function () { if (cur === my) dropPicture(); }, 300);   // the new channel's picture is drawn by then
      my.dur = Math.max(0, Math.round(durationSeconds || 0));
      log('playing (' + my.engine + ')' + (my.dur ? ', ' + my.dur + ' s' : ''));
      fire('onVideoBufferingEnd');
      // in milliseconds, as the Android player reports it (the portal divides by 1000; in seconds it showed a
      // 4-hour film as 15 s long and stopped its clock there)
      fire('onVideoStart', [Math.round(Math.max(0, durationSeconds || 0) * 1000)]);
      reportTracksSoon();
      post({ t: 'playing', engine: my.engine, url: safeUrl(my.url) });
    } else if (my.buffering) {
      my.buffering = false;
      fire('onVideoBufferingEnd');
    }
  }
  function buffering(my, on) {
    if (cur !== my || my.buffering === on) return;
    my.buffering = on;
    if (on) rcStallBegin(my); else rcStallClear();
    fire(on ? 'onVideoBufferingBegin' : 'onVideoBufferingEnd');
  }
  function completed(my) {
    if (cur !== my) return;
    log('ended');
    fire('onVideoComplete');
  }
  // As the Android app: the first errors in a row are reported without a message (the portal retries),
  // the third one with it.
  function failed(reason) {
    var my = cur;
    log('error: ' + reason);
    stopAll(false);
    errorRun++;
    if (errorRun < 3) fire('onVideoError');
    else { errorRun = 0; fire('onVideoError', [String(reason || 'Playback error')]); }
    post({ t: 'failed', url: my && safeUrl(my.url), reason: String(reason) });
  }

  var pictureTimer = 0;
  function stopAll(report, keep) {
    var my = cur;
    // the last picture stays on screen while the next channel starts, instead of black; a plain stop lets go of
    // it after 1.5 s unless a channel follows
    if (!keep) {
      clearTimeout(pictureTimer);
      if (report && my && my.started && my.engine && my.engine !== 'vlc' && !my.dur) { keepPicture('stop'); pictureTimer = setTimeout(dropPicture, 1500); }
      else if (!rc.active) dropPicture();
    }
    if (rc.active || rc.stalled) rcCancel(report ? 'stopped' : 'another channel');
    if (my) lastPositionMs = positionMs();
    cur = null;
    if (my) {
      clearTimeout(my.timer);
      if (my.engine === 'vlc') post({ t: 'vlc', a: 'stop' });
      else destroyWeb(my);
    }
    if (box) { showEl('none'); showLayer(false); }
    hideClose();
    if (report && my) log('stopped');
    D.positionAsked = false;
    if (my) post({ t: 'idle', pos: Math.round(lastPositionMs / 1000) });   // nothing playing (Dinbox.exe may put the screen's refresh rate back)
  }

  function play() {
    if (!cur) return;
    cur.paused = false;
    if (cur.engine === 'vlc') post({ t: 'vlc', a: 'play' });
    else tryPlay(cur);
  }
  function pause() {
    if (!cur) return;
    cur.paused = true;
    if (cur.engine === 'vlc') post({ t: 'vlc', a: 'pause' });
    else try { video.pause(); } catch (e) { }
  }
  function seek(ms) {
    if (!cur || !isFinite(ms)) return;
    ms = Math.max(0, ms);
    if (cur.engine === 'vlc') { post({ t: 'vlc', a: 'seek', ms: Math.round(ms) }); cur.pos = ms; cur.posAt = Date.now(); }
    else try { video.currentTime = ms / 1000; } catch (e) { }
  }
  var lastPositionMs = 0;   // after a stop: where the stream was, as the Android player keeps it
  function positionMs() {
    if (!cur) return lastPositionMs;
    if (cur.engine === 'vlc') return cur.pos + (cur.started && !cur.paused && cur.posAt ? Date.now() - cur.posAt : 0);
    return video && isFinite(video.currentTime) ? video.currentTime * 1000 : 0;
  }
  function setVolume(v) {
    v = Math.max(0, Math.min(100, Math.round(v)));
    prefs.volume = v;
    if (video) video.volume = v / 100;
    post({ t: 'volume', v: v });
  }

  // --- tracks
  var tracksTimer = 0;
  function reportTracksSoon() { clearTimeout(tracksTimer); tracksTimer = setTimeout(reportTracks, 400); }
  function reportTracks() {
    var my = cur;
    if (!my || !my.started) return;
    if (my.engine === 'vlc') { post({ t: 'vlc', a: 'tracks' }); return; }
    var audio = [], subs = [], aSel = -1, sSel = -1;
    if (my.hls) {
      (my.hls.audioTracks || []).forEach(function (t, i) { audio.push({ language: t.lang || t.name || ('Audio ' + (i + 1)), trackId: i }); });
      (my.hls.subtitleTracks || []).forEach(function (t, i) { subs.push({ title: t.name || t.lang || ('Subtitles ' + (i + 1)), trackId: i }); });
      aSel = my.hls.audioTrack; sSel = my.hls.subtitleTrack;
    }
    sendTracks(audio, aSel, subs, sSel);
  }
  function sendTracks(audio, aSel, subs, sSel) {
    fire('onAudioTrackList', [JSON.stringify({ tracks: audio, selectedTrackId: aSel })]);
    fire('onSubtitlesTrackList', [JSON.stringify({ tracks: subs, selectedTrackId: sSel })]);
  }
  function selectAudio(i) {
    if (!cur || !isFinite(i)) return;
    if (cur.engine === 'vlc') post({ t: 'vlc', a: 'audio', id: i });
    else if (cur.hls) {
      cur.hls.audioTrack = i;
      var t = (cur.hls.audioTracks || [])[i];
      if (t) cur.audioPick = { name: t.name || '', lang: t.lang || '' };   // kept through reconnects
    }
  }
  function selectSubs(i) {
    if (!cur || !isFinite(i)) return;
    if (cur.engine === 'vlc') post({ t: 'vlc', a: 'subs', id: i });
    else if (cur.hls) cur.hls.subtitleTrack = i;
  }

  // ------------------------------------------------------------------ VLC (frames from Dinbox.exe)

  var fb = null, pendingSlot = -1, drawScheduled = false;

  function startVlc(why) {
    var my = cur;
    my.engine = 'vlc'; my.started = false; my.tried.push('vlc');
    vlcShape = 0;
    log('play vlc (' + why + '): ' + safeUrl(my.url));
    showEl('canvas');
    if (ctx) { ctx.fillStyle = '#000'; ctx.fillRect(0, 0, canvas.width, canvas.height); }
    post({ t: 'vlc', a: 'load', url: my.url, gen: my.gen, volume: prefs.volume });
  }

  wv.addEventListener('sharedbufferreceived', function (e) {
    var d = e.additionalData || {};
    if (d.kind !== 'vlc-frames') return;
    if (fb && fb.buf) try { wv.releaseBuffer(fb.buf); } catch (x) { }
    fb = { buf: e.getBuffer(), w: d.w, h: d.h, slots: d.slots, id: d.id, bytes: d.w * d.h * 4 };
    if (ensureLayer()) { canvas.width = d.w; canvas.height = d.h; applyAspect(); }
  });

  function drawFrame() {
    drawScheduled = false;
    if (!fb || pendingSlot < 0 || !cur || cur.engine !== 'vlc') return;
    var s = pendingSlot;
    pendingSlot = -1;
    try {
      ctx.putImageData(new ImageData(new Uint8ClampedArray(fb.buf, s * fb.bytes, fb.bytes), fb.w, fb.h), 0, 0);
      if (!D.frames) D.frames = 0;
      D.frames++;
    } catch (e) { log('frame draw failed: ' + e); }
  }

  function onVlcEvent(m) {
    var my = cur;
    if (!my || my.engine !== 'vlc' || (m.gen && m.gen !== my.gen)) return;
    switch (m.e) {
      case 'start': my.pos = 0; my.posAt = Date.now(); started(my, (m.len || 0) / 1000); break;
      case 'pos': my.pos = m.ms || 0; my.posAt = Date.now(); if (m.len && !my.dur) my.dur = Math.round(m.len / 1000); break;
      case 'buffering': if (my.started) buffering(my, !!m.on); break;
      case 'paused': my.paused = !!m.on; break;
      case 'shape': if (m.dar > 0.2 && m.dar < 5) { vlcShape = m.dar; applyAspect(); } break;
      case 'end': completed(my); break;
      case 'error': failed(m.msg || 'VLC could not play this stream'); break;
      case 'tracks':
        sendTracks((m.audio || []).map(function (t) { return { language: t.name, trackId: t.id }; }), m.audioSel,
          (m.subs || []).map(function (t) { return { title: t.name, trackId: t.id }; }), m.subsSel);
        break;
    }
  }

  // ------------------------------------------------------------------ messages from Dinbox.exe

  wv.addEventListener('message', function (e) {
    var m = e.data;
    if (!m || typeof m !== 'object') return;
    switch (m.t) {
      case 'cb': reply(m.id, m.v); break;
      case 'vf':
        if (fb && m.id === fb.id && cur && cur.engine === 'vlc') {
          pendingSlot = m.s;
          if (!drawScheduled) { drawScheduled = true; requestAnimationFrame(drawFrame); }
        }
        break;
      case 'vlc': onVlcEvent(m); break;
      case 'prefs':
        for (var k in m) if (k !== 't') prefs[k] = m[k];
        if (video) video.volume = prefs.volume / 100;
        cursorIdle();
        break;
      case 'cleared': clearanceDone(m.ok); break;
      case 'stop': stopAll(true); break;
      case 'memory': {   // for memory.csv: what the player is doing
        var r = { t: 'memory', engine: cur ? cur.engine || '' : '', frames: D.frames || 0 };
        if (cur && video && cur.engine && cur.engine !== 'vlc') {
          var b = video.buffered, total = 0, ahead = 0, at = video.currentTime;
          for (var i = 0; i < b.length; i++) { total += b.end(i) - b.start(i); if (b.end(i) > at) ahead += b.end(i) - Math.max(b.start(i), at); }
          r.pos = Math.round(at); r.buf = Math.round(total); r.ahead = Math.round(ahead);
          var q = video.getVideoPlaybackQuality ? video.getVideoPlaybackQuality() : null;
          if (q) { r.decoded = q.totalVideoFrames; r.dropped = q.droppedVideoFrames; }
          r.late = smooth.late; r.fps = Math.round(smooth.fps * 100) / 100;
          r.holds = '1:' + smooth.holds[1] + ' 2:' + smooth.holds[2] + ' 3:' + smooth.holds[3] + ' 4+:' + smooth.holds[4];
          r.uneven = smooth.uneven;
          r.smooth = sm.on ? 'on' : 'off';
        } else if (cur) r.pos = Math.round(positionMs() / 1000);
        r.hz = smooth.hz;
        post(r);
        break;
      }
      case 'key': appKey(m.code); break;
      case 'notice': showNotice(m.text, m.ms); break;
      case 'netspeed': if (m.conns) statsInfo.conns = m.conns; if (m.bps > 0) statsInfo.net = m.bps; if (m.bps > 0 && !prefs.speedFixed) measuredBps(m.bps); break;   // (speedFixed: the self-test sets the speed itself)
    }
  });

  // ------------------------------------------------------------------ Cloudflare's check, passed again
  // Cloudflare clears this browser for 30 minutes. When they run out it answers the portal's calls to its server
  // (/api/...) with 403 and its check page, and the portal shows "The authorization key has expired". Such a call
  // is held here: Dinbox.exe passes the check again in a background view (Clearance.cs), then the call goes out
  // again and the portal gets that answer, as if nothing happened. One retry per call; calls made meanwhile wait.
  var clear = { waiting: [], busy: false, timer: 0, held: 0 };
  var links = {}, replayCall = null;   // stream link (without its query) -> the server call that gave it
  function renewClearance(url) {
    return new Promise(function (resolve) {
      clear.waiting.push(resolve);
      if (clear.busy) return;
      clear.busy = true;
      log('Cloudflare turned a server call away: passing its check again');
      post({ t: 'clearance', url: url || '' });
      clear.timer = setTimeout(function () { clearanceDone(false); }, 130000);
    });
  }
  function clearanceDone(ok) {
    clearTimeout(clear.timer);
    clear.busy = false;
    var w = clear.waiting; clear.waiting = [];
    w.forEach(function (f) { f(!!ok); });
  }
  D.renewClearance = renewClearance;
  (function () {
    var X = window.XMLHttpRequest, P = X && X.prototype;
    if (!P || !window.Promise) return;
    var open = P.open, send = P.send, abort = P.abort, setHeader = P.setRequestHeader;
    function apiCall(url) {
      try { var u = new URL(url, location.href); return u.origin === location.origin && /^\/api\//.test(u.pathname); } catch (e) { return false; }
    }
    function turnedAway(x) {
      if (x.status !== 403) return false;
      var cf = '';
      try { cf = x.getResponseHeader('cf-mitigated') || ''; } catch (e) { }
      if (/challenge/i.test(cf)) return true;
      try { return (x.responseType === '' || x.responseType === 'text') && /challenge-platform|cf_chl_|cf-chl|Just a moment/i.test(x.responseText); } catch (e) { return false; }
    }
    // Stream links in the portal's server answers (channel/url, video/url...): which call gave which link, so
    // that a stream that stops can ask the same call again for a fresh link (see "a stream that stops").
    function mediaLinks(text) {
      var out = [], m, re = /https?:(?:\/\/|\\\/\\\/)[^\s"'<>]+/g;
      while ((m = re.exec(text)) && out.length < 50) {
        var u = m[0].replace(/\\\//g, '/').replace(/&amp;/g, '&');
        if (/\.(m3u8?|ts|mpd|mp4|flv)(\?|$)/i.test(u) || /\/(video|mono|index|playlist)\.m3u8/i.test(u)) out.push(u);
      }
      return out;
    }
    function noteLinks(d, x) {
      var text = '';
      try { if (x.responseType === '' || x.responseType === 'text') text = x.responseText || ''; } catch (e) { }
      if (!text || text.length > 2000000) return;
      var found = mediaLinks(text);
      found.forEach(function (u) { links[keyOf(u)] = { method: d.method, url: d.url, headers: d.headers.slice(), body: d.body }; });
      if (found.length) { var n = 0; for (var k in links) n++; if (n > 300) links = {}; }
    }
    replayCall = function (src, done) {
      var x = new X();
      try {
        open.call(x, src.method, src.url, true);
        src.headers.forEach(function (h) { setHeader.call(x, h[0], h[1]); });
        x.timeout = 10000;
        x.onreadystatechange = function () { if (x.readyState === 4) done(x.status === 200 ? mediaLinks(x.responseText || '') : null, x.status); };
        send.call(x, src.body === undefined ? null : src.body);
      } catch (e) { done(null, 0); }
    };
    P.open = function (method, url, async) {
      this.__dc = (async !== false && apiCall(url)) ? { method: method, url: String(url), headers: [], front: this } : null;
      return open.apply(this, arguments);
    };
    P.setRequestHeader = function (k, v) {
      if (this.__dc) this.__dc.headers.push([k, v]);
      return setHeader.apply(this, arguments);
    };
    P.send = function (body) {
      var d = this.__dc;
      if (!d) return send.apply(this, arguments);
      d.body = body;
      expose(d);
      go(d);
    };
    P.abort = function () {
      var d = this.__dc;
      if (!d || !d.started) return abort.apply(this, arguments);
      if (d.finished || d.aborted) return;
      d.aborted = true;
      try { if (d.inner) abort.call(d.inner); } catch (e) { }
      d.state = 4; d.shown = null;
      fireOn(d, ['readystatechange', 'abort', 'loadend']);
      d.state = 0;
    };
    // The portal's object shows the answer of the call that went out for it.
    function expose(d) {
      var f = d.front;
      d.started = true; d.state = 1;
      ['status', 'statusText', 'responseText', 'responseXML', 'response', 'responseURL'].forEach(function (k) {
        Object.defineProperty(f, k, { configurable: true, get: function () { var x = d.shown; return x ? x[k] : (k === 'status' ? 0 : k === 'responseXML' || k === 'response' ? null : ''); } });
      });
      Object.defineProperty(f, 'readyState', { configurable: true, get: function () { return d.state; } });
      f.getResponseHeader = function (n) { return d.shown ? d.shown.getResponseHeader(n) : null; };
      f.getAllResponseHeaders = function () { return d.shown ? d.shown.getAllResponseHeaders() : ''; };
    }
    function fireOn(d, names, x) {
      names.forEach(function (n) {
        var ev;
        if (n === 'readystatechange') ev = new Event(n);
        else { var len = 0; try { len = x && x.response && x.response.length || 0; } catch (e) { } ev = new ProgressEvent(n, { lengthComputable: false, loaded: len, total: len }); }
        try { d.front.dispatchEvent(ev); } catch (e) { }
      });
    }
    function go(d) {
      var f = d.front, x = new X();
      d.inner = x;
      open.call(x, d.method, d.url, true);
      d.headers.forEach(function (h) { setHeader.call(x, h[0], h[1]); });
      try { x.timeout = f.timeout || 0; } catch (e) { }
      try { x.withCredentials = f.withCredentials; } catch (e) { }
      try { if (f.responseType) x.responseType = f.responseType; } catch (e) { }
      function end(names) {
        if (d.aborted || d.inner !== x) return;
        d.finished = true; d.shown = x; d.state = 4;
        if (x.status === 200) noteLinks(d, x);
        fireOn(d, names, x);
      }
      x.onreadystatechange = function () {
        if (x.readyState !== 4 || d.aborted || d.inner !== x) return;
        if (x.status === 0) return;   // timeout, error or abort: their own events follow
        if (!d.retried && turnedAway(x)) {
          d.retried = true;
          clear.held++;
          renewClearance().then(function (ok) {
            if (d.aborted) return;
            log('server call ' + (ok ? 'sent again' : 'given up') + ' after Cloudflare\'s check: ' + safeUrl(d.url));
            if (ok) go(d); else end(['readystatechange', 'load', 'loadend']);
          });
          return;
        }
        end(['readystatechange', 'load', 'loadend']);
      };
      x.ontimeout = function () { end(['readystatechange', 'timeout', 'loadend']); };
      x.onerror = function () { end(['readystatechange', 'error', 'loadend']); };
      send.call(x, d.body === undefined ? null : d.body);
    }
  })();

  // ------------------------------------------------------------------ name and version under the user ID
  // On the portal's start screen, under the account number at the top left: "Dinbox for Windows 0.3.1-beta", and
  // an update that is waiting. The label goes into the portal's top bar, right below the number, so it shows and
  // hides together with it, whichever screen is on display.
  (function versionLabel() {
    var lbl = null, idEl = null, placedIn = '';
    function visible(e) { return !!e && e.isConnected && e.offsetParent !== null && e.offsetWidth > 0; }
    function findId() {
      if (visible(idEl) && /^\d{4,12}$/.test((idEl.textContent || '').trim())) return idEl;
      idEl = null;
      var all = document.body ? document.body.getElementsByTagName('*') : [];
      for (var i = 0; i < all.length; i++) {
        var e = all[i];
        if (e === lbl || e.children.length || e.closest('#dinbox-video-layer')) continue;
        if (!/^\d{4,12}$/.test((e.textContent || '').trim()) || !visible(e)) continue;
        var r = e.getBoundingClientRect();
        if (r.top >= 0 && r.top < window.innerHeight * 0.15 && r.left < window.innerWidth * 0.5) { idEl = e; break; }
      }
      return idEl;
    }
    function place() {
      try {
        if (!prefs.version) return;
        var id = findId();
        if (!id) return;
        var parent = id.parentNode, want = 'Dinbox for Windows ' + prefs.version + (prefs.update ? '  \u00b7  update ' + prefs.update + ' ready (F12)' : '');
        if (!lbl) {
          lbl = document.createElement('div');
          lbl.className = 'dinbox-version';
          lbl.style.cssText = 'position:absolute;z-index:5;pointer-events:none;white-space:nowrap;margin:0;padding:0;' +
            'font:400 17px/1.2 Roboto,Arial,sans-serif;color:rgba(255,255,255,0.55);';
        }
        if (lbl.textContent !== want) lbl.textContent = want;
        if (lbl.parentNode !== parent) {
          if (getComputedStyle(parent).position === 'static') parent.style.position = 'relative';
          parent.appendChild(lbl);
        }
        var left = id.offsetLeft, top = id.offsetTop + id.offsetHeight + 4;
        if (id.offsetParent !== parent) {   // the offsets above are from another element: measure against the parent
          var pr = parent.getBoundingClientRect(), ir = id.getBoundingClientRect();
          left = ir.left - pr.left; top = ir.bottom - pr.top + 4;
        }
        if (lbl.style.left !== Math.round(left) + 'px') lbl.style.left = Math.round(left) + 'px';
        if (lbl.style.top !== Math.round(top) + 'px') lbl.style.top = Math.round(top) + 'px';
        var where = String(parent.id || parent.className || parent.tagName).slice(0, 60);
        if (where !== placedIn) { placedIn = where; log('version label under the user ID (in ' + where + ')'); }
      } catch (e) { }
    }
    setInterval(place, 700);
  })();

  // ------------------------------------------------------------------ notes from Dinbox.exe over the portal
  // (an update that is ready, say): bottom centre, for a few seconds, without taking the keys or the mouse.
  var noticeEl = null, noticeTimer = 0;
  function showNotice(text, ms) {
    if (!document.documentElement) return;
    if (!noticeEl) {
      noticeEl = document.createElement('div');
      noticeEl.id = 'dinbox-notice';
      css(noticeEl, { position: 'fixed', left: '50%', bottom: '48px', transform: 'translateX(-50%)', 'max-width': '80%', padding: '14px 26px',
        background: 'rgba(10,14,22,.88)', color: '#fff', 'border-radius': '12px', border: '1px solid rgba(255,255,255,.25)',
        font: '600 20px/1.35 "Segoe UI", Arial, sans-serif', 'text-align': 'center', 'z-index': '2147483647', 'pointer-events': 'none',
        'box-shadow': '0 6px 24px rgba(0,0,0,.5)', display: 'none', opacity: '1', margin: '0' });
    }
    if (!noticeEl.isConnected) document.documentElement.appendChild(noticeEl);
    noticeEl.textContent = String(text || '');
    css(noticeEl, { display: 'block' });
    clearTimeout(noticeTimer);
    noticeTimer = setTimeout(function () { css(noticeEl, { display: 'none' }); }, Math.max(3000, +ms || 10000));
    log('notice: ' + noticeEl.textContent);
  }
  D.showNotice = showNotice;

  // ------------------------------------------------------------------ stats on screen (F12)
  // A small panel in the corner of the picture: the player, the picture size, the quality the player chose and
  // its bitrate, the stream's real bitrate, the network speed and connections, the cushion, dropped frames, and
  // the last quality changes (the panel flashes when the quality changes).
  var statsInfo = { rate: 0, net: 0, conns: 0, changes: [], flashUntil: 0 };
  var statsEl = null, statsTimer = 0;
  function statsSwitch(from, to) {
    var t = new Date(), hh = ('0' + t.getHours()).slice(-2) + ':' + ('0' + t.getMinutes()).slice(-2) + ':' + ('0' + t.getSeconds()).slice(-2);
    var up = from && (to.bitrate || 0) > (from.bitrate || 0);
    statsInfo.changes.unshift(hh + '  ' + (from ? levelName(from) + (up ? '  ▲  ' : '  ▼  ') : 'start  ') + levelName(to));
    statsInfo.changes.length = Math.min(statsInfo.changes.length, 4);
    if (from) statsInfo.flashUntil = Date.now() + 4000;
    statsDraw();
  }
  function statsDraw() {
    var my = cur, on = prefs.stats && my && box && box.style.display !== 'none';
    if (!on) { if (statsEl) css(statsEl, { display: 'none' }); return; }
    if (!statsEl) {
      statsEl = document.createElement('div');
      statsEl.id = 'dinbox-stats';
      css(statsEl, { position: 'absolute', left: '12px', top: '12px', padding: '8px 12px', margin: '0', background: 'rgba(0,0,0,.72)', color: '#e8f0ff',
        font: '500 13px/1.45 Consolas, "Cascadia Mono", monospace', 'white-space': 'pre', 'border-radius': '8px', 'pointer-events': 'none', 'z-index': '5',
        border: '2px solid transparent', 'text-align': 'left' });
    }
    if (statsEl.parentNode !== box) box.appendChild(statsEl);
    var L = [], eng = my.engine || '?';
    if (eng !== 'vlc' && video) {
      L.push('Player   ' + eng + (video.videoWidth ? '  ·  ' + video.videoWidth + 'x' + video.videoHeight : ''));
      if (my.hls && my.hls.levels && my.hls.levels.length) {
        var h = my.hls, lv = h.levels[h.currentLevel >= 0 ? h.currentLevel : h.loadLevel] || h.levels[0];
        var idx = h.levels.indexOf(lv) + 1;
        L.push('Quality  ' + levelName(lv) + '  (' + idx + ' of ' + h.levels.length + (h.autoLevelEnabled ? ', auto' : ', fixed') + ')');
        if (h.bandwidthEstimate) L.push('Estimate ' + mbit(h.bandwidthEstimate) + ' (player)');
      }
      if (statsInfo.rate) L.push('Bitrate  ' + mbit(statsInfo.rate) + ' (measured on pieces)');
      if (my.ts && my.ts.statisticsInfo && my.ts.statisticsInfo.speed) L.push('Incoming ' + mbit(my.ts.statisticsInfo.speed * 8192));
      var b = video.buffered, ahead = 0, at = video.currentTime;
      for (var i = 0; i < b.length; i++) if (b.end(i) > at) ahead += b.end(i) - Math.max(b.start(i), at);
      var q = video.getVideoPlaybackQuality ? video.getVideoPlaybackQuality() : null;
      L.push('Buffer   ' + ahead.toFixed(1) + ' s' + (q ? '  ·  dropped ' + q.droppedVideoFrames + ' of ' + q.totalVideoFrames : ''));
      if (my.live && my.engine === 'hls') L.push('Reserve  ' + (my.cut ? 'cut: playing from it (' + Math.round((Date.now() - my.cut.t0) / 1000) + ' s)' : video.playbackRate < 1 ? 'building up to ' + RESERVE_FULL + ' s (1% slower)' : 'full'));
    } else {
      L.push('Player   VLC' + (fb && fb.w ? '  ·  ' + fb.w + 'x' + fb.h : ''));
    }
    if (statsInfo.net || speed.bps) L.push('Network  ' + mbit(statsInfo.net || speed.bps) + (statsInfo.conns ? '  ·  ' + statsInfo.conns + ' connections' : ''));
    if (statsInfo.changes.length) { L.push('Changes'); statsInfo.changes.forEach(function (c) { L.push('  ' + c); }); }
    statsEl.textContent = L.join('\n');
    css(statsEl, { display: 'block', 'border-color': Date.now() < statsInfo.flashUntil ? '#ffd23f' : 'transparent' });
  }
  setInterval(statsDraw, 500);
  D.statsText = function () { statsDraw(); return statsEl && statsEl.style.display !== 'none' ? statsEl.textContent : ''; };

  // ------------------------------------------------------------------ a stream that stops
  // As Dinbox Reborn fix12 does on the TV box: when a channel or film that was playing stops (the provider breaks
  // off the broadcast, the connection drops, or the picture stays stuck for 6 s), the last picture stays on screen
  // and a message in the middle says what happened, in Romanian and English, and counts the tries. Dinbox asks
  // the provider for a fresh link right away (the portal's own server call that gave the link, sent again; if it
  // isn't known, the same link is opened again), then again after each failed try, for at most a minute (20
  // tries). Success: "the broadcast is back". After a minute: a final message, and the error goes to the portal
  // as before. Changing channel or leaving the player cancels it. (Browser player; VLC has its own retries.)
  var noteEl = null, noteTimer = 0;
  function showNote(text, ms) {
    if (!document.documentElement) return;
    if (!noteEl) {
      noteEl = document.createElement('div');
      noteEl.id = 'dinbox-note';
      css(noteEl, { position: 'fixed', left: '50%', top: '50%', transform: 'translate(-50%,-50%)', padding: '22px 34px',
        background: 'rgba(8,12,20,.86)', color: '#fff', 'border-radius': '14px', border: '1px solid rgba(255,255,255,.22)',
        font: '600 22px/1.4 "Segoe UI", Arial, sans-serif', 'max-width': '90%', 'text-align': 'center', 'white-space': 'pre-line', 'z-index': '2147483646',
        'pointer-events': 'none', 'box-shadow': '0 8px 30px rgba(0,0,0,.55)', display: 'none', margin: '0' });
    }
    if (!noteEl.isConnected) document.documentElement.appendChild(noteEl);
    if (noteEl.textContent !== text) noteEl.textContent = text;
    css(noteEl, { display: 'block' });
    clearTimeout(noteTimer);
    if (ms) noteTimer = setTimeout(hideNote, ms);
  }
  function hideNote() { clearTimeout(noteTimer); if (noteEl) css(noteEl, { display: 'none' }); }
  D.noteText = function () { return noteEl && noteEl.style.display !== 'none' ? noteEl.textContent : ''; };

  var RC_TRIES = 20, RC_MAX_MS = 60000, RC_EVERY_MS = 3000, RC_TRY_MS = 10000;
  var rc = { active: false, my: null, kind: 0, code: 0, tries: 0, t0: 0, lastTry: 0, tick: 0, stallNote: 0, stuck: 0, stalled: false, resumeAt: 0, tryFailed: false };
  var PROVIDER = 1, CONNECTION = 2, STUCK = 3;

  // the stream stopped playing: true when it is handled here (not passed on as before)
  function rcStreamFailed(my, reason) {
    if (!my || my.engine === 'vlc') return false;
    var code = +(String(reason).match(/HTTP (\d{3})/) || [])[1] || 0;
    if (rc.active && rc.my === my) {
      if (code) rc.code = code;
      rc.tryFailed = true;
      log('reconnect: try ' + rc.tries + ' failed (' + (code ? 'HTTP ' + code : reason) + ')');
      destroyWeb(my);
      return true;
    }
    if (!my.started) return false;   // never played: as before
    rcStart(my, code ? PROVIDER : CONNECTION, code);
    return true;
  }
  // the last picture, kept on screen over the video while it reconnects (the player itself goes black)
  var stillEl = null;
  function keepPicture(why) {
    why = why || 'reconnect';
    try {
      if (!video || !inner || !video.videoWidth) return;
      var w = Math.min(1920, video.videoWidth), h = Math.round(video.videoHeight * w / video.videoWidth);
      if (!stillEl) {
        stillEl = document.createElement('canvas');
        css(stillEl, { position: 'absolute', left: '0', top: '0', width: '100%', height: '100%', margin: '0', padding: '0', border: '0', 'pointer-events': 'none' });
      }
      stillEl.width = w; stillEl.height = h;
      var c = stillEl.getContext('2d');
      c.drawImage(video, 0, 0, w, h);
      var px = c.getImageData(0, 0, w, h).data, max = 0;
      for (var y = 0; y < 6; y++) for (var x = 0; x < 8; x++) {
        var i = ((Math.floor((y + 0.5) * h / 6) * w) + Math.floor((x + 0.5) * w / 8)) * 4;
        max = Math.max(max, (px[i] * 3 + px[i + 1] * 6 + px[i + 2]) / 10);
      }
      if (max < 16) { if (why === 'reconnect') log('reconnect: the picture was already black, nothing to keep'); return; }
      css(stillEl, { 'object-fit': video.style.objectFit || 'contain', display: 'block' });
      inner.appendChild(stillEl);
      log(why + ': last picture kept on screen (' + w + 'x' + h + ')');
    } catch (e) { log('reconnect: picture copy failed: ' + e); }
  }
  function dropPicture() { if (stillEl) css(stillEl, { display: 'none' }); }
  function rcStart(my, kind, code) {
    rcStallClear();
    keepPicture();
    my.cut = null;
    rc.active = true; rc.my = my; rc.kind = kind; rc.code = code; rc.tries = 0; rc.t0 = Date.now(); rc.tryFailed = false;
    rc.resumeAt = my.dur > 0 ? positionMs() / 1000 : 0;   // a film carries on where it stopped
    log('reconnect: the picture stopped (' + (kind === PROVIDER ? 'the provider answered HTTP ' + code : kind === CONNECTION ? 'connection lost' : 'stuck for 5 s') +
        ') - a fresh link now, then after each failed try, for ' + RC_MAX_MS / 1000 + ' s');
    clearInterval(rc.tick);
    rc.tick = setInterval(rcTick, 1000);
    rcAttempt();
  }
  function rcAttempt() {
    var my = rc.my;
    if (!rc.active || cur !== my) return;
    rc.tries++; rc.lastTry = Date.now(); rc.tryFailed = false;
    rcShow();
    var tryNo = rc.tries;
    rcFreshLink(my.url, function (u) {
      if (!rc.active || cur !== my || rc.tries !== tryNo) return;
      destroyWeb(my);
      my.url = u || my.url;
      my.token = null;
      my.buffering = true;
      log('reconnect: try ' + tryNo + '/' + RC_TRIES + ' - ' + (u ? 'opening the fresh link' : 'opening the same link again'));
      try {
        if (my.engine === 'hls') startHls(my);
        else if (my.engine === 'mpegts' || my.engine === 'flv') startMpegts(my, my.engine);
        else startNative(my);
        if (rc.resumeAt > 1) {
          var at = rc.resumeAt, go = function () { video.removeEventListener('loadedmetadata', go); try { video.currentTime = at; } catch (e) { } };
          video.addEventListener('loadedmetadata', go);
        }
      } catch (e) { rc.tryFailed = true; log('reconnect: try ' + tryNo + ' could not start: ' + e); }
    });
  }
  // the server call that gave this link, asked again; '' when it isn't known or gives nothing new
  function rcFreshLink(old, done) {
    var src = links[keyOf(old)];
    if (!src || !replayCall) { done(''); return; }
    var finished = false, timer = setTimeout(function () { if (!finished) { finished = true; log('reconnect: no answer for a fresh link'); done(''); } }, 4000);
    replayCall(src, function (found, status) {
      if (finished) return;
      finished = true; clearTimeout(timer);
      var same = (found || []).filter(function (u) { return keyOf(u) === keyOf(old); })[0], u = same || (found || [])[0] || '';
      if (!u) log('reconnect: the server call for a fresh link answered ' + (status ? 'HTTP ' + status : 'nothing') + ', without a link');
      else { links[keyOf(u)] = src; log('reconnect: fresh link from the provider' + (u === old ? ' (the same link)' : '')); }
      done(u);
    });
  }
  function rcTick() {
    if (!rc.active) return;
    if (cur !== rc.my) { rcCancel('another stream'); return; }
    var now = Date.now();
    if (now - rc.t0 >= RC_MAX_MS) { rcGiveUp(); return; }
    // the next try: 3 s after a failed one, or when a try brought no picture in 10 s
    if (rc.tries < RC_TRIES && ((rc.tryFailed && now - rc.lastTry >= RC_EVERY_MS) || now - rc.lastTry >= RC_TRY_MS)) { rcAttempt(); return; }
    rcShow();
  }
  function rcShow() {
    var next = Math.max(1, Math.ceil(((rc.tryFailed ? RC_EVERY_MS : RC_TRY_MS) - (Date.now() - rc.lastTry)) / 1000)), last = rc.tries >= RC_TRIES;
    var ro = rc.kind === PROVIDER ? 'Furnizorul a întrerupt transmisia pentru câteva clipe.' : rc.kind === CONNECTION ? 'Legătura cu furnizorul s-a întrerupt.' : 'Transmisia s-a blocat.';
    var en = rc.kind === PROVIDER ? 'The TV provider briefly interrupted the broadcast.' : rc.kind === CONNECTION ? 'The connection to the TV provider dropped.' : 'The broadcast got stuck.';
    showNote('Imaginea s-a oprit. ' + ro + '\nReconectez… încercarea ' + rc.tries + ' din ' + RC_TRIES + (last ? '' : ' · următoarea în ' + next + ' s') +
      '\n\nThe picture paused. ' + en + '\nReconnecting… attempt ' + rc.tries + ' of ' + RC_TRIES + (last ? '' : ' · next in ' + next + ' s'), 0);
  }
  function rcRecovered() {
    log('reconnect: playing again after ' + Math.round((Date.now() - rc.t0) / 1000) + ' s, ' + rc.tries + ' tries');
    rcStop();
    setTimeout(dropPicture, 600);   // the live picture is drawn by then
    showNote('Transmisia a revenit.\n\nThe broadcast is back.', 2500);
  }
  function rcGiveUp() {
    var my = rc.my, code = rc.code;
    log('reconnect: gave up after ' + RC_MAX_MS / 1000 + ' s, ' + rc.tries + ' tries - the error goes to the portal');
    rcStopAndDrop();
    showNote('Nu am putut relua transmisia timp de un minut.\nÎncearcă alt canal sau revino mai târziu.\n\nThe broadcast could not be resumed for a minute.\nTry another channel or come back later.', 10000);
    if (cur === my) failed(code ? 'HTTP ' + code : 'The broadcast could not be resumed');
  }
  function rcStop() { rc.active = false; rc.my = null; clearInterval(rc.tick); rcStallClear(); }
  function rcStopAndDrop() { rcStop(); dropPicture(); }
  function rcCancel(why) {
    if (!rc.active && !rc.stalled) return;
    log('reconnect: cancelled (' + why + ')');
    rcStopAndDrop();
    hideNote();
  }
  // a playing stream started buffering: after 2 s say so, after 6 s treat it as stuck
  function rcStallBegin(my) {
    if (rc.active || !my.started || my.engine === 'vlc') return;
    rcStallClear();
    rc.stallNote = setTimeout(function () {
      if (cur !== my || !my.buffering || rc.active) return;
      rc.stalled = true;
      showNote('Imaginea s-a oprit: transmisia întârzie.\nAștept semnalul…\n\nThe picture paused: the broadcast is delayed.\nWaiting for the signal…', 0);
      log('reconnect: buffering for 2 s, waiting');
    }, 2000);
    rc.stuck = setTimeout(function () { if (cur === my && my.buffering && !rc.active) rcStart(my, STUCK, 0); }, 5000);
  }
  function rcStallClear() {
    clearTimeout(rc.stallNote); clearTimeout(rc.stuck);
    if (rc.stalled) { rc.stalled = false; if (!rc.active) hideNote(); }
  }
  // ------------------------------------------------------------------ the reserve: hiding the provider's cuts
  // Every 2 hours the provider stops each channel for 25-55 s (the playlist answers HTTP 402). Live channels
  // start about 20 s behind live and play 1% slower until about 65 s of video are ready ahead (full after about
  // 75 minutes on a channel); a cut is then played through from the reserve, with a jump of the missing seconds
  // when the broadcast comes back. Changing channel starts it again. A picture that stands still for 5 s with
  // video ready restarts the channel.
  var RESERVE_FULL = 65, RESERVE_SLOW = 0.99;
  function bufferedAhead() {
    if (!video || !video.buffered) return 0;
    var b = video.buffered, at = video.currentTime, ahead = 0;
    for (var i = 0; i < b.length; i++) if (b.end(i) > at && b.start(i) <= at + 1) ahead = b.end(i) - at;
    return ahead;
  }
  function cutShouldRetry(my, count, timeout, resp) {
    if (cur !== my) return false;
    var code = resp && resp.code || 0, ahead = bufferedAhead();
    if (code === 401 || code === 403 || code === 404 || code === 410) return count < 1 && !my.started;   // a dead link: a fresh one (reconnect)
    if (!my.started || !my.live) return count < 3;   // as before
    if (ahead < 1.5) { if (my.cut) log('cut: the reserve ran out after ' + Math.round((Date.now() - my.cut.t0) / 1000) + ' s - reconnecting'); return false; }
    if (!my.cut) {
      my.cut = { t0: Date.now(), ahead0: ahead, code: code, fresh: 0 };
      log('cut: the provider answered ' + (code ? 'HTTP ' + code : timeout ? 'nothing (timeout)' : 'with an error') + ' - playing from the reserve (' + ahead.toFixed(0) + ' s ready)');
    }
    // after 15 s, and then every 20 s, a fresh link in the background: the playlists switch to its token
    var gone = Date.now() - my.cut.t0;
    if (gone > 15000 && Date.now() - my.cut.fresh > 20000) {
      my.cut.fresh = Date.now();
      rcFreshLink(my.url, function (u) { if (cur === my && u && u !== my.url) { my.token = u; log('cut: playlists move to the fresh link'); } });
    }
    return true;
  }
  function cutOver(my) {
    var c = my.cut; my.cut = null;
    log('cut: the broadcast is back after ' + Math.round((Date.now() - c.t0) / 1000) + ' s; the reserve went from ' + c.ahead0.toFixed(0) + ' s to ' + bufferedAhead().toFixed(0) + ' s, and the picture never stopped');
  }
  // a playlist address with the fresh link's token (same server and folder), relayed or not
  function swapToken(my, url) {
    if (!my || !my.token) return url;
    try {
      var rel = prefs.relay && url.indexOf(prefs.relay) === 0, orig = url;
      if (rel) { var b = url.substring(prefs.relay.length).split('/')[0].replace(/-/g, '+').replace(/_/g, '/'); while (b.length % 4) b += '='; orig = decodeURIComponent(escape(atob(b))); }
      var o = new URL(orig), f = new URL(my.token);
      if (o.host !== f.host || !f.search) return url;
      o.search = f.search;
      return rel ? relay(o.href) : o.href;
    } catch (e) { return url; }
  }
  var reserve = { lastPos: -1, sameFor: 0, rate: 1 };
  function reserveTick() {
    var my = cur;
    if (!my || my.engine !== 'hls' || !my.started || !video) { reserve.lastPos = -1; reserve.sameFor = 0; return; }
    var ahead = bufferedAhead(), rate = 1;
    if (my.live && !video.paused && !my.cut && !rc.active && !my.buffering && ahead < RESERVE_FULL - (reserve.rate < 1 ? 0 : 3)) rate = RESERVE_SLOW;
    if (video.playbackRate !== rate) { try { video.playbackRate = rate; } catch (e) { } }
    if (rate !== reserve.rate) { reserve.rate = rate; log(rate < 1 ? 'reserve: ' + ahead.toFixed(0) + ' s ready, building it up to ' + RESERVE_FULL + ' s (1% slower)' : 'reserve: ' + ahead.toFixed(0) + ' s ready' + (ahead >= RESERVE_FULL - 3 ? ', full: normal speed' : ', normal speed')); }
    my.reserve = ahead;
    // a picture that stands still with video ready (no 'waiting' from the browser): the channel restarts
    var pos = video.currentTime;
    if (!video.paused && !rc.active && !my.buffering && ahead > 1 && reserve.lastPos >= 0 && Math.abs(pos - reserve.lastPos) < 0.01) reserve.sameFor++; else reserve.sameFor = 0;
    reserve.lastPos = pos;
    if (reserve.sameFor >= 5) { reserve.sameFor = 0; log('the picture stood still for 5 s with ' + ahead.toFixed(0) + ' s ready - restarting the channel'); rcStart(my, STUCK, 0); }
  }
  setInterval(reserveTick, 1000);
  D.reserveState = function () { return { ahead: bufferedAhead(), rate: video ? video.playbackRate : 1, cut: !!(cur && cur.cut), live: !!(cur && cur.live) }; };

  // for the self-test: the playing stream breaks off as if the connection dropped
  D.simulateStreamLoss = function () { if (cur) webFail('simulated: connection lost'); };
  D.reconnectState = function () { return { active: rc.active, tries: rc.tries, kind: rc.kind, note: D.noteText(), url: cur ? cur.url : '' }; };

  // ------------------------------------------------------------------ AndroidApp

  // For the log: the portal's saved settings hold the account and password, stream addresses a token.
  function safeUrl(u) { u = String(u == null ? '' : u); var q = u.indexOf('?'); return q < 0 ? u : u.substring(0, q) + '?…'; }
  function safeArg(n, i, a) {
    if (a == null) return 'null';
    if (n === '_settingsset' && i === 1) return '(' + String(a).length + ' characters)';
    if (/^https?:\/\//i.test(String(a))) return JSON.stringify(safeUrl(a));
    return JSON.stringify(a);
  }
  D.safeUrl = safeUrl;

  function callSub(name, args) {
    var n = '_' + String(name).toLowerCase();
    if (n === '_videostop') { if (lastStop) { lastStop = false; return null; } lastStop = true; }   // as Android
    else lastStop = false;
    if (n !== '_setvideobounds' || prefs.debug) log('CallSub ' + n + '(' + args.map(function (a, i) { return safeArg(n, i, a); }).join(', ') + ')');
    switch (n) {
      case '_deviceinfo':
        measureScreen();
        fullBounds();
        post({ t: 'call', n: 'deviceinfo', a: [args[0], String(screenW), String(screenH)] });
        break;
      case '_getaspectratio': reply(args[0], aspect); break;
      case '_setaspectratio': {
        // While the portal's own picture-shape setting is still empty it sends the Android player's default,
        // Fill (stretched). Dinbox's default is Fit, for channels and VOD alike; a shape picked in the portal
        // (saved in its settings) is applied as sent.
        var mode = String(args[0] || ''), saved = portalAspectSetting();
        if (mode === 'RESIZE_MODE_FILL' && saved && saved.global === '' && !saved.perChannel) { mode = 'RESIZE_MODE_FIT'; log('portal default Fill: Fit instead'); }
        setAspect(mode);
        break;
      }
      case '_getvolume': reply(args[0], prefs.volume.toFixed(1)); break;
      case '_setvolume': break;   // does nothing on Android either
      case '_settopwin': layerStyle.top = String(args[0]) === '1'; applyLayer(); break;
      case '_setvideobounds': setBounds(args); break;
      case '_setwinalphalevel': {
        var a = parseInt(args[1], 10);
        a = isNaN(a) ? 255 : a > 255 ? 255 : a < 0 ? 50 : a;
        if (document.body) document.body.style.opacity = String(a / 255);
        break;
      }
      case '_videoloadchannel': load(args[0]); break;
      case '_videoplay': play(); break;
      case '_videopause': pause(); break;
      case '_videostop': stopAll(true); break;
      case '_videoseek': seek(parseFloat(args[0])); break;
      case '_selectaudiotrack': selectAudio(parseInt(args[0], 10)); break;
      case '_selectsubtitlestrack': selectSubs(parseInt(args[0], 10)); break;
      case '_settingsget': case '_settingsset': case '_exitapp': case '_rebootportal': case '_openwebbrowser':
      case '_openappbyid': case '_showsystemsettings': case '_setstandbymode': case '_openfilebrowser': case '_dispatchappkeyevent':
        post({ t: 'call', n: n.substring(1), a: args });
        break;
      default:
        log('CallSub: no such command ' + n);
    }
    return null;
  }

  function modifiers() {
    return JSON.stringify({
      activePlayer: prefs.player === 'vlc' ? 'vlc_default' : 'exoplayer',
      activeOptions: [],
      options: {
        exoplayer: { hw_acceleration: ['exo_extension_renderer_mode_on', 'exo_extension_renderer_mode_prefer'], supported_aspect_ratio: ASPECTS },
        vlc_default: { hw_acceleration: ['vlc_hw_acceleration_disabled', 'vlc_hw_acceleration_decoding', 'vlc_hw_acceleration_full', 'vlc_hw_acceleration_automatic'], supported_aspect_ratio: ASPECTS }
      }
    });
  }

  function str(a) { return a == null ? null : String(a); }
  var AndroidApp = {
    CallSub: function (name) { return callSub(name, Array.prototype.slice.call(arguments, 2, 6).map(str)); },
    getCurrentTime: function () {
      var sec = Math.floor(positionMs() / 1000);
      if (!cur && !D.positionAsked) { D.positionAsked = true; log('getCurrentTime after stop: ' + sec + ' s'); }
      return sec;
    },
    getVideoPlayerModifiers: function () { return modifiers(); },
    setVideoPlayerModifier: function (s) {
      s = String(s);
      log('setVideoPlayerModifier(' + s + ')');
      var p = /vlc/i.test(s) ? 'vlc' : /exo|native/i.test(s) ? 'auto' : null;
      if (p) { prefs.player = p; post({ t: 'player', v: p }); }
      return '';
    },
    setDeviceUID: function (uid) { post({ t: 'call', n: 'setdeviceuid', a: [str(uid)] }); return true; },
    isNewerVersion: function () { return false; },
    volumeRaise: function () { setVolume(prefs.volume + 5); return true; },
    volumeLower: function () { setVolume(prefs.volume - 5); return true; },
    getSpeechAvailability: function () { return 'false'; },
    startSpeech: function () { return ''; },
    stopSpeech: function () { return ''; },
    cancelSpeech: function () { return ''; },
    startSpeechRecognition: function () { },
    downloadAppUpdate: function () { return "{error:'Updates come with Dinbox for Windows'}"; },
    updateApp: function () { return "{error:'Updates come with Dinbox for Windows'}"; },
    installAppUpdate: function () { return "{error:'Updates come with Dinbox for Windows'}"; },
    launchSberPayDialog: function () { },
    openExternalDeepLink: function (url) { post({ t: 'call', n: 'openwebbrowser', a: [str(url)] }); return true; },
    showAppsList: function () { },
    statisticPayTv: function () { log('statisticPayTv(' + arguments.length + ' values)'); },
    statisticPlayChannel: function (a, b) { log('statisticPlayChannel(' + a + ', ' + b + ')'); return 0; },
    statisticSearchQuery: function () { log('statisticSearchQuery'); },
    statisticStopChannel: function () { log('statisticStopChannel(' + Array.prototype.slice.call(arguments).join(', ') + ')'); }
  };
  try { Object.defineProperty(window, 'AndroidApp', { value: AndroidApp, writable: false, configurable: false, enumerable: false }); }
  catch (e) { window.AndroidApp = AndroidApp; }

  // ------------------------------------------------------------------ keyboard (remote control keys)

  // Keys the Android app sends to the portal as onAppKeyEvent(code) instead of passing them to the page.
  var KEYS = {
    Escape: 4, BrowserBack: 4, GoBack: 4,
    ContextMenu: 82, F8: 82,
    F1: 183, F2: 184, F3: 185, F4: 186,
    PageUp: 166, PageDown: 167,
    MediaPlayPause: 85, MediaPlay: 85, MediaPause: 85, Pause: 85,
    MediaStop: 86, MediaTrackNext: 87, MediaTrackPrevious: 88, MediaRewind: 89, MediaFastForward: 90,
    MediaRecord: 130, F7: 165, F6: 172, BrowserSearch: 84
  };
  function editable(el) {
    if (!el) return false;
    var tag = (el.tagName || '').toLowerCase();
    if (tag === 'textarea' || el.isContentEditable) return true;
    if (tag !== 'input') return false;
    var type = (el.type || 'text').toLowerCase();
    return ['button', 'checkbox', 'radio', 'submit', 'reset', 'image', 'range', 'color', 'file'].indexOf(type) < 0;
  }
  function stop(e) { e.preventDefault(); e.stopImmediatePropagation(); }
  function appKey(code) { fire('onAppKeyEvent', [code]); }

  var enterDown = 0, enterLong = false;
  window.addEventListener('keydown', function (e) {
    var k = e.key, code = null, host = null, typing = editable(e.target);
    if (k === 'F11' || (k === 'Enter' && e.altKey)) host = 'fullscreen';
    else if (k === 'F12') host = 'menu';
    else if (k === 'F5' || (e.ctrlKey && (k === 'r' || k === 'R'))) host = 'reload';
    else if (prefs.debug && e.ctrlKey && e.shiftKey && (k === 'I' || k === 'i')) host = 'devtools';
    else if (e.ctrlKey && k === 'ArrowLeft') code = 89;
    else if (e.ctrlKey && k === 'ArrowRight') code = 90;
    else if (e.ctrlKey && (k === 'f' || k === 'F')) code = 84;
    else if (KEYS.hasOwnProperty(k)) code = KEYS[k];
    else if (!typing && k === 'Backspace') code = 4;
    else if (!typing && k === ' ') code = 85;
    if (host) { stop(e); if (!e.repeat) post({ t: 'host', a: host }); return; }
    if (code !== null) { stop(e); if (!e.repeat) appKey(code); return; }
    if (k === 'Enter') {   // held OK (0.7 s): onLongKeyEnter(), as on the Android box
      if (!e.repeat) { enterDown = Date.now(); enterLong = false; }
      else if (enterLong) stop(e);
      else if (Date.now() - enterDown >= 700) { enterLong = true; stop(e); fire('onLongKeyEnter'); }
    }
  }, true);
  window.addEventListener('keyup', function (e) {
    if (e.key === 'Enter' && enterLong) { enterLong = false; stop(e); }
  }, true);
  window.addEventListener('mouseup', function (e) {
    if (e.button === 3) { stop(e); appKey(4); }   // the mouse's back button
    else if (e.button === 2 && e.isTrusted && !typingTarget(e.target)) stop(e);
  }, true);
  // Right click = Back (the right button's own presses stay away from the portal).
  window.addEventListener('mousedown', function (e) {
    if (e.button === 2 && e.isTrusted && !typingTarget(e.target)) stop(e);
  }, true);
  window.addEventListener('contextmenu', function (e) {
    if (!e.isTrusted) return;
    e.preventDefault();
    if (typingTarget(e.target)) return;
    e.stopImmediatePropagation();
    appKey(4);
  }, true);
  function typingTarget(el) { return editable(el); }

  // ------------------------------------------------------------------ mouse: no hover, a click selects

  // The portal moves its selection wherever the pointer passes. Here only a click does: the pointer's own
  // hover events stay away from the portal, and a click first tells the portal the pointer is over that item
  // (as if it had moved there), then the click itself goes through and selects it.
  var HOVER = ['mouseover', 'mouseout', 'mouseenter', 'mouseleave', 'mousemove', 'pointerover', 'pointerout', 'pointerenter', 'pointerleave', 'pointermove'];
  function ours(el) { return !!(el && el.closest && el.closest('#dinbox-close')); }
  var hoverAt = null;   // where the portal last heard the pointer was (a click or the wheel); null once it moves
  HOVER.forEach(function (type) {
    window.addEventListener(type, function (e) {
      if (type === 'mousemove') { cursorIdle(); pointerMoved(); if (e.isTrusted && hoverAt && (Math.abs(e.clientX - hoverAt.x) > 2 || Math.abs(e.clientY - hoverAt.y) > 2)) hoverAt = null; }
      if (e.isTrusted && !prefs.hover && !ours(e.target)) e.stopImmediatePropagation();
    }, true);
  });
  window.addEventListener('pointerdown', function (e) {
    if (!e.isTrusted || prefs.hover || ours(e.target) || e.button !== 0) return;
    hoverOver(e);
  }, true);
  // The wheel scrolls the part of the portal under the pointer (the portal turns it into up/down in the part
  // it last saw the pointer over): the first turn after the pointer moved tells the portal where it is.
  window.addEventListener('wheel', function (e) {
    if (!e.isTrusted || prefs.hover || ours(e.target) || hoverAt) return;
    hoverOver(e);
  }, { capture: true, passive: true });
  function hoverOver(e) {
    hoverAt = { x: e.clientX, y: e.clientY };
    var t = e.target, o = { bubbles: true, cancelable: true, view: window, clientX: e.clientX, clientY: e.clientY, screenX: e.screenX, screenY: e.screenY };
    var chain = [];
    for (var n = t; n && n.nodeType === 1; n = n.parentElement) chain.unshift(n);
    try {
      t.dispatchEvent(new MouseEvent('mouseover', o));
      chain.forEach(function (n) { n.dispatchEvent(new MouseEvent('mouseenter', { bubbles: false, cancelable: false, view: window, clientX: e.clientX, clientY: e.clientY })); });
      t.dispatchEvent(new MouseEvent('mousemove', o));
    } catch (x) { }
  }

  // ------------------------------------------------------------------ a close button over the film

  // While a film or channel fills the screen, moving the mouse shows a ✕ (top right) that works as Back.
  var closeBtn = null, closeTimer = 0;
  function closeButton() {
    if (closeBtn) { if (!closeBtn.isConnected && document.documentElement) document.documentElement.appendChild(closeBtn); return closeBtn; }
    if (!document.documentElement) return null;
    closeBtn = document.createElement('div');
    closeBtn.id = 'dinbox-close';
    closeBtn.title = 'Back';
    closeBtn.setAttribute('role', 'button');
    closeBtn.innerHTML = '<svg viewBox="0 0 24 24" width="30" height="30" style="display:block"><path d="M6 6l12 12M18 6L6 18" stroke="#fff" stroke-width="2.6" stroke-linecap="round" fill="none"/></svg>';
    css(closeBtn, { position: 'fixed', top: '26px', right: '26px', width: '60px', height: '60px', 'border-radius': '50%', background: 'rgba(10,15,25,.62)',
      border: '2px solid rgba(255,255,255,.55)', display: 'none', 'align-items': 'center', 'justify-content': 'center', 'z-index': '2147483647',
      cursor: 'pointer', 'pointer-events': 'auto', 'box-sizing': 'border-box', margin: '0', padding: '0', opacity: '1', transform: 'none' });
    ['pointerdown', 'mousedown', 'mouseup', 'pointerup'].forEach(function (type) {
      closeBtn.addEventListener(type, function (e) { e.stopPropagation(); e.preventDefault(); }, true);
    });
    closeBtn.addEventListener('click', function (e) {
      e.stopPropagation(); e.preventDefault();
      hideClose();
      log('close button: Back');
      appKey(4);
    }, true);
    closeBtn.addEventListener('mouseenter', function () { css(closeBtn, { background: 'rgba(230,90,40,.9)' }); });
    closeBtn.addEventListener('mouseleave', function () { css(closeBtn, { background: 'rgba(10,15,25,.62)' }); });
    document.documentElement.appendChild(closeBtn);
    return closeBtn;
  }
  function filmOnScreen() {
    return !!(cur && cur.started && box && box.style.display !== 'none' && layerStyle.w >= 0.9 && layerStyle.h >= 0.9);
  }
  function hideClose() { clearTimeout(closeTimer); if (closeBtn) css(closeBtn, { display: 'none' }); }
  function pointerMoved() {
    if (!filmOnScreen()) { hideClose(); return; }
    var b = closeButton();
    if (!b) return;
    css(b, { display: 'flex' });
    clearTimeout(closeTimer);
    closeTimer = setTimeout(function () { if (!b.matches(':hover')) hideClose(); else pointerMoved(); }, 3000);
  }
  D.closeButton = function () { return closeBtn; };

  // The mouse pointer hides after 3 s without movement in full screen.
  var idleTimer = 0, cursorStyle = null, cursorHidden = false;
  function setCursorHidden(hidden) {
    if (hidden === cursorHidden && cursorStyle) return;   // a mouse move mustn't restyle the page
    if (!cursorStyle) {
      if (!document.documentElement) return;
      cursorStyle = document.createElement('style');
      (document.head || document.documentElement).appendChild(cursorStyle);
    }
    cursorHidden = hidden;
    cursorStyle.textContent = hidden ? '*{cursor:none!important}' : '';
  }
  function cursorIdle() {
    clearTimeout(idleTimer);
    setCursorHidden(false);
    if (prefs.fullscreen || filmOnScreen()) idleTimer = setTimeout(function () { setCursorHidden(!(closeBtn && closeBtn.matches(':hover'))); }, 3000);
  }


  // ------------------------------------------------------------------ start

  // Dinbox is closing while something plays: leave the player the portal's own way first (Back).
  D.leave = function () {
    if (!cur) return false;
    log('closing while playing: Back first, at ' + Math.round(positionMs() / 1000) + ' s');
    appKey(4);
    return true;
  };

  D.state = function () {
    return { engine: cur && cur.engine, started: !!(cur && cur.started), url: cur && cur.url, relayed: !!(cur && cur.src && cur.src !== cur.url && cur.engine !== 'vlc'), tried: cur ? cur.tried.slice() : [], frames: D.frames || 0,
      shape: canvasShape(), layer: { x: layerStyle.x, y: layerStyle.y, w: layerStyle.w, h: layerStyle.h, top: layerStyle.top, shown: !!(box && box.style.display !== 'none') }, aspect: aspect, prefs: prefs, screen: [screenW, screenH] };
  };
  window.addEventListener('pagehide', function () { stopAll(false); });
  post({ t: 'hello', url: location.href, hls: !!Hls, mpegts: !!mpegts });
})();

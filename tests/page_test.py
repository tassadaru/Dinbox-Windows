"""Tests web/shim.js in Google Chrome, without Windows: Playwright loads tests/selftest.html with the same scripts
Dinbox.exe injects, and plays Dinbox.exe's part (DeviceInfo, settings, VLC frames from a test pattern).

  python tests/page_test.py <hls.min.js> <mpegts.js> [out-folder]

Needs Python Playwright, Google Chrome and ffmpeg. On Windows, tests/selftest.ps1 runs the real Dinbox.exe."""
import functools, http.server, json, os, re, subprocess, sys, threading

here = os.path.dirname(os.path.abspath(__file__))
root = os.path.dirname(here)
hls_js, mpegts_js = sys.argv[1], sys.argv[2]
out = OUT_DIR = os.path.abspath(sys.argv[3] if len(sys.argv) > 3 else os.path.join(root, 'build', 'page-test'))
os.makedirs(out, exist_ok=True)


def make_media(folder):
    os.makedirs(os.path.join(folder, 'hls'), exist_ok=True)
    src = ['-f', 'lavfi', '-i', 'testsrc2=size=1280x720:rate=25', '-f', 'lavfi', '-i', 'sine=frequency=440:sample_rate=48000', '-t', '12']
    jobs = [
        (os.path.join(folder, 'hls', 'index.m3u8'), ['-c:v', 'libx264', '-preset', 'veryfast', '-pix_fmt', 'yuv420p', '-g', '25', '-c:a', 'aac', '-f', 'hls', '-hls_time', '2', '-hls_playlist_type', 'vod']),
        (os.path.join(folder, 'h264.ts'), ['-c:v', 'libx264', '-preset', 'veryfast', '-pix_fmt', 'yuv420p', '-g', '25', '-c:a', 'aac', '-f', 'mpegts']),
        (os.path.join(folder, 'mpeg2.ts'), ['-c:v', 'mpeg2video', '-q:v', '4', '-c:a', 'mp2', '-f', 'mpegts']),
        (os.path.join(folder, 'sd169.ts'), ['-vf', 'setsar=64/45', '-c:v', 'mpeg2video', '-q:v', '4', '-aspect', '16:9', '-c:a', 'mp2', '-b:a', '192k', '-f', 'mpegts']),
    ]
    sd = ['-f', 'lavfi', '-i', 'testsrc2=size=720x576:rate=25', '-f', 'lavfi', '-i', 'sine=frequency=330:sample_rate=48000', '-t', '12']
    for target, codec in jobs:
        if not os.path.exists(target):
            subprocess.run(['ffmpeg', '-v', 'error', '-y'] + (sd if 'sd169' in target else src) + codec + [target], check=True)
    # a stream with two qualities (180p and 720p), as a multi-quality channel
    if not os.path.exists(os.path.join(folder, 'abr', 'master.m3u8')):
        os.makedirs(os.path.join(folder, 'abr'), exist_ok=True)
        subprocess.run(['ffmpeg', '-v', 'error', '-y'] + ['-f', 'lavfi', '-i', 'testsrc2=size=1280x720:rate=25', '-f', 'lavfi', '-i', 'sine=frequency=440:sample_rate=48000', '-t', '12', '-filter_complex', '[0:v]split=2[a][b];[a]scale=320:180[lo];[b]scale=1280:720[hi]', '-map', '[lo]', '-map', '1:a', '-map', '[hi]', '-map', '1:a', '-c:v', 'libx264', '-preset', 'veryfast', '-pix_fmt', 'yuv420p', '-g', '25', '-b:v:0', '300k', '-b:v:1', '2500k', '-c:a', 'aac', '-f', 'hls', '-hls_time', '2', '-hls_playlist_type', 'vod', '-master_pl_name', 'master.m3u8', '-hls_segment_filename', 'abr/v%v_%03d.ts', '-var_stream_map', 'v:0,a:0 v:1,a:1', 'abr/v%v.m3u8'], check=True, cwd=folder)


def page_scripts():
    """The same text MainForm.PageScripts() injects."""
    parts = ["(function(){if(window.top!==window)return;try{var n=performance.getEntriesByType('navigation')[0];if(n&&n.responseStatus>=400)return;}catch(e){}if(/^\\/cdn-cgi\\//.test(location.pathname))return;\n"]
    for path, g in ((hls_js, 'Hls'), (mpegts_js, 'mpegts')):
        code = re.sub(r'//# sourceMappingURL=\S*', '', open(path, encoding='utf-8').read())
        parts.append("(function(){if(window.top!==window||window.__dinbox)return;var had=Object.prototype.hasOwnProperty.call(window,'%s'),old=window.%s;var exports,module,define;\n" % (g, g))
        parts.append(code)
        parts.append("\n;var L=window.__dinboxLibs=window.__dinboxLibs||{};L.%s=window.%s;if(had)window.%s=old;else try{delete window.%s;}catch(e){window.%s=undefined;}}).call(window);\n" % (g, g, g, g, g))
    parts.append(open(os.path.join(root, 'web', 'shim.js'), encoding='utf-8').read())
    parts.append("\n})();\n")
    return ''.join(parts)


# Dinbox.exe's part, in the page: answers the bridge and sends VLC "frames" (a moving test pattern).
FAKE_HOST = r"""
(function(){
  var listeners = {message: [], sharedbufferreceived: []}, settings = {}, vlcTimer = 0;
  function deliver(type, ev) { setTimeout(function(){ listeners[type].forEach(function(f){ f(ev); }); }, 0); }
  function toPage(o) { deliver('message', {data: JSON.parse(JSON.stringify(o))}); }
  function vlcLoad(m) {
    clearInterval(vlcTimer);
    var w = 640, h = 360, bytes = w*h*4, buf = new ArrayBuffer(bytes*3), px = new Uint8Array(buf), n = 0;
    deliver('sharedbufferreceived', {additionalData: {kind: 'vlc-frames', w: w, h: h, slots: 3, id: 7}, getBuffer: function(){ return buf; }});
    setTimeout(function(){ toPage({t: 'vlc', e: 'start', gen: m.gen, len: 0}); }, 600);
    vlcTimer = setInterval(function(){
      var s = n % 3, o = s*bytes;
      for (var y = 0; y < h; y++) for (var x = 0; x < w; x++) { var i = o + (y*w + x)*4; px[i] = (x + n*4) & 255; px[i+1] = y*255/h; px[i+2] = 160; px[i+3] = 255; }
      toPage({t: 'vf', id: 7, s: s}); n++;
    }, 40);
  }
  window.__hostLog = []; window.__selftestQueue = [];
  window.__shotDone = function(name){ toPage({t: 'selftest-shot', name: name}); };
  window.chrome = window.chrome || {};
  window.chrome.webview = {
    addEventListener: function(t, f){ (listeners[t] = listeners[t] || []).push(f); },
    removeEventListener: function(){},
    releaseBuffer: function(){},
    postMessage: function(m){
      m = JSON.parse(JSON.stringify(m));
      window.__hostLog.push(m);
      if (m.t === 'call' && m.n === 'deviceinfo') toPage({t: 'cb', id: m.a[0], v: JSON.stringify({Common: {brand: 'Dinbox'}, Device: {DeviceId: 'abc', Serial: 'S'}, Screen: {Width: m.a[1], Height: m.a[2]}, DevInfo: {MacAddress: '02:00:00:00:00:01'}})});
      else if (m.t === 'call' && m.n === 'settingsset') settings[m.a[0]] = m.a[1];
      else if (m.t === 'call' && m.n === 'settingsget') toPage({t: 'cb', id: m.a[0], v: settings[m.a[1]] || ''});
      else if (m.t === 'vlc' && m.a === 'load') vlcLoad(m);
      else if (m.t === 'vlc' && m.a === 'stop') clearInterval(vlcTimer);
      else if (m.t === 'player') toPage({t: 'prefs', player: m.v});
      else if (m.t === 'hello') toPage({t: 'prefs', player: 'auto', volume: 100, fullscreen: false, debug: true, version: '0.0.0-test'});
      else if (m.t === 'selftest') window.__selftestQueue.push(m);
      // Dinbox.exe's background check (Clearance.cs), played by a cookie: Cloudflare's clearance is back
      else if (m.t === 'clearance') setTimeout(function(){ document.cookie = 'cf_clearance=ok; path=/'; toPage({t: 'cleared', ok: true}); }, 700);
    }
  };
})();
"""


def mouse_checks(page):
    """Real mouse input: hovering doesn't reach the portal, a click selects what's under the pointer, and
    the close button appears over a playing film and works as Back."""
    out = []
    page.evaluate('''() => {
      window.__m = [];
      document.querySelectorAll('.mtest').forEach(e => e.remove());
      [['A', 300], ['B', 700]].forEach(([id, x]) => {
        const d = document.createElement('div');
        d.className = 'mtest'; d.id = 'm' + id;
        d.style.cssText = 'position:fixed;left:' + x + 'px;top:420px;width:180px;height:90px;background:#246;z-index:10';
        ['mouseover', 'mouseenter', 'mousemove', 'click'].forEach(t => d.addEventListener(t, () => window.__m.push(id + ':' + t)));
        document.body.appendChild(d);
      });
    }''')
    page.mouse.move(390, 465)
    page.mouse.move(395, 470)
    page.wait_for_timeout(200)
    hovered = page.evaluate('window.__m.slice()')
    page.mouse.click(790, 465)
    page.wait_for_timeout(200)
    clicked = page.evaluate('window.__m.slice()')
    out.append(('Hovering with the mouse selects nothing', hovered == [], str(hovered)))
    want = clicked[:1] == ['B:mouseover'] and 'B:click' in clicked and not any(e.startswith('A:') for e in clicked)
    out.append(('A click selects what is under the pointer', want, str(clicked)))
    page.evaluate("window.__m = []; window.__k0 = keys.length")
    page.mouse.click(790, 465, button='right')
    page.wait_for_timeout(200)
    right = page.evaluate('[keys.slice(window.__k0), window.__m.slice()]')
    out.append(('A right click is Back', right[0] == [4] and not any(e.endswith(':click') for e in right[1]), str(right)))
    # The wheel over the titles scrolls the titles (a portal-like page: hovering a part focuses it, the wheel
    # moves the selection in the focused part), not the menu on the left that had the focus.
    page.evaluate('''() => {
      window.__w = { focus: 'menu', menu: 0, titles: 0 };
      [['A', 'menu'], ['B', 'titles']].forEach(([id, part]) => document.getElementById('m' + id).addEventListener('mouseover', () => { window.__w.focus = part; }));
      if (!window.__wheelHooked) { window.__wheelHooked = 1; document.addEventListener('wheel', e => { window.__w[window.__w.focus] += e.deltaY > 0 ? 1 : -1; }); }
    }''')
    page.mouse.move(600, 300)
    page.mouse.move(790, 465)
    for _ in range(3):
        page.mouse.wheel(0, 100)
        page.wait_for_timeout(120)
    w = page.evaluate('Object.assign({}, window.__w)')
    out.append(('The wheel scrolls the part under the pointer', w == {'focus': 'titles', 'menu': 0, 'titles': 3}, str(w)))
    page.evaluate("document.querySelectorAll('.mtest').forEach(e => e.remove())")
    # The close button over a playing film
    page.evaluate('''() => { window.__keys0 = keys.length; window.__t0 = Date.now(); AndroidApp.CallSub('VideoLoadChannel', true, media + 'hls/index.m3u8'); }''')
    page.wait_for_function('events.some(e => e.n === "onVideoStart" && e.at >= window.__t0)', timeout=30000)
    page.wait_for_timeout(500)
    page.mouse.move(600, 300)
    page.mouse.move(610, 310)
    page.wait_for_timeout(300)
    shown = page.evaluate("(() => { const b = document.getElementById('dinbox-close'); return !!b && getComputedStyle(b).display !== 'none'; })()")
    page.screenshot(path=os.path.join(OUT_DIR, 'close-button.png'))
    box = page.evaluate("(() => { const b = document.getElementById('dinbox-close'); if (!b) return null; const r = b.getBoundingClientRect(); return [r.x + r.width / 2, r.y + r.height / 2]; })()")
    if box:
        page.mouse.click(box[0], box[1])
        page.wait_for_timeout(300)
    back = page.evaluate('keys.slice(window.__keys0)')
    out.append(('A close button over the film works as Back', bool(shown and back == [4]), 'shown %s, keys %s' % (shown, back)))
    page.wait_for_timeout(3600)
    hidden = page.evaluate("(() => { const b = document.getElementById('dinbox-close'); return !b || getComputedStyle(b).display === 'none'; })()")
    page.evaluate("AndroidApp.CallSub('VideoStop', true)")
    out.append(('The close button hides by itself', hidden, ''))
    return out


def main():
    from playwright.sync_api import sync_playwright
    media = os.path.join(out, 'site', 'media')
    make_media(media)
    site = os.path.join(out, 'site')
    for name in ('selftest.html', 'challenge.html'):
        with open(os.path.join(here, name), 'rb') as f, open(os.path.join(site, name), 'wb') as g:
            g.write(f.read())
    import socket, time
    sock = socket.socket(); sock.bind(('127.0.0.1', 0)); port = sock.getsockname()[1]; sock.close()
    server = subprocess.Popen([sys.executable, os.path.join(here, 'serve.py'), site, str(port)], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    import atexit
    atexit.register(server.kill)
    time.sleep(1)
    url = 'http://127.0.0.1:%d/selftest.html' % port
    result = {}
    with sync_playwright() as p:
        browser = p.chromium.launch(channel='chrome', args=['--autoplay-policy=no-user-gesture-required'])
        page = browser.new_page(viewport={'width': 1280, 'height': 720})
        page.on('console', lambda m: print('console:', m.text) if m.type in ('error', 'warning') else None)

        page.add_init_script(FAKE_HOST)
        page.add_init_script(page_scripts())
        page.goto(url)
        last = ''
        for _ in range(3000):   # up to ~10 minutes
            page.wait_for_timeout(200)
            m = page.evaluate('window.__selftestQueue && window.__selftestQueue.shift() || null')
            stepText = page.evaluate('(document.getElementById("step")||{}).textContent')
            if stepText != last:
                print('step:', stepText, flush=True)
                last = stepText
            if not m:
                continue
            if m.get('a') == 'shot':
                page.screenshot(path=os.path.join(out, m['name'] + '.png'))
                page.evaluate('window.__shotDone(%s)' % json.dumps(m['name']))
            elif m.get('a') == 'done':
                result.update(m)
                break
        mouse = mouse_checks(page)
        logs = page.evaluate('window.__hostLog.filter(function(m){return m.t==="log"}).map(function(m){return m.m})')
        # A page sent with HTTP 403 (a site's check page) must be left alone.
        page.goto('http://127.0.0.1:%d/challenge.html' % port)
        page.wait_for_timeout(1500)
        check = page.evaluate('window.__hostLog.filter(function(m){return m.a==="challenge"}).pop() || null')
        browser.close()
    server.terminate()
    if result.get('report') is not None:
        for name, ok, detail in mouse:
            result['report'].setdefault('results', []).append({'name': name, 'ok': ok, 'detail': detail})
            result['ok'] = bool(result.get('ok')) and ok
        leaked = [m for m in logs if 'selftest-secret' in m or 'selftest-token' in m]
        result['report'].setdefault('results', []).append({'name': 'The log holds no saved settings or stream tokens', 'ok': not leaked, 'detail': '; '.join(leaked)[:200]})
        result['ok'] = bool(result.get('ok')) and not leaked
        ok = bool(check and check.get('ok'))
        result['report'].setdefault('results', []).append({'name': "A server's check page is left alone", 'ok': ok, 'detail': check and check.get('detail')})
        result['ok'] = bool(result.get('ok')) and ok
    report = result.get('report', {})
    with open(os.path.join(out, 'report.json'), 'w') as f:
        json.dump({'report': report, 'log': logs}, f, indent=1)
    for r in report.get('results', []):
        print(('PASS ' if r['ok'] else 'FAIL ') + r['name'] + ': ' + str(r.get('detail', '')))
    print('page log:\n  ' + '\n  '.join(logs[-40:]))
    sys.exit(0 if result.get('ok') else 1)


main()

"""Test server for tests/selftest.ps1: serves the test videos like a provider's stream server (no cross-site
headers, so only Dinbox's relay can play them in the browser player), answers /ua with the browser's user
agent, and sends challenge.html with HTTP 403, the way a site's "Verify you are human" page arrives.
/api/... plays Cloudflare's clearance running out (403 and a check page until its cookie is set).

  python tests/serve.py <folder> <port>"""
import http.server, os, sys

root, port = sys.argv[1], int(sys.argv[2])


class Handler(http.server.SimpleHTTPRequestHandler):
    def __init__(self, *a, **k):
        super().__init__(*a, directory=root, **k)

    def send_body(self, code, body, kind, cors=False):
        self.send_response(code)
        self.send_header('Content-Type', kind)
        self.send_header('Content-Length', str(len(body)))
        if cors:
            self.send_header('Access-Control-Allow-Origin', '*')
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        path = self.path.split('?')[0]
        if path == '/ua':
            return self.send_body(200, (self.headers.get('User-Agent') or '').encode(), 'text/plain', cors=True)
        if path == '/challenge.html':
            with open(os.path.join(root, 'challenge.html'), 'rb') as f:
                return self.send_body(403, f.read(), 'text/html; charset=utf-8')
        # Cloudflare's 30 minutes, played: without its cookie the portal's server calls get 403 and the check page,
        # which sets the cookie and loads the address again (Dinbox.exe's background view opens the health check).
        cleared = 'cf_clearance=ok' in (self.headers.get('Cookie') or '')
        if path.startswith('/api/'):
            if path == '/api/tvmiddleware/api/health/check/':
                with open(os.path.join(root, 'clearance-visits.txt'), 'a', encoding='utf-8') as f:
                    f.write(('200' if cleared else '403') + '\n')
            if cleared and path == '/api/channel/url/':   # a fresh stream link each time, as the portal's channel/url
                Handler.links = getattr(Handler, 'links', 0) + 1
                host = self.headers.get('Host') or '127.0.0.1'
                body = '{"error":0,"url":"http:\\/\\/%s\\/media\\/hls\\/index.m3u8?n=%d"}' % (host, Handler.links)
                return self.send_body(200, body.encode(), 'application/json')
            if cleared:
                return self.send_body(200, b'{"error":0,"value":42}', 'application/json')
            page = b'<!doctype html><title>Just a moment...</title><p>Checking (cf_chl_test)</p><script>document.cookie="cf_clearance=ok; path=/";setTimeout(function(){location.reload()},400)</script>'
            self.send_response(403)
            self.send_header('Content-Type', 'text/html; charset=utf-8')
            self.send_header('cf-mitigated', 'challenge')
            self.send_header('Content-Length', str(len(page)))
            self.end_headers()
            return self.wfile.write(page)
        # A live channel: a sliding playlist of 2 s pieces (8 in the list) that starts at the first request, with the
        # provider's cut played 14-20 s later (the playlist answers HTTP 402, as the provider every 2 hours).
        if path == '/media/live/index.m3u8':
            import time
            now = time.time()
            if getattr(Handler, 'live0', None) is None: Handler.live0 = now
            t = now - Handler.live0
            if 14 <= t < 20:
                return self.send_body(402, b'Payment Required', 'text/plain')
            n = min(30, int(t / 2) + 8)
            lines = ['#EXTM3U', '#EXT-X-VERSION:3', '#EXT-X-TARGETDURATION:2', '#EXT-X-MEDIA-SEQUENCE:%d' % (n - 8)]
            for i in range(n - 8, n):
                lines += ['#EXTINF:2.000,', 's%03d.ts' % i]
            return self.send_body(200, ('\n'.join(lines) + '\n').encode(), 'application/vnd.apple.mpegurl')
        if path.startswith('/media/'):   # who asked for the video: the browser, the relay or VLC
            with open(os.path.join(root, 'media-requests.txt'), 'a', encoding='utf-8') as f:
                f.write((self.headers.get('User-Agent') or '') + '\n')
        # "Range: bytes=N-" or "bytes=N-M" on a file (the updater carrying on, the relay asking parts)
        rng = self.headers.get('Range') or ''
        full = os.path.join(root, path.lstrip('/').replace('/', os.sep))
        m = __import__('re').match(r'bytes=(\d+)-(\d*)$', rng)
        if m and os.path.isfile(full):
            data = open(full, 'rb').read()
            start = int(m.group(1))
            if m.group(2): data = data[:int(m.group(2)) + 1]   # a closed range: up to its end
            total = os.path.getsize(full)
            if start < len(data):
                self.send_response(206)
                self.send_header('Content-Type', 'application/octet-stream')
                self.send_header('Content-Range', 'bytes %d-%d/%d' % (start, len(data) - 1, total))
                self.send_header('Content-Length', str(len(data) - start))
                self.end_headers()
                return self.wfile.write(data[start:])
        return super().do_GET()

    def log_message(self, *a):
        pass


http.server.ThreadingHTTPServer(('127.0.0.1', port), Handler).serve_forever()

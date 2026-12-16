"""Test server for tests/selftest.ps1: serves the test videos like a provider's stream server (no cross-site
headers, so only Dinbox's relay can play them in the browser player), answers /ua with the browser's user
agent, and sends challenge.html with HTTP 403, the way a site's "Verify you are human" page arrives.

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
        if path.startswith('/media/'):   # who asked for the video: the browser, the relay or VLC
            with open(os.path.join(root, 'media-requests.txt'), 'a', encoding='utf-8') as f:
                f.write((self.headers.get('User-Agent') or '') + '\n')
        return super().do_GET()

    def log_message(self, *a):
        pass


http.server.ThreadingHTTPServer(('127.0.0.1', port), Handler).serve_forever()

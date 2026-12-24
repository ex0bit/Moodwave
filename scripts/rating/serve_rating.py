"""Serve the rating page on localhost (default port 5100), e.g. behind a cloudflared tunnel for a friend.

  python3 ../Moodwave-data/research/scripts/rating/build_rating_page.py   # build the page first
  python3 scripts/rating/serve_rating.py [--port 5100]

Prints a share link with a random token (new each start). Only that link works: the page is served at
/r/<token>/ and answers are accepted only with the token. "Send answers" on the page posts the rater's export to
/r/<token>/answers; each send is stored as Moodwave-data/ratings/incoming/<rater>-<time>.json (private).
Binds to 127.0.0.1 only; cloudflared forwards to it. Note: the page contains your library (album names, plays).
"""
import argparse, json, re, secrets, sys, pathlib
from datetime import datetime
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
sys.path[:0] = [str(p) for p in pathlib.Path(__file__).resolve().parents[1].iterdir() if p.is_dir()]  # scripts/*
from moodwave_paths import RATING_OUT, RATINGS

ap = argparse.ArgumentParser()
ap.add_argument("--port", type=int, default=5100)
ap.add_argument("--token", help="fixed token instead of a random one (keeps old links working)")
args = ap.parse_args()
PAGE = RATING_OUT / "rating_page.html"
INCOMING = RATINGS / "incoming"
INCOMING.mkdir(parents=True, exist_ok=True)
TOKEN = args.token or secrets.token_urlsafe(9)
MAX_BODY = 4 * 1024 * 1024
if not PAGE.exists():
    sys.exit("No page yet: build it in Moodwave-data first.")


class H(BaseHTTPRequestHandler):
    def _send(self, code, body=b"", ctype="text/plain; charset=utf-8"):
        self.send_response(code)
        self.send_header("Content-Type", ctype)
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-store")
        self.send_header("X-Robots-Tag", "noindex")
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        path = self.path.split("?")[0]
        if path in (f"/r/{TOKEN}", f"/r/{TOKEN}/"):
            if path.endswith(TOKEN):
                self.send_response(301); self.send_header("Location", f"/r/{TOKEN}/"); self.end_headers(); return
            return self._send(200, PAGE.read_bytes(), "text/html; charset=utf-8")   # read fresh: rebuilds show up
        self._send(404, b"not found")

    def do_POST(self):
        if self.path.split("?")[0] != f"/r/{TOKEN}/answers":
            return self._send(404, b"not found")
        n = int(self.headers.get("Content-Length") or 0)
        if n <= 0 or n > MAX_BODY:
            return self._send(413, b"too large")
        try:
            d = json.loads(self.rfile.read(n))
            assert d.get("format") == "moodwave-rating-v0"
        except Exception:
            return self._send(400, b"not a rating export")
        rater = re.sub(r"[^a-z0-9_-]+", "-", (d.get("rater") or "anonymous").lower()).strip("-")[:32] or "anonymous"
        f = INCOMING / f"{rater}-{datetime.now():%Y%m%d-%H%M%S}.json"
        f.write_text(json.dumps(d, ensure_ascii=False), encoding="utf-8")
        print(f"  answers from {rater}: {sum(len(v) for v in d['placements'].values())} placements -> {f.name}", flush=True)
        self._send(200, b'{"ok":true}', "application/json")

    def log_message(self, fmt, *a):   # quiet: only our own lines
        pass


print(f"Serving {PAGE.name} on http://127.0.0.1:{args.port}/r/{TOKEN}/")
print(f"Share link: https://<your tunnel host>/r/{TOKEN}/   (Ctrl+C to stop)")
ThreadingHTTPServer(("127.0.0.1", args.port), H).serve_forever()

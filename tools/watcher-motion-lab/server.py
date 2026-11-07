#!/usr/bin/env python3
"""Local-only authoring UI. Unity consumes a fixed JSON mailbox; no command execution."""
import argparse, json, math, os, threading, time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2]
WEB = Path(__file__).resolve().parent
BOX = ROOT / "Library/WatcherMotionLab"
LIMITS = {
    "stride": (.65, 1.25), "lift": (.015, .18), "contact": (.5, .8),
    "bob": (0, .06), "sway": (0, .4), "twist": (0, 12), "lean": (0, 15),
    "arms": (0, 45), "elbow": (5, 65), "asymmetry": (-.3, .3),
    "shoulderTilt": (-8, 8), "headLag": (.04, .4), "headTravel": (0, .15)}
lock = threading.Lock()

def validate(value):
    if not isinstance(value, dict) or value.get("action", "update") not in ("start", "stop", "update", "save"):
        raise ValueError("Unknown action")
    style = value.get("style")
    if not isinstance(style, dict) or set(style) != set(LIMITS):
        raise ValueError("A complete gait profile is required")
    for key, (lo, hi) in LIMITS.items():
        n = style[key]
        if isinstance(n, bool) or not isinstance(n, (int, float)) or not math.isfinite(n):
            raise ValueError("Invalid " + key)
        style[key] = max(lo, min(hi, n))
    out = {"action": value.get("action", "update"), "style": style, "paused": bool(value.get("paused", False))}
    for key, lo, hi, default in (("speed", 0, 2.5, 1), ("playback", .1, 1.5, 1),
                                  ("azimuth", -180, 180, 25), ("elevation", -10, 45, 8), ("zoom", 2, 5, 3.3)):
        n = value.get(key, default)
        if not isinstance(n, (int, float)) or not math.isfinite(n):
            raise ValueError("Invalid " + key)
        out[key] = max(lo, min(hi, n))
    return out

class Handler(BaseHTTPRequestHandler):
    def send(self, code, data, mime="application/json"):
        self.send_response(code)
        self.send_header("Content-Type", mime)
        self.send_header("Cache-Control", "no-store")
        self.send_header("X-Content-Type-Options", "nosniff")
        self.end_headers()
        self.wfile.write(data)

    def do_GET(self):
        path = self.path.split("?")[0]
        choices = {"/": (WEB / "index.html", "text/html; charset=utf-8"),
                   "/frame.jpg": (BOX / "frame.jpg", "image/jpeg")}
        if path == "/api/status":
            try:
                data = json.loads((BOX / "status.json").read_text())
                data["fresh"] = time.time() - (BOX / "status.json").stat().st_mtime < 3
                self.send(200, json.dumps(data).encode())
            except (OSError, ValueError):
                self.send(200, b'{"active":false,"fresh":false,"message":"Unity preview is not running"}')
        elif path in choices:
            file, mime = choices[path]
            try: self.send(200, file.read_bytes(), mime)
            except OSError: self.send(404, b'{}')
        else: self.send(404, b'{}')

    def do_POST(self):
        if self.path != "/api/control":
            self.send(404, b'{}'); return
        # Browser requests must originate from this loopback page.
        origin = self.headers.get("Origin")
        allowed = ("http://127.0.0.1:" + str(self.server.server_port), "http://localhost:" + str(self.server.server_port))
        if origin and origin not in allowed:
            self.send(403, b'{}'); return
        try:
            length = int(self.headers.get("Content-Length", 0))
            if not 0 < length <= 16384: raise ValueError("Invalid payload size")
            value = validate(json.loads(self.rfile.read(length)))
            with lock:
                value["revision"] = time.time_ns() // 1000
                BOX.mkdir(parents=True, exist_ok=True)
                destination = BOX / ("save.json" if value["action"] == "save" else "request.json")
                tmp = destination.with_suffix(".json.tmp")
                tmp.write_text(json.dumps(value, allow_nan=False))
                os.replace(tmp, destination)
            self.send(200, json.dumps({"revision": value["revision"]}).encode())
        except (ValueError, TypeError, KeyError) as e:
            self.send(400, json.dumps({"error": str(e)}).encode())

    def log_message(self, *_): pass

if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--port", type=int, default=8766)
    args = parser.parse_args()
    print("Watcher Motion Lab: http://127.0.0.1:%d" % args.port, flush=True)
    ThreadingHTTPServer(("127.0.0.1", args.port), Handler).serve_forever()

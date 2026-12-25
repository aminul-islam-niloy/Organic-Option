"""Live page with the state of the work: http://localhost:4300 (only on this computer, nothing is sent anywhere).

    python scripts/status_monitor.py [--open]                  start the page (it reads the tracker again every few seconds)
    python scripts/status_monitor.py now "title" ["detail"]    what is being worked on now
    python scripts/status_monitor.py step "title" doing|done|todo|waiting ["note"]    a line of the plan of this session
    python scripts/status_monitor.py reset                     forget the plan (a new session begins)

The numbers come from docs/TASK_TRACKER.md through tracker_status.py. The plan of the session is kept in logs/session.json
(not in git). No packages needed.
"""
import collections, ctypes, http.server, json, pathlib, socket, sys, time, webbrowser
from concurrent.futures import ThreadPoolExecutor

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import tracker_status as tracker

PORT = 4300
SESSION = tracker.TRACKER.parent.parent / "logs" / "session.json"
SERVERS = [("API", 5002), ("Customer app", 4201), ("Farmer app", 4202), ("Rider app", 4203), ("Admin app", 4204), ("Keycloak", 8180),
           ("PostgreSQL", 5432), ("File storage", 8333), ("Mail inbox", 8025), ("Road router", 5005)]
STEPS = ("doing", "todo", "waiting", "done")


def session():
    try:
        return json.loads(SESSION.read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return {}


def save(data):
    SESSION.parent.mkdir(exist_ok=True)
    part = SESSION.with_suffix(".part")
    part.write_text(json.dumps(data, ensure_ascii=False, indent=1), encoding="utf-8")
    part.replace(SESSION)  # the page never reads half a file


def counts():
    return collections.Counter(r["status"] for r in tracker.read(tracker.TRACKER)[0])


def open_session():
    data = session()
    if not data.get("started"):
        data = {"started": time.time(), "doneAtStart": counts()["done"], "steps": []}
    return data


def answers(port):
    for family, host in ((socket.AF_INET, "127.0.0.1"), (socket.AF_INET6, "::1")):
        with socket.socket(family, socket.SOCK_STREAM) as s:
            s.settimeout(0.4)
            if s.connect_ex((host, port)) == 0: return True
    return False


def memory():
    class Status(ctypes.Structure):
        _fields_ = [("size", ctypes.c_ulong), ("load", ctypes.c_ulong)] + [(n, ctypes.c_ulonglong) for n in ("total", "free", "a", "b", "c", "d", "e")]
    if sys.platform != "win32": return None
    m = Status(); m.size = ctypes.sizeof(m)
    ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(m))
    return {"free": round(m.free / 2**30, 1), "total": round(m.total / 2**30, 1)}


def state():
    rows, mistakes = tracker.read(tracker.TRACKER)
    line = lambda c: dict(zip(("rows", "done", "untested", "progress", "todo", "deferred"), tracker.line_of("", c)[1:7]))
    areas = collections.defaultdict(collections.Counter)
    for r in rows: areas[tracker.AREA.get(r["area"], r["area"])][r["status"]] += 1
    order = {s: i for i, s in enumerate(tracker.OPEN)}
    pick = lambda r: {k: r[k] for k in ("id", "status", "priority", "text", "notes")}
    with ThreadPoolExecutor(len(SERVERS)) as pool: up = list(pool.map(lambda s: answers(s[1]), SERVERS))
    return {"time": time.time(), "tracker": tracker.TRACKER.stat().st_mtime, "total": line(collections.Counter(r["status"] for r in rows)),
            "areas": [{"name": n, **line(c)} for n, c in sorted(areas.items(), key=lambda a: -sum(a[1].values()))],
            "open": [pick(r) for r in sorted((r for r in rows if r["status"] != "done"), key=lambda r: (order[r["status"]], r["priority"], r["line"]))],
            "mistakes": mistakes, "session": session(), "memory": memory(),
            "servers": [{"name": n, "port": p, "up": u} for (n, p), u in zip(SERVERS, up)]}


class Page(http.server.BaseHTTPRequestHandler):
    def do_GET(self):
        # Only for a browser on this computer: another site cannot read the page through a name that points here.
        if self.headers.get("Host", "").rsplit(":", 1)[0] not in ("localhost", "127.0.0.1"): return self.send_error(403)
        if self.path.split("?")[0] == "/data": kind, body = "application/json", json.dumps(state(), ensure_ascii=False)
        elif self.path == "/": kind, body = "text/html", pathlib.Path(__file__).with_name("status_monitor.html").read_text(encoding="utf-8")
        else: return self.send_error(404)
        body = body.encode()
        self.send_response(200)
        for name, value in (("Content-Type", f"{kind}; charset=utf-8"), ("Content-Length", str(len(body))), ("Cache-Control", "no-store")): self.send_header(name, value)
        self.end_headers()
        self.wfile.write(body)

    def log_message(self, *_): pass


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    todo, *rest = [a for a in sys.argv[1:] if a != "--open"] or [None]
    if todo is None:
        if answers(PORT): print(f"already running: http://localhost:{PORT}")
        if "--open" in sys.argv: webbrowser.open(f"http://localhost:{PORT}")
        if not answers(PORT):
            print(f"http://localhost:{PORT}", flush=True)
            http.server.ThreadingHTTPServer(("127.0.0.1", PORT), Page).serve_forever()
    elif todo == "reset": SESSION.unlink(missing_ok=True)
    elif todo == "now" and rest:
        data = open_session()
        data["now"] = {"title": rest[0], "detail": rest[1] if len(rest) > 1 else "", "since": time.time()}
        save(data)
    elif todo == "step" and len(rest) > 1 and rest[1] in STEPS:
        data = open_session()
        step = next((s for s in data["steps"] if s["title"] == rest[0]), None)
        if step is None: data["steps"].append(step := {"title": rest[0]})
        step.update(status=rest[1], changed=time.time())
        if len(rest) > 2: step["note"] = rest[2]
        save(data)
    else:
        print(__doc__); return 1


if __name__ == "__main__":
    sys.exit(main())

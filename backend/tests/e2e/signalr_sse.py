"""Minimal SignalR client for the e2e scripts (standard library only): Server-Sent Events transport + JSON protocol.

    hub = HubClient("http://localhost:5001", token).start()
    event = hub.wait("OrderStatusChanged", lambda p: p["orderId"] == order_id, seconds=10)
    hub.close()

Received invocations are kept in `hub.events` as (target, first argument) so a check can also look back.
"""
import json, threading, time, urllib.request

RS = "\x1e"  # SignalR record separator


class HubClient:
    def __init__(self, base_url, token, path="/hubs/notify"):
        self.url = base_url.rstrip("/") + path
        self.token = token
        self.events = []
        self._lock = threading.Condition()
        self._response = None
        self._closed = False

    def _request(self, url, data=None, accept=None, content_type=None):
        req = urllib.request.Request(url, data=data, method="POST" if data is not None else "GET")
        req.add_header("Authorization", f"Bearer {self.token}")
        if accept: req.add_header("Accept", accept)
        if content_type: req.add_header("Content-Type", content_type)
        return req

    def start(self, seconds=10):
        with urllib.request.urlopen(self._request(f"{self.url}/negotiate?negotiateVersion=1", data=b""), timeout=seconds) as r:
            negotiation = json.loads(r.read())
        transports = [t["transport"] for t in negotiation.get("availableTransports", [])]
        if "ServerSentEvents" not in transports:
            raise RuntimeError(f"hub does not offer ServerSentEvents: {transports}")
        conn = negotiation.get("connectionToken") or negotiation["connectionId"]
        stream_url = f"{self.url}?id={conn}"
        self._response = urllib.request.urlopen(self._request(stream_url, accept="text/event-stream"), timeout=None)
        threading.Thread(target=self._read, daemon=True).start()
        handshake = (json.dumps({"protocol": "json", "version": 1}) + RS).encode()
        urllib.request.urlopen(self._request(stream_url, data=handshake, content_type="text/plain"), timeout=seconds).read()
        if not self._wait_for(lambda: any(t == "__handshake__" for t, _ in self.events), seconds):
            raise RuntimeError("SignalR handshake not answered")
        return self

    def _read(self):
        buffer = ""
        try:
            while not self._closed:
                line = self._response.readline()
                if not line: break
                line = line.decode("utf-8").rstrip("\r\n")
                if not line.startswith("data:"): continue
                buffer += line[5:].lstrip(" ")
                while RS in buffer:
                    record, buffer = buffer.split(RS, 1)
                    self._handle(json.loads(record) if record else {})
        except Exception:
            pass  # stream closed

    def _handle(self, message):
        with self._lock:
            if "type" not in message:
                self.events.append(("__handshake__", message))
            elif message["type"] == 1:  # invocation
                args = message.get("arguments") or [None]
                self.events.append((message["target"], args[0]))
            elif message["type"] == 7:  # close
                self.events.append(("__close__", message))
            self._lock.notify_all()

    def _wait_for(self, predicate, seconds):
        end = time.time() + seconds
        with self._lock:
            while not predicate():
                left = end - time.time()
                if left <= 0: return False
                self._lock.wait(left)
            return True

    def find(self, target, match=None):
        with self._lock:
            return next((p for t, p in self.events if t == target and (match is None or match(p))), None)

    def wait(self, target, match=None, seconds=10):
        found = []
        def ready():
            p = next((p for t, p in self.events if t == target and (match is None or match(p))), None)
            if p is not None: found.append(p)
            return bool(found)
        return found[0] if self._wait_for(ready, seconds) else None

    def close(self):
        self._closed = True
        try:
            if self._response: self._response.close()
        except Exception:
            pass

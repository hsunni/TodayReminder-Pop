"""模擬 Google 的登入和日曆 API，只給測試用。"""
import base64, hashlib, json, sys, urllib.parse as U
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
S = dict(cals={}, n=0, now="2026-12-27T00:00:00Z", codes={}, refresh="r1", access="a1", fail=None, log=[], deny=False, floor=0, denied_other=0)
def merge(a, b):
    for k, v in b.items():
        if v is None: a.pop(k, None)
        elif isinstance(v, dict): merge(a.setdefault(k, {}), v)
        else: a[k] = v
class H(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"
    def log_message(self, *a): pass
    def out(self, code, body=None, headers=()):
        d = b"" if body is None else json.dumps(body).encode()
        self.send_response(code); [self.send_header(*h) for h in headers]; self.send_header("Content-Length", str(len(d))); self.end_headers(); self.wfile.write(d)
    def err(self, code, reason): self.out(code, {"error": {"code": code, "errors": [{"reason": reason}], "status": reason}})
    def go(self):
        u = U.urlparse(self.path); q = dict(U.parse_qsl(u.query)); p = u.path
        raw = self.rfile.read(int(self.headers.get("Content-Length") or 0)).decode()
        m = self.command
        if p == "/_set": S.update(json.loads(U.unquote(u.query))); return self.out(200, {})
        if p == "/_state": return self.out(200, dict(cals=S["cals"], log=S["log"]))
        if p == "/_phone":
            b = json.loads(U.unquote(u.query)); c = next(iter(S["cals"].values())); S["n"] += 1
            e = c.setdefault(b["id"], {"id": b["id"], "status": "confirmed"}); merge(e, b); e["updated"] = S["now"]; e["_n"] = S["n"]; return self.out(200, {})
        if p == "/_dropcal": S["cals"].clear(); return self.out(200, {})
        if p == "/auth":
            assert q["scope"].endswith("calendar.app.created") and q["code_challenge_method"] == "S256" and q["access_type"] == "offline"
            if S["deny"]: return self.out(302, None, [("Location", q["redirect_uri"] + "/?error=" + S["deny"] + "&state=" + q["state"])])
            S["codes"]["c1"] = q; return self.out(302, None, [("Location", q["redirect_uri"] + "/?state=%s&code=c1" % q["state"])])
        if p == "/token":
            f = dict(U.parse_qsl(raw))
            if f.get("client_secret") != "sec": return self.out(401, {"error": "invalid_client"})
            if f["grant_type"] == "authorization_code":
                a = S["codes"].pop(f["code"])
                ch = base64.urlsafe_b64encode(hashlib.sha256(f["code_verifier"].encode()).digest()).rstrip(b"=").decode()
                if ch != a["code_challenge"] or f["redirect_uri"] != a["redirect_uri"]: return self.out(400, {"error": "invalid_grant"})
                return self.out(200, {"access_token": S["access"], "expires_in": 3600, "refresh_token": S["refresh"], "scope": a["scope"]})
            if f["refresh_token"] != S["refresh"]: return self.out(400, {"error": "invalid_grant"})
            return self.out(200, {"access_token": S["access"], "expires_in": 3600})
        if p == "/revoke": S["log"].append("revoke"); return self.out(200, {})
        if self.headers.get("Authorization") != "Bearer " + S["access"]: return self.err(401, "authError")
        if S["fail"]: return self.err(S["fail"], "accessNotConfigured" if S["fail"] == 403 else "backendError")
        b = json.loads(raw) if raw else {}
        if p == "/api/calendars": cid = "cal%d" % (len(S["log"])); S["cals"][cid] = {}; S["log"].append("calendar"); return self.out(200, {"id": cid, **b})
        parts = [U.unquote(x) for x in p.split("/")]  # '', api, calendars, id, events, [eid]
        c = S["cals"].get(parts[3])
        if c is None: return self.err(404, "notFound")
        if len(parts) == 5 and m == "GET":
            since = int(q.get("syncToken", 0))
            if since and since < S["floor"]: return self.err(410, "fullSyncRequired")
            ev = sorted((e for e in c.values() if e["_n"] > since), key=lambda e: e["_n"]); at = int(q.get("pageToken", 0)); page = ev[at:at + 3]
            r = {"items": page}
            if at + 3 < len(ev): r["nextPageToken"] = str(at + 3)
            else: r["nextSyncToken"] = str(S["n"] or 1)
            return self.out(200, r)
        S["n"] += 1; S["log"].append(m)
        if m == "POST":
            if b["id"] in c: return self.err(409, "duplicate")
            assert set(b["id"]) <= set("0123456789abcdefghijklmnopqrstuv"); assert None not in b["start"].values()
            c[b["id"]] = {**b, "status": "confirmed", "updated": S["now"], "_n": S["n"]}; return self.out(200, c[b["id"]])
        e = c.get(parts[5])
        if e is None: return self.err(404, "notFound")
        if m == "DELETE":
            if e["status"] == "cancelled": return self.err(410, "deleted")
            e["status"] = "cancelled"; e["updated"] = S["now"]; e["_n"] = S["n"]; return self.out(204)
        merge(e, b); assert len(e["start"]) == 1 and len(e["end"]) == 1, e
        e["updated"] = S["now"]; e["_n"] = S["n"]; self.out(200, e)
    do_GET = do_POST = do_PATCH = do_DELETE = go
ThreadingHTTPServer(("127.0.0.1", int(sys.argv[1])), H).serve_forever()

"""Tests des demandes bug / idée (DS-001) : vérifications, limites et attaques courantes.

    py -3 -B -m unittest discover -s website-recipes/tests -p "test_*.py"
"""
import http.client
import json
import os
import socket
import sys
import tempfile
import threading
import time
import unittest

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, HERE)
import feedback  # noqa: E402
import serve     # noqa: E402

GOOD = {"type": "bug", "message": "The axe tree shows a wrong count.", "name": "Bob", "page": "#/item/i1?qty=2"}


class Clock:
    def __init__(self):
        self.t = 1_000_000.0

    def __call__(self):
        return self.t


class TestValidate(unittest.TestCase):
    def v(self, data):
        return feedback.validate(json.dumps(data).encode(), "9.9.9")

    def test_good(self):
        r = self.v(GOOD)
        self.assertEqual((r["type"], r["name"], r["version"]), ("bug", "Bob", "9.9.9"))
        self.assertEqual(set(r), {"id", "date", "type", "name", "page", "message", "version"})

    def test_unknown_fields_dropped(self):
        r = self.v({**GOOD, "admin": True, "version": "hack", "id": "x", "date": "y"})
        self.assertEqual(r["version"], "9.9.9")
        self.assertNotEqual(r["id"], "x")
        self.assertNotIn("admin", r)

    def test_refused(self):
        bad = [
            {**GOOD, "type": "spam"}, {**GOOD, "type": None}, {**GOOD, "message": "hi"},
            {**GOOD, "message": "x" * (feedback.MAX_MESSAGE + 1)}, {**GOOD, "name": "n" * 41},
            {**GOOD, "message": ["list"]}, {**GOOD, "name": {"a": 1}}, {**GOOD, "website": "http://spam"},
        ]
        for data in bad:
            with self.assertRaises(feedback.Refused, msg=str(data)[:80]):
                self.v(data)
        for raw in (b"not json", b"[1,2]", b"\xff\xfe", b'"text"', b"null"):
            with self.assertRaises(feedback.Refused):
                feedback.validate(raw, "1")

    def test_control_characters_removed(self):
        r = self.v({**GOOD, "name": "Bo\x1b[31mb‮", "message": "line1\r\nline2\x00\x07 end"})
        self.assertEqual(r["name"], "Bo[31mb")
        self.assertEqual(r["message"], "line1\nline2 end")

    def test_same_origin(self):
        self.assertTrue(feedback.same_origin("https://site.example", "site.example"))
        self.assertTrue(feedback.same_origin("http://localhost:8790", "localhost:8790"))
        self.assertFalse(feedback.same_origin("https://evil.example", "site.example"))
        self.assertFalse(feedback.same_origin("null", "site.example"))
        self.assertFalse(feedback.same_origin(None, "site.example"))
        self.assertFalse(feedback.same_origin("https://site.example.evil.com", "site.example"))

    def test_visitor_header_trusted_only_from_local_proxy(self):
        self.assertEqual(serve.visitor("172.17.0.2", {"X-Real-IP": "8.8.8.8"}), "8.8.8.8")
        self.assertEqual(serve.visitor("8.8.4.4", {"X-Real-IP": "1.2.3.4"}), "8.8.4.4")
        self.assertEqual(serve.visitor("172.17.0.2", {"X-Real-IP": "garbage"}), "172.17.0.2")


class TestStore(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.TemporaryDirectory()
        self.clock = Clock()
        self.store = feedback.Store(os.path.join(self.dir.name, "fb"), now=self.clock)

    def tearDown(self):
        self.dir.cleanup()

    def add(self, person="a"):
        self.store.add(feedback.validate(json.dumps(GOOD).encode(), "1"), person)

    def test_written_as_json_lines(self):
        self.add()
        self.add("b")
        with open(self.store.path, encoding="utf-8") as f:
            lines = [json.loads(x) for x in f]
        self.assertEqual(len(lines), 2)
        self.assertEqual(lines[0]["message"], GOOD["message"])

    def test_two_minutes_between_requests(self):
        self.add()
        with self.assertRaises(feedback.Refused) as e:
            self.add()
        self.assertEqual(e.exception.code, 429)
        self.assertIn("wait", e.exception.message)
        self.add("someone-else")                     # une autre personne n'attend pas
        self.clock.t += feedback.COOLDOWN - 1
        with self.assertRaises(feedback.Refused):
            self.add()
        self.clock.t += 2
        self.add()

    def test_limit_per_person_then_reset_after_one_hour(self):
        for _ in range(feedback.PER_PERSON_HOUR):
            self.add()
            self.clock.t += feedback.COOLDOWN + 1
        with self.assertRaises(feedback.Refused) as e:
            self.add()
        self.assertEqual(e.exception.code, 429)
        self.add("someone-else")
        self.clock.t += 3601
        self.add()

    def test_limit_per_day(self):
        for i in range(feedback.PER_DAY):
            self.add("p%d" % i)
        with self.assertRaises(feedback.Refused):
            self.add("new")
        self.clock.t += 86401
        self.add("new")

    def test_file_size_cap(self):
        os.makedirs(self.store.folder, exist_ok=True)
        with open(self.store.path, "wb") as f:
            f.write(b"x" * feedback.MAX_FILE)
        with self.assertRaises(feedback.Refused) as e:
            self.add()
        self.assertEqual(e.exception.code, 503)


class TestServer(unittest.TestCase):
    """Vrai serveur sur un port libre, dossier des demandes temporaire."""

    @classmethod
    def setUpClass(cls):
        cls.dir = tempfile.TemporaryDirectory()
        cls.old_store, cls.old_timeout = serve.FEEDBACK, serve.Handler.timeout
        serve.Handler.timeout = 1
        cls.srv = serve.make_server("127.0.0.1", 0)
        cls.port = cls.srv.server_address[1]
        cls.host = "127.0.0.1:%d" % cls.port
        threading.Thread(target=cls.srv.serve_forever, daemon=True).start()

    @classmethod
    def tearDownClass(cls):
        cls.srv.shutdown()
        cls.srv.server_close()
        serve.FEEDBACK, serve.Handler.timeout = cls.old_store, cls.old_timeout
        cls.dir.cleanup()

    def setUp(self):
        serve.FEEDBACK = feedback.Store(os.path.join(self.dir.name, "fb%d" % id(self)))

    def post(self, body, origin="default", ctype="application/json", path="/api/feedback", headers=None):
        c = http.client.HTTPConnection("127.0.0.1", self.port, timeout=5)
        h = {"Content-Type": ctype, "Host": self.host}
        if origin:
            h["Origin"] = "http://" + self.host if origin == "default" else origin
        h.update(headers or {})
        data = body if isinstance(body, bytes) else json.dumps(body).encode()
        c.request("POST", path, body=data, headers=h)
        r = c.getresponse()
        out = (r.status, json.loads(r.read() or b"{}"), r.getheader("Content-Security-Policy"))
        c.close()
        return out

    def get(self, path, method="GET"):
        c = http.client.HTTPConnection("127.0.0.1", self.port, timeout=5)
        c.request(method, path)
        r = c.getresponse()
        r.read()
        c.close()
        return r.status

    def saved(self):
        p = serve.FEEDBACK.path
        if not os.path.exists(p):
            return []
        with open(p, encoding="utf-8") as f:
            return f.read().splitlines()

    def test_good_request_saved(self):
        code, answer, csp = self.post(GOOD)
        self.assertEqual((code, answer), (200, {"ok": True}))
        self.assertTrue(csp)
        self.assertEqual(len(self.saved()), 1)

    def test_attacks_refused_and_nothing_saved(self):
        cases = [
            (dict(origin=None), 403), (dict(origin="https://evil.example"), 403),
            (dict(ctype="text/plain"), 415), (dict(ctype="application/x-www-form-urlencoded"), 415),
            (dict(path="/api/other"), 404), (dict(path="/feedback/requests.jsonl"), 404),
        ]
        for kw, expected in cases:
            self.assertEqual(self.post(GOOD, **kw)[0], expected, kw)
        self.assertEqual(self.post(b"x" * (feedback.MAX_BODY + 1))[0], 413)
        self.assertEqual(self.post({**GOOD, "website": "spam"})[0], 400)
        self.assertEqual(self.post(b"{broken")[0], 400)
        self.assertEqual(self.saved(), [])

    def test_rate_limit_over_http(self):
        self.assertEqual(self.post(GOOD)[0], 200)
        code, answer, _ = self.post(GOOD)
        self.assertEqual(code, 429)
        self.assertIn("wait", answer["error"])

    def test_file_never_served_and_other_methods_refused(self):
        self.post(GOOD)
        for path in ("/feedback/requests.jsonl", "/feedback/", "/../feedback/requests.jsonl", "/%2e%2e/feedback/requests.jsonl",
                     "/feedback.py", "/serve.py", "/api/feedback"):
            self.assertEqual(self.get(path), 404, path)
        for method in ("PUT", "DELETE", "PATCH"):
            self.assertEqual(self.get("/api/feedback", method), 501, method)

    def test_silent_connection_does_not_block_server(self):
        s = socket.create_connection(("127.0.0.1", self.port))
        s.sendall(b"POST /api/feedback HTTP/1.1\r\nHost: x\r\nContent-Length: 100\r\n")   # puis plus rien
        self.assertEqual(self.get("/version.txt"), 200)        # le serveur répond aux autres
        s.settimeout(5)
        start = time.time()
        try:
            while s.recv(1024):
                pass
        except OSError:
            pass
        self.assertLess(time.time() - start, 4)                  # la connexion muette est coupée
        s.close()


    def test_limit_of_simultaneous_connections_queue_then_cut(self):
        self.assertEqual(self.srv.max_connections, 20)
        old_wait = self.srv.queue_wait
        self.srv.slots = threading.BoundedSemaphore(1)
        try:
            # 1) la seule place est prise par une connexion muette : la suivante attend son tour, puis passe.
            s = socket.create_connection(("127.0.0.1", self.port))
            s.sendall(b"GET /version.txt HTTP/1.1\r\n")
            time.sleep(0.2)
            start = time.time()
            self.assertEqual(self.get("/version.txt"), 200)
            self.assertGreater(time.time() - start, 0.5)            # a attendu que la place se libère
            s.close()
            # 2) attente trop longue : la connexion en trop est coupée (le serveur ne s'écroule pas).
            self.srv.queue_wait = 0.3
            s = socket.create_connection(("127.0.0.1", self.port))
            s.sendall(b"GET /version.txt HTTP/1.1\r\n")
            time.sleep(0.2)
            with self.assertRaises((OSError, http.client.HTTPException)):
                self.get("/version.txt")
            s.close()
            time.sleep(1.5)
            self.assertEqual(self.get("/version.txt"), 200)          # puis tout revient
        finally:
            self.srv.queue_wait = old_wait
            self.srv.slots = threading.BoundedSemaphore(self.srv.max_connections)

    def test_path_tricks_never_leave_served_folders(self):
        tricks = ["/..%2fserve.py", "/..%5cserve.py", "/%2e%2e%2fserve.py", "/icons/..%2f..%2fserve.py",
                  "/icons/../../serve.py", "/icons/..%2f..%2ffeedback%2frequests.jsonl", "/%00", "/app.js%00.webp",
                  "/icons/%2e%2e/%2e%2e/VERSION.webp", "//etc/passwd", "/....//serve.py", "/C:/Windows/win.ini",
                  "/icons/..\..\serve.py", "/data.json/../serve.py", "/.versions/", "/.redemarrer", "/deploy.local.json",
                  "/tools/deploy.py", "/container.py", "/build/data.json", "/feedback.py"]
        for path in tricks:
            self.assertIn(self.get(path), (400, 404), path)

    def test_site_icon_served_as_svg(self):
        c = http.client.HTTPConnection("127.0.0.1", self.port, timeout=5)
        c.request("GET", "/favicon.svg")
        r = c.getresponse()
        body = r.read()
        c.close()
        self.assertEqual(r.status, 200)
        self.assertEqual(r.getheader("Content-Type"), "image/svg+xml")
        self.assertNotIn(b"<script", body.lower())              # image seule, aucun script
        self.assertEqual(self.get("/feedback/x.svg"), 404)        # les .svg ne sont servis que depuis le dossier public

    def test_unchanged_file_not_downloaded_again(self):
        # Le navigateur qui a déjà la page reçoit « 304, rien n'a changé », sans le contenu ; sinon le fichier entier.
        def ask(headers):
            c = http.client.HTTPConnection("127.0.0.1", self.port, timeout=5)
            c.request("GET", "/app.js", headers=headers)
            r = c.getresponse()
            body = r.read()
            c.close()
            return r, body
        r, body = ask({"Accept-Encoding": "gzip"})
        self.assertEqual(r.status, 200)
        tag = r.getheader("ETag")
        self.assertTrue(tag and body)
        r, body = ask({"Accept-Encoding": "gzip", "If-None-Match": tag})
        self.assertEqual((r.status, body), (304, b""))
        self.assertEqual(r.getheader("ETag"), tag)
        self.assertTrue(r.getheader("Content-Security-Policy"))
        r, body = ask({"If-None-Match": 'W/"old-version"'})
        self.assertEqual(r.status, 200)
        self.assertTrue(body)
        # Même chose avec la date de modification (c'est ce qu'envoie Chrome).
        r, body = ask({})
        date = r.getheader("Last-Modified")
        self.assertTrue(date)
        r, body = ask({"If-Modified-Since": date})
        self.assertEqual((r.status, body), (304, b""))
        r, body = ask({"If-Modified-Since": "Mon, 01 Jan 2001 00:00:00 GMT"})
        self.assertEqual(r.status, 200)
        self.assertTrue(body)

    def test_security_headers(self):
        c = http.client.HTTPConnection("127.0.0.1", self.port, timeout=5)
        c.request("GET", "/")
        r = c.getresponse()
        r.read()
        c.close()
        for name in ("Content-Security-Policy", "X-Content-Type-Options", "X-Frame-Options", "Referrer-Policy",
                     "Cross-Origin-Opener-Policy", "Cross-Origin-Resource-Policy", "Permissions-Policy"):
            self.assertTrue(r.getheader(name), name)
        self.assertNotIn("Python", r.getheader("Server") or "")


if __name__ == "__main__":
    unittest.main()

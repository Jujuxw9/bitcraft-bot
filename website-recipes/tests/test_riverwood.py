"""Tests des pages Riverwood : client BitJita, relevé quotidien, accès protégé, rendu de /stats.

    python3 -B -m unittest discover -s website-recipes/tests -p "test_*.py"

Aucun appel réseau : l'API est simulée. Tous les IDs sont faux (le dépôt est public).
"""
import datetime
from contextlib import closing
import http.client
import json
import os
import sqlite3
import sys
import tempfile
import threading
import unittest
from urllib.parse import urlencode

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, ".."))
import access  # noqa: E402
import bitjita  # noqa: E402
import releve  # noqa: E402
import serve  # noqa: E402
import stats_page  # noqa: E402

CLAIM = "1000000000000000001"
P1, P2, P3 = "2000000000000000001", "2000000000000000002", "2000000000000000003"
LEVELS = [{"level": 1, "xp": 0}, {"level": 2, "xp": 520}, {"level": 3, "xp": 1100}, {"level": 10, "xp": 7540}]


def paris(y, mo, d, h, mi=0):
    return datetime.datetime(y, mo, d, h, mi, tzinfo=releve.PARIS).timestamp()


class FakeApi:
    """Fausse API BitJita : rend des réponses toutes faites et note les adresses demandées."""

    def __init__(self, members=((P1, "Alpha"), (P2, "Beta")), xp=1000, fail=()):
        self.members, self.xp, self.fail, self.urls = list(members), xp, set(fail), []

    def __call__(self, url, headers, timeout):
        self.urls.append(url)
        self.headers = headers
        path = url.replace(bitjita.BASE, "").split("?")[0]
        if any(f in path for f in self.fail):
            return 503, b""
        if path == f"/api/claims/{CLAIM}/citizens":
            body = {"citizens": [{"entityId": pid, "userName": name, "totalLevel": 20, "totalXP": self.xp * 2,
                                  "skills": {"Forestry": 3}} for pid, name in self.members]}
        elif path == f"/api/claims/{CLAIM}":
            body = {"claim": {"entityId": CLAIM, "regionId": 18, "treasury": "1500", "supplies": "700",
                              "maxSupplies": 54000}}
        elif path == "/static/experience/levels.json":
            body = LEVELS
        elif path.endswith("/skill-rankings"):
            body = {"rankings": {"2": {"rank": 42, "totalPlayers": 1000, "xp": self.xp}}}
        elif path.startswith("/api/players/"):
            body = {"player": {"entityId": path.split("/")[3], "timePlayed": 3600, "timeSignedIn": 7200,
                               "lastLoginTimestamp": "2026-12-19 09:26:21+00",
                               "experience": [{"quantity": self.xp, "skill_id": 2}, {"quantity": 5, "skill_id": 1}],
                               "skillMap": {"1": {"name": "ANY"}, "2": {"name": "Forestry"}}}}
        else:
            return 404, b""
        return 200, json.dumps(body).encode()


def client(api):
    return bitjita.Client(transport=api, pause=0)


class ClientTests(unittest.TestCase):
    def test_reads_json_with_generic_user_agent(self):
        api = FakeApi()
        data = client(api).claim(CLAIM)
        self.assertEqual(data["claim"]["treasury"], "1500")
        self.assertEqual(api.headers["User-Agent"], "riverwood-site/0.1")

    def test_refuses_unknown_path_and_other_region(self):
        c = client(FakeApi())
        for path, params in (("/api/auth/chat/validate", {}), ("/api/claims", {"regionId": 18}),
                             ("/api/market/orders", {"regionId": 7}), ("/api/market/orders", {}),
                             (f"/api/claims/{CLAIM}/../x", {})):
            with self.assertRaises(bitjita.BitJitaError):
                c.get(path, params)

    def test_errors_are_clean(self):
        def broken(url, headers, timeout):
            raise TimeoutError()
        with self.assertRaises(bitjita.BitJitaError):
            client(broken).claim(CLAIM)
        with self.assertRaises(bitjita.BitJitaError):
            client(lambda u, h, t: (500, b"")).claim(CLAIM)
        with self.assertRaises(bitjita.BitJitaError):
            client(lambda u, h, t: (200, b"<html>")).claim(CLAIM)

    def test_pause_between_requests(self):
        slept, clock = [], [100.0]
        c = bitjita.Client(transport=FakeApi(), pause=0.35, sleep=slept.append, clock=lambda: clock[0])
        c.claim(CLAIM)
        c.claim(CLAIM)
        self.assertEqual(len(slept), 1)
        self.assertAlmostEqual(slept[0], 0.35)


class ReleveTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.db = os.path.join(self.tmp.name, "data", "stats.sqlite")

    def tearDown(self):
        self.tmp.cleanup()

    def count(self, table):
        with closing(sqlite3.connect(self.db)) as db:
            return db.execute(f"SELECT COUNT(*) FROM {table}").fetchone()[0]

    def test_snapshot_then_no_duplicate_same_day(self):
        api = FakeApi()
        day = releve.run_once(client(api), CLAIM, self.db, now=paris(2026, 12, 20, 6, 1), log=lambda m: None)
        self.assertEqual(day, "2026-12-20")
        self.assertEqual(self.count("snapshots"), 1)
        self.assertEqual(self.count("members"), 2)
        self.assertEqual(self.count("skills"), 2)          # « ANY » ignoré
        with closing(sqlite3.connect(self.db)) as db:
            self.assertEqual(db.execute("SELECT level, rank FROM skills WHERE player_id = ?", (P1,)).fetchone(), (2, 42))
            self.assertEqual(db.execute("SELECT treasury FROM snapshots").fetchone()[0], 1500)
        calls = len(api.urls)
        self.assertIsNone(releve.run_once(client(api), CLAIM, self.db, now=paris(2026, 12, 20, 18), log=lambda m: None))
        self.assertEqual(len(api.urls), calls)             # rien redemandé
        self.assertEqual(self.count("snapshots"), 1)
        # Écriture forcée de la même date : refusée par la base
        db = releve.connect(self.db)
        snap = releve.collect(client(api), CLAIM, os.path.join(self.tmp.name, "data", "cache"))
        self.assertFalse(releve.store(db, "2026-12-20", snap))
        db.close()
        self.assertEqual(self.count("members"), 2)

    def test_due_schedule_and_catch_up(self):
        db = releve.connect(self.db)
        self.assertEqual(releve.due(db, paris(2026, 12, 20, 3)), "2026-12-19")      # aucun relevé : rattrapage (veille)
        releve.store(db, "2026-12-20", {"claim": {"treasury": 1, "supplies": 1, "max_supplies": 1},
                                        "members": [], "errors": []}, now=paris(2026, 12, 20, 6))
        self.assertIsNone(releve.due(db, paris(2026, 12, 21, 5, 30)))               # avant 06h00 : journée déjà relevée
        self.assertEqual(releve.due(db, paris(2026, 12, 21, 6)), "2026-12-21")      # 06h00 : relevé du jour
        self.assertEqual(releve.due(db, paris(2026, 12, 23, 2)), "2026-12-22")      # trou : rattrapage de la veille
        db.close()

    def test_start_at_4am_then_6am(self):
        db = releve.connect(self.db)
        empty = {"claim": {"treasury": 1, "supplies": 1, "max_supplies": 1}, "members": [], "errors": []}
        day = releve.due(db, paris(2026, 12, 20, 4))                                  # site démarré à 04h
        self.assertEqual(day, "2026-12-19")
        releve.store(db, day, empty, now=paris(2026, 12, 20, 4))
        self.assertIsNone(releve.due(db, paris(2026, 12, 20, 5, 59)))
        self.assertEqual(releve.due(db, paris(2026, 12, 20, 6)), "2026-12-20")      # 06h00 a bien lieu
        releve.store(db, "2026-12-20", empty, now=paris(2026, 12, 20, 6))
        self.assertIsNone(releve.due(db, paris(2026, 12, 21, 5)))                   # pas de dérive le lendemain
        self.assertEqual(releve.due(db, paris(2026, 12, 21, 6)), "2026-12-21")
        db.close()

    def test_members_reread_each_time(self):
        releve.run_once(client(FakeApi()), CLAIM, self.db, now=paris(2026, 12, 20, 7), log=lambda m: None)
        api = FakeApi(members=[(P1, "Alpha"), (P3, "Gamma")])
        releve.run_once(client(api), CLAIM, self.db, now=paris(2026, 12, 21, 7), log=lambda m: None)
        with closing(sqlite3.connect(self.db)) as db:
            names = [r[0] for r in db.execute("SELECT name FROM members WHERE day = '2026-12-21' ORDER BY name")]
        self.assertEqual(names, ["Alpha", "Gamma"])

    def test_partial_and_total_failures(self):
        api = FakeApi(fail=[f"/api/players/{P2}"])
        releve.run_once(client(api), CLAIM, self.db, now=paris(2026, 12, 20, 7), log=lambda m: None)
        self.assertEqual(self.count("members"), 2)         # membre gardé même sans détail
        with self.assertRaises(bitjita.BitJitaError):
            releve.run_once(client(FakeApi(fail=["citizens"])), CLAIM, self.db, now=paris(2026, 12, 21, 7))
        self.assertEqual(self.count("snapshots"), 1)       # rien écrit pour le 21

    def test_claim_outside_region_refused(self):
        with self.assertRaises(bitjita.BitJitaError):
            releve.parse_claim({"claim": {"regionId": 7, "treasury": "1"}})


def configured_config(password="bon-mot-de-passe"):
    return {"claim_id": CLAIM, "password_hash": access.hash_password(password, iterations=1000),
            "cookie_secret": "s" * 64}


class AccessTests(unittest.TestCase):
    def test_password_hash(self):
        stored = access.hash_password("secret-123", iterations=1000)
        self.assertTrue(access.verify_password("secret-123", stored))
        self.assertFalse(access.verify_password("secret-124", stored))
        self.assertFalse(access.verify_password("x", "nimporte"))

    def test_wrong_password_and_limit(self):
        config, lim = configured_config(), access.Limiter()
        self.assertEqual(access.check_login(config, "faux", "1.2.3.4", lim)[0], 401)
        for _ in range(4):
            access.check_login(config, "faux", "1.2.3.4", lim)
        self.assertEqual(access.check_login(config, "bon-mot-de-passe", "1.2.3.4", lim)[0], 429)
        self.assertEqual(access.check_login(config, "bon-mot-de-passe", "5.6.7.8", lim)[0], 200)

    def test_forged_expired_and_old_cookies(self):
        config = configured_config()
        good = access.make_session(config, now=1000)
        self.assertTrue(access.session_valid(config, good, now=2000))
        expires, nonce, sig = good.split(".")
        self.assertFalse(access.session_valid(config, f"{int(expires) + 999}.{nonce}.{sig}", now=2000))
        self.assertFalse(access.session_valid(config, good[:-2] + "AA", now=2000))
        self.assertFalse(access.session_valid(config, "n.importe.quoi", now=2000))
        self.assertFalse(access.session_valid(config, good, now=int(expires) + 1))
        self.assertFalse(access.session_valid(configured_config("autre-mot-de-passe"), good, now=2000))

    def test_closed_without_password(self):
        self.assertFalse(access.configured({}))
        self.assertFalse(access.configured(access.load_config(os.path.join(HERE, "..", "riverwood.example.json"))))
        self.assertEqual(access.check_login({}, "", "1.2.3.4", access.Limiter())[0], 503)
        self.assertFalse(access.session_valid({}, "1.2.3"))

    def test_next_page_stays_on_site(self):
        self.assertEqual(access.safe_next("https://ailleurs.example/"), "/stats")
        self.assertEqual(access.safe_next("/quetes"), "/quetes")


class ServerTests(unittest.TestCase):
    """Vrai serveur sur un port libre, réglages et base dans un dossier temporaire."""

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.config_path = os.path.join(self.tmp.name, "riverwood.local.json")
        self.db = os.path.join(self.tmp.name, "data", "stats.sqlite")
        self.saved = (serve.RW_CONFIG, serve.RW_DB, access.LIMITER)
        serve.RW_CONFIG, serve.RW_DB, access.LIMITER = self.config_path, self.db, access.Limiter()
        self.srv = serve.make_server("127.0.0.1", 0)
        self.port = self.srv.server_address[1]
        threading.Thread(target=self.srv.serve_forever, daemon=True).start()

    def tearDown(self):
        self.srv.shutdown()
        self.srv.server_close()
        serve.RW_CONFIG, serve.RW_DB, access.LIMITER = self.saved
        self.tmp.cleanup()

    def request(self, method, path, body=None, headers=None):
        conn = http.client.HTTPConnection("127.0.0.1", self.port, timeout=10)
        conn.request(method, path, body=body, headers=headers or {})
        r = conn.getresponse()
        data = r.read().decode("utf-8", "replace")
        conn.close()
        return r, data

    def login(self, password):
        origin = f"http://127.0.0.1:{self.port}"
        return self.request("POST", "/connexion", urlencode({"mot_de_passe": password, "suite": "/stats"}),
                            {"Origin": origin, "Content-Type": "application/x-www-form-urlencoded"})

    def test_closed_without_config(self):
        r, body = self.request("GET", "/stats")
        self.assertEqual(r.status, 503)
        self.assertIn("Page fermée", body)
        self.assertEqual(self.request("GET", "/stats.json")[0].status, 503)
        self.assertEqual(self.login("bon-mot-de-passe")[0].status, 503)

    def test_login_flow(self):
        access.save_config(configured_config(), self.config_path)
        releve.run_once(client(FakeApi()), CLAIM, self.db, now=paris(2026, 12, 20, 7), log=lambda m: None)
        r, _ = self.request("GET", "/stats")
        self.assertEqual((r.status, r.getheader("Location")), (303, "/connexion?suite=/stats"))
        self.assertEqual(self.request("GET", "/stats.json")[0].status, 401)
        r, body = self.login("faux")
        self.assertEqual(r.status, 401)
        self.assertIn("Mot de passe incorrect", body)
        self.assertIsNone(r.getheader("Set-Cookie"))
        r, _ = self.request("POST", "/connexion", "mot_de_passe=bon-mot-de-passe")   # sans Origin
        self.assertEqual(r.status, 403)
        r, _ = self.login("bon-mot-de-passe")
        self.assertEqual(r.status, 303)
        cookie = r.getheader("Set-Cookie")
        self.assertIn("HttpOnly", cookie)
        self.assertIn("SameSite=Strict", cookie)
        self.assertNotIn("Secure", cookie)                 # HTTP simple en local
        value = cookie.split(";")[0]
        r, body = self.request("GET", "/stats", headers={"Cookie": value})
        self.assertEqual(r.status, 200)
        self.assertIn("Alpha", body)
        self.assertIn("form-action 'self'", r.getheader("Content-Security-Policy"))
        r, body = self.request("GET", "/stats.json", headers={"Cookie": value})
        self.assertEqual(json.loads(body)["members"][0]["name"] in ("Alpha", "Beta"), True)
        forged = value[:-3] + "abc"
        self.assertEqual(self.request("GET", "/stats", headers={"Cookie": forged})[0].status, 303)

    def test_public_site_unchanged(self):
        self.assertEqual(self.request("GET", "/")[0].status, 200)
        self.assertEqual(self.request("GET", "/riverwood.css")[0].status, 200)
        self.assertEqual(self.request("GET", "/data.sqlite")[0].status, 404)


class StatsPageTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.db = os.path.join(self.tmp.name, "data", "stats.sqlite")

    def tearDown(self):
        self.tmp.cleanup()

    def test_empty(self):
        self.assertIn("Aucun relevé", stats_page.render(self.db))

    def test_one_then_two_snapshots(self):
        releve.run_once(client(FakeApi(xp=1000)), CLAIM, self.db, now=paris(2026, 12, 20, 7), log=lambda m: None)
        page = stats_page.render(self.db, now=paris(2026, 12, 20, 8))
        self.assertIn("Un seul relevé", page)
        self.assertIn("Données du 20/12/2026 à 07h00", page)
        self.assertIn("2\u202f000", page)                  # XP totale
        releve.run_once(client(FakeApi(xp=1600)), CLAIM, self.db, now=paris(2026, 12, 21, 6, 5), log=lambda m: None)
        page = stats_page.render(self.db, now=paris(2026, 12, 21, 8))
        self.assertNotIn("Un seul relevé", page)
        self.assertIn("+1\u202f200", page)                 # gain 1 j : 3 200 − 2 000
        self.assertIn("<polyline", page)                   # courbes du trésor et des réserves
        detail = stats_page.render(self.db, member=P1, now=paris(2026, 12, 21, 8))
        self.assertIn("Forestry", detail)
        self.assertIn("rang 42 / 1\u202f000", detail)

    def test_names_are_escaped(self):
        api = FakeApi(members=[(P1, "<script>x</script>")])
        releve.run_once(client(api), CLAIM, self.db, now=paris(2026, 12, 20, 7), log=lambda m: None)
        page = stats_page.render(self.db)
        self.assertNotIn("<script>x", page)
        self.assertIn("&lt;script&gt;", page)


if __name__ == "__main__":
    unittest.main()


class ReferrerPolicyTests(unittest.TestCase):
    """Avec « no-referrer », un vrai navigateur envoie « Origin: null » et la connexion est toujours refusée."""

    def test_riverwood_pages_keep_origin(self):
        import serve
        self.assertEqual(serve.RW_HEADERS["Referrer-Policy"], "same-origin")
        self.assertEqual(serve.HEADERS["Referrer-Policy"], "no-referrer")   # le site des recettes ne change pas
class SharedMenuTests(unittest.TestCase):
    """Le menu des pages Riverwood a exactement les mêmes liens que celui des recettes (public/index.html)."""

    def test_same_links_everywhere(self):
        import re
        here = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
        with open(os.path.join(here, "public", "index.html"), encoding="utf-8") as f:
            page = f.read()
        nav = page[page.index('<nav class="nav"'):page.index("</nav>")]
        links = lambda text: re.findall(r'<a href="([^"]+)"', text)
        self.assertEqual(links(nav), links(access.menu("", logged_in=False)))
        self.assertIn("/stats", links(nav))
        self.assertIn("/#/supplies", links(nav))

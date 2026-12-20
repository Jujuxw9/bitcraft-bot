"""Tests de la page /rappels : urgence, heure exacte, regroupement, « Dans l'eau », panne de BitJita, membres relus,
page protégée et noms échappés.

    python3 -B -m unittest discover -s website-recipes/tests -p "test_*.py"

Aucun appel réseau : l'API est simulée. Tous les IDs sont faux (le dépôt est public).
"""
import datetime
import http.client
import json
import os
import sys
import tempfile
import threading
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, ".."))
import access  # noqa: E402
import bitjita  # noqa: E402
import rappels  # noqa: E402
import serve  # noqa: E402

CLAIM = "1000000000000000001"
P1, P2, P3 = "2000000000000000001", "2000000000000000002", "2000000000000000003"
# 20/12/2026 12h00 heure de Paris (11h00 UTC)
NOW = datetime.datetime(2026, 12, 20, 11, 0, tzinfo=datetime.timezone.utc).timestamp()


def iso(ts):
    return datetime.datetime.fromtimestamp(ts, datetime.timezone.utc).strftime("%Y-%m-%d %H:%M:%S.123456+00")


def inst(eid, name, tag, urgency, pid, next_at=None, exact=False, created=None, life=None):
    return {"entityId": eid, "placeableId": pid, "lifecycleId": life, "createdAt": iso(created or NOW - 7200),
            "placeable": {"id": pid, "name": name, "tag": tag}, "urgency": urgency,
            "nextStateAt": iso(next_at) if next_at else None, "nextStateExact": exact, "availableInteractions": []}


SIFT, NET, TREE, CROP, TRAP, IDLE = 11, 12, 13, 14, 15, 16
P1_DATA = {
    "instances": [inst(f"30{i}", "Full Simple Sift Collector", "Sift", "ready", SIFT, created=NOW - 3600)
                  for i in range(6)] + [
        inst("310", "Rough Full Fishing Net", "Fishing Net", "ready", NET),
        inst("311", "Fertile Mature Pine Tree", "Plantable Tree", "ready", TREE),
        inst("312", "Planted Simple Wispweave", "Farmed Crop", "needs_attention", CROP, life=72),
        inst("313", "Sturdy Snap Trap", "Snap Trap", "growing", TRAP, next_at=NOW + 3 * 3600 + 18 * 60, exact=True),
        inst("314", "Sturdy Snap Trap", "Snap Trap", "growing", TRAP, next_at=NOW + 3 * 3600 + 30 * 60, exact=True),
        inst("315", "Growing Starbulb", "Farmed Crop", "growing", 17),
        inst("316", "Old Thing", "Misc", "idle", IDLE)],
    "types": {str(SIFT): {"contents": [{"name": "Simple River Muck", "expected": 1}]},
              str(NET): {"contents": [{"name": "Briny Argus", "expected": 8}]},
              str(TREE): {"contents": [{"name": "Fine Trunk", "expected": 54}]}},
    "lifecycles": {"72": {"id": 72, "name": "Simple Wispweave", "members": [], "stages": []}},
    "summary": {"total": 14},
}
P2_DATA = {"instances": [inst("320", "<b>Piège</b>", "Snap Trap", "ready", TRAP)], "types": {}, "lifecycles": {}}


class FakeApi:
    def __init__(self):
        self.calls, self.down, self.down_players = [], False, set()
        self.citizens = [{"entityId": P1, "userName": "Alpha"}, {"entityId": P2, "userName": "Béta<script>"}]
        self.data = {P1: P1_DATA, P2: P2_DATA, P3: {"instances": []}}

    def __call__(self, url, headers, timeout):
        self.calls.append(url)
        if self.down:
            raise OSError("réseau coupé")
        path = url.split("bitjita.com", 1)[1].split("?")[0]
        if path.endswith("/citizens"):
            return 200, json.dumps({"citizens": self.citizens}).encode()
        pid = path.split("/")[3]
        if pid in self.down_players:
            return 503, b""
        return 200, json.dumps(self.data[pid]).encode()


class ParseTests(unittest.TestCase):
    def test_time_formats(self):
        self.assertAlmostEqual(rappels.parse_time("2026-12-20 11:00:00+00"), NOW)
        self.assertAlmostEqual(rappels.parse_time("2026-12-20T11:00:00Z"), NOW)
        self.assertAlmostEqual(rappels.parse_time(NOW * 1000), NOW)
        self.assertAlmostEqual(rappels.parse_time(NOW), NOW)
        self.assertIsNone(rappels.parse_time("n'importe quoi"))
        self.assertIsNone(rappels.parse_time(None))

    def test_categories_by_urgency(self):
        objs = {o["id"]: o for o in rappels.parse_placeables(P1_DATA)}
        self.assertEqual(objs["300"]["category"], "ready")
        self.assertEqual(objs["312"]["category"], "attention")
        self.assertEqual(objs["313"]["category"], "timed")           # growing + heure exacte
        self.assertEqual(objs["315"]["category"], "growing")         # growing sans heure exacte
        self.assertNotIn("316", objs)                                 # idle : rien à rappeler
        self.assertEqual(objs["310"]["harvest"], ["8 × Briny Argus"])
        self.assertEqual(objs["312"]["harvest"], ["Simple Wispweave"])   # repli sur le cycle de vie

    def test_average_quantities(self):
        self.assertEqual(rappels._quantity(27, "Bois"), "27 × Bois")
        self.assertEqual(rappels._quantity(30.0682, "Écorce"), "≈ 30 × Écorce")
        self.assertEqual(rappels._quantity(0.003, "Graine"), "Graine (parfois)")
        self.assertEqual(rappels._quantity(1, "Boue"), "Boue")

    def test_water_group(self):
        self.assertTrue(rappels.is_water("Full Simple Sift Collector", "Sift"))
        self.assertTrue(rappels.is_water("Rough Full Fishing Net", "Fishing Net"))
        self.assertFalse(rappels.is_water("Sturdy Snap Trap", "Snap Trap"))

    def test_grouping_and_order(self):
        groups = rappels.group(rappels.parse_placeables(P1_DATA))
        sift = [g for g in groups if g["name"] == "Full Simple Sift Collector"][0]
        self.assertEqual(sift["count"], 6)
        self.assertEqual([g["category"] for g in groups], ["ready"] * 3 + ["timed", "growing", "attention"])
        trap = [g for g in groups if g["category"] == "timed"][0]
        self.assertEqual(trap["count"], 2)
        self.assertEqual(rappels.status(trap, NOW), "Prêt à 15h18 – 15h30")    # heure de Paris

    def test_exact_time_labels(self):
        g = {"category": "timed", "first_at": NOW + 15 * 3600, "last_at": NOW + 15 * 3600}
        self.assertEqual(rappels.status(g, NOW), "Prêt à demain à 03h00")
        g = {"category": "timed", "first_at": NOW - 60, "last_at": NOW - 60}
        self.assertIn("heure passée", rappels.status(g, NOW))
        self.assertEqual(rappels.status({"category": "growing"}, NOW), "En cours")
        self.assertEqual(rappels.status({"category": "attention"}, NOW), "À entretenir")

    def test_ready_since(self):
        objs = rappels.mark_ready_since(rappels.parse_placeables(P1_DATA), [], NOW)
        self.assertAlmostEqual(objs[0]["ready_since"], NOW - 3600, places=0)           # createdAt du nouvel état
        g = [g for g in rappels.group(objs) if g["name"] == "Full Simple Sift Collector"][0]
        self.assertEqual(rappels.status(g, NOW), "Prêt maintenant (depuis 11h00)")
        # Sans createdAt : passage vu entre deux relevés
        new = [{"id": "9", "category": "ready", "state_at": None}]
        rappels.mark_ready_since(new, [{"id": "9", "category": "growing", "next_at": None}], NOW)
        self.assertEqual(new[0]["ready_since"], NOW)


class PollTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.path = os.path.join(self.tmp.name, "data", "rappels.json")
        self.api = FakeApi()
        self.client = bitjita.Client(transport=self.api, pause=0)

    def tearDown(self):
        self.tmp.cleanup()

    def run_once(self, now=NOW):
        return rappels.run_once(self.client, CLAIM, self.path, now=now, log=lambda *_: None)

    def test_full_pass_and_counts(self):
        state = self.run_once()
        self.assertEqual(len(self.api.calls), 3)                          # citizens + 2 membres
        data = rappels.load(self.path, now=NOW)
        self.assertEqual(data["counts"], {"ready": 9, "timed": 2, "growing": 1, "attention": 1})
        alpha = [m for m in data["list"] if m["name"] == "Alpha"][0]
        self.assertEqual({g["name"] for g in alpha["water"]},
                         {"Full Simple Sift Collector", "Rough Full Fishing Net"})
        self.assertNotIn("Fertile Mature Pine Tree", {g["name"] for g in alpha["water"]})
        self.assertLess(os.path.getsize(self.path), 50_000)
        self.assertIsNone(state["error"])

    def test_members_reread_each_pass(self):
        self.run_once()
        self.api.citizens = [{"entityId": P3, "userName": "Gamma"}]          # nouveau membre, les autres partis
        self.run_once(NOW + 1800)
        data = rappels.load(self.path, now=NOW + 1800)
        self.assertEqual([m["name"] for m in data["members"]], ["Gamma"])

    def test_member_filter_and_refusal(self):
        self.run_once()
        d = rappels.load(self.path, "alpha", now=NOW)
        self.assertEqual([m["name"] for m in d["list"]], ["Alpha"])
        self.assertEqual(rappels.load(self.path, P2, now=NOW)["member"]["name"], "Béta<script>")
        d = rappels.load(self.path, "Inconnu", now=NOW)
        self.assertIn("n'est pas membre de Riverwood", d["refused"])
        self.assertEqual(d["list"], [])

    def test_api_down_keeps_last_state(self):
        self.run_once()
        self.api.down = True
        self.run_once(NOW + 1800)
        data = rappels.load(self.path, now=NOW + 1800)
        self.assertAlmostEqual(data["taken_at"], NOW)                       # ancien état gardé
        self.assertIn("Membres illisibles", data["error"])
        self.assertEqual(data["counts"]["ready"], 9)
        html = rappels.render(data, NOW + 1800)
        self.assertIn("Données du 20/12/2026 à 12h00", html)
        self.assertIn("Attention", html)

    def test_empty_member_list_keeps_last_state(self):
        self.run_once()
        self.api.citizens = []
        self.run_once(NOW + 1800)
        data = rappels.load(self.path, now=NOW + 1800)
        self.assertEqual(data["counts"]["ready"], 9)
        self.assertTrue(data["error"])                                       # erreur signalée, ancien état gardé

    def test_old_ready_since_not_shown_as_date(self):
        g = {"category": "ready", "ready_since": NOW - 5 * 86400}
        self.assertEqual(rappels.status(g, NOW), "Prêt maintenant (depuis plus de 2 jours)")
        g["ready_since"] = NOW - 3600
        self.assertIn("depuis", rappels.status(g, NOW))
        self.assertNotIn("2 jours", rappels.status(g, NOW))

    def test_one_member_down(self):
        self.run_once()
        self.api.down_players = {P2}
        self.run_once(NOW + 1800)
        data = rappels.load(self.path, now=NOW + 1800)
        beta = [m for m in data["list"] if m["id"] == P2][0]
        self.assertTrue(beta["error"])
        self.assertAlmostEqual(beta["taken_at"], NOW)                       # données d'avant pour ce membre
        self.assertEqual(beta["counts"]["ready"], 1)
        self.assertIn("Non relu au dernier passage", rappels.render(data, NOW + 1800))

    def test_stale_and_empty(self):
        self.assertIn("Aucun relevé", rappels.render(rappels.load(self.path, now=NOW), NOW))
        self.run_once()
        self.assertTrue(rappels.load(self.path, now=NOW + 3 * 3600)["stale"])

    def test_names_escaped(self):
        self.run_once()
        html = rappels.render(rappels.load(self.path, now=NOW), NOW)
        self.assertNotIn("<script>", html)
        self.assertNotIn("<b>Piège</b>", html)
        self.assertIn("&lt;b&gt;Piège&lt;/b&gt;", html)
        self.assertIn("6 × Full Simple Sift Collector", html)
        self.assertIn("<h3>Dans l'eau</h3>", html)

    def test_loop_stops_and_survives_errors(self):
        stop = threading.Event()
        logs = []
        config = os.path.join(self.tmp.name, "riverwood.local.json")
        with open(config, "w", encoding="utf-8") as f:
            json.dump({"claim_id": CLAIM}, f)
        self.api.down = True

        def log(text):
            logs.append(text)
            stop.set()
        rappels.loop(config, self.path, self.client, log, stop, interval=0)
        self.assertTrue(logs and "Rappels Riverwood" in logs[0])


class ServerTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.config_path = os.path.join(self.tmp.name, "riverwood.local.json")
        self.state = os.path.join(self.tmp.name, "rappels.json")
        self.saved = (serve.RW_CONFIG, serve.RW_REMINDERS, access.LIMITER)
        serve.RW_CONFIG, serve.RW_REMINDERS, access.LIMITER = self.config_path, self.state, access.Limiter()
        api = FakeApi()
        rappels.run_once(bitjita.Client(transport=api, pause=0), CLAIM, self.state, now=NOW, log=lambda *_: None)
        self.srv = serve.make_server("127.0.0.1", 0)
        self.port = self.srv.server_address[1]
        threading.Thread(target=self.srv.serve_forever, daemon=True).start()

    def tearDown(self):
        self.srv.shutdown()
        self.srv.server_close()
        serve.RW_CONFIG, serve.RW_REMINDERS, access.LIMITER = self.saved
        self.tmp.cleanup()

    def get(self, path, cookie=None):
        conn = http.client.HTTPConnection("127.0.0.1", self.port, timeout=10)
        conn.request("GET", path, headers={"Cookie": cookie} if cookie else {})
        r = conn.getresponse()
        body = r.read().decode("utf-8", "replace")
        conn.close()
        return r, body

    def configure(self):
        config = {"claim_id": CLAIM, "password_hash": access.hash_password("secret", iterations=1000),
                  "cookie_secret": "x" * 40}
        access.save_config(config, self.config_path)
        return f"{access.COOKIE}={access.make_session(config)}"

    def test_closed_without_config(self):
        r, _ = self.get("/rappels")
        self.assertEqual(r.status, 503)
        r, _ = self.get("/rappels.json")
        self.assertEqual(r.status, 503)

    def test_login_required_then_page(self):
        cookie = self.configure()
        r, _ = self.get("/rappels")
        self.assertEqual(r.status, 303)
        self.assertEqual(r.getheader("Location"), "/connexion?suite=/rappels")
        r, _ = self.get("/rappels.json")
        self.assertEqual(r.status, 401)
        r, body = self.get("/rappels", cookie)
        self.assertEqual(r.status, 200)
        self.assertIn("Rappels : objets posés", body)
        self.assertIn('<a href="/rappels" aria-current="page" class="on">Rappels</a>', body)
        self.assertEqual(r.getheader("Cache-Control"), "no-store")
        r, body = self.get("/rappels.json?pseudo=Alpha", cookie)
        self.assertEqual(r.status, 200)
        self.assertEqual(json.loads(body)["member"]["name"], "Alpha")
        r, body = self.get("/rappels?pseudo=Personne", cookie)
        self.assertIn("n&#x27;est pas membre de Riverwood", body)

    def test_menu_link_ready(self):
        self.assertIn("/rappels", access.READY)
        self.assertIn('<a href="/rappels">Rappels</a>', access.menu("/stats"))


if __name__ == "__main__":
    unittest.main()

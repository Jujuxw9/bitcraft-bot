"""Tests de la page /quetes : classement, stock mixte (nombre / texte), membre refusé, page protégée, cache des prix.

    python3 -B -m unittest discover -s website-recipes/tests -p "test_*.py"

Aucun appel réseau : l'API est simulée. Tous les IDs sont faux (le dépôt est public).
"""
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
import quetes  # noqa: E402
import serve  # noqa: E402

CLAIM, OTHER_CLAIM = "1000000000000000001", "1000000000000000009"
P1, P2 = "2000000000000000001", "2000000000000000002"
WOOD, FISH, FUR, INK, TARP = 101, 102, 103, 104, 7000   # objets ; TARP est un cargo


def task(desc, coins, required, region=18, completed=False, skill=2, level=1):
    return {"description": desc, "completed": completed, "regionId": region,
            "levelRequirement": {"skill_id": skill, "min_level": level, "max_level": 120},
            "requiredItems": [{"item_id": i, "item_type": k, "quantity": q} for k, i, q in required],
            "rewardedItems": [{"item_id": 1, "item_type": "item", "quantity": coins}]}


TASKS = {
    "tasks": [
        task("Bois", 250, [("item", WOOD, 10)]),
        task("Poisson <b>gras</b>", 1000, [("item", FISH, 1)]),
        task("Bâche", 250, [("cargo", TARP, 1)]),
        task("Fourrure", 300, [("item", FUR, 10)]),
        task("Encre", 100, [("item", INK, 2)]),
        task("Autre région", 999, [("item", WOOD, 1)], region=7),
        task("Déjà finie", 999, [("item", WOOD, 1)], completed=True),
        task("Encore du bois", 200, [("item", WOOD, 10)], level=50),
    ],
    "items": {"1": {"id": 1, "name": "Hex Coin"}, str(WOOD): {"id": WOOD, "name": "Bois <script>"},
              str(FISH): {"id": FISH, "name": "Poisson"}, str(FUR): {"id": FUR, "name": "Fourrure"},
              str(INK): {"id": INK, "name": "Encre"}},
    "cargo": {str(TARP): {"id": TARP, "name": "Bâche"}},
}
PLAYER_INV = {"inventories": [
    {"inventoryName": "Inventory", "regionId": 18, "claimEntityId": None,
     "pockets": [{"contents": {"itemId": WOOD, "itemType": 0, "quantity": 6}},
                 {"contents": {"itemId": TARP, "itemType": 1, "quantity": 1}},
                 {"contents": None}]},
    {"inventoryName": "Settlement Stash", "regionId": 18, "claimEntityId": CLAIM,
     "pockets": [{"contents": {"itemId": FUR, "itemType": 0, "quantity": 1}}]},
    {"inventoryName": "Settlement Stash", "regionId": 18, "claimEntityId": OTHER_CLAIM,   # autre colonie : ignoré
     "pockets": [{"contents": {"itemId": FISH, "itemType": 0, "quantity": 50}}]},
]}
CLAIM_INV = {"buildings": [{"buildingName": "Sturdy Large Chest", "buildingNickname": "wood",
                            "inventory": [{"contents": {"item_id": WOOD, "item_type": "item", "quantity": 8}}]},
                           {"buildingName": "Sturdy Large Chest", "buildingNickname": "Fishing",
                            "inventory": [{"contents": {"item_id": FISH, "item_type": "item", "quantity": 3}},
                                          {"contents": {"item_id": TARP, "item_type": "item", "quantity": 99}}]}]}
MARKET = {"sellOrders": [{"itemId": FUR, "itemType": 0, "priceThreshold": "88", "quantity": "5", "regionId": 18},
                         {"itemId": FUR, "itemType": 0, "priceThreshold": "95", "quantity": "5", "regionId": 18},
                         {"itemId": FISH, "itemType": 0, "priceThreshold": "3", "quantity": "0", "regionId": 18}],
          "buyOrders": [{"itemId": WOOD, "itemType": 0, "priceThreshold": "1", "quantity": "50", "regionId": 18},
                        {"itemId": FISH, "itemType": 0, "priceThreshold": "2", "quantity": "1", "regionId": 18},
                        {"itemId": FISH, "itemType": 0, "priceThreshold": "1", "quantity": "1", "regionId": 18}]}


class FakeApi:
    def __init__(self, fail=()):
        self.fail, self.urls = set(fail), []
        self.members = [(P1, "Alpha"), (P2, "Beta")]

    def __call__(self, url, headers, timeout):
        self.urls.append(url)
        path = url.replace(bitjita.BASE, "").split("?")[0]
        if any(f in path for f in self.fail):
            return 503, b""
        if path == f"/api/claims/{CLAIM}/citizens":
            body = {"citizens": [{"entityId": p, "userName": n, "skills": {"2": 10}} for p, n in self.members],
                    "skillNames": {"2": "Forestry"}}
        elif path == f"/api/claims/{CLAIM}/inventories":
            body = CLAIM_INV
        elif path.endswith("/traveler-tasks"):
            body = TASKS
        elif path.endswith("/inventories"):
            body = PLAYER_INV
        elif path == "/api/market/orders":
            body = MARKET
        else:
            return 404, b""
        return 200, json.dumps(body).encode()

    def count(self, part):
        return sum(part in u for u in self.urls)


class QuestTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.api = FakeApi()
        self.client = bitjita.Client(transport=self.api, pause=0)

    def tearDown(self):
        self.tmp.cleanup()

    def load(self, wanted=None, default=None, now=1_000_000):
        return quetes.load(self.client, CLAIM, wanted, default, self.tmp.name, now=now, cache=quetes.TTLCache())

    def test_mixed_item_types_are_merged(self):
        stock = quetes.player_stock(PLAYER_INV, CLAIM)
        quetes.claim_stock(CLAIM_INV, stock)
        self.assertEqual(stock[("item", WOOD)]["total"], 14)                 # 6 (nombre 0) + 8 (texte « item »)
        self.assertEqual(stock[("item", WOOD)]["where"], {"Inventory": 6, "Coffre wood": 8})
        self.assertEqual(stock[("cargo", TARP)]["total"], 1)                 # cargo 7000 ≠ objet 7000
        self.assertEqual(stock[("item", TARP)]["total"], 99)
        self.assertEqual(stock[("item", FISH)]["total"], 3)                  # réserve d'un autre claim ignorée

    def test_classification_and_totals(self):
        d = self.load("Alpha")
        self.assertIsNone(d["error"])
        ready = [q["description"] for q in d["ready"]]
        self.assertEqual(ready, ["Poisson <b>gras</b>", "Bâche", "Bois", "Encore du bois"])   # tri par gain net
        self.assertEqual(d["ready"][0]["net"], 998)                           # 1000 − revente 2
        self.assertEqual(d["ready"][2]["net"], 240)                           # 250 − 10 × 1
        self.assertTrue(d["ready"][3]["conflict"])                            # 14 bois : une seule quête de 10
        self.assertFalse(d["ready"][3]["level_ok"])
        self.assertEqual([q["description"] for q in d["missing"]], ["Encre"])
        self.assertIsNone(d["missing"][0]["buy_cost"])                        # pas de prix
        self.assertEqual(d["missing"][0]["items"][0]["missing"], 2)
        fur = d["unprofitable"][0]
        self.assertEqual((fur["description"], fur["buy_cost"]), ("Fourrure", 9 * 88))
        self.assertEqual(d["totals"], {"open": 6, "open_coins": 2100, "ready": 3, "ready_coins": 1500,
                                       "ready_net": 1488, "conflicts": 1})

    def test_duplicate_lines_zero_quantity_and_list_tables(self):
        stock = {}
        quetes._add(stock, "item", 5, 4, "Sac")
        tasks = {"tasks": [
            {"description": "Double", "regionId": 18, "rewardedItems": [{"item_type": "item", "item_id": 1, "quantity": 100}],
             "requiredItems": [{"item_type": "item", "item_id": 5, "quantity": 3},
                               {"item_type": "item", "item_id": 5, "quantity": 3}]},
            {"description": "Zéro", "regionId": 18, "rewardedItems": [{"item_type": "item", "item_id": 1, "quantity": 50}],
             "requiredItems": [{"item_type": "item", "item_id": 9, "quantity": 0}]}],
            "items": [{"id": 5, "name": "Bois"}], "cargo": []}
        d = quetes.classify(tasks, stock, {"buy": {}, "sell": {}})
        self.assertEqual([q["description"] for q in d["ready"]], ["Zéro"])       # 0 demandé : pas de plantage
        self.assertEqual(d["missing"][0]["items"][0]["missing"], 2)              # 3 + 3 demandés, 4 en stock
        self.assertEqual(d["missing"][0]["items"][0]["name"], "Bois")            # tables en liste acceptées

    def test_member_by_name_id_and_default(self):
        self.assertEqual(self.load(P2)["member"]["name"], "Beta")
        self.assertEqual(self.load("beta")["member"]["id"], P2)
        self.assertEqual(self.load(default="Beta")["member"]["name"], "Beta")
        self.assertEqual(self.load(default="Inconnu")["member"]["name"], "Alpha")

    def test_pseudo_outside_riverwood_refused(self):
        d = self.load("Intrus")
        self.assertTrue(d.get("refused"))
        self.assertIn("n'est pas membre de Riverwood", d["error"])
        self.assertEqual(self.api.count("traveler-tasks"), 0)                 # rien demandé pour un intrus
        self.assertEqual(len(d["members"]), 2)                                # le menu reste affiché
        self.assertIn("&lt;", quetes.render(self.load("<b>x")))

    def test_member_list_reread(self):
        cache = quetes.TTLCache(clock=lambda: self.now)
        self.now = 0
        quetes.load(self.client, CLAIM, "Alpha", cache_dir=self.tmp.name, cache=cache)
        self.api.members.append(("2000000000000000003", "Gamma"))
        self.assertIn("n'est pas", quetes.load(self.client, CLAIM, "Gamma", cache_dir=self.tmp.name,
                                               cache=cache)["error"])           # encore dans les 10 min
        self.now = quetes.MEMBERS_TTL + 1
        d = quetes.load(self.client, CLAIM, "Gamma", cache_dir=self.tmp.name, cache=cache)
        self.assertEqual(d["member"]["name"], "Gamma")

    def test_price_cache_one_hour(self):
        self.load(now=1_000_000)
        self.load(now=1_000_000 + 3000)
        self.assertEqual(self.api.count("/api/market/orders"), 1)
        self.assertIn("regionId=18", [u for u in self.api.urls if "market" in u][0])
        self.load(now=1_000_000 + 3700)
        self.assertEqual(self.api.count("/api/market/orders"), 2)
        self.api.fail.add("/api/market")                                      # BitJita tombe : anciens prix gardés
        d = self.load(now=1_000_000 + 9000)
        self.assertEqual(d["prices_at"], 1_000_000 + 3700)
        self.assertTrue(d["prices_error"])
        self.assertEqual(d["unprofitable"][0]["buy_cost"], 792)

    def test_api_down_is_clean(self):
        self.api.fail.add("traveler-tasks")
        d = self.load("Alpha")
        self.assertIn("BitJita ne répond pas", d["error"])
        page = quetes.render(d)
        self.assertIn("BitJita ne répond pas", page)
        self.assertIn("Alpha", page)                                          # menu des membres toujours là
        self.api.fail.add("citizens")
        d = quetes.load(self.client, CLAIM, None, None, self.tmp.name, cache=quetes.TTLCache())
        self.assertIn("BitJita ne répond pas", quetes.render(d))
        self.assertIn("ID du claim", quetes.load(self.client, "", cache=quetes.TTLCache())["error"])

    def test_render_escapes_and_dates(self):
        page = quetes.render(self.load("Alpha"))
        self.assertIn("Données du", page)
        self.assertIn("Bois &lt;script&gt;", page)
        self.assertNotIn("<script>", page)
        self.assertIn("Poisson &lt;b&gt;gras&lt;/b&gt;", page)
        self.assertIn("À rendre maintenant", page)
        self.assertIn("Il manque", page)
        self.assertIn("Peu rentable", page)
        self.assertIn("pas de prix", page)


class QuestServerTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.config_path = os.path.join(self.tmp.name, "riverwood.local.json")
        self.api = FakeApi()
        self.saved = (serve.RW_CONFIG, serve.RW_CLIENT, serve.RW_CACHE, access.LIMITER)
        serve.RW_CONFIG, serve.RW_CLIENT = self.config_path, bitjita.Client(transport=self.api, pause=0)
        serve.RW_CACHE, access.LIMITER = os.path.join(self.tmp.name, "cache"), access.Limiter()
        quetes.MEMORY.clear()
        self.srv = serve.make_server("127.0.0.1", 0)
        self.port = self.srv.server_address[1]
        threading.Thread(target=self.srv.serve_forever, daemon=True).start()

    def tearDown(self):
        self.srv.shutdown()
        self.srv.server_close()
        serve.RW_CONFIG, serve.RW_CLIENT, serve.RW_CACHE, access.LIMITER = self.saved
        quetes.MEMORY.clear()
        self.tmp.cleanup()

    def get(self, path, cookie=None):
        conn = http.client.HTTPConnection("127.0.0.1", self.port, timeout=10)
        conn.request("GET", path, headers={"Cookie": cookie} if cookie else {})
        r = conn.getresponse()
        body = r.read().decode("utf-8", "replace")
        conn.close()
        return r, body

    def test_protected_page(self):
        self.assertEqual(self.get("/quetes")[0].status, 503)                  # pas de mot de passe : fermé
        config = {"claim_id": CLAIM, "password_hash": access.hash_password("x", iterations=1000),
                  "cookie_secret": "s" * 64, "default_member": "Beta"}
        access.save_config(config, self.config_path)
        r, _ = self.get("/quetes")
        self.assertEqual((r.status, r.getheader("Location")), (303, "/connexion?suite=/quetes"))
        self.assertEqual(self.get("/quetes.json")[0].status, 401)
        self.assertEqual(self.api.urls, [])                                   # aucun appel sans session
        cookie = f"{access.COOKIE}={access.make_session(config)}"
        r, body = self.get("/quetes", cookie)
        self.assertEqual(r.status, 200)
        self.assertIn('<option value="' + P2 + '" selected>Beta</option>', body)
        self.assertIn('aria-current="page" class="on">Quêtes', body)
        r, body = self.get("/quetes?pseudo=Intrus&membre=" + P1, cookie)
        self.assertIn("n&#x27;est pas membre de Riverwood", body)
        r, body = self.get("/quetes.json?membre=" + P1, cookie)
        data = json.loads(body)
        self.assertEqual((data["member"]["name"], data["totals"]["ready"]), ("Alpha", 3))
        self.assertIn('href="/quetes"', access.menu("/stats"))


if __name__ == "__main__":
    unittest.main()

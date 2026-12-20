"""Seul point d'appel à l'API publique BitJita (pages Riverwood : stats, puis quêtes et rappels).

Règles (consignes du 20/12) :
- User-Agent générique, aucune information personnelle envoyée ;
- pause d'au moins 0,3 s entre deux requêtes (tous fils confondus) ; la limite de l'API est 250 requêtes/minute ;
- liste fermée des adresses permises ; toute requête qui vise une autre région que la 18 (Keldan) est refusée ;
- délai d'attente, taille de réponse bornée, erreurs propres (BitJitaError) : l'appelant garde ses anciennes données.
Bibliothèque standard seulement.
"""
import json
import re
import threading
import time
import urllib.error
import urllib.parse
import urllib.request

BASE = "https://bitjita.com"
USER_AGENT = "riverwood-site/0.1"
REGION = 18
MIN_PAUSE = 0.35          # secondes entre deux requêtes
TIMEOUT = 20              # secondes
MAX_BYTES = 4 * 1024 * 1024

_ID = r"\d{1,20}"
# Adresses permises (lecture seule). Les pages Quêtes et Rappels ajouteront les leurs ici, et nulle part ailleurs.
ALLOWED = [re.compile("^" + p + "$") for p in (
    rf"/api/claims/{_ID}",
    rf"/api/claims/{_ID}/citizens",
    rf"/api/claims/{_ID}/inventories",
    rf"/api/players/{_ID}",
    rf"/api/players/{_ID}/skill-rankings",
    rf"/api/players/{_ID}/traveler-tasks",
    rf"/api/players/{_ID}/inventories",
    rf"/api/players/{_ID}/placeables",
    r"/api/market/orders",
    rf"/api/items/{_ID}",
    rf"/api/cargo/{_ID}",
    r"/static/experience/levels\.json",
)]
REGION_PARAMS = ("regionId", "region")
NEEDS_REGION = ("/api/market/orders",)   # requêtes qui couvrent tout le monde si on oublie la région


class BitJitaError(Exception):
    """Erreur d'appel (refus local, réseau, code HTTP, réponse illisible). Message court, sans adresse complète."""


def check_request(path, params):
    """Refuse ce qui n'est pas dans la liste ou qui vise une autre région que R18."""
    if not any(p.match(path) for p in ALLOWED):
        raise BitJitaError(f"Requête non permise : {path.split('/')[2] if path.count('/') > 1 else path}")
    for key in REGION_PARAMS:
        if key in params and str(params[key]) != str(REGION):
            raise BitJitaError("Seule la région 18 est permise")
    if path in NEEDS_REGION and str(params.get("regionId")) != str(REGION):
        raise BitJitaError("Région 18 obligatoire pour cette requête")


def urllib_transport(url, headers, timeout):
    """Transport réel : rend (code HTTP, contenu). Remplacé par une fausse API dans les tests."""
    request = urllib.request.Request(url, headers=headers, method="GET")
    try:
        with urllib.request.urlopen(request, timeout=timeout) as r:
            body = r.read(MAX_BYTES + 1)
            return r.status, body
    except urllib.error.HTTPError as e:
        return e.code, b""


class Client:
    def __init__(self, transport=None, pause=MIN_PAUSE, timeout=TIMEOUT, sleep=time.sleep, clock=time.monotonic):
        self.transport = transport or urllib_transport
        self.pause = max(pause, 0)
        self.timeout = timeout
        self.sleep, self.clock = sleep, clock
        self._lock = threading.Lock()
        self._last = None
        self.count = 0                    # requêtes envoyées (pour le journal)

    def get(self, path, params=None):
        params = {k: v for k, v in (params or {}).items() if v is not None}
        check_request(path, params)
        url = BASE + path + ("?" + urllib.parse.urlencode(params) if params else "")
        headers = {"User-Agent": USER_AGENT, "Accept": "application/json"}
        with self._lock:                  # une requête à la fois, espacées
            if self._last is not None:
                wait = self.pause - (self.clock() - self._last)
                if wait > 0:
                    self.sleep(wait)
            try:
                status, body = self.transport(url, headers, self.timeout)
            except (OSError, ValueError) as e:   # réseau coupé, délai dépassé, TLS…
                raise BitJitaError(f"BitJita injoignable ({type(e).__name__})") from None
            finally:
                self._last = self.clock()
                self.count += 1
        if status != 200:
            raise BitJitaError(f"BitJita a répondu {status}")
        if len(body) > MAX_BYTES:
            raise BitJitaError("Réponse trop grosse")
        try:
            return json.loads(body)
        except ValueError:
            raise BitJitaError("Réponse illisible") from None

    # Raccourcis pour la page Stats
    def claim(self, claim_id):
        return self.get(f"/api/claims/{claim_id}")

    def citizens(self, claim_id):
        return self.get(f"/api/claims/{claim_id}/citizens")

    def player(self, player_id):
        return self.get(f"/api/players/{player_id}")

    def skill_rankings(self, player_id):
        return self.get(f"/api/players/{player_id}/skill-rankings")

    def levels(self):
        return self.get("/static/experience/levels.json")

    # Page Rappels
    def placeables(self, player_id):
        return self.get(f"/api/players/{player_id}/placeables")

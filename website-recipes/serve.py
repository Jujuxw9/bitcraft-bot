"""Serveur web du site des recettes (maquette : sur le PC ; plus tard : dans le conteneur Unraid).

    py -3 -B website-recipes/serve.py                 http://127.0.0.1:8790
    options : --host 0.0.0.0 --port 8790

Sert la page (public/), le fichier de données et les images (build/, fabriqués par tools/build_data.py).
Reçoit les demandes « bug / idée » sur une seule adresse (POST /api/feedback), vérifiées par feedback.py (DS-001).
Pages Riverwood protégées par mot de passe (/stats, /quetes, /rappels et leurs .json) : access.py
pour la connexion (POST /connexion, POST /deconnexion), stats_page.py et releve.py pour les stats, quetes.py pour
les quêtes (calcul à l'ouverture, ?membre=<id> ou ?pseudo=<nom>), rappels.py pour les objets posés (relevé
toutes les 30 min dans data/rappels.json, même filtre ?membre= / ?pseudo=).
Bibliothèque standard seulement. En-têtes de sécurité et pas d'indexation par les moteurs de recherche.
"""
import argparse
import email.utils
import gzip
import ipaddress
import json
import mimetypes
import os
import posixpath
import sys
import threading
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, unquote, urlsplit

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import feedback  # noqa: E402  (module voisin)
import access  # noqa: E402
import releve  # noqa: E402
import stats_page  # noqa: E402
import bitjita  # noqa: E402
import quetes  # noqa: E402
import rappels  # noqa: E402
RW_CONFIG = access.CONFIG_PATH   # réglages privés des pages Riverwood (remplacés dans les tests)
RW_DB = releve.DB_PATH
RW_CLIENT = bitjita.Client()     # un seul client BitJita pour les pages (pause entre requêtes partagée)
RW_CACHE = quetes.CACHE_DIR      # cache des prix du marché (remplacé dans les tests)
RW_REMINDERS = rappels.STATE_PATH   # dernier état des objets posés (remplacé dans les tests)
FEEDBACK = feedback.Store(os.path.join(HERE, "feedback"))   # jamais servi : resolve() ne connaît pas ce dossier
_GZ_CACHE = {}   # fichier → (date de modification, contenu compressé) : on ne recompresse pas à chaque visite
PUBLIC = os.path.join(HERE, "public")
BUILD = os.path.join(HERE, "build")
TYPES = {".js": "text/javascript; charset=utf-8", ".css": "text/css; charset=utf-8", ".html": "text/html; charset=utf-8",
         ".json": "application/json; charset=utf-8", ".webp": "image/webp", ".png": "image/png", ".svg": "image/svg+xml", ".txt": "text/plain; charset=utf-8"}
HEADERS = {
    "X-Content-Type-Options": "nosniff",
    "X-Frame-Options": "DENY",
    "Referrer-Policy": "no-referrer",
    "X-Robots-Tag": "noindex, nofollow",
    "Content-Security-Policy": "default-src 'self'; img-src 'self' data:; style-src 'self'; script-src 'self'; "
                               "connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'",
    "Permissions-Policy": "camera=(), microphone=(), geolocation=(), payment=(), usb=()",
    "Cross-Origin-Opener-Policy": "same-origin",
    "Cross-Origin-Resource-Policy": "same-origin",
}
# Pages Riverwood : mêmes règles, sauf l'envoi du formulaire de connexion vers ce site, et jamais de cache.
# Pages Riverwood : formulaires (connexion, déconnexion) vers le site lui-même. Avec « no-referrer », le navigateur
# envoie « Origin: null » à la validation du formulaire et la vérification d'origine refuse tout : « same-origin »
# garde le Referer hors des autres sites mais laisse passer la vraie origine.
RW_HEADERS = {"Content-Security-Policy": HEADERS["Content-Security-Policy"].replace("form-action 'none'", "form-action 'self'"),
              "Referrer-Policy": "same-origin"}
MAX_LOGIN_BODY = 2048


def is_https(client_ip, headers):
    """Vrai si le visiteur passe par HTTPS (Nginx Proxy Manager sur le réseau local le dit dans X-Forwarded-Proto)."""
    try:
        local = ipaddress.ip_address(client_ip).is_private
    except ValueError:
        local = False
    return local and (headers.get("X-Forwarded-Proto") or "").strip().lower() == "https"


def version():
    try:
        with open(os.path.join(HERE, "VERSION"), encoding="utf-8") as f:
            return f.read().strip()
    except OSError:
        return "?"


def resolve(url_path):
    """Chemin demandé → fichier sur le disque, ou None. Refuse toute sortie des dossiers servis."""
    path = posixpath.normpath(unquote(urlsplit(url_path).path))
    if path in ("/", "/index.html", "."):
        return os.path.join(PUBLIC, "index.html")
    if path == "/robots.txt":
        return "robots"
    if path == "/version.txt":
        return "version"
    rel = path.lstrip("/")
    if rel == "data.json":
        base, rel = BUILD, "data.json"
    elif rel.startswith("icons/") and rel.endswith(".webp"):
        base = BUILD
    elif "/" not in rel and os.path.splitext(rel)[1] in (".js", ".css", ".png", ".svg", ".html"):
        base = PUBLIC
    else:
        return None
    full = os.path.realpath(os.path.join(base, *rel.split("/")))
    if not full.startswith(os.path.realpath(base) + os.sep) or not os.path.isfile(full):
        return None
    return full


def visitor(client_ip, headers):
    """Qui envoie (pour la limite par personne, en mémoire seulement).
    Derrière Nginx Proxy Manager, la vraie adresse est dans X-Real-IP ; on ne croit cet en-tête que s'il vient
    du réseau local (le proxy), sinon n'importe qui pourrait se faire passer pour quelqu'un d'autre."""
    try:
        local = ipaddress.ip_address(client_ip).is_private
    except ValueError:
        local = False
    forwarded = (headers.get("X-Real-IP") or "").strip()
    if local and forwarded:
        try:
            return str(ipaddress.ip_address(forwarded))
        except ValueError:
            pass
    return client_ip


class Handler(BaseHTTPRequestHandler):
    server_version = "RiverwoodRecipes"
    sys_version = ""
    timeout = 10             # une connexion lente ou muette est coupée (ne bloque pas le serveur)

    def log_message(self, fmt, *args):   # journal court, sans adresse de visiteur
        pass

    def send(self, code, body, ctype, cache="no-cache", source=None, etag=None, modified=None, extra=None):
        gz = "gzip" in (self.headers.get("Accept-Encoding") or "") and ctype.split(";")[0] in (
            "application/json", "text/javascript", "text/css", "text/html") and len(body) > 1024
        if gz:
            stamp = os.path.getmtime(source) if source else None
            cached = _GZ_CACHE.get(source)
            if source and cached and cached[0] == stamp:
                body = cached[1]
            else:
                body = gzip.compress(body, 6)
                if source:
                    _GZ_CACHE[source] = (stamp, body)
        self.send_response(code)
        self.send_header("Content-Type", ctype)
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", cache)
        if etag:
            self.send_header("ETag", etag)
        if modified:
            self.send_header("Last-Modified", modified)
        if gz:
            self.send_header("Content-Encoding", "gzip")
            self.send_header("Vary", "Accept-Encoding")
        for k, v in {**HEADERS, **(extra or {})}.items():
            self.send_header(k, v)
        self.end_headers()
        if self.command != "HEAD":
            self.wfile.write(body)

    # ---- Pages Riverwood protégées ----

    def rw_send(self, code, html_text, cookie=None, location=None, ctype=None):
        extra = dict(RW_HEADERS)
        if cookie:
            extra["Set-Cookie"] = cookie
        if location:
            extra["Location"] = location
        self.send(code, html_text.encode("utf-8"), ctype or TYPES[".html"], "no-store", extra=extra)

    def protected(self, path, render):
        """Garde commune des pages protégées : sert render() si la session est valide, sinon la connexion."""
        config = access.load_config(RW_CONFIG)
        if not access.configured(config):
            if path.endswith(".json"):
                return self.rw_send(503, json.dumps({"error": "closed"}), ctype=TYPES[".json"])
            return self.rw_send(503, access.login_page(path, closed=True))
        if not access.session_valid(config, access.read_cookie(self.headers.get("Cookie"))):
            if path.endswith(".json"):
                return self.rw_send(401, json.dumps({"error": "login"}), ctype=TYPES[".json"])
            return self.rw_send(303, "", location="/connexion?suite=" + access.safe_next(path))
        try:
            body, ctype = render()
        except Exception as e:   # la page ne plante jamais le serveur
            print("Erreur de page Riverwood :", type(e).__name__, flush=True)
            return self.rw_send(500, access.layout("Erreur", "<p>Erreur du serveur. Réessayer plus tard.</p>", path))
        return self.rw_send(200, body, ctype=ctype)

    def riverwood_get(self):
        """Rend True si l'adresse est une page Riverwood (déjà servie), False sinon."""
        parts = urlsplit(self.path)
        query = parse_qs(parts.query)
        if parts.path == "/stats":
            member = (query.get("membre") or [""])[0]
            member = member if member.isdigit() else None
            self.protected("/stats", lambda: (stats_page.render(RW_DB, member), TYPES[".html"]))
        elif parts.path == "/stats.json":
            self.protected("/stats.json", lambda: (json.dumps(stats_page.load(RW_DB)), TYPES[".json"]))
        elif parts.path in ("/quetes", "/quetes.json"):
            wanted = ((query.get("pseudo") or [""])[0].strip() or (query.get("membre") or [""])[0].strip())[:40]

            def load():
                config = access.load_config(RW_CONFIG)
                return quetes.load(RW_CLIENT, config.get("claim_id"), wanted or None,
                                   config.get("default_member"), RW_CACHE)
            if parts.path == "/quetes":
                self.protected("/quetes", lambda: (quetes.render(load()), TYPES[".html"]))
            else:
                self.protected("/quetes.json", lambda: (json.dumps(load()), TYPES[".json"]))
        elif parts.path in ("/rappels", "/rappels.json"):
            # Lit seulement data/rappels.json (relevé toutes les 30 min par rappels.loop) : aucun appel à BitJita.
            wanted = ((query.get("pseudo") or [""])[0].strip() or (query.get("membre") or [""])[0].strip())[:40]
            if parts.path == "/rappels":
                self.protected("/rappels", lambda: (rappels.render(rappels.load(RW_REMINDERS, wanted or None)),
                                                    TYPES[".html"]))
            else:
                self.protected("/rappels.json", lambda: (json.dumps(rappels.load(RW_REMINDERS, wanted or None)),
                                                         TYPES[".json"]))
        elif parts.path == "/connexion":
            config = access.load_config(RW_CONFIG)
            nxt = (query.get("suite") or ["/stats"])[0]
            self.rw_send(200 if access.configured(config) else 503,
                         access.login_page(nxt, closed=not access.configured(config)))
        else:
            return False
        return True

    def riverwood_post(self, path):
        """POST /connexion (mot de passe → cookie) et POST /deconnexion. Rend False pour une autre adresse."""
        if path not in ("/connexion", "/deconnexion"):
            return False
        self.close_connection = True
        if not feedback.same_origin(self.headers.get("Origin"), self.headers.get("Host")):
            self.rw_send(403, access.layout("Refusé", "<p>Requête refusée.</p>", logged_in=False))
            return True
        secure = is_https(self.client_address[0], self.headers)
        if path == "/deconnexion":
            self.rw_send(303, "", cookie=access.cookie_header("", secure, max_age=0), location="/connexion")
            return True
        try:
            length = int(self.headers.get("Content-Length") or "-1")
        except ValueError:
            length = -1
        if length < 0 or length > MAX_LOGIN_BODY or self.headers.get("Transfer-Encoding"):
            self.rw_send(413, access.login_page("/stats", "Requête invalide."))
            return True
        form = parse_qs(self.rfile.read(length).decode("utf-8", "replace"))
        password = (form.get("mot_de_passe") or [""])[0]
        nxt = access.safe_next((form.get("suite") or ["/stats"])[0])
        config = access.load_config(RW_CONFIG)
        code, message = access.check_login(config, password, visitor(self.client_address[0], self.headers))
        if code == 200:
            cookie = access.cookie_header(access.make_session(config), secure)
            self.rw_send(303, "", cookie=cookie, location=nxt)
        else:
            self.rw_send(code, access.login_page(nxt, message, closed=(code == 503)))
        return True

    def do_GET(self):
        if self.riverwood_get():
            return
        f = resolve(self.path)
        if f == "robots":
            return self.send(200, b"User-agent: *\nDisallow: /\n", TYPES[".txt"])
        if f == "version":
            return self.send(200, version().encode(), TYPES[".txt"])
        if not f:
            return self.send(404, b"Not found", TYPES[".txt"])
        ext = os.path.splitext(f)[1]
        cache = "public, max-age=604800" if ext == ".webp" else "no-cache"
        # Étiquette du fichier (date + taille) : un visiteur qui a déjà la même version reçoit « 304, rien n'a
        # changé » au lieu de tout retélécharger (les données font 0,5 Mo compressées). Les mises à jour arrivent
        # quand même tout de suite : le navigateur redemande à chaque visite (« no-cache »).
        st = os.stat(f)
        etag = 'W/"%x-%x"' % (st.st_mtime_ns, st.st_size)
        modified = email.utils.formatdate(int(st.st_mtime), usegmt=True)
        asked = self.headers.get("If-None-Match")
        if (etag in [t.strip() for t in asked.split(",")]) if asked else self.headers.get("If-Modified-Since") == modified:
            return self.not_modified(etag, cache, modified)
        with open(f, "rb") as fh:
            body = fh.read()
        self.send(200, body, TYPES.get(ext) or mimetypes.guess_type(f)[0] or "application/octet-stream", cache, f, etag, modified)

    def not_modified(self, etag, cache, modified):
        self.send_response(304)
        self.send_header("ETag", etag)
        self.send_header("Last-Modified", modified)
        self.send_header("Cache-Control", cache)
        self.send_header("Vary", "Accept-Encoding")
        for k, v in HEADERS.items():
            self.send_header(k, v)
        self.end_headers()

    do_HEAD = do_GET

    def answer(self, code, payload):
        self.send(code, json.dumps(payload).encode(), "application/json; charset=utf-8", "no-store")

    def do_POST(self):
        """Seule entrée de données du site : les demandes bug / idée (DS-001)."""
        if self.riverwood_post(urlsplit(self.path).path):
            return
        try:
            if urlsplit(self.path).path != "/api/feedback":
                raise feedback.Refused(404, "Not found.")
            if not feedback.same_origin(self.headers.get("Origin"), self.headers.get("Host")):
                raise feedback.Refused(403, "Forbidden.")
            if (self.headers.get("Content-Type") or "").split(";")[0].strip().lower() != "application/json":
                raise feedback.Refused(415, "Invalid request.")
            if self.headers.get("Transfer-Encoding"):
                raise feedback.Refused(411, "Invalid request.")
            try:
                length = int(self.headers.get("Content-Length") or "-1")
            except ValueError:
                length = -1
            if length < 0:
                raise feedback.Refused(411, "Invalid request.")
            if length > feedback.MAX_BODY:
                raise feedback.Refused(413, "Text too long.")
            raw = self.rfile.read(length)
            request = feedback.validate(raw, version())
            FEEDBACK.add(request, visitor(self.client_address[0], self.headers))
            self.answer(200, {"ok": True})
        except feedback.Refused as e:
            self.close_connection = True
            self.answer(e.code, {"ok": False, "error": e.message})
        except (OSError, ValueError):
            self.close_connection = True
            self.answer(500, {"ok": False, "error": "Server error. Please try again later."})


class Server(ThreadingHTTPServer):
    daemon_threads = True
    request_queue_size = 64
    # 20 connexions servies en même temps au plus (Julien, 28/11). Les suivantes attendent leur tour
    # (quelques millisecondes en temps normal) ; après 10 s d'attente, elles sont coupées : le serveur ne s'écroule pas.
    max_connections = 20
    queue_wait = 10

    def __init__(self, *args, **kwargs):
        super().__init__(*args, **kwargs)
        self.slots = threading.BoundedSemaphore(self.max_connections)

    def process_request(self, request, client_address):
        if not self.slots.acquire(timeout=self.queue_wait):
            self.shutdown_request(request)
            return
        try:
            super().process_request(request, client_address)
        except Exception:
            self.slots.release()
            raise

    def handle_error(self, request, client_address):
        # Visiteur parti avant la réponse : normal, rien à écrire. Le reste : journal court, sans adresse ni détail.
        exc = sys.exc_info()[1]
        if isinstance(exc, (ConnectionError, TimeoutError)):
            return
        print("Erreur du serveur web :", type(exc).__name__, flush=True)

    def process_request_thread(self, request, client_address):
        try:
            super().process_request_thread(request, client_address)
        finally:
            self.slots.release()


def make_server(host, port):
    return Server((host, port), Handler)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--host", default="127.0.0.1")
    ap.add_argument("--port", type=int, default=8790)
    args = ap.parse_args()
    if not os.path.exists(os.path.join(BUILD, "data.json")):
        print("Données absentes : lancer d'abord tools/build_data.py")
    srv = make_server(args.host, args.port)
    print(f"Site des recettes : http://{args.host}:{args.port}")
    srv.serve_forever()


if __name__ == "__main__":
    main()

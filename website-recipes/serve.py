"""Serveur web du site des recettes (maquette : sur le PC ; plus tard : dans le conteneur Unraid).

    py -3 -B website-recipes/serve.py                 http://127.0.0.1:8790
    options : --host 0.0.0.0 --port 8790

Sert la page (public/), le fichier de données et les images (build/, fabriqués par tools/build_data.py).
Reçoit les demandes « bug / idée » sur une seule adresse (POST /api/feedback), vérifiées par feedback.py (DS-001).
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
from urllib.parse import unquote, urlsplit

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import feedback  # noqa: E402  (module voisin)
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

    def send(self, code, body, ctype, cache="no-cache", source=None, etag=None, modified=None):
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
        for k, v in HEADERS.items():
            self.send_header(k, v)
        self.end_headers()
        if self.command != "HEAD":
            self.wfile.write(body)

    def do_GET(self):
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

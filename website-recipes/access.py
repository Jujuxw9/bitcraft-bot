"""Accès protégé des pages Riverwood (/stats, puis /quetes et /rappels) : mot de passe, cookie signé, limite d'essais.

- Réglages privés dans riverwood.local.json (ignoré par Git) : ID du claim, hachage du mot de passe, secret du cookie.
  Modèle avec valeurs factices : riverwood.example.json. Mot de passe défini par tools/mot_de_passe.py.
- Mot de passe haché en PBKDF2-SHA256 avec sel ; comparaison en temps constant.
- Cookie de session signé HMAC-SHA256 (HttpOnly, SameSite=Strict, Secure en HTTPS), valable 30 jours.
  La clé de signature dépend aussi du hachage : changer le mot de passe déconnecte tout le monde.
- Sans mot de passe ou sans secret configuré : pages fermées (jamais ouvertes par défaut).
- 5 essais ratés par visiteur en 15 min, 30 pour tout le site : au-delà, refus (429) jusqu'à la fin de la fenêtre.
Bibliothèque standard seulement.
"""
import base64
import hashlib
import hmac
import html
import json
import os
import secrets
import threading
import time

HERE = os.path.dirname(os.path.abspath(__file__))
CONFIG_PATH = os.path.join(HERE, "riverwood.local.json")
COOKIE = "rw_session"
SESSION_DAYS = 30
ITERATIONS = 200_000
MAX_FAILS_VISITOR = 5
MAX_FAILS_SITE = 30
FAIL_WINDOW = 15 * 60

# Pages protégées et menu commun (ordre d'affichage). Une page sans route encore est montrée « bientôt ».
PAGES = [("/stats", "Stats"), ("/quetes", "Quêtes"), ("/rappels", "Rappels")]
READY = {"/stats", "/quetes", "/rappels"}


def load_config(path=None):
    """Réglages privés, ou {} si le fichier manque ou est illisible (les pages restent alors fermées)."""
    try:
        with open(path or CONFIG_PATH, encoding="utf-8") as f:
            data = json.load(f)
        return data if isinstance(data, dict) else {}
    except (OSError, ValueError):
        return {}


def save_config(config, path=None):
    path = path or CONFIG_PATH
    tmp = path + ".tmp"
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(config, f, indent=2, ensure_ascii=False)
        f.write("\n")
    try:
        os.chmod(tmp, 0o600)
    except OSError:
        pass
    os.replace(tmp, path)


def hash_password(password, salt=None, iterations=ITERATIONS):
    salt = salt or secrets.token_bytes(16)
    digest = hashlib.pbkdf2_hmac("sha256", password.encode("utf-8"), salt, iterations)
    return f"pbkdf2_sha256${iterations}${salt.hex()}${digest.hex()}"


def verify_password(password, stored):
    try:
        algo, iterations, salt, digest = str(stored).split("$")
        if algo != "pbkdf2_sha256":
            return False
        test = hashlib.pbkdf2_hmac("sha256", password.encode("utf-8"), bytes.fromhex(salt), int(iterations))
        return hmac.compare_digest(test, bytes.fromhex(digest))
    except (ValueError, TypeError):
        return False


def configured(config):
    """Vrai seulement si un mot de passe haché ET un secret de cookie assez long sont présents."""
    return (str(config.get("password_hash", "")).startswith("pbkdf2_sha256$")
            and len(str(config.get("cookie_secret", ""))) >= 32)


def _key(config):
    return (str(config["cookie_secret"]) + "|" + str(config["password_hash"])).encode("utf-8")


def _sign(config, message):
    mac = hmac.new(_key(config), message.encode("ascii"), hashlib.sha256).digest()
    return base64.urlsafe_b64encode(mac).decode("ascii").rstrip("=")


def make_session(config, now=None):
    expires = int((now or time.time()) + SESSION_DAYS * 86400)
    message = f"{expires}.{secrets.token_urlsafe(12)}"
    return f"{message}.{_sign(config, message)}"


def session_valid(config, value, now=None):
    if not configured(config) or not value:
        return False
    try:
        expires, nonce, sig = value.split(".")
        if int(expires) < (now or time.time()):
            return False
    except ValueError:
        return False
    return hmac.compare_digest(sig, _sign(config, f"{expires}.{nonce}"))


def read_cookie(header, name=COOKIE):
    for part in (header or "").split(";"):
        k, _, v = part.strip().partition("=")
        if k == name:
            return v.strip()
    return ""


def cookie_header(value, secure, max_age=SESSION_DAYS * 86400):
    flags = f"{COOKIE}={value}; Path=/; Max-Age={max_age}; HttpOnly; SameSite=Strict"
    return flags + ("; Secure" if secure else "")


def safe_next(target):
    """Page où revenir après connexion : seulement une des pages protégées (pas de redirection vers ailleurs)."""
    return target if target in dict(PAGES) else "/stats"


class Limiter:
    """Compte les essais ratés (en mémoire seulement)."""

    def __init__(self, per_visitor=MAX_FAILS_VISITOR, per_site=MAX_FAILS_SITE, window=FAIL_WINDOW, clock=time.time):
        self.per_visitor, self.per_site, self.window, self.clock = per_visitor, per_site, window, clock
        self.fails = {}
        self.lock = threading.Lock()

    def _recent(self, who):
        limit = self.clock() - self.window
        self.fails[who] = [t for t in self.fails.get(who, []) if t > limit]
        if not self.fails[who]:
            del self.fails[who]
            return []
        return self.fails[who]

    def blocked(self, visitor):
        with self.lock:
            return len(self._recent(visitor)) >= self.per_visitor or len(self._recent("*")) >= self.per_site

    def failed(self, visitor):
        with self.lock:
            now = self.clock()
            self.fails.setdefault(visitor, []).append(now)
            self.fails.setdefault("*", []).append(now)

    def succeeded(self, visitor):
        with self.lock:
            self.fails.pop(visitor, None)


LIMITER = Limiter()


def check_login(config, password, visitor, limiter=LIMITER):
    """Rend (code, message) : 200 si bon, 401 mauvais mot de passe, 429 trop d'essais, 503 non configuré."""
    if not configured(config):
        return 503, "Accès non configuré : lancer tools/mot_de_passe.py sur le serveur."
    if limiter.blocked(visitor):
        return 429, "Trop d'essais ratés. Réessayer dans 15 minutes."
    if verify_password(password or "", config["password_hash"]):
        limiter.succeeded(visitor)
        return 200, ""
    limiter.failed(visitor)
    return 401, "Mot de passe incorrect."


# ---- Gabarit commun des pages protégées (menu entre les 3 pages) ----

def esc(text):
    return html.escape(str(text), quote=True)


RECIPE_LINKS = [("/#/", "Search"), ("/#/supplies", "Supplies"), ("/#/tools", "Tools"),
                ("/#/project", "Project"), ("/#/feedback", "Feedback")]


def menu(current, logged_in=True):
    """Menu commun à tout le site : mêmes liens que public/index.html (vérifié par les tests)."""
    recipes = "".join(f'<a href="{path}" data-nav="{path[1:]}">{esc(label)}</a>' for path, label in RECIPE_LINKS)
    links = []
    for path, label in PAGES:
        if path == current:
            links.append(f'<a href="{path}" aria-current="page" class="on">{esc(label)}</a>')
        elif path in READY:
            links.append(f'<a href="{path}">{esc(label)}</a>')
        else:
            links.append(f'<span class="muted" title="Bientôt">{esc(label)}</span>')
    out = ('<nav class="nav" aria-label="Menu">'
           '<div class="nav-group"><span class="nav-label">Recipes</span>' + recipes + '</div>'
           '<div class="nav-group nav-guild"><span class="nav-label" title="Mot de passe demandé">🔒 Riverwood</span>'
           + "".join(links) + "</div></nav>")
    if logged_in:
        out += ('<form class="logout" method="post" action="/deconnexion">'
                '<button class="btn ghost small" type="submit">Déconnexion</button></form>')
    return out


def layout(title, body, current="", logged_in=True):
    return ("<!doctype html><html lang=\"fr\"><head><meta charset=\"utf-8\">"
            "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">"
            "<meta name=\"robots\" content=\"noindex, nofollow\">"
            f"<title>{esc(title)} · Riverwood</title>"
            "<link rel=\"icon\" href=\"/favicon.svg\"><link rel=\"stylesheet\" href=\"/style.css\">"
            "<link rel=\"stylesheet\" href=\"/riverwood.css\"></head><body>"
            "<header class=\"top\"><a class=\"brand\" href=\"/#/\"><span class=\"brand-mark\">⚒</span>"
            "<span class=\"brand-text\"><b>Riverwood</b> Recipes</span></a>"
            + menu(current, logged_in) + "</header><main class=\"rw\">" + body + "</main></body></html>")


def login_page(next_path, message="", closed=False):
    if closed:
        body = ('<div class="card rw-login"><h1>Page fermée</h1><p>' + esc(message or
                "Accès non configuré : lancer tools/mot_de_passe.py sur le serveur.") + "</p></div>")
    else:
        error = f'<p class="rw-error" role="alert">{esc(message)}</p>' if message else ""
        body = ('<div class="card rw-login"><h1>Connexion</h1>'
                '<p class="muted">Pages réservées aux membres de Riverwood.</p>' + error +
                '<form method="post" action="/connexion">'
                f'<input type="hidden" name="suite" value="{esc(safe_next(next_path))}">'
                '<label>Mot de passe <input type="password" name="mot_de_passe" autocomplete="current-password" '
                'required autofocus></label> <button class="btn" type="submit">Entrer</button></form></div>')
    return layout("Connexion", body, logged_in=False)

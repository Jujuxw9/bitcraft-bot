"""Demandes « bug / idée » envoyées par les visiteurs (DS-001). Utilisé par serve.py.

C'est la seule partie du serveur qui reçoit des données d'Internet : tout est vérifié et limité ici.
- une seule adresse (POST /api/feedback), JSON seulement, 4 Ko au plus ;
- même site seulement (l'en-tête Origin doit correspondre au site) : un autre site ne peut pas envoyer à la place d'un visiteur ;
- champs connus seulement, longueurs limitées, caractères de contrôle retirés ;
- piège à robots (champ caché « website » qui doit rester vide) ;
- limites : 2 minutes entre deux demandes d'une même personne, 5 par heure, 50 par jour en tout, fichier plafonné à 2 Mo ;
- l'adresse IP ne sert qu'à la limite, en mémoire seulement : elle n'est jamais écrite ;
- le fichier est écrit en ajout seul, droits réduits, et n'est jamais servi par le site.
"""
import json
import os
import re
import threading
import time
import uuid
from urllib.parse import urlsplit

MAX_BODY = 4096
MAX_MESSAGE = 2000
MIN_MESSAGE = 5
MAX_NAME = 40
MAX_PAGE = 200
COOLDOWN = 120          # secondes entre deux demandes d'une même personne (Julien, 28/11)
PER_PERSON_HOUR = 5
PER_DAY = 50
MAX_FILE = 2 * 1024 * 1024
TYPES = ("bug", "idea")
_CONTROL = re.compile(r"[\x00-\x08\x0b-\x1f\x7f-\x9f​-‏‪-‮⁦-⁩]")


class Refused(Exception):
    """Demande refusée : code HTTP et court message (anglais, montré au visiteur)."""
    def __init__(self, code, message):
        super().__init__(message)
        self.code = code
        self.message = message


def clean(value, limit, multiline=False):
    if value is None:
        return ""
    if not isinstance(value, str):
        raise Refused(400, "Invalid request.")
    value = value.replace("\r\n", "\n").replace("\r", "\n")
    if not multiline:
        value = value.replace("\n", " ").replace("\t", " ")
    value = _CONTROL.sub("", value).strip()
    if len(value) > limit:
        raise Refused(400, "Text too long.")
    return value


def same_origin(origin, host):
    """Vrai si l'en-tête Origin désigne ce site (même nom et port que l'en-tête Host)."""
    if not origin or not host:
        return False
    parts = urlsplit(origin)
    return parts.scheme in ("http", "https") and parts.netloc.lower() == host.strip().lower()


def validate(raw, version):
    """Corps JSON → demande propre (dict). Lève Refused sinon."""
    try:
        data = json.loads(raw.decode("utf-8"))
    except (UnicodeDecodeError, ValueError):
        raise Refused(400, "Invalid request.")
    if not isinstance(data, dict):
        raise Refused(400, "Invalid request.")
    if data.get("website"):                      # piège à robots : un humain ne voit pas ce champ
        raise Refused(400, "Invalid request.")
    kind = data.get("type")
    if kind not in TYPES:
        raise Refused(400, "Choose Bug or Idea.")
    message = clean(data.get("message"), MAX_MESSAGE, multiline=True)
    if len(message) < MIN_MESSAGE:
        raise Refused(400, "Message too short.")
    return {
        "id": uuid.uuid4().hex[:12],
        "date": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
        "type": kind,
        "name": clean(data.get("name"), MAX_NAME),
        "page": clean(data.get("page"), MAX_PAGE),
        "message": message,
        "version": version,
    }


class Store:
    """Fichier des demandes + limites. Une seule écriture à la fois (le serveur répond à plusieurs visiteurs en même temps)."""

    def __init__(self, folder, now=time.time):
        self.folder = folder
        self.path = os.path.join(folder, "requests.jsonl")
        self.now = now
        self.lock = threading.Lock()
        self.by_person = {}      # personne → dates des dernières demandes (mémoire seulement)
        self.day = []            # dates des demandes des dernières 24 h

    def check_limits(self, person):
        t = self.now()
        recent = [x for x in self.by_person.get(person, []) if t - x < 3600]
        self.day = [x for x in self.day if t - x < 86400]
        if recent and t - recent[-1] < COOLDOWN:
            wait = int(COOLDOWN - (t - recent[-1])) + 1
            raise Refused(429, "Please wait %d seconds before sending another message." % wait)
        if len(recent) >= PER_PERSON_HOUR:
            raise Refused(429, "Too many requests. Please try again later.")
        if len(self.day) >= PER_DAY:
            raise Refused(429, "Too many requests today. Please try again tomorrow.")
        return t, recent

    def add(self, request, person):
        with self.lock:
            t, recent = self.check_limits(person)
            os.makedirs(self.folder, mode=0o770, exist_ok=True)
            size = os.path.getsize(self.path) if os.path.exists(self.path) else 0
            line = (json.dumps(request, ensure_ascii=False) + "\n").encode("utf-8")
            if size + len(line) > MAX_FILE:
                raise Refused(503, "Feedback box is full. Please tell Julien in game.")
            fd = os.open(self.path, os.O_WRONLY | os.O_APPEND | os.O_CREAT | getattr(os, "O_NOFOLLOW", 0), 0o660)
            try:
                os.write(fd, line)
            finally:
                os.close(fd)
            self.by_person[person] = recent + [t]
            self.day.append(t)
            if len(self.by_person) > 10000:      # mémoire bornée
                self.by_person = {k: v for k, v in self.by_person.items() if v and t - v[-1] < 3600}

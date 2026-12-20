"""Relevé quotidien des membres de Riverwood (page Stats), dans data/stats.sqlite.

    python3 -B website-recipes/releve.py             fait le relevé du jour s'il est dû (sinon ne fait rien)
    python3 -B website-recipes/releve.py --boucle    tourne sans fin (c'est ce que lance container.py)

- Un relevé par jour, à 06h00 heure de Paris. Journée de relevé = 06h00 → 05h59 le lendemain : au démarrage,
  rattrapage si le relevé de la journée en cours manque (avant 06h00, il compte pour la veille).
- Jamais deux relevés pour la même date (clé primaire sur la date, vérifiée avant et pendant l'écriture).
- Liste des membres relue à chaque relevé (/api/claims/{claim}/citizens) : jamais de liste figée.
- Contenu : par membre (niveau total, XP totale, XP et niveau par métier, temps joué, dernière connexion, rangs),
  par date (trésor, réserves). ≈ 2 + 2 × membres requêtes (≈ 20 pour 9 membres).
- Si BitJita ne répond pas : rien n'est écrit, nouvel essai 30 min plus tard ; la page garde « données du … ».
Fuseau : zoneinfo « Europe/Paris ». Si la base des fuseaux manque (image Docker minimale), repli sur l'heure
locale du conteneur, que container.py règle sur Paris (heure d'été comprise) avec la variable TZ.
"""
import datetime
import json
import os
import sqlite3
import sys
import threading
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import access   # noqa: E402  (module voisin : lecture des réglages privés)
import bitjita  # noqa: E402

DATA = os.path.join(HERE, "data")
DB_PATH = os.path.join(DATA, "stats.sqlite")
HOUR = 6
RETRY_AFTER = 30 * 60
CHECK_EVERY = 60

try:
    from zoneinfo import ZoneInfo
    PARIS = ZoneInfo("Europe/Paris")
except Exception:   # base des fuseaux absente : heure locale du conteneur (TZ réglée par container.py)
    PARIS = None

SCHEMA = """
CREATE TABLE IF NOT EXISTS snapshots (
    day TEXT PRIMARY KEY, taken_at INTEGER NOT NULL, treasury INTEGER, supplies INTEGER, max_supplies INTEGER,
    members INTEGER NOT NULL, requests INTEGER, errors TEXT);
CREATE TABLE IF NOT EXISTS members (
    day TEXT NOT NULL, player_id TEXT NOT NULL, name TEXT NOT NULL, total_level INTEGER, total_xp INTEGER,
    time_played INTEGER, time_signed_in INTEGER, last_login TEXT, PRIMARY KEY (day, player_id));
CREATE TABLE IF NOT EXISTS skills (
    day TEXT NOT NULL, player_id TEXT NOT NULL, skill_id INTEGER NOT NULL, skill_name TEXT NOT NULL,
    level INTEGER, xp INTEGER, rank INTEGER, rank_total INTEGER, PRIMARY KEY (day, player_id, skill_id));
"""
IGNORED_SKILLS = {"ANY"}


def connect(path=DB_PATH):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    db = sqlite3.connect(path, timeout=10)
    db.executescript(SCHEMA)
    return db


def paris_now(now=None):
    ts = now if now is not None else time.time()
    if PARIS is None:
        return datetime.datetime.fromtimestamp(ts).astimezone()
    return datetime.datetime.fromtimestamp(ts, PARIS)


def due(db, now=None):
    """Date (AAAA-MM-JJ, heure de Paris) du relevé à faire maintenant, ou None.

    Une « journée de relevé » va de 06h00 à 05h59 le lendemain : un rattrapage à 04h compte pour la veille,
    et le relevé de 06h00 a donc toujours lieu (pas de dérive de l'heure).
    """
    now = now if now is not None else time.time()
    day = (paris_now(now) - datetime.timedelta(hours=HOUR)).strftime("%Y-%m-%d")
    if db.execute("SELECT 1 FROM snapshots WHERE day = ?", (day,)).fetchone():
        return None
    return day


# ---- Lecture des réponses BitJita (champs vus le 20/12 ; noms de repli au cas où l'API change un peu) ----

def _int(value):
    try:
        return int(float(value))
    except (TypeError, ValueError):
        return None


def _first(d, *keys):
    for k in keys:
        if isinstance(d, dict) and d.get(k) not in (None, ""):
            return d[k]
    return None


def parse_citizens(data):
    rows = data
    if isinstance(data, dict):
        rows = _first(data, "citizens", "members", "players") or []
    out = []
    for c in rows if isinstance(rows, list) else []:
        pid = _first(c, "entityId", "playerEntityId", "player_entity_id", "id")
        name = _first(c, "userName", "username", "name", "playerName")
        if pid is None or not str(pid).isdigit():
            continue
        out.append({"id": str(pid), "name": str(name or pid), "total_level": _int(_first(c, "totalLevel")),
                    "total_xp": _int(_first(c, "totalXP", "totalXp", "totalExperience")),
                    "skills": c.get("skills") if isinstance(c.get("skills"), (dict, list)) else {}})
    return out


def level_for(xp, levels):
    """Niveau pour une XP donnée d'après levels.json ([{level, xp}], XP cumulée au début du niveau)."""
    best = 1
    for row in levels:
        if xp >= row["xp"]:
            best = max(best, row["level"])
    return best


def parse_player(data, levels):
    p = data.get("player", data) if isinstance(data, dict) else {}
    names = {str(k): v.get("name", str(k)) for k, v in (p.get("skillMap") or {}).items() if isinstance(v, dict)}
    skills = {}
    for e in p.get("experience") or []:
        sid, xp = _int(e.get("skill_id")), _int(e.get("quantity"))
        name = names.get(str(sid), f"Métier {sid}")
        if sid is None or xp is None or name in IGNORED_SKILLS:
            continue
        skills[sid] = {"name": name, "xp": xp, "level": level_for(xp, levels) if levels else None}
    return {"time_played": _int(p.get("timePlayed")), "time_signed_in": _int(p.get("timeSignedIn")),
            "last_login": p.get("lastLoginTimestamp"), "skills": skills}


def parse_rankings(data):
    out = {}
    for sid, r in ((data or {}).get("rankings") or {}).items():
        if isinstance(r, dict) and _int(sid) is not None:
            out[_int(sid)] = (_int(r.get("rank")), _int(r.get("totalPlayers")))
    return out


def parse_claim(data):
    c = data.get("claim", data) if isinstance(data, dict) else {}
    region = _int(c.get("regionId"))
    if region is not None and region != bitjita.REGION:
        raise bitjita.BitJitaError("Le claim n'est pas en région 18")
    return {"treasury": _int(c.get("treasury")), "supplies": _int(c.get("supplies")),
            "max_supplies": _int(c.get("maxSupplies"))}


def citizen_skill_levels(citizen):
    """Niveaux par métier donnés par citizens (repli si l'XP du joueur manque) : {nom ou id: niveau}."""
    skills = citizen.get("skills") or {}
    if isinstance(skills, list):
        return {str(_first(s, "name", "skillName", "skill_id", "skillId")): _int(_first(s, "level", "value"))
                for s in skills if isinstance(s, dict)}
    return {str(k): _int(v.get("level") if isinstance(v, dict) else v) for k, v in skills.items()}


# ---- Relevé ----

def _levels(client, cache_dir):
    path = os.path.join(cache_dir, "levels.json")
    try:
        with open(path, encoding="utf-8") as f:
            levels = json.load(f)
        if isinstance(levels, list) and levels:
            return levels
    except (OSError, ValueError):
        pass
    try:
        levels = [{"level": int(r["level"]), "xp": int(r["xp"])} for r in client.levels()]
    except (bitjita.BitJitaError, KeyError, TypeError, ValueError):
        return []
    os.makedirs(cache_dir, exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        json.dump(levels, f)
    return levels


def collect(client, claim_id, cache_dir):
    """Interroge BitJita et rend le relevé en mémoire. Lève BitJitaError si les membres ou le claim manquent."""
    errors = []
    members = parse_citizens(client.citizens(claim_id))
    if not members:
        raise bitjita.BitJitaError("Aucun membre lu")
    claim = parse_claim(client.claim(claim_id))
    levels = _levels(client, cache_dir)
    for m in members:
        try:
            m.update(parse_player(client.player(m["id"]), levels))
        except bitjita.BitJitaError as e:
            errors.append(f"{m['name']} : {e}")
            m.update({"time_played": None, "time_signed_in": None, "last_login": None, "skills": {}})
        try:
            ranks = parse_rankings(client.skill_rankings(m["id"]))
        except bitjita.BitJitaError as e:
            errors.append(f"{m['name']} (rangs) : {e}")
            ranks = {}
        by_name = citizen_skill_levels(m)
        for sid, s in m["skills"].items():
            if s["level"] is None:
                s["level"] = by_name.get(s["name"], by_name.get(str(sid)))
            s["rank"], s["rank_total"] = ranks.get(sid, (None, None))
    return {"claim": claim, "members": members, "errors": errors}


def store(db, day, snapshot, now=None, requests=None):
    """Écrit le relevé d'une date en une seule transaction. Rend False si cette date existe déjà (pas de doublon)."""
    now = int(now if now is not None else time.time())
    c = snapshot["claim"]
    try:
        with db:
            db.execute("INSERT INTO snapshots VALUES (?,?,?,?,?,?,?,?)",
                       (day, now, c["treasury"], c["supplies"], c["max_supplies"], len(snapshot["members"]),
                        requests, "\n".join(snapshot["errors"]) or None))
            for m in snapshot["members"]:
                db.execute("INSERT INTO members VALUES (?,?,?,?,?,?,?,?)",
                           (day, m["id"], m["name"], m["total_level"], m["total_xp"], m["time_played"],
                            m["time_signed_in"], m["last_login"]))
                for sid, s in m["skills"].items():
                    db.execute("INSERT INTO skills VALUES (?,?,?,?,?,?,?,?)",
                               (day, m["id"], sid, s["name"], s["level"], s["xp"], s["rank"], s["rank_total"]))
    except sqlite3.IntegrityError:
        return False
    return True


def run_once(client, claim_id, db_path=DB_PATH, now=None, log=print):
    """Fait le relevé s'il est dû. Rend la date écrite, ou None (pas dû, déjà fait ou erreur)."""
    db = connect(db_path)
    try:
        day = due(db, now)
        if not day:
            return None
        before = client.count
        snapshot = collect(client, claim_id, os.path.join(os.path.dirname(db_path), "cache"))
        if not store(db, day, snapshot, now, client.count - before):
            return None
        log(f"Relevé Riverwood du {day} : {len(snapshot['members'])} membres, "
            f"{client.count - before} requêtes" + (f", {len(snapshot['errors'])} erreur(s)" if snapshot["errors"] else ""))
        return day
    finally:
        db.close()


def loop(config_path=None, db_path=DB_PATH, client=None, log=print, stop=None):
    """Tâche de fond : vérifie chaque minute si un relevé est dû ; après une erreur, attend 30 min."""
    client = client or bitjita.Client()
    stop = stop or threading.Event()
    retry_at = 0
    while not stop.is_set():
        if time.time() >= retry_at:
            claim_id = str(access.load_config(config_path).get("claim_id", ""))
            if not claim_id.isdigit():
                log("Relevé Riverwood : claim_id absent de riverwood.local.json, relevé en pause")
                retry_at = time.time() + RETRY_AFTER
            else:
                try:
                    run_once(client, claim_id, db_path, log=log)
                except (bitjita.BitJitaError, sqlite3.Error, OSError) as e:
                    log(f"Relevé Riverwood raté ({e}) : nouvel essai dans 30 min")
                    retry_at = time.time() + RETRY_AFTER
                except Exception as e:   # jamais d'arrêt du site à cause du relevé
                    log(f"Relevé Riverwood : erreur imprévue {type(e).__name__}")
                    retry_at = time.time() + RETRY_AFTER
        stop.wait(CHECK_EVERY)


def main():
    if "--boucle" in sys.argv:
        loop()
        return
    claim_id = str(access.load_config().get("claim_id", ""))
    if not claim_id.isdigit():
        sys.exit("claim_id absent de riverwood.local.json (voir riverwood.example.json)")
    try:
        day = run_once(bitjita.Client(), claim_id)
    except bitjita.BitJitaError as e:
        sys.exit(f"Relevé raté : {e}")
    print(f"Relevé écrit : {day}" if day else "Rien à faire : relevé du jour déjà présent (ou pas encore 06h00)")


if __name__ == "__main__":
    main()

"""Page /rappels (protégée) : objets posés par les membres de Riverwood (pièges, collecteurs, cultures…).

    python3 -B website-recipes/rappels.py             fait un passage maintenant (tous les membres)
    python3 -B website-recipes/rappels.py --boucle    un passage toutes les 30 min (c'est ce que lance container.py)

- Membres relus à chaque passage (/api/claims/{claim}/citizens, via quetes.members) : jamais de liste figée.
- Pour chaque membre : /api/players/{id}/placeables (≈ 1 + 9 requêtes toutes les 30 min, ≈ 480 par jour).
- Stockage : dernier état seulement, dans data/rappels.json (quelques dizaines de Ko), avec pour chaque objet
  l'heure de son passage à « prêt » quand on la connaît (`createdAt` du nouvel état, ou passage vu entre deux relevés).
- Si BitJita ne répond pas : l'ancien état est gardé (pour tout le monde, ou pour le membre en erreur) et la page
  affiche « données du … ».
Rappels sur la page seulement (pas de notification). Rendu côté serveur, aucun script.
« Dans l'eau » : objets à tag « Sift » (Sift Collector, la « jarre posée dans l'eau ») et filets de pêche.
"""
import datetime
import json
import os
import sys
import threading
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from access import esc, layout  # noqa: E402
import access  # noqa: E402
import bitjita  # noqa: E402
import quetes  # noqa: E402  (liste des membres relue depuis citizens, cache 10 min)
import releve  # noqa: E402  (heure de Paris)

STATE_PATH = os.path.join(HERE, "data", "rappels.json")
INTERVAL = 30 * 60
STALE_AFTER = 75 * 60          # au-delà, la page signale des données anciennes
CATEGORIES = [("ready", "Prêt maintenant"), ("timed", "Prêt à heure connue"),
              ("growing", "En cours"), ("attention", "À entretenir")]
URGENCY_TO_CATEGORY = {"ready": "ready", "needs_attention": "attention"}   # growing : timed ou growing


# ---- Lecture de la réponse BitJita ----

def parse_time(value):
    """Heure de l'API (texte « 2026-12-19 20:59:21.7+00 », secondes ou millisecondes) → secondes, ou None."""
    if value in (None, ""):
        return None
    if isinstance(value, (int, float)) and not isinstance(value, bool):
        return float(value) / 1000 if value > 1e11 else float(value)
    text = str(value).strip().replace(" ", "T")
    if text.endswith("Z"):
        text = text[:-1] + "+00:00"
    elif len(text) > 3 and text[-3] in "+-" and text[-2:].isdigit():   # « +00 » → « +00:00 »
        text += ":00"
    try:
        t = datetime.datetime.fromisoformat(text)
    except ValueError:
        try:
            return parse_time(float(value))
        except (TypeError, ValueError):
            return None
    if t.tzinfo is None:
        t = t.replace(tzinfo=datetime.timezone.utc)
    return t.timestamp()


def is_water(name, tag):
    """Objet posé dans l'eau : Sift Collector (tag « Sift ») ou filet de pêche."""
    return str(tag or "").lower() == "sift" or "fishing net" in f"{name} {tag}".lower()


def _quantity(qty, name):
    """« 27 × Bois », « ≈ 30 × Écorce » (moyenne de l'API), « Graine (parfois) » (moins d'une en moyenne)."""
    if not isinstance(qty, (int, float)) or isinstance(qty, bool) or qty == 1:
        return name
    if qty < 1:
        return f"{name} (parfois)"
    return f"{qty:g} × {name}" if float(qty).is_integer() else f"≈ {round(qty)} × {name}"


def _harvest(instance, types, lifecycles):
    """Ce qu'on récolte : contenu annoncé par l'API, sinon sorties des actions, sinon nom du cycle de vie."""
    pid = str(instance.get("placeableId") or (instance.get("placeable") or {}).get("id") or "")
    out = []
    for c in ((types or {}).get(pid) or {}).get("contents") or []:
        if isinstance(c, dict) and c.get("name"):
            out.append(_quantity(c.get("expected"), str(c["name"])))
    if not out:
        for action in instance.get("availableInteractions") or []:
            for o in (action or {}).get("outputItemStacks") or []:
                name = ((o or {}).get("info") or {}).get("name")
                if name and name not in out:
                    out.append(str(name))
    if not out:
        life = (lifecycles or {}).get(str(instance.get("lifecycleId")))
        if isinstance(life, dict) and life.get("name"):
            out.append(str(life["name"]))
    return out


def parse_placeables(data):
    """Objets d'un membre : [{id, name, tag, urgency, category, next_at, exact, harvest, water}] (idle ignorés)."""
    data = data if isinstance(data, dict) else {}
    types, lifecycles = data.get("types") or {}, data.get("lifecycles") or {}
    out = []
    for inst in data.get("instances") or []:
        if not isinstance(inst, dict):
            continue
        p = inst.get("placeable") or {}
        urgency = str(inst.get("urgency") or "")
        name, tag = str(p.get("name") or "Objet inconnu"), str(p.get("tag") or "")
        exact = bool(inst.get("nextStateExact"))
        next_at = parse_time(inst.get("nextStateAt"))
        if urgency == "growing":
            category = "timed" if exact and next_at else "growing"
        else:
            category = URGENCY_TO_CATEGORY.get(urgency)
        if not category:
            continue   # idle ou inconnu : rien à rappeler
        out.append({"id": str(inst.get("entityId") or ""), "name": name, "tag": tag, "urgency": urgency,
                    "category": category, "next_at": next_at if exact else None, "exact": exact,
                    "state_at": parse_time(inst.get("createdAt")),
                    "harvest": _harvest(inst, types, lifecycles), "water": is_water(name, tag)})
    return out


def mark_ready_since(objects, previous, now):
    """Heure du passage à « prêt ». L'API recrée l'objet à chaque changement d'état (« Full … », « Grown … »),
    donc son `createdAt` est l'heure du passage (vu le 20/12 : collecteurs pleins à 03h18). À défaut : heure
    gardée du relevé d'avant, heure exacte annoncée alors, ou « maintenant » si l'objet n'était pas prêt."""
    before = {o.get("id"): o for o in previous or [] if o.get("id")}
    for o in objects:
        old = before.get(o["id"])
        if o["category"] != "ready":
            o["ready_since"] = None
        elif o.get("state_at") and o["state_at"] <= now:
            o["ready_since"] = o["state_at"]
        elif old and old.get("category") == "ready":
            o["ready_since"] = old.get("ready_since")
        elif old and old.get("next_at") and old["next_at"] <= now:
            o["ready_since"] = old["next_at"]          # heure exacte annoncée au relevé d'avant
        elif old:
            o["ready_since"] = now                     # passage vu entre deux relevés
        else:
            o["ready_since"] = None                    # déjà prêt la première fois qu'on le voit
    return objects


# ---- Relevé toutes les 30 min ----

def load_state(path=STATE_PATH):
    try:
        with open(path, encoding="utf-8") as f:
            state = json.load(f)
        return state if isinstance(state, dict) else {}
    except (OSError, ValueError):
        return {}


def save_state(state, path=STATE_PATH):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    tmp = path + ".tmp"
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(state, f, ensure_ascii=False, separators=(",", ":"))
    os.replace(tmp, path)


def poll(client, claim_id, previous=None, now=None, cache=None):
    """Un passage sur tous les membres actuels. Rend le nouvel état (jamais d'exception BitJita :
    si la liste des membres manque, l'ancien état est rendu avec l'erreur)."""
    now = time.time() if now is None else now
    previous = previous or {}
    old_members = {m.get("id"): m for m in previous.get("members") or []}
    try:
        rows = quetes.members(client, claim_id, cache or quetes.TTLCache())
    except bitjita.BitJitaError as e:
        return dict(previous, error=f"Membres illisibles ({e})", tried_at=now)
    if not rows and previous.get("members"):
        return dict(previous, error="Liste des membres vide : ancien état gardé", tried_at=now)
    members, errors = [], 0
    for m in rows:
        old = old_members.get(m["id"]) or {}
        try:
            objects = parse_placeables(client.placeables(m["id"]))
        except bitjita.BitJitaError as e:
            errors += 1
            members.append({"id": m["id"], "name": m["name"], "taken_at": old.get("taken_at"),
                            "objects": old.get("objects") or [], "error": str(e)})
            continue
        mark_ready_since(objects, old.get("objects"), now)
        members.append({"id": m["id"], "name": m["name"], "taken_at": now, "objects": objects, "error": None})
    if rows and errors == len(rows) and previous.get("taken_at"):
        return dict(previous, error="BitJita ne répond pas pour les objets posés", tried_at=now)
    return {"taken_at": now, "tried_at": now, "members": members,
            "error": f"{errors} membre(s) non relu(s)" if errors else None}


def run_once(client, claim_id, path=STATE_PATH, now=None, log=print, cache=None):
    before = client.count
    state = poll(client, claim_id, load_state(path), now, cache)
    save_state(state, path)
    n = sum(len(m["objects"]) for m in state.get("members") or [])
    log(f"Rappels Riverwood : {len(state.get('members') or [])} membres, {n} objets, "
        f"{client.count - before} requêtes" + (f" ({state['error']})" if state.get("error") else ""))
    return state


def loop(config_path=None, path=STATE_PATH, client=None, log=print, stop=None, interval=INTERVAL):
    """Tâche de fond : un passage au démarrage puis toutes les 30 min. Ne s'arrête jamais sur une erreur."""
    client = client or bitjita.Client()
    stop = stop or threading.Event()
    while not stop.is_set():
        claim_id = str(access.load_config(config_path).get("claim_id", ""))
        if not claim_id.isdigit():
            log("Rappels Riverwood : claim_id absent de riverwood.local.json, en pause")
        else:
            try:
                run_once(client, claim_id, path, log=log)
            except Exception as e:   # jamais d'arrêt du site à cause des rappels
                log(f"Rappels Riverwood : erreur imprévue {type(e).__name__}")
        stop.wait(interval)


# ---- Données de la page ----

def fr_time(ts, now):
    """« 03h18 », « demain à 03h18 », « hier à 03h18 » ou « le 22/12 à 03h18 » (heure de Paris)."""
    t, today = releve.paris_now(ts), releve.paris_now(now).date()
    hm = t.strftime("%Hh%M")
    if t.date() == today:
        return hm
    if t.date() == today + datetime.timedelta(days=1):
        return "demain à " + hm
    if t.date() == today - datetime.timedelta(days=1):
        return "hier à " + hm
    return t.strftime("le %d/%m à ") + hm


def group(objects):
    """Regroupe les objets identiques (même catégorie, nom et récolte). Heure : la plus tôt et la plus tard."""
    groups = {}
    for o in objects:
        key = (o["category"], o["name"], tuple(o.get("harvest") or ()))
        g = groups.setdefault(key, {"category": o["category"], "name": o["name"], "harvest": list(key[2]),
                                    "count": 0, "first_at": None, "last_at": None, "ready_since": None,
                                    "water": o.get("water", False)})
        g["count"] += 1
        for field, src, pick in (("first_at", "next_at", min), ("last_at", "next_at", max),
                                 ("ready_since", "ready_since", min)):
            if o.get(src):
                g[field] = o[src] if g[field] is None else pick(g[field], o[src])
    order = {c: i for i, (c, _) in enumerate(CATEGORIES)}
    return sorted(groups.values(), key=lambda g: (order[g["category"]], g["first_at"] or 0, g["name"]))


def counts(members):
    out = {c: 0 for c, _ in CATEGORIES}
    for m in members:
        for o in m["objects"]:
            out[o["category"]] += 1
    return out


def load(path=STATE_PATH, wanted=None, now=None):
    """Toutes les données de la page (aussi servies en JSON). Ne lève pas."""
    now = time.time() if now is None else now
    state = load_state(path)
    members = state.get("members") or []
    out = {"taken_at": state.get("taken_at"), "tried_at": state.get("tried_at"), "error": state.get("error"),
           "stale": bool(state.get("taken_at")) and now - state["taken_at"] > STALE_AFTER,
           "members": [{"id": m["id"], "name": m["name"]} for m in members], "member": None, "refused": None}
    shown = members
    if wanted:
        try:
            m = quetes.find_member(members, wanted)
            out["member"], shown = {"id": m["id"], "name": m["name"]}, [m]
        except quetes.QuestError as e:
            out["refused"], shown = str(e), []
    out["counts"] = counts(shown)
    out["list"] = []
    for m in sorted(shown, key=lambda m: m["name"].lower()):
        groups = group(m["objects"])
        out["list"].append({"id": m["id"], "name": m["name"], "taken_at": m.get("taken_at"), "error": m.get("error"),
                            "counts": counts([m]), "water": [g for g in groups if g["water"]],
                            "groups": [g for g in groups if not g["water"]]})
    out["list"].sort(key=lambda m: (-m["counts"]["ready"], -m["counts"]["timed"], m["name"].lower()))
    return out


# ---- Rendu ----

def _when(ts):
    return releve.paris_now(ts).strftime("%d/%m/%Y à %Hh%M")


def status(g, now):
    """Libellé d'un groupe : « Prêt maintenant », « Prêt à 03h18 », « En cours », « À entretenir »."""
    c = g["category"]
    if c == "ready":
        since = g.get("ready_since")
        if not since:
            return "Prêt maintenant"
        if now - since > 48 * 3600:   # date ancienne : souvent l'enregistrement chez BitJita, pas le vrai passage
            return "Prêt maintenant (depuis plus de 2 jours)"
        return f"Prêt maintenant (depuis {fr_time(since, now)})"
    if c == "timed":
        first, last = fr_time(g["first_at"], now), fr_time(g["last_at"], now)
        text = "Prêt à " + first + (f" – {last}" if last != first else "")
        return text + (" (heure passée, à vérifier)" if g["last_at"] <= now else "")
    return "En cours" if c == "growing" else "À entretenir"


def _row(g, now):
    harvest = (f' <span class="muted small">→ {esc(", ".join(g["harvest"]))}</span>' if g["harvest"] else "")
    return (f'<tr class="rw-{g["category"]}"><td><b>{esc(status(g, now))}</b></td>'
            f'<td>{g["count"]} × {esc(g["name"])}{harvest}</td></tr>')


def _table(groups, now):
    return ('<div class="rw-scroll"><table class="rw-table rw-remind"><tbody>'
            + "".join(_row(g, now) for g in groups) + "</tbody></table></div>")


def _form(data):
    current = (data.get("member") or {}).get("id")
    options = '<option value="">Tous les membres</option>' + "".join(
        f'<option value="{esc(m["id"])}"{" selected" if m["id"] == current else ""}>{esc(m["name"])}</option>'
        for m in sorted(data.get("members") or [], key=lambda m: m["name"].lower()))
    return ('<form class="card rw-pick" method="get" action="/rappels">'
            f'<label>Membre <select name="membre">{options}</select></label> '
            '<label>ou pseudo <input type="text" name="pseudo" maxlength="40" autocomplete="off"></label> '
            '<button class="btn" type="submit">Voir</button></form>')


def render(data, now=None):
    now = time.time() if now is None else now
    body = ["<h1>Rappels : objets posés</h1>", _form(data)]
    if not data.get("taken_at"):
        body.append('<div class="card rw-note"><p>Aucun relevé pour l\'instant. Le premier se fait au démarrage '
                    'du site, puis toutes les 30 minutes.</p></div>')
        return layout("Rappels", "".join(body), current="/rappels")
    note = f"Données du {_when(data['taken_at'])} (heure de Paris), relevées toutes les 30 min"
    body.append(f'<p class="muted small">{note}.</p>')
    if data.get("error") or data.get("stale"):
        detail = data.get("error") or "pas de relevé récent"
        body.append(f'<p class="rw-warn small">Attention : {esc(detail)}. Les données affichées sont celles du '
                    f'{_when(data["taken_at"])}.</p>')
    if data.get("refused"):
        body.append(f'<div class="card rw-note"><p class="rw-error" role="alert">{esc(data["refused"])}</p></div>')
        return layout("Rappels", "".join(body), current="/rappels")
    c = data["counts"]
    body.append('<section class="card rw-counts"><p class="rw-big">'
                f'<b>{c["ready"]}</b> prêt(s) maintenant · <b>{c["timed"]}</b> prêt(s) à heure connue · '
                f'<b>{c["growing"]}</b> en cours · <b>{c["attention"]}</b> à entretenir</p>'
                '<p class="muted small">Heures de Paris. « En cours » : l\'API ne donne pas d\'heure exacte. '
                'Rappels sur cette page seulement.</p></section>')
    for m in data["list"]:
        parts = [f'<section class="card"><h2>{esc(m["name"])}</h2>']
        if m.get("error"):
            when = f"données du {_when(m['taken_at'])}" if m.get("taken_at") else "aucune donnée"
            parts.append(f'<p class="rw-warn small">Non relu au dernier passage ({esc(m["error"])}) : {when}.</p>')
        if m["water"]:
            parts.append("<h3>Dans l'eau</h3>" + _table(m["water"], now))
        if m["groups"]:
            parts.append(("<h3>Autres objets</h3>" if m["water"] else "") + _table(m["groups"], now))
        if not m["water"] and not m["groups"]:
            parts.append('<p class="muted">Aucun objet à surveiller.</p>')
        body.append("".join(parts) + "</section>")
    return layout("Rappels", "".join(body), current="/rappels")


def main():
    claim_id = str(access.load_config().get("claim_id", ""))
    if not claim_id.isdigit():
        sys.exit("claim_id absent de riverwood.local.json (voir riverwood.example.json)")
    if "--boucle" in sys.argv:
        loop()
        return
    run_once(bitjita.Client(), claim_id)


if __name__ == "__main__":
    main()

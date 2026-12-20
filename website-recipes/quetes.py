"""Page /quetes (protégée) : quêtes de voyageur d'un membre de Riverwood, croisées avec le stock et les prix R18.

- Membres relus dans /api/claims/{claim}/citizens (jamais de liste figée ; gardés 10 min en mémoire).
  Choix dans un menu, ou pseudo tapé : refusé s'il n'est pas membre de Riverwood.
- Pour le membre : /api/players/{id}/traveler-tasks (quêtes, seulement région 18, non finies) et
  /api/players/{id}/inventories (sac, ceinture, chariot, Settlement Stash de Riverwood, autres stocks en R18).
- Stock commun : /api/claims/{claim}/inventories (les coffres de la colonie, gardés 2 min en mémoire).
  Attention : `itemType` est un nombre (0 objet, 1 cargo) chez le joueur, `item_type` un texte dans les coffres.
- Prix : /api/market/orders?regionId=18, réduits au plus bas prix de vente et au meilleur ordre d'achat
  par objet, gardés 1 h dans data/cache/market_r18.json (repli sur l'ancien fichier si BitJita ne répond pas).
- Récompense en pièces = objet 1 (Hex Coin) de `rewardedItems`.
Classement :
- « À rendre maintenant » : tout est en stock ; trié par gain net = pièces − valeur de revente des objets
  (meilleur ordre d'achat R18). Le stock est réservé dans cet ordre : une quête dont le stock est déjà pris par
  une quête mieux placée est signalée (stock commun) et ne compte pas dans le total.
- « Il manque… » : objet, quantité, coût d'achat (plus bas prix de vente × quantité) ou « pas de prix ».
- « Peu rentable » : coût d'achat des manquants > récompense.
Recettes des manquants : pas encore (À vérifier).
"""
import json
import os
import sys
import threading
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from access import esc, layout  # noqa: E402
import bitjita  # noqa: E402
import releve  # noqa: E402

REGION = 18
COIN = ("item", 1)
CACHE_DIR = os.path.join(HERE, "data", "cache")
PRICE_FILE = "market_r18.json"
PRICE_TTL = 3600
MEMBERS_TTL = 600
CHESTS_TTL = 120


class QuestError(Exception):
    """Erreur montrée telle quelle sur la page (membre refusé, BitJita injoignable…)."""


# ---- Petits caches en mémoire (membres, coffres) ----

class TTLCache:
    def __init__(self, clock=time.time):
        self.clock, self.data, self.lock = clock, {}, threading.Lock()

    def get(self, key, ttl, load):
        with self.lock:
            hit = self.data.get(key)
            if hit and self.clock() - hit[0] < ttl:
                return hit[1]
        value = load()
        with self.lock:
            self.data[key] = (self.clock(), value)
        return value

    def clear(self):
        with self.lock:
            self.data.clear()


MEMORY = TTLCache()


def _citizens(client, claim_id, cache):
    """Réponse citizens gardée 10 min : membres actuels et noms des métiers."""
    def load():
        data = client.citizens(claim_id)
        rows = releve.parse_citizens(data)
        if not rows:
            raise bitjita.BitJitaError("Aucun membre lu")
        names = data.get("skillNames") if isinstance(data, dict) else None
        names = {str(k): str(v) for k, v in names.items()} if isinstance(names, dict) else {}
        return sorted(rows, key=lambda m: m["name"].lower()), names
    return cache.get(("citizens", claim_id), MEMBERS_TTL, load)


def members(client, claim_id, cache=MEMORY):
    """Membres actuels de Riverwood : [{id, name, skills}] triés par nom."""
    return _citizens(client, claim_id, cache)[0]


def find_member(rows, wanted):
    """Membre par ID ou par pseudo (sans tenir compte des majuscules). QuestError s'il n'est pas de Riverwood."""
    wanted = str(wanted or "").strip()
    for m in rows:
        if wanted == m["id"] or wanted.lower() == m["name"].lower():
            return m
    raise QuestError(f"« {wanted} » n'est pas membre de Riverwood.")


# ---- Stock ----

def _kind(value):
    """Type d'objet normalisé : « item » ou « cargo » (nombre chez le joueur, texte dans les coffres)."""
    if value in (0, "0", "item", "Item"):
        return "item"
    if value in (1, "1", "cargo", "Cargo"):
        return "cargo"
    return None


def _int(value):
    try:
        return int(float(value))
    except (TypeError, ValueError):
        return 0


def _add(stock, kind, item_id, qty, where):
    if kind is None or item_id is None or qty <= 0:
        return
    entry = stock.setdefault((kind, int(item_id)), {"total": 0, "where": {}})
    entry["total"] += qty
    entry["where"][where] = entry["where"].get(where, 0) + qty


def _contents(pocket):
    c = pocket.get("contents") if isinstance(pocket, dict) else None
    if not isinstance(c, dict):
        return None
    item_id = c.get("itemId", c.get("item_id"))
    kind = _kind(c.get("itemType", c.get("item_type")))
    return kind, item_id, _int(c.get("quantity"))


def player_stock(data, claim_id, stock=None):
    """Sac, ceinture, chariot, Settlement Stash de Riverwood… (seulement en R18, pas les réserves d'un autre claim)."""
    stock = {} if stock is None else stock
    for inv in (data or {}).get("inventories") or []:
        if str(inv.get("regionId", REGION)) != str(REGION):
            continue
        claim = inv.get("claimEntityId")
        if claim not in (None, "") and str(claim) != str(claim_id):
            continue
        where = inv.get("inventoryName") or inv.get("buildingName") or "Autre stock perso"
        for pocket in inv.get("pockets") or []:
            got = _contents(pocket)
            if got:
                _add(stock, *got, where)
    return stock


def claim_stock(data, stock=None):
    """Coffres communs de la colonie (surnom du coffre s'il en a un)."""
    stock = {} if stock is None else stock
    for b in (data or {}).get("buildings") or []:
        where = "Coffre " + str(b.get("buildingNickname") or b.get("buildingName") or "?")
        for pocket in b.get("inventory") or []:
            got = _contents(pocket)
            if got:
                _add(stock, *got, where)
    return stock


# ---- Prix R18 (cache 1 h) ----

def reduce_orders(data):
    """{"item:123": prix} : plus bas prix de vente (coût d'achat) et meilleur ordre d'achat (valeur de revente)."""
    sell, buy = {}, {}
    for orders, best, pick in ((data.get("sellOrders"), sell, min), (data.get("buyOrders"), buy, max)):
        for o in orders or []:
            if str(o.get("regionId", REGION)) != str(REGION) or _int(o.get("quantity")) <= 0:
                continue
            kind = _kind(o.get("itemType"))
            price = _int(o.get("priceThreshold"))
            if kind is None or price <= 0:
                continue
            key = f"{kind}:{o.get('itemId')}"
            best[key] = pick(best[key], price) if key in best else price
    return {"sell": sell, "buy": buy}


def prices(client, cache_dir=CACHE_DIR, now=None):
    """Prix R18 depuis le cache s'il a moins d'1 h, sinon BitJita ; repli sur l'ancien cache en cas d'erreur."""
    now = time.time() if now is None else now
    path = os.path.join(cache_dir, PRICE_FILE)
    old = None
    try:
        with open(path, encoding="utf-8") as f:
            old = json.load(f)
        if now - old["fetched_at"] < PRICE_TTL:
            return old
    except (OSError, ValueError, KeyError, TypeError):
        old = None
    try:
        fresh = reduce_orders(client.get("/api/market/orders", {"regionId": REGION}))
    except bitjita.BitJitaError as e:
        if old:
            return dict(old, stale=str(e))
        return {"fetched_at": None, "sell": {}, "buy": {}, "error": str(e)}
    fresh["fetched_at"] = now
    os.makedirs(cache_dir, exist_ok=True)
    tmp = path + ".tmp"
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(fresh, f)
    os.replace(tmp, path)
    return fresh


# ---- Quêtes ----

def _names(tasks_data):
    names = {}
    for kind, key in (("item", "items"), ("cargo", "cargo")):
        table = tasks_data.get(key) or {}
        for k, v in (table.items() if isinstance(table, dict) else ((r.get("id"), r) for r in table if isinstance(r, dict))):
            if isinstance(v, dict):
                names[(kind, _int(v.get("id", k)))] = str(v.get("name") or k)
    return names


def classify(tasks_data, stock, price, member_skills=None, skill_names=None):
    """Classe les quêtes R18 non finies. Rend {ready, missing, unprofitable, totals}."""
    names = _names(tasks_data)
    skill_names = skill_names or {}
    member_skills = member_skills or {}
    sell, buy = price.get("sell", {}), price.get("buy", {})
    quests = []
    for t in tasks_data.get("tasks") or []:
        if t.get("completed") or str(t.get("regionId")) != str(REGION):
            continue
        coins = sum(_int(r.get("quantity")) for r in t.get("rewardedItems") or []
                    if (_kind(r.get("item_type")), _int(r.get("item_id"))) == COIN)
        other = [f"{_int(r.get('quantity'))} × {names.get((_kind(r.get('item_type')), _int(r.get('item_id'))), '?')}"
                 for r in t.get("rewardedItems") or []
                 if (_kind(r.get("item_type")), _int(r.get("item_id"))) != COIN]
        req = t.get("levelRequirement") or {}
        sid = str(req.get("skill_id", ""))
        need_level = _int(req.get("min_level"))
        have_level = member_skills.get(sid) if isinstance(member_skills, dict) else None
        items, resale, buy_cost, no_price = [], 0, 0, []
        wanted = {}   # même objet sur plusieurs lignes : quantités additionnées
        for r in t.get("requiredItems") or []:
            key = (_kind(r.get("item_type")), _int(r.get("item_id")))
            wanted[key] = wanted.get(key, 0) + (_int(r.get("quantity")) or 0)
        for key, qty in wanted.items():
            have = stock.get(key, {}).get("total", 0)
            missing = max(0, qty - have)
            pkey = f"{key[0]}:{key[1]}"
            unit_buy = buy.get(pkey)
            resale += (unit_buy or 0) * min(qty, have)
            cost = None
            if missing:
                unit_sell = sell.get(pkey)
                if unit_sell is None:
                    no_price.append(names.get(key, str(key[1])))
                else:
                    cost = unit_sell * missing
                    buy_cost += cost
            items.append({"kind": key[0], "id": key[1], "name": names.get(key, f"{key[0]} {key[1]}"),
                          "quantity": qty, "have": have, "missing": missing, "cost": cost,
                          "where": stock.get(key, {}).get("where", {}), "resale_unit": unit_buy})
        quest = {"description": str(t.get("description") or ""), "coins": coins, "other_rewards": other,
                 "skill": skill_names.get(sid) or (f"métier {sid}" if sid else ""), "min_level": need_level,
                 "level_ok": have_level is None or _int(have_level) >= need_level,
                 "items": items, "resale": resale, "net": coins - resale}
        if not any(i["missing"] for i in items):
            quest["status"] = "ready"
        else:
            quest["buy_cost"] = None if no_price else buy_cost
            quest["no_price"] = no_price
            quest["net_if_bought"] = None if no_price else coins - buy_cost - resale
            quest["status"] = "unprofitable" if not no_price and buy_cost > coins else "missing"
        quests.append(quest)

    ready = sorted((q for q in quests if q["status"] == "ready"), key=lambda q: (-q["net"], q["description"]))
    left = {k: v["total"] for k, v in stock.items()}
    for q in ready:   # stock commun : réservé dans l'ordre du classement
        q["conflict"] = any(left.get((i["kind"], i["id"]), 0) < i["quantity"] for i in q["items"])
        if not q["conflict"]:
            for i in q["items"]:
                k = (i["kind"], i["id"])
                left[k] = left.get(k, 0) - i["quantity"]
    missing = sorted((q for q in quests if q["status"] == "missing"),
                     key=lambda q: (q["net_if_bought"] is None, -(q["net_if_bought"] or 0), q["description"]))
    unprofitable = sorted((q for q in quests if q["status"] == "unprofitable"), key=lambda q: -q["net_if_bought"])
    ok = [q for q in ready if not q["conflict"]]
    return {"ready": ready, "missing": missing, "unprofitable": unprofitable,
            "totals": {"open": len(quests), "open_coins": sum(q["coins"] for q in quests),
                       "ready": len(ok), "ready_coins": sum(q["coins"] for q in ok),
                       "ready_net": sum(q["net"] for q in ok), "conflicts": len(ready) - len(ok)}}


def load(client, claim_id, wanted=None, default=None, cache_dir=CACHE_DIR, now=None, cache=MEMORY):
    """Toutes les données de la page (aussi servies en JSON). Ne lève pas : les erreurs vont dans « error »."""
    now = time.time() if now is None else now
    out = {"taken_at": now, "members": [], "member": None, "error": None}
    if not str(claim_id or "").isdigit():
        out["error"] = "Réglage manquant : ID du claim absent de riverwood.local.json."
        return out
    try:
        rows = members(client, claim_id, cache)
        out["members"] = [{"id": m["id"], "name": m["name"]} for m in rows]
        if wanted:
            member = find_member(rows, wanted)
        else:
            try:
                member = find_member(rows, default) if default else rows[0]
            except QuestError:
                member = rows[0]
        out["member"] = {"id": member["id"], "name": member["name"]}
        tasks = client.get(f"/api/players/{member['id']}/traveler-tasks")
        stock = player_stock(client.get(f"/api/players/{member['id']}/inventories"), claim_id)
        chests = cache.get(("chests", claim_id), CHESTS_TTL,
                           lambda: client.get(f"/api/claims/{claim_id}/inventories"))
        claim_stock(chests, stock)
        price = prices(client, cache_dir, now)
        skill_names = _citizens(client, claim_id, cache)[1]
        out.update(classify(tasks, stock, price, member.get("skills"), skill_names))
        out["prices_at"] = price.get("fetched_at")
        out["prices_error"] = price.get("error") or price.get("stale")
    except QuestError as e:
        out["error"] = str(e)
        out["refused"] = True
    except bitjita.BitJitaError as e:
        out["error"] = f"BitJita ne répond pas pour l'instant ({e}). Réessayer dans quelques minutes."
    return out


# ---- Rendu ----

def _n(n):
    return "—" if n is None else f"{n:,}".replace(",", "\u202f")


def _when(ts):
    return releve.paris_now(ts).strftime("%d/%m/%Y à %Hh%M")


def _items_cell(q, show_missing=False):
    parts = []
    for i in q["items"]:
        where = ", ".join(f"{esc(w)} : {_n(n)}" for w, n in sorted(i["where"].items(), key=lambda x: -x[1]))
        text = f"{_n(i['quantity'])} × {esc(i['name'])}"
        if show_missing and i["missing"]:
            cost = "pas de prix" if i["cost"] is None else f"achat {_n(i['cost'])} pièces"
            text += (f' <span class="rw-warn">manque {_n(i["missing"])} ({cost})</span>'
                     f' <span class="muted small">en stock : {_n(i["have"])}</span>')
        elif where:
            text += f' <span class="muted small">({where})</span>'
        parts.append(text)
    return "<br>".join(parts)


def _quest_title(q):
    level = "" if q["level_ok"] else f' <span class="rw-warn">niveau {q["min_level"]} requis</span>'
    skill = f'<span class="muted small">{esc(q["skill"])}</span> ' if q["skill"] else ""
    return skill + esc(q["description"]) + level


def _table(rows, head):
    return ('<div class="rw-scroll"><table class="rw-table rw-quests"><thead><tr>'
            + "".join(f"<th>{h}</th>" for h in head) + "</tr></thead><tbody>" + "".join(rows)
            + "</tbody></table></div>")


def render(data):
    body = ["<h1>Quêtes de voyageur</h1>", _form(data)]
    if data.get("error"):
        body.append(f'<div class="card rw-note"><p class="rw-error" role="alert">{esc(data["error"])}</p></div>')
        return layout("Quêtes", "".join(body), current="/quetes")
    m, t = data["member"], data["totals"]
    when = f"Données du {_when(data['taken_at'])} (heure de Paris)"
    if data.get("prices_at"):
        when += f" · prix du marché R18 du {_when(data['prices_at'])}"
    body.append(f'<p class="muted small">{when}.</p>')
    if data.get("prices_error"):
        body.append(f'<p class="rw-warn small">Prix du marché : {esc(data["prices_error"])}'
                    + (" (anciens prix gardés)." if data.get("prices_at") else " (aucun prix).") + "</p>")
    conflicts = (f" · {t['conflicts']} autre(s) en stock commun déjà pris" if t["conflicts"] else "")
    body.append(f'<section class="card"><h2>{esc(m["name"])}</h2>'
                f'<p class="rw-big"><b>{_n(t["ready"])}</b> quête(s) à rendre maintenant : '
                f'<b>{_n(t["ready_coins"])}</b> pièces (gain net {_n(t["ready_net"])}){conflicts}.</p>'
                f'<p class="muted small">{_n(t["open"])} quêtes ouvertes en R18, {_n(t["open_coins"])} pièces au total. '
                'Stock compté : sac, ceinture, chariot, Settlement Stash et coffres de Riverwood (communs à tous '
                'les membres).</p></section>')

    rows = []
    for q in data["ready"]:
        flag = ' <span class="rw-warn">stock déjà pris par une quête au-dessus</span>' if q["conflict"] else ""
        rows.append(f'<tr><td>{_quest_title(q)}{flag}</td><td>{_items_cell(q)}</td>'
                    f'<td class="num">{_n(q["coins"])}</td><td class="num">{_n(q["resale"])}</td>'
                    f'<td class="num"><b>{_n(q["net"])}</b></td></tr>')
    body.append('<section class="card"><h2>À rendre maintenant (' + str(len(data["ready"])) + ')</h2>'
                + (_table(rows, ["Quête", "Objets (où)", "Pièces", "Revente", "Gain net"]) if rows
                   else '<p class="muted">Aucune quête faisable avec le stock actuel.</p>')
                + '<p class="muted small">Gain net = pièces − valeur de revente des objets (meilleur ordre '
                'd\'achat en R18).</p></section>')

    for key, title, note in (
            ("missing", "Il manque…", "Coût d'achat = plus bas prix de vente en R18 × quantité manquante. "
             "Recettes : à vérifier sur le site des recettes."),
            ("unprofitable", "Peu rentable", "Acheter les objets manquants coûte plus que la récompense.")):
        rows = []
        for q in data[key]:
            cost = "pas de prix" if q["buy_cost"] is None else _n(q["buy_cost"])
            rows.append(f'<tr><td>{_quest_title(q)}</td><td>{_items_cell(q, True)}</td>'
                        f'<td class="num">{_n(q["coins"])}</td><td class="num">{cost}</td>'
                        f'<td class="num">{_n(q["net_if_bought"])}</td></tr>')
        body.append(f'<section class="card"><h2>{title} ({len(data[key])})</h2>'
                    + (_table(rows, ["Quête", "Objets", "Pièces", "Achat", "Gain si acheté"]) if rows
                       else '<p class="muted">Aucune.</p>')
                    + f'<p class="muted small">{note}</p></section>')
    return layout("Quêtes", "".join(body), current="/quetes")


def _form(data):
    current = (data.get("member") or {}).get("id")
    options = "".join(f'<option value="{esc(m["id"])}"{" selected" if m["id"] == current else ""}>'
                      f'{esc(m["name"])}</option>' for m in data.get("members") or [])
    return ('<form class="card rw-pick" method="get" action="/quetes">'
            f'<label>Membre <select name="membre">{options}</select></label> '
            '<label>ou pseudo <input type="text" name="pseudo" maxlength="40" autocomplete="off"></label> '
            '<button class="btn" type="submit">Voir</button></form>')

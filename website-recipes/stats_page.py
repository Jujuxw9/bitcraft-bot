"""Page /stats (protégée) : membres de Riverwood au fil des relevés quotidiens (data/stats.sqlite, voir releve.py).

- Haut de page : trésor et réserves de Riverwood dans le temps.
- Tableau des membres du dernier relevé : niveau total, XP totale, gain d'XP sur 1 j / 7 j / 30 j, dernière connexion.
- /stats?membre=<id> : une courbe par métier (niveau et XP) et le rang mondial.
- Toujours « données du … » ; message clair tant qu'il n'y a qu'un relevé (l'API n'a pas d'historique).
Rendu côté serveur, graphiques en SVG simple, aucun script (la politique de sécurité du site les interdit en ligne).
"""
import datetime
import os
import sqlite3

from access import esc, layout
import releve

GAINS = (1, 7, 30)


def _open(db_path):
    if not os.path.isfile(db_path):
        return None
    try:
        return sqlite3.connect(f"file:{db_path}?mode=ro", uri=True, timeout=5)
    except sqlite3.Error:
        return None


def _day(text):
    return datetime.date.fromisoformat(text)


def fr_date(day):
    return _day(day).strftime("%d/%m/%Y")


def fr_number(n):
    return "—" if n is None else f"{n:,}".replace(",", "\u202f")


def fr_signed(n):
    return "—" if n is None else ("+" if n > 0 else "") + fr_number(n)


def fr_when(ts):
    """Heure de Paris d'un relevé (secondes)."""
    return releve.paris_now(ts).strftime("%d/%m/%Y à %Hh%M")


def fr_login(text, now):
    """« 19/12/2026 (il y a 1 j) » depuis le texte de l'API (ex. « 2026-12-19 09:26:21+00 »)."""
    if not text:
        return "—"
    try:
        t = datetime.datetime.fromisoformat(str(text).replace(" ", "T").replace("+00", "+00:00"))
    except ValueError:
        return esc(text)
    local = t.astimezone(releve.PARIS)
    days = (releve.paris_now(now).date() - local.date()).days
    ago = "aujourd'hui" if days <= 0 else f"il y a {days} j"
    return f"{local.strftime('%d/%m/%Y')} ({ago})"


def load(db_path, now=None):
    """Toutes les données de la page (aussi servies en JSON sur /stats.json)."""
    db = _open(db_path)
    if db is None:
        return {"days": [], "members": [], "colony": []}
    try:
        db.row_factory = sqlite3.Row
        colony = [dict(r) for r in db.execute(
            "SELECT day, taken_at, treasury, supplies, max_supplies, members FROM snapshots ORDER BY day")]
        days = [c["day"] for c in colony]
        if not days:
            return {"days": [], "members": [], "colony": []}
        latest = days[-1]
        history = {}
        for r in db.execute("SELECT day, player_id, total_xp FROM members ORDER BY day"):
            history.setdefault(r["player_id"], []).append((r["day"], r["total_xp"]))
        members = []
        for r in db.execute("SELECT * FROM members WHERE day = ? ORDER BY total_level DESC, name", (latest,)):
            m = dict(r)
            for n in GAINS:
                limit = (_day(latest) - datetime.timedelta(days=n)).isoformat()
                older = [xp for d, xp in history.get(m["player_id"], []) if d <= limit and xp is not None]
                m[f"gain_{n}d"] = (m["total_xp"] - older[-1]) if older and m["total_xp"] is not None else None
            members.append(m)
        return {"days": days, "latest": latest, "taken_at": colony[-1]["taken_at"], "members": members,
                "colony": colony}
    except sqlite3.Error:
        return {"days": [], "members": [], "colony": []}
    finally:
        db.close()


def load_member(db_path, player_id):
    """Historique d'un membre : nom, et pour chaque métier la liste (jour, niveau, XP, rang, total)."""
    db = _open(db_path)
    if db is None:
        return None
    try:
        row = db.execute("SELECT name FROM members WHERE player_id = ? ORDER BY day DESC LIMIT 1",
                         (str(player_id),)).fetchone()
        if not row:
            return None
        skills = {}
        for day, sid, name, level, xp, rank, total in db.execute(
                "SELECT day, skill_id, skill_name, level, xp, rank, rank_total FROM skills WHERE player_id = ? "
                "ORDER BY day", (str(player_id),)):
            skills.setdefault(sid, {"name": name, "points": []})["points"].append(
                {"day": day, "level": level, "xp": xp, "rank": rank, "rank_total": total})
        totals = [{"day": d, "level": lv, "xp": xp} for d, lv, xp in db.execute(
            "SELECT day, total_level, total_xp FROM members WHERE player_id = ? ORDER BY day", (str(player_id),))]
        ordered = sorted(skills.values(), key=lambda s: -(s["points"][-1]["xp"] or 0))
        return {"name": row[0], "skills": ordered, "totals": totals}
    except sqlite3.Error:
        return None
    finally:
        db.close()


def line_chart(points, label, width=320, height=110, css="rw-line"):
    """Petite courbe SVG : points = [(jour, valeur)], valeurs None ignorées. Min et max écrits sur l'axe."""
    pts = [(d, v) for d, v in points if v is not None]
    if not pts:
        return f'<p class="muted small">{esc(label)} : pas de donnée.</p>'
    pad_l, pad_r, pad_t, pad_b = 6, 6, 16, 18
    lo, hi = min(v for _, v in pts), max(v for _, v in pts)
    first, last = _day(pts[0][0]), _day(pts[-1][0])
    span = max((last - first).days, 1)
    w, h = width - pad_l - pad_r, height - pad_t - pad_b

    def xy(d, v):
        x = pad_l + (w * (_day(d) - first).days / span if len(pts) > 1 else w / 2)
        y = pad_t + (h / 2 if hi == lo else h * (hi - v) / (hi - lo))
        return f"{x:.1f},{y:.1f}"

    coords = [xy(d, v) for d, v in pts]
    line = f'<polyline class="{css}" points="{" ".join(coords)}"/>' if len(coords) > 1 else ""
    dots = "".join(f'<circle class="{css}-dot" cx="{c.split(",")[0]}" cy="{c.split(",")[1]}" r="2.5"/>'
                   for c in coords[-30:])
    return (f'<svg class="rw-chart" viewBox="0 0 {width} {height}" role="img" aria-label="{esc(label)}">'
            f'<title>{esc(label)}</title>'
            f'<text class="rw-axis" x="{pad_l}" y="11">{esc(label)} · {fr_number(pts[-1][1])}</text>'
            f'<text class="rw-axis" x="{pad_l}" y="{height - 4}">{fr_date(pts[0][0])}</text>'
            f'<text class="rw-axis" x="{width - pad_r}" y="{height - 4}" text-anchor="end">{fr_date(pts[-1][0])}</text>'
            f'<line class="rw-base" x1="{pad_l}" y1="{pad_t + h}" x2="{pad_l + w}" y2="{pad_t + h}"/>'
            f'{line}{dots}</svg>')


def _notice(data):
    n = len(data["days"])
    if n == 0:
        return ('<div class="card rw-note"><p>Aucun relevé pour l\'instant. Le premier se fait au démarrage du '
                'site puis chaque jour à 06h00 (heure de Paris).</p></div>')
    when = f'<p class="muted small">Données du {fr_when(data["taken_at"])} (heure de Paris) · {n} relevé(s).</p>'
    if n == 1:
        when += ('<div class="card rw-note"><p>Un seul relevé pour l\'instant : les gains d\'XP et les courbes '
                 'apparaîtront après le prochain (chaque jour à 06h00). BitJita ne garde pas d\'historique : '
                 'tout commence au premier relevé du site.</p></div>')
    return when


def render(db_path, member=None, now=None):
    data = load(db_path, now)
    body = ["<h1>Stats des membres</h1>", _notice(data)]
    if not data["days"]:
        return layout("Stats", "".join(body), current="/stats")
    if member:
        body.append(_member_section(db_path, member))
    colony = data["colony"]
    last = colony[-1]
    supplies = fr_number(last["supplies"]) + (f" / {fr_number(last['max_supplies'])}" if last["max_supplies"] else "")
    body.append('<section class="card"><h2>Riverwood</h2>'
                f'<p>Trésor : <b>{fr_number(last["treasury"])}</b> pièces · Réserves : <b>{supplies}</b></p>'
                '<div class="rw-charts">'
                + line_chart([(c["day"], c["treasury"]) for c in colony], "Trésor")
                + line_chart([(c["day"], c["supplies"]) for c in colony], "Réserves", css="rw-line2")
                + "</div></section>")
    rows = []
    for m in data["members"]:
        gains = "".join(f'<td class="num">{fr_signed(m[f"gain_{n}d"])}</td>' for n in GAINS)
        rows.append(f'<tr><td><a href="/stats?membre={esc(m["player_id"])}">{esc(m["name"])}</a></td>'
                    f'<td class="num">{fr_number(m["total_level"])}</td><td class="num">{fr_number(m["total_xp"])}</td>'
                    f'{gains}<td>{fr_login(m["last_login"], now)}</td></tr>')
    body.append('<section class="card"><h2>Membres (' + str(len(data["members"])) + ')</h2>'
                '<div class="rw-scroll"><table class="rw-table"><thead><tr><th>Membre</th><th>Niveau total</th>'
                '<th>XP totale</th><th>Gain 1 j</th><th>Gain 7 j</th><th>Gain 30 j</th><th>Dernière connexion</th>'
                '</tr></thead><tbody>' + "".join(rows) + '</tbody></table></div>'
                '<p class="muted small">Cliquer sur un membre pour voir ses courbes par métier. '
                'Gain = XP gagnée depuis le relevé d\'il y a 1, 7 ou 30 jours (— s\'il n\'existe pas encore).</p>'
                '</section>')
    return layout("Stats", "".join(body), current="/stats")


def _member_section(db_path, player_id):
    m = load_member(db_path, player_id)
    if not m:
        return '<div class="card rw-note"><p>Membre inconnu.</p></div>'
    charts = []
    for s in m["skills"]:
        p = s["points"][-1]
        rank = (f"rang {fr_number(p['rank'])} / {fr_number(p['rank_total'])}" if p["rank"] else "rang —")
        charts.append(f'<div class="rw-skill"><h3>{esc(s["name"])} <span class="muted small">niv. '
                      f'{fr_number(p["level"])} · {fr_number(p["xp"])} XP · {rank}</span></h3>'
                      + line_chart([(q["day"], q["xp"]) for q in s["points"]], "XP " + s["name"], 280, 90)
                      + "</div>")
    total = line_chart([(t["day"], t["xp"]) for t in m["totals"]], "XP totale")
    return (f'<section class="card rw-member"><h2>{esc(m["name"])}</h2><p><a href="/stats">← retour au tableau</a></p>'
            f'{total}<div class="rw-skills">{"".join(charts)}</div></section>')

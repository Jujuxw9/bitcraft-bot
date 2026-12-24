#!/usr/bin/env python3
"""Tests corsés : réunir les resultats-*.json (une machine = un fichier) en un rapport court, et comparer deux versions.

  python3 tools/simulation/corses.py reunir DOSSIER [--sortie corses.json]   -> rapport Markdown à l'écran, JSON réuni écrit
  python3 tools/simulation/corses.py comparer AVANT.json APRES.json           -> taux de réussite et troncs, famille par famille

Code de sortie de « reunir » : 0 = toutes les nuits réussies, 1 = au moins une ratée (ce n'est pas une panne du script).
Fiche : memory/technique/tests-corses.md
"""
import json
import pathlib
import sys
from collections import Counter, defaultdict


def charger(chemins):
    nuits, versions, commits = [], set(), set()
    for p in chemins:
        d = json.loads(pathlib.Path(p).read_text(encoding="utf-8"))
        nuits += d["Nuits"]
        versions.add(d["Version"])
        commits.add(d["Commit"])
    return {"Version": "/".join(sorted(versions)), "Commit": "/".join(sorted(commits)), "Nuits": nuits}


def mediane(v):
    v = sorted(v)
    return v[len(v) // 2] if v else 0


def groupes(nuits):
    g = defaultdict(list)
    for n in nuits:
        g[(n["Familles"], n["Profil"])].append(n)
    return g


def rapport(d):
    l = [f"# Tests corsés — v{d['Version']} ({d['Commit']}), {len(d['Nuits'])} nuits", "",
         "Réussie = nuit au bout, sans arrêt définitif, aucune règle violée.", "",
         "| Familles | Profil | Réussies | Au bout | Troncs (médiane) |", "|---|---|---|---|---|"]
    for (f, p), ns in sorted(groupes(d["Nuits"]).items()):
        l.append(f"| {f} | {p} | {sum(n['Reussie'] for n in ns)}/{len(ns)} | {sum(n['AuBout'] for n in ns)}/{len(ns)} | {mediane([n['Troncs'] for n in ns])} |")
    regles = Counter(r for n in d["Nuits"] for r in {e.split(" — ")[0] for e in n["Ecarts"]})
    l += ["", "## Règles violées (nuits)", ""] + ([f"- {k} : {v}" for k, v in regles.most_common()] or ["Aucune."])
    fins = Counter(n["Fin"] for n in d["Nuits"] if not n["AuBout"])
    l += ["", "## Causes des arrêts définitifs", ""] + ([f"- {v} × {k}" for k, v in fins.most_common(10)] or ["Aucun."])
    ratees = [n for n in d["Nuits"] if not n["Reussie"]]
    l += ["", f"## Nuits ratées à rejouer ({len(ratees)})", ""]
    l += [f"- `{n['Rejouer']}` — {(n['Ecarts'] or [n['Fin']])[0][:160]}" for n in ratees[:30]] or ["Aucune."]
    if len(ratees) > 30:
        l.append(f"- … et {len(ratees) - 30} autres (corses.json)")
    return "\n".join(l)


def comparer(a, b):
    ga, gb = groupes(a["Nuits"]), groupes(b["Nuits"])
    l = [f"# Tests corsés : v{a['Version']} ({a['Commit']}) → v{b['Version']} ({b['Commit']})", "",
         "| Familles | Profil | Réussite avant | Réussite après | Troncs avant | Troncs après |", "|---|---|---|---|---|---|"]
    for k in sorted(set(ga) | set(gb)):
        x, y = ga.get(k, []), gb.get(k, [])
        taux = lambda ns: f"{100 * sum(n['Reussie'] for n in ns) // len(ns)} % ({len(ns)})" if ns else "—"
        l.append(f"| {k[0]} | {k[1]} | {taux(x)} | {taux(y)} | {mediane([n['Troncs'] for n in x]) if x else '—'} | {mediane([n['Troncs'] for n in y]) if y else '—'} |")
    # Graines communes : ratées avant et réussies après (corrigé), et l'inverse (recul).
    ia = {(n["Familles"], n["Profil"], n["Graine"]): n["Reussie"] for n in a["Nuits"]}
    ib = {(n["Familles"], n["Profil"], n["Graine"]): n["Reussie"] for n in b["Nuits"]}
    commun = set(ia) & set(ib)
    recul = sorted(k for k in commun if ia[k] and not ib[k])
    gain = sorted(k for k in commun if not ia[k] and ib[k])
    l += ["", f"Mêmes graines : {len(commun)} ; corrigées {len(gain)} ; RECULS {len(recul)}."]
    l += [f"- recul : {f} {p} graine {g}" for f, p, g in recul[:20]]
    return "\n".join(l)


def main():
    if len(sys.argv) >= 3 and sys.argv[1] == "reunir":
        fichiers = sorted(pathlib.Path(sys.argv[2]).rglob("resultats-*.json"))
        if not fichiers:
            print("Aucun resultats-*.json trouvé.")
            return 2
        d = charger(fichiers)
        if "--sortie" in sys.argv:
            pathlib.Path(sys.argv[sys.argv.index("--sortie") + 1]).write_text(json.dumps(d, ensure_ascii=False, indent=1), encoding="utf-8")
        print(rapport(d))
        return 0 if all(n["Reussie"] for n in d["Nuits"]) else 1
    if len(sys.argv) == 4 and sys.argv[1] == "comparer":
        print(comparer(charger([sys.argv[2]]), charger([sys.argv[3]])))
        return 0
    print(__doc__)
    return 2


if __name__ == "__main__":
    sys.exit(main())

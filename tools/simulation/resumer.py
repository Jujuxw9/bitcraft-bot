"""Résume en quelques lignes les rapports du simulateur de nuit (un fichier Markdown par machine).

Usage : resumer.py DOSSIER --attendues N [--tolerant]
Code 1 s'il manque des nuits ou, sans --tolerant, si une nuit s'est arrêtée avant la fin.
"""
import argparse
import re
import sys
from collections import Counter
from pathlib import Path

FULL_NIGHT = "fin de la nuit simulée"
COLUMNS = ["Scénario", "Graine", "Arbres", "Troncs déposés", "Dépôts", "Troncs perdus", "Objets perdus", "Aides", "Anomalies", "En ligne", "Fin"]


def read_report(text):
    """Nuits (une ligne du tableau chacune) et anomalies {nature: (fois, nuits)} d'un rapport."""
    nights, bugs, section = [], {}, ""
    for line in text.splitlines():
        if line.startswith("## "):
            section = line[3:]
        elif section.startswith("Résumé par nuit") and line.startswith("| "):
            cells = [c.strip() for c in line.strip().strip("|").split("|")]
            if cells[0] == "Scénario":
                if cells != COLUMNS:
                    raise ValueError(f"colonnes du rapport changées : {cells}")
                continue
            nights.append(dict(zip(COLUMNS, cells, strict=True)))
        elif section.startswith("Anomalies"):
            m = re.match(r"- \*\*(.+?)\*\* : (\d+) fois, dans (\d+) nuit", line)
            if m:
                bugs[m[1]] = (int(m[2]), int(m[3]))
    return nights, bugs


def summarize(reports, expected, tolerant):
    """Texte du résumé et code de sortie."""
    nights, times, touched = [], Counter(), Counter()
    for text in reports:
        found, bugs = read_report(text)
        nights += found
        for kind, (n, on) in bugs.items():
            times[kind] += n
            touched[kind] += on
    stopped = [n for n in nights if n["Fin"] != FULL_NIGHT]
    missing = expected - len(nights)
    failed = missing > 0 or (bool(stopped) and not tolerant)
    out = ["## Simulateur de nuit", "", f"**{len(nights) - len(stopped)} nuits sur {expected} vont au bout.**"]
    if missing > 0:
        out.append(f"Il manque {missing} nuit(s) : une machine a échoué, voir son journal.")
    if nights:
        logs = sorted(int(n["Troncs déposés"]) for n in nights)
        lost = sum(int(n["Troncs perdus"]) for n in nights)
        clean = sum(n["Anomalies"] == "0" for n in nights)
        out += ["", f"- Troncs déposés par nuit : {sum(logs) // len(logs)} en moyenne, {logs[0]} au pire, {logs[-1]} au mieux",
                f"- Troncs perdus : {lost} en tout", f"- Nuits sans aucune anomalie : {clean} sur {len(nights)}"]
    if times:
        out += ["", "| Anomalie | Fois | Nuits |", "|---|---|---|"]
        out += [f"| {k} | {n} | {touched[k]} |" for k, n in times.most_common()]
    if stopped:
        out += ["", "| Arrêt avant la fin | Nuits | Graines |", "|---|---|---|"]
        for end, n in Counter(s["Fin"] for s in stopped).most_common():
            seeds = [s["Graine"] for s in stopped if s["Fin"] == end]
            out.append(f"| {end} | {n} | {', '.join(seeds[:10])}{'…' if n > 10 else ''} |")
    out += ["", "Une nuit simulée réussie ne prouve rien en jeu."]
    return "\n".join(out), 1 if failed else 0


def main():
    p = argparse.ArgumentParser()
    p.add_argument("dossier", type=Path)
    p.add_argument("--attendues", type=int, required=True)
    p.add_argument("--tolerant", action="store_true")
    a = p.parse_args()
    reports = [f.read_text(encoding="utf-8-sig") for f in sorted(a.dossier.glob("*.md"))]
    text, code = summarize(reports, a.attendues, a.tolerant)
    print(text)
    return code


if __name__ == "__main__":
    sys.exit(main())

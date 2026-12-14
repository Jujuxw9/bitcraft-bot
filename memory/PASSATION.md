# PASSATION — fichier roulant (réécrit en fin de chaque session)

- **Dernière session** : 2026-12-14, refonte de la mémoire (sous-agent de documentation, sous la session maître).
- **Version** : v0.5.5 (inchangée).

## Fait
- Mémoire remise à plat : `ETAT.md` (démarrage), `PASSATION.md` (ce fichier), décisions en « Règles en vigueur » + historique D-001 à D-131.
- Décisions D-125 à D-131 écrites (validées par Julien le 14/12). D-122 remplacée par D-125 ; statuts de D-116, D-118, D-120 complétés.
- Archivés dans `memory/archive/` (avec `git mv`) : `journal/`, `taches-planifiees/`, `tests/`, presque tout `echanges/`, l'ancien index `memory/README.md`, `resume-global.md`.
- Liens relatifs corrigés ; `CLAUDE.md`, `README.md` racine et `tools/agent-memoire/` adaptés.

## En cours
- Chantier 1 : retrait du chat et des recettes dans le code (D-130). Une autre session a des changements **non commités** dans `src/` et `tests/` (fichiers du chat supprimés, `ServerReader.cs`, `Queries.cs`, etc.).
- Chantier 2 : socle qui ne meurt pas (voir `ETAT.md`).

## À faire ensuite
1. Commiter la refonte de la mémoire (fichiers `memory/`, `CLAUDE.md`, `README.md`, `tools/agent-memoire/`) séparément des changements de `src/`.
2. Finir les chantiers 1 et 2, puis essai du premier coup calculé (v0.5.5) avec Julien.
3. Poser à Julien les questions de `ETAT.md`.

## À ne pas toucher
- `memory/site-recettes/`, `website-recipes/` : session du site.
- Les changements non commités de `src/` et `tests/` d'une autre session : ne pas les écraser.
- `memory/archive/` : lecture seule, sauf pour corriger un lien.

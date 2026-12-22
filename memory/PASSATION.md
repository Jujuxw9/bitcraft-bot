# PASSATION — fichier roulant (réécrit en fin de chaque session)

- **Dernière session** : nuit du 21 au 22/12, projet Claude « BOT BITCRAFT » (mise à jour des documents ; d'autres fils travaillent sur le code en même temps).
- **Version** : **v0.5.13** sur `claude/cycle-complet` (8a8161f), 1293 tests verts sur le PC, `.exe` fabriqué, cycle **jamais essayé en jeu**. `main` = v0.5.10 (ea80709).

## Fait le 21/12
- Décisions de Julien → [D-137](decisions/D-137-cycle-complet-stash-8h-bot.md) : dépôt au Settlement Stash, chèvre permise, 8 h par jour pour le bot seul, arbres plantés interdits, une Échap après 5 min.
- **Cycle complet codé** (v0.5.11 à v0.5.13, fiche [E-010](etapes/E-010-cycle-complet.md)) : chariot et chèvre, longs trajets, dépôt, zones, danger, relance après panne. Relectures indépendantes : GO, sous réserve de l'essai en jeu.
- Simulateur de nuit construit (branche `claude/simulateur-nuit`).
- v0.5.10, README, CHANGELOG et inventaire du code client fusionnés dans `main`.

## Fait la nuit du 21 au 22/12 (documents)
- `main` fusionnée dans cette branche ; ETAT, PLAN, PASSATION, fiches, questions, README et CHANGELOG remis à l'état réel.
- **GitHub Actions** (`.github/workflows/tests.yml`) : compilation et tests sous Windows à chaque demande de fusion. 3 tests de mini-carte y sont ignorés (captures hors de Git).
- Code officiel du jeu 1.1 (20/12) comparé à notre copie : [changements-1.1.md](technique/jeu-open-source/changements-1.1.md), avec 5 améliorations proposées. La copie `references/` n'est **pas** refaite.

- **Récolte de pierre** codée ([E-011](etapes/E-011-recolte-pierre.md), branche `claude/recolte-pierre`), éteinte par défaut, à essayer après le cycle bois.
- **Cueillette** codée ([E-012](etapes/E-012-cueillette.md), branche `claude/cueillette`, partie de la pierre), éteinte par défaut, à essayer en dernier.

## À faire ensuite, dans l'ordre
1. Coder la touche Échap (une fois, après 5 min de fenêtre bloquante, puis relire l'écran), si ce n'est pas déjà fait par un autre fil.
2. Essai court avec Julien : un tour complet (marche à suivre dans E-010), rapport d'essai lu juste après.
3. Corriger, puis essai de 1 h, puis nuit. Fusion sur `main` après l'essai réussi et le go de Julien.
4. Déconnexion par le menu (filet d'une fuite ratée) : repérer le bouton avec Julien.
5. Sur le PC : `tools/maj-bitcraftpublic.ps1` (copie du code du jeu 1.1).

## Questions ouvertes
- [Q-039](questions-ouvertes/Q-039-reprise-seule-gardien.md) reprise seule après le gardien ; [Q-044](questions-ouvertes/Q-044-reglage-remplir-vehicule.md) réglage « véhicule d'abord » ; Q-032 relais bitcraftsync.

## À ne pas toucher
- `memory/site-recettes/`, `website-recipes/` : site des recettes. `memory/archive/` : lecture seule.
- BitJita : mémoire et site seulement, hors plan du bot.

# Q-035 — Changer d'architecture après l'ouverture du code du jeu ?

- **Statut** : Résolue → D-101 (option B : après les tâches du 07/12)
- **Priorité** : Très haute (à trancher avant les tâches du 07/12, 3 h)
- **Créée le** : 2026-12-06
- **Liens** : Q-034, D-039, D-093, [architecture-cible.md](../technique/jeu-open-source/architecture-cible.md), `taches-planifiees/2026-12-07/plan.md`

## Question
Julien (06/12) demande s'il faut prendre du recul. Proposition : trois changements, dans cet ordre :
1. **Visée calculée** : le point du tronc à l'écran est calculé (caméra connue par le code du jeu, positions du serveur), l'écran sert seulement à vérifier. Commencer par un prototype qui dessine le point prévu, sans cliquer.
2. **Moteur à part** de la fenêtre (tâches, étapes, raisons d'échec, rejeu hors jeu).
3. **Jumeau du serveur** : SDK officiel SpacetimeDB et classes générées du jeu, lecture seule garantie (aucun reducer inclus).

Le bot reste un programme à côté du jeu (seule voie permise).

## Pistes / options
- A : suivre ce plan ; adapter les tâches du 07/12 (P3 remplacé par le prototype de visée, P8 + P15 par une étude du SDK).
- B : laisser les tâches du 07/12 telles quelles, puis changer d'architecture ensuite.
- C : garder l'architecture actuelle.

## Ce qui bloque
Le choix de Julien.

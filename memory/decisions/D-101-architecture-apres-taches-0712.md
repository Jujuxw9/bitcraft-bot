# D-101 — Nouvelle architecture après les tâches du 07/12

- **Statut** : Validée
- **Date** : 2026-12-06
- **Validée par** : Julien (« on le fait après les modifs de demain », 06/12 au soir)
- **Liens** : Q-035 (résolue), Q-034, D-039, [architecture-cible.md](../technique/jeu-open-source/architecture-cible.md), `taches-planifiees/2026-12-07/plan.md`

## Contexte
L'analyse du jeu open source montre que le bot peut calculer ce qu'il cherche aujourd'hui à l'écran. Une proposition d'architecture a été faite (Q-035). Un plan de 17 tâches pour le 07/12 code déjà des propositions dans l'architecture actuelle.

## Décision
1. Les tâches du 07/12 tournent **telles quelles** (option B de Q-035).
2. **Ensuite**, dans cet ordre :
   1. prototype de **visée calculée** : l'overlay dessine le point prévu du tronc, sans cliquer ; Julien juge s'il tombe sur l'arbre ;
   2. **moteur à part** de la fenêtre (tâches, étapes, raisons d'échec, rejeu hors jeu) ;
   3. **jumeau du serveur** (SDK officiel SpacetimeDB et classes générées du jeu, lecture seule garantie : aucun reducer) ;
   4. puis « Récolter la zone », nuit en forêt, banque (v0.5).
3. Le bot reste un programme à côté du jeu (D-039).

## Alternatives écartées
- A : adapter les tâches du 07/12 à la nouvelle direction.
- C : garder l'architecture actuelle.

## Conséquences
Ce que les tâches du 07/12 font sur le premier coup par taches vertes (P3) et sur les données et requêtes (P8, P15) pourra être remplacé par la visée calculée et le jumeau du serveur.

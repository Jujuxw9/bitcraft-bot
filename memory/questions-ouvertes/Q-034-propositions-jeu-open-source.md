# Q-034 — Quelles propositions de l'analyse du jeu open source appliquer ?

- **Statut** : Résolue → D-102 à D-115 (fermée le 2026-12-14, accord de Julien)
- **Priorité** : Haute
- **Créée le** : 2026-12-06
- **Liens** : D-093, D-097, Q-008, Q-033, [impact-sur-le-bot.md](../technique/jeu-open-source/impact-sur-le-bot.md)

## Question
L'analyse du 06/12 propose 17 changements (P2 à P18, classés par gain, difficulté et risque). Aucun n'est appliqué. Lesquels faire, et dans quel ordre ?

## Pistes / options
Les 5 plus utiles pour « une nuit en forêt » (D-093) :
- **P2** : après M, contrôle par le serveur (`target_state`, `mounting_state`) → arrêt propre si ce n'est pas l'arbre ou si le personnage est monté.
- **P3** : premier coup par taches vertes séparées, couleurs exactes, rouge/orange refusés, viser le tronc.
- **P4** : caméra remise par W seul (0,3 s), sans S ni Z.
- **P5** : lire les événements du serveur (refus, déconnexion, mort, téléportation) pour donner la raison de chaque arrêt.
- **P7** : alerte d'inactivité (30 min, déconnexion automatique du serveur).

Les autres : voir le tableau de `impact-sur-le-bot.md`.

## Ce qui bloque
Le choix de Julien. Certaines propositions demandent d'abord un essai en jeu (rendu du contour, durée de W, flèches).

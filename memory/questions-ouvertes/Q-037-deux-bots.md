# Q-037 — Deux bots en parallèle : comment les faire cohabiter ?

- **Statut** : Résolue → D-120 (12/12)
- **Priorité** : Haute (avant que le second bot se connecte)
- **Créée le** : 2026-12-12
- **Liens** : D-116, D-039, [2026-12-12-pour-le-second-bot.md](../echanges/2026-12-12-pour-le-second-bot.md)

## Question
Julien développe un second bot dans un autre dépôt, **privé**. Même jeu, même compte. Les deux doivent s'entraider.
1. **Jamais les deux en même temps ?** Le serveur garde la connexion la plus récente : le second lancé couperait l'autre, ou le jeu.
2. **Temps en ligne** : ici, 2 h par session, 8 h par jour et pas de nuit (D-116). L'autre projet prévoit de tourner la nuit, de 22 h à 8-9 h. Le compte est le même, donc les heures s'additionnent. Quelle règle vaut pour les deux ?
3. **À terme** : garder les deux, ou fondre le meilleur dans un seul ?

## Pistes / options
- Recommandé : un seul bot lancé à la fois ; les 8 h par jour comptent pour les deux ; celui-ci sert de terrain d'essai, l'autre réutilise ce qui est prouvé en jeu.

## Ce qui bloque
Les réponses de Julien.

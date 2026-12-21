# D-136 — Sac qui déborde : alerte et arrêt ; session de 6 h ; dépôt à Riverwood

- **Statut** : Validée ; points 1 à 3 changés par D-137 (21/12)
- **Date** : 2026-12-20
- **Validée par** : Julien (message du 20/12, 15 h 25)
- **Liens** : D-116 (point 6 changé), D-127, D-128 (point 3 changé), Q-038 (résolue), E-009

## Contexte
Questions du week-end 19-20/12 : Q-038 (sac qui déborde), D-116 (limite de 2 h), lieu de dépôt (D-128 disait « banque de Snowrest », mais la colonie de Julien est Riverwood, région 18 ; Snowrest est la ville de départ).

## Décision
1. **Sac qui déborde** (écorce, sève au sol) : pour l'instant, **notification puis arrêt propre** de la récolte. But futur : sac plein → retour au dépôt (chariot, chèvre ou les deux) et dépôt des objets (cargo stockpile, stash ou coffres).
2. **Limite de session** : **6 h** au lieu de 2 h. La limite de 8 h par jour (D-116) n'est pas changée.
3. **Dépôt** : à **Riverwood** (colonie de Julien), pas à Snowrest. Le bâtiment exact (stockpile, stash, coffres) est à préciser avant le chantier 6.
4. Reprise automatique après le gardien (Q-039) : plus tard.

## Conséquences
- Codé en v0.5.10 (fiche E-009, branche `claude/v0.5.10-sac-plein-6h`) : arrêt « sac plein » allumé à chaque démarrage, bulle d'alerte et son Windows ; plafond de session à 6 h.
- Le dépôt quand le sac est plein n'est **pas** codé (chantier 6).

# Q-032 — Relais bitcraftsync : que donne-t-il de plus ou de moins que le jeton de Julien ?

- **Statut** : Ouverte (étude à faire, pas de changement pour l'instant)
- **Priorité** : Moyenne (après la v0.4.40)
- **Créée le** : 2026-11-29
- **Liens** : D-039 (voie hybride, jeton), `technique/sources.md` (relay.bitcraftsync.app)

## Question
Julien (29/11) : étudier dans l'ordre :
1. Quelles informations `relay.bitcraftsync.app` est capable de fournir.
2. Par rapport au jeton de Julien : ce qu'il y a en plus, ce qu'il y a en moins.
3. Ensuite seulement : est-ce OK de faire passer le bot par le relais.

Avis de Julien : « il y aura besoin des deux dans tous les cas ».

## Déjà constaté (28/11)
- Lecture seule, sans jeton, toutes les tables (542 dans le schéma de idc-14), état « live ».
- API JSON (joueur, inventaire, claim, classement) et abonnement SpacetimeDB.
- Limites : 30 requêtes ou 30 connexions par minute.

## À vérifier
- Retard du relais face au serveur officiel.
- Tables vraiment remplies (positions, endurance, ressources).
- Tables visibles avec le jeton et absentes du relais (données propres au joueur ?).
- Envoi du nom de joueur à un tiers : accord de Julien à demander.

## Ce qui bloque
Rien : à faire après la v0.4.40.

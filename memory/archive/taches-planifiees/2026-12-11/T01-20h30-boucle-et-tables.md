# T01, 20:30 : boucle du client et tables (ligne 1)

## Pourquoi la ligne 1 à 20:30
La tâche de 19:30 s'est arrêtée au bout d'une minute (« error_during_execution », cause inconnue), sans rien produire. Son verrou avait 60 minutes et sa session ne tournait plus : verrou repris, ligne 1 rattrapée. Toutes les lignes sont donc décalées d'une heure.

## Fait
- Fiche [01-boucle-et-tables.md](../../../technique/client-profond/01-boucle-et-tables.md) et sa [suite](../../../technique/client-profond/01-boucle-et-tables-suite.md) (carte des tables, faite par un script).
- Lus en entier : `GameInitializer`, `SpacetimeService`, `SubscriptionQueries`, `VisibleEntityManager`, `FloatingOriginManager`, `ServerTime`, les index locaux. Côté serveur : `player_move`, `player_action_state`, `extract.rs` en partie.
- Aucun sous-agent utilisé.

## À retenir
1. Le bot redemande tout à chaque changement de zone (4,8 à 10,1 Mo) ; le jeu ajoute et retire un morceau à la fois.
2. Événements de récolte (`extract_event`, `resource_depleted_event`) disponibles et non lus par le bot.
3. Position du serveur = début du segment ; formule d'interpolation dans la fiche.

## Pas fait
- Environ 7 000 lignes de rendu pur de `StateRendering/` (contours, murs, vent, équipement, ascenseurs), et une partie des réactions (`TransactionHandlers/`).
- Le SDK SpacetimeDB n'est pas dans le dépôt : l'ordre des rappels vient du code du client, pas du SDK.

## Pour la suite
- Ligne 2 : `player_action_state` et `RequestManager` sont décrits ici du côté des tables ; il reste la file d'actions et les raisons d'une capacité qui ne prend pas.
- Ligne 4 : pose des ressources (hauteur, rotation) en 2.8 ; maillage du sol à lire.
- Ligne 5 : segments et interpolation en 2.7.
- Ligne 6 : `extract.rs` reste à lire en entier (lignes 330 à 505 et 548 à 600 non lues ici).
- **Décalage** : de 21:30 à 06:30, il reste 10 tâches pour 11 lignes (2 à 12). La ligne 12 (contrôle) ne passera pas. La tâche de 07:30 doit le dire.

## Questions pour Julien
Aucune.

## Quota
Au début (20:30) : 45 % de la limite de 5 h, 27 % de la semaine. À la fin (20:39) : 58 % et 28 % (une autre session tournait en même temps). Remise à zéro de la limite de 5 h à 23:30.

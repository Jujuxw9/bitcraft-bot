# D-114 — P8 : données du jeu lues sur le serveur (préparation, pas encore active)

- **Statut** : Validée
- **Date** : 2026-12-07
- **Validée par** : Julien (propositions validées le 06/12, plan du 07/12), ligne 15
- **Liens** : D-033, D-039, Q-034, `taches-planifiees/2026-12-07/T15-17h00-donnees-du-serveur.md`

## Contexte
Le bot lit les données du jeu (ressources, outils, recettes…) dans la copie communautaire `BitCraft_GameData` (D-033). Le jeu, lui, lit les mêmes tables `*_desc` directement sur le serveur (`SubscriptionQueries.StaticDataSubscriptions` : `SELECT * FROM resource_desc`…). P8 propose de faire pareil, la copie communautaire restant en secours. La ligne 15 n'avait que 28 min, sans aucun essai possible sur le serveur.

## Décision
- Nouveau module `Server/World/GameDataCheck` : requêtes `SELECT * FROM resource_desc` et `SELECT * FROM tool_desc` (même texte que le jeu), lecture des lignes, choix de la source (serveur d'abord, `BitCraft_GameData` en secours), comparaison journalisable (absentes d'un côté, nom, palier, PV, repousse, type et niveau d'outil ; 20 lignes au plus).
- **Pas encore branché sur la connexion** : une requête refusée dans un abonnement groupé fait échouer tout le groupe (cas déjà vu, D-099), et le format exact des lignes `*_desc` (colonnes, nombres) n'est pas vérifiable sans essai réel. Le bot garde donc la source communautaire seule.
- P15 (requêtes copiées sur celles du jeu) : non fait, noté pour Julien. Les requêtes des ressources diffèrent du jeu (le bot ajoute un carré x/z au numéro du morceau) ; les copier changerait les lignes reçues.

## Alternatives écartées
- Brancher tout de suite dans l'abonnement principal : risque de couper toute la lecture du serveur sans pouvoir le tester.
- Remplacer la source communautaire : impossible à vérifier aujourd'hui.

## Conséquences
- v0.4.58. Tests : `V0458Tests` (6).
- Prochaine étape : abonnement à part (une requête par table, une seule fois par connexion), comparaison écrite une fois dans le journal, puis bascule si aucun écart gênant.
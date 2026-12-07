# D-109 — Vérification de la raison des arrêts (ligne 7)

- **Statut** : Validée
- **Date** : 2026-12-07
- **Validée par** : Julien (plan du 07/12 validé le 06/12), ligne 8 (vérification)
- **Liens** : D-108, `taches-planifiees/2026-12-07/T08-10h00-verif-ligne-7.md`

## Contexte
Relecture du commit de la ligne 7 (v0.4.52, D-108). Vérifié dans le code du jeu et du serveur : les quatre tables, leurs colonnes, l'ordre des énumérations (gravité, raison de déconnexion, raison du déplacement) et les filtres sont justes. La déconnexion n'est publiée que pour inactivité, action d'un admin ou du serveur (pas quand Julien quitte lui-même).

## Décision
1. Si la connexion au serveur tombe juste après une mort ou une déconnexion, l'événement reçu arrête quand même le bot (avant, il était perdu).
2. Traductions : « permission » et « nage » passent avant « outil » (« no permission to use this tool » = permission, pas outil).

## Conséquences
- v0.4.53. `MainWindow.Server.cs` (événements lus aussi quand le serveur est coupé), `PlayerEvents.cs` (ordre). Tests : `V0453Tests` (4).

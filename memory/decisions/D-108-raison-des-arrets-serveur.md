# D-108 — Raison de chaque arrêt lue sur le serveur

- **Statut** : Validée
- **Date** : 2026-12-07
- **Validée par** : Julien (proposition P5, plan du 07/12 validé le 06/12), ligne 7
- **Liens** : D-039, D-099, D-102, Q-034, `technique/jeu-open-source/impact-sur-le-bot.md` (P5), `taches-planifiees/2026-12-07/T07-09h00-raison-des-arrets.md`

## Contexte
Quand le personnage s'arrête (mort, déconnexion, refus du jeu), le bot ne savait pas pourquoi. Le code du serveur publie quatre tables publiques lisibles par abonnement : `player_notification_event` (message du jeu au joueur), `player_signed_out_event` (déconnexion), `player_death_event` (mort), `server_teleport_event` (déplacé par le serveur).

## Décision
1. Le bot s'abonne aux quatre tables, en lecture seule, filtrées comme le fait le jeu : sur le personnage, ou sur l'identité du compte pour la déconnexion.
2. Messages du jeu : traduits en français (« Not enough stamina! » → « Plus d'endurance », « Too far » → « Trop loin », inventaire plein, outil, nage, permission…), au journal et en bulle, **sans arrêt**. Un message inconnu garde son texte anglais. Même message dans les 10 s : journal seulement.
3. Déconnexion, mort, déplacement par le serveur (quelle que soit la raison) : journal, bulle, **arrêt du bot** (actions bloquées jusqu'au prochain départ).
4. Si le serveur refuse l'abonnement, ces quatre tables sont retirées **en premier** (comme le marché, D-099) : le bot garde le comportement d'avant.
5. Ces lignes ne sont jamais gardées en mémoire (une ligne déjà là à l'abonnement est un vieil événement).

## Limite connue
Les refus d'une action lancée par le jeu (« Not enough stamina! » pendant une récolte, « You are too far. ») sont renvoyés **au seul jeu** (erreur de l'appel), pas aux autres connexions. Le bot ne les verra que si le serveur les publie aussi en notification. Le manque d'endurance reste lu par `stamina_state` (D-082).

## Conséquences
- v0.4.52. `Server/World/PlayerEvents.cs`, `ServerReader` (file d'événements, `TakeEvents`), `MainWindow.Events.cs`. Tests : `V0452Tests` (16).
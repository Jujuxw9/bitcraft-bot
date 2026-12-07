# D-104 — Caméra remise par W seul, direction du personnage ; alerte d'inactivité à 25 min

- **Statut** : Validée
- **Date** : 2026-12-07
- **Validée par** : Julien (propositions P4 et P7 validées le 06/12, plan du 07/12), ligne 3
- **Liens** : D-094 (remplacée pour la séquence S, Z, W), D-057 (W), D-052 (visée fiable), Q-034, `technique/jeu-open-source/impact-sur-le-bot.md`, `taches-planifiees/2026-12-07/T03-05h00-camera-w-inactivite.md`

## Contexte
L'analyse du code du jeu (06/12) montre que W (AZERTY) remet la caméra derrière le personnage (zoom 0,5, inclinaison 32°, 0,3 s), et que le cône de la mini-carte n'est **jamais** mis à jour par W : seulement par une rotation manuelle. La séquence S, Z, W (D-094) faisait bouger le personnage pour rien. Le serveur du jeu déconnecte aussi après **30 min** sans action de jeu.

## Décision
1. **P4** : avant le premier coup, la caméra est remise par **W seul**, puis 0,5 s d'attente. Plus de S ni de Z. La rotation (Q, D, flèches) n'est pas touchée.
2. Après W, la direction de la caméra = **direction du personnage**. Le serveur ne donne pas l'orientation : le bot la déduit du **dernier déplacement** lu sur le serveur (au moins 1 case). Elle devient inconnue si une action tournée vers une cible (récolte, attaque, construction…) a commencé après ce déplacement.
3. Direction du personnage inconnue : lecture du cône comme avant (D-094), avec une ligne au journal (le cône peut être en retard).
4. **P7** : compteur d'inactivité lu sur le serveur (déplacement, action commencée, coup de récolte, nouvelle cible). À **25 min** sans action : alerte au journal et bulle dans l'overlay, une fois par période. « Récolter la zone » n'existe pas encore : son arrêt avant 30 min sera ajouté avec elle.

## Alternatives écartées
- Micro-rotation (flèche) pour rafraîchir le cône : fait tourner la caméra, à garder en secours si la direction du personnage se révèle fausse en jeu.
- Compter les appuis du bot et de Julien comme activité : le jeu ne compte que les actions envoyées au serveur ; le serveur est la source juste.

## Conséquences
- v0.4.48 (précisé par D-105, v0.4.49). `GameKeys.CameraReset`, `GameKeys.CameraResetSettle` ; `Server/Aim/FacingTracker.cs` ; `Server/World/IdleWatch.cs` ; `MainWindow.Idle.cs` ; `MainWindow.FirstHit.cs` (`RecenterCameraAsync`, `CameraAfterResetAsync`). Tests : `V0448Tests`.
- **À vérifier en jeu** : la caméra après W regarde-t-elle bien dans le sens de la dernière marche ? (journal « Caméra prise dans la direction du personnage », avec la valeur du cône pour comparer).

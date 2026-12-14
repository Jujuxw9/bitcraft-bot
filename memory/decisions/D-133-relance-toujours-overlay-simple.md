# D-133 — Relance après chaque coupure ; overlay réduit à l'essentiel ; réglages du jeu

- **Statut** : Validée
- **Date** : 2026-12-14
- **Validée par** : Julien (réponses dictées du 14/12)
- **Liens** : D-039 (point changé), D-091, D-131 (point changé), Q-033

## Décision
1. **Coupure du jeu ou du serveur : le bot se relance toujours**, pas une seule fois. Il ferme proprement, reconnecte le bot **avant** le jeu, relance le jeu, y entre et reprend la boucle. Change D-131 (« une fois ») et l'interdiction de reconnexion automatique de D-039 : la reconnexion est permise **dans cet ordre seulement** (bot d'abord, jeu ensuite).
2. Choix de Claude, pour ne pas tourner à vide si le serveur est en panne : attente qui s'allonge entre deux relances (1, 2, 5, 10 min, puis toutes les 15 min), chaque relance écrite au journal avec sa raison.
3. **Overlay refait au plus simple** : l'état du bot en clair, la tâche en cours, la raison du dernier arrêt, le chariot (rempli / total), la durée ; démarrer et arrêter. Rien d'esthétique. Règle générale de Julien : **technique, simple, fiable, robuste ; l'apparence ne compte pas pour l'instant.**
4. **Réglages du jeu de Julien** (clôt Q-033) : mini-carte verrouillée, thème sombre. Barre d'action : chèvre, radeau et chariot sur des cases ; le reste, des capacités. Le bot lit la barre sur le serveur et ne presse jamais une case de véhicule (déjà codé, D-116).
5. Les images d'écrans inconnus en attente de classement ne comptent plus : à supprimer (le dossier était déjà vide le 14/12).

## À vérifier (chantier 8)
- Fermer le jeu proprement depuis le bot (menu du jeu, pas de fermeture forcée).
- Durée réelle d'une relance complète.

Rien n'est codé.

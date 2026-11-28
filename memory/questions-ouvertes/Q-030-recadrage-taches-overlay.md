# Q-030 — Recadrage : bot par tâches, commandé depuis le jeu (F1 à F8), fenêtre du bot en simple retour d'information

- **Statut** : Résolue → D-091 (navigation horizontale ajoutée le 28/11)
- **Priorité** : Très haute (demande de Julien, 2026-11-28, 13:44)
- **Créée le** : 2026-11-28
- **Liens** : D-086, D-087, D-089, Q-029 ; journal `artifacts/release/journaux/v0.4.33/2026-11-28/`

## Question
Julien veut recadrer l'usage du bot sur l'essentiel :
1. Donner une **tâche** au bot (une ou plusieurs à la suite). Le bot la fait seul, puis dit « terminé ».
2. Première tâche visée, « récolter du bois » : savoir où il est, trouver un arbre, y aller, le récolter jusqu'à épuisement, puis afficher un message de fin.
3. **Tout commander depuis le jeu** (plein écran sans bordure), avec les touches F1 à F8 et un overlay. Le jeu reste toujours la fenêtre active. La fenêtre du bot, sur le 2e écran, sert seulement à regarder.
4. Retirer l'onglet CHAT. L'archive du chat continue (canal, joueur, texte, heure). Garder PERSONNAGE et VOYAGEURS tels quels.

## Constats du 2026-11-28
- « Se déplacer ici » : « Carte non ouverte par la touche 0x34 ». La touche envoyée n'ouvre pas la grande carte du jeu.
- Registre du jeu (liste blanche) : un seul raccourci est modifié, Interact sur `/Keyboard/semicolon`, ce qui donne M sur un clavier AZERTY (touche à la même place). La touche de la carte est celle par défaut : à identifier (touche physique).
- Écart avec `technique/reglages-du-jeu.md` : mini-carte à 750 (250 noté), « Open nearby deploy storage » à 1 (0 noté). Affichage : plein écran fenêtré (1), bon pour un overlay.
- La position est connue dès la connexion (serveur, `N 9042, E 6808` à 13:46).

## Pistes / options
- Touches F1 à F8 en raccourcis globaux de Windows (`RegisterHotKey`). Ce n'est pas une injection : rien n'est envoyé au jeu, le bot reçoit seulement la touche. L'overlay actuel ne prend déjà jamais la main (fenêtre transparente aux clics).
- À vérifier : le jeu n'utilise aucune des touches F1 à F8.

## Ce qui bloque
Réponses de Julien sur le plan proposé le 2026-11-28.

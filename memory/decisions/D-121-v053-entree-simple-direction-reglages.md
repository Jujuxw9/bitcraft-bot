# D-121 — v0.5.3 : entrée dans le jeu simplifiée, points corrigés, tous les réglages du jeu notés

- **Statut** : Validée
- **Date** : 2026-12-13
- **Validée par** : Julien (message dicté du 13/12)
- **Liens** : D-116, D-117, D-119

## Demandes de Julien
- Entrée dans le jeu : « il faut juste cliquer sur le bouton, pas besoin d'attendre une couleur. Fais simple et fiable. »
- Points sur les arbres : bons la première fois, décalés ensuite. Chercher le bug et le corriger.
- **À chaque lancement, noter tous les réglages du jeu**, même inutiles (Gameplay, Controls, Keybinds, Graphics, Audio, Map), et dire ce qui gêne le bot.

## Fait
1. **Entrée** : le bot lit « ENTER BITCRAFT » sur un bouton clair, puis clique. Plus d'attente de couleur. La souris doit toujours être sur ce bouton au moment d'appuyer (« LOG OUT » est juste en dessous).
   - Cause de l'échec de la v0.5.2 (très probable) : au survol le bouton devient **blanc** (9 captures), pas doré. Doré = bouton appuyé (1 capture).
   - Écran d'accueil classé par Julien : cliquable. **Exception à D-116** (« un écran appris ne donne jamais le droit d'agir »), pour ce seul clic, seulement quand le bot a lancé le jeu.
   - La raison de chaque attente est notée dans le journal.
2. **Points** : le jeu mesure la distance chariot-arbre en **cases hexagonales** ; le bot la mesurait en ligne droite. Au-delà de 1,6 case, le chariot tourne vers l'arbre. Le 12/12 à 19:23 : 1,64 pour le jeu, 1,42 pour le bot. Direction donnée 110°, vraie direction 89,5°, nouveau calcul 89,5° à 2° près.
   - Les points disparaissent dès que la caméra ou le personnage bouge : ils sont fixes à l'écran.
3. **Réglages** : 125 réglages et 58 raccourcis lus au lancement, puis chaque minute. Journal : relevé complet, changements, problèmes. Fichier `reglages-jeu.json` à côté du .exe. Liste blanche : jamais le jeton ni l'e-mail.

## Testé
969 tests verts. Nouvelle direction contrôlée sur les images du 12/12. Lecture des réglages essayée pour de vrai sur le PC de Julien. **Pas encore essayé en jeu** : l'entrée et les points.

## Limites
- Après une fabrication, la direction du personnage reste inconnue : faire deux pas, puis W.
- Pas lus : filtres des canaux de chat, position des fenêtres du jeu.

## Constat de Julien sur les arbres proches
Très près d'un arbre, le jeu cache le haut pour dégager la vue. L'arbre est toujours là : ne pas le prendre pour une vraie souche. Contrôles : arbre présent sur la carte à cet endroit ; au survol, le contour vert monte autour de l'arbre invisible. À utiliser pour le premier coup calculé.

## Essai du 13/12
- **Entrée dans le jeu : validée par Julien** (accueil puis « ENTER BITCRAFT » cliqués seuls). À accélérer : souris plus rapide, moins d'attente avant le clic.
- Points sur les arbres : pas encore essayés (décor noir ce jour-là, bug du jeu, voir `technique/reglages-du-jeu.md`).
- « Tous les réglages » : sauf ceux ajoutés au jeu après le 04/12.

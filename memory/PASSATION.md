# PASSATION — fichier roulant (réécrit en fin de chaque session)

- **Dernière session** : 2026-12-18 au soir, projet Claude « BOT BITCRAFT ».
- **Version** : **v0.5.8**, fabriquée (`artifacts/release/BitcraftBot-v0.5.8.exe`), 963 tests verts. **Pas encore essayée en jeu.**

## Fait le 18/12
- Projet Claude (D-135), méthode du second bot (D-134), règle de la hache (Emarium T3 coupe le T4).
- Jeton refait par Julien : connexion acceptée. Essai v0.5.7 en T1 : 3 arbres par le bot sur 2 F3, 0 mauvais objet ; défauts : arbre collé (cime cachée) refusé, arbre hors de vue ignoré, liste noire immédiate.
- **v0.5.8 (fiche `etapes/E-001`)**, deux relectures indépendantes Opus (GO) :
  - premier coup raté → le bot se place face à l'arbre par **clics gauches au sol** (Move To Cursor), puis second essai ; liste noire seulement après ;
  - arbre collé : contour court accepté si le serveur ne voit ni autre ressource ni chariot à côté ;
  - **rapport d'essai** `rapport_HH-mm-ss.md` à côté du journal, à la fin de chaque F3.
- Trouvé par la relecture : **chez Julien, Z Q S D tournent la caméra** (réglages du 18/12), le personnage ne marche pas au clavier.

## À faire ensuite, dans l'ordre
1. **Essai en jeu de la v0.5.8 avec Julien** (marche à suivre dans `etapes/E-001`) : chariot au milieu d'au moins 5 arbres, dont un collé et un derrière ; un seul F3. Lire le rapport d'essai et le journal (catégories « Replacement », « Premier coup », « Moteur »).
2. À vérifier en jeu : le clic au sol fait bien marcher avec le chariot tiré, la place cliquée tombe juste, le clic de face suffit à tourner le personnage.
3. Chantier 4 suite (`PLAN.md`) : chariot plein réel, contrôle des réglages ; puis chantiers 5 à 8.

## Questions ouvertes
- Q-032 (relais bitcraftsync) : étude pas faite.
- Arbres plantés de la base de Julien : le bot a-t-il le droit de les couper ? (16/12, sans réponse).

## À ne pas toucher
- `memory/site-recettes/`, `website-recipes/` : site des recettes (en ligne en v0.1.11).
- `memory/archive/` : lecture seule. Limites 2 h / 8 h : chantier 8.

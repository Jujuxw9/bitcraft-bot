# T13 — 15h00 — Fenêtres par largeur, voile plein écran, lumière du jeu (P12 + P13)

Ligne 13 du plan. Version **v0.4.56**, décision **D-112**. Durée : environ 30 min.

## Fait (pour Julien)
- **Voile plein écran (P12)** : quand ton personnage meurt (« Knocked Out ») ou que le compte est connecté ailleurs (« Logged in elsewhere »), le jeu assombrit tout l'écran. Avant, le bot voyait un « écran inconnu » et ne bloquait pas ses actions. Maintenant il reconnaît ce voile : **bot arrêté**, bulle et journal. Si le texte du voile est lu, l'arrêt est immédiat ; sinon il faut voir le voile 2 fois de suite (≈ 2 s), pour ne pas s'arrêter sur un simple fondu au noir.
- **Fenêtres du jeu (P12)** : le bot compare la largeur de chaque fenêtre vue à celle des vraies fenêtres du jeu (314 à 1340 px). Une grande zone crème d'une autre taille **bloque toujours** le bot (sécurité D-052 gardée) ; le journal la nomme « zone crème de taille inhabituelle ». Nouveau : les fenêtres du **thème sombre** sont vues aussi (avant, seules les crème l'étaient), mais seulement à la bonne largeur, pour qu'un ciel de nuit ne bloque pas le bot.
- **Lumière (P13)** : le bot calcule l'heure du jeu (jour 95 min, nuit 20 min) et le biome sous ton personnage (forêts sombres : Bois de pins, Toundra, Jungle, Canopée tropicale, Crêtes volcaniques). Il l'écrit dans le journal (mode détail) à chaque changement, et l'ajoute au message « Pas de contour vert trouvé ». **Aucun seuil changé** : on ajustera sur tes journaux si la nuit pose problème.

## Testé
- Build Release : 0 avertissement, 0 erreur.
- Tests : **999 / 999** (27 nouveaux dans `V0456Tests` : voile sur scène, sur blanc et noir ; noir pur et carte du monde refusés ; mots du voile ; arrêt immédiat ou au 2e coup ; largeurs ; fenêtre sombre ; bande sombre trop large ignorée ; gris de la carte ; zone crème hors largeur qui bloque ; heure du jeu ; biome sous le personnage ; forêts sombres).
- `.exe` : `artifacts/release/BitcraftBot-v0.4.56.exe` (69,9 Mo). Aucun bot ne tournait. La v0.4.45 a été supprimée de `artifacts/old` (règle des 10).
- Pas d'essai en jeu (interdit par le plan).

## Pas fait, problèmes
- Aucune capture réelle du voile : la plage de couleurs vient du code du jeu, pas d'une image. À confirmer en jeu.
- « Sous terre, toujours midi » n'est pas géré : sous terre, le biome est inconnu et l'heure est celle de la surface (seul le journal est touché).
- Choix prudents : voile sans texte = arrêt au 2e coup seulement ; fenêtres sombres seulement à la bonne largeur ; aucun seuil de lecture modifié pour la nuit.

## À essayer en jeu par Julien
1. Mode détail : une ligne « Lumière : jour du jeu (… min dans le cycle de 115 min), Bois de pins (forêt sombre) » doit apparaître. Vérifier que « nuit » correspond bien à la nuit du jeu.
2. Si tu passes en thème sombre : ouvrir l'inventaire ; le bot doit dire « fenêtre sombre » (ou son titre) et ne plus agir.
3. Au prochain « Logged in elsewhere » ou à la prochaine mort : le bot doit s'arrêter avec « compte connecté ailleurs » ou « personnage mort ».

## Questions pour Julien
1. Utilises-tu le thème sombre pour les fenêtres du jeu (inventaire, chariot), ou seulement pour le panneau de la cible ?
2. (reprises) Carte du bot : relief du bot ou relief officiel ? Reprise après l'endurance : relancer dès 5 coups possibles ?

## Consignes pour les tâches suivantes
- Ligne 14 (vérif de la ligne 13) : relire surtout `ScreenVeil` (plage de couleurs, exclusion de la carte), l'ordre dans `GameScreenClassifier.ClassifyAsync` (voile après coordonnées et chargement), `GameWindows.Find` (crème inchangé en dehors du journal) et le fil de `WatchVeil`. Prochaine version si le code change : **v0.4.57**, prochaine décision **D-113**.

# T14 — 16 h 00 : vérification de la ligne 13 (v0.4.56 → v0.4.57, D-113)

## Fait (pour Julien)
- Relu tout le commit 6644122 (voile plein écran, fenêtres par largeur et thème sombre, lumière du jeu).
- **Une correction** : une nuit sombre ressemble beaucoup au voile du jeu (presque tout l'écran dans les mêmes teintes sombres). Si les coordonnées étaient mal lues ce soir-là, le bot pouvait se croire « mort » et s'arrêter à tort. Maintenant, il regarde d'abord la goutte bleue de ton personnage sur la mini-carte : si elle se voit, ce n'est pas le voile. Sous le vrai voile, la goutte est trop assombrie pour être vue : la mort et « Logged in elsewhere » arrêtent toujours le bot.
- Le reste est juste :
  - voile : plage de couleurs conforme au calcul (0,8 × `#1D1B22` + 0,2 × fond), carte du monde exclue, arrêt immédiat si le mot est lu, sinon au 2e voile, un seul arrêt par voile ; l'arrêt est sûr depuis le fil de lecture de l'écran (verrou dans `Halt`) ;
  - actions bloquées pendant le voile (comme accueil, connexion, chargement) ;
  - fenêtres : la zone crème bloque toujours, quelle que soit sa largeur (sécurité D-052 gardée) ; fenêtres sombres seulement à la bonne largeur ;
  - lumière : numéros des forêts sombres vérifiés dans la liste des biomes (Bois de pins 2, Toundra 6, Jungle 13, Canopée tropicale 16, Crêtes volcaniques 17) ; biome principal pris correctement ; journal seulement, aucun seuil changé.
- Version **v0.4.57**, décision **D-113**.

## Testé
- Build Release : 0 avertissement, 0 erreur.
- Tests : **1001 / 1001** (2 nouveaux dans `V0457Tests` : nuit sombre avec goutte bleue visible ; goutte bleue effacée par le voile).
- `.exe` : `artifacts/release/BitcraftBot-v0.4.57.exe` (69,9 Mo). Aucun bot ne tournait. v0.4.46 supprimée de `artifacts/old` (règle des 10).
- Pas d'essai en jeu (interdit par le plan).

## Pas fait, problèmes
- Heure du jeu calculée sur l'horloge du PC, pas sur l'heure envoyée par le serveur (écart de quelques secondes au plus, sans effet sur un cycle de 115 min). Laissé tel quel.
- Une grande zone sombre `#2E2B3B` de la largeur d'une fenêtre (ciel de nuit très uniforme ?) bloquerait les actions. Côté sûr ; à surveiller dans les journaux de nuit.
- Aucune capture réelle du voile ni du thème sombre : toujours à confirmer en jeu.

## À essayer en jeu par Julien
1. Mêmes essais que la ligne 13 (ligne « Lumière » en mode détail, fenêtre sombre, arrêt à la mort ou « Logged in elsewhere »).
2. De nuit : le bot ne doit **pas** s'arrêter avec « voile du jeu » tant que ton personnage est vivant.

## Questions pour Julien
1. (ligne 13) Utilises-tu le thème sombre pour les fenêtres du jeu, ou seulement pour le panneau de la cible ?
2. (reprises) Carte du bot : relief du bot ou relief officiel ? Reprise après l'endurance : relancer dès 5 coups possibles ?

## Consignes pour les tâches suivantes
- Ligne 15 (P8 + P15, **28 min au plus**) : prochaine version **v0.4.58**, prochaine décision **D-114**.
- Quota de la semaine à 86 % : rester court.

## Quota (16 h 15)
- 5 h : 24 % (remise à zéro à 18 h 00).
- Semaine : 86 % (remise à zéro le 09/12 à 22 h).

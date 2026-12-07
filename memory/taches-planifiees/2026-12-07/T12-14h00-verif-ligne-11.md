# T12 — 14 h 00 : vérification de la ligne 11 (v0.4.55, D-111)

## Fait
- Relu tout le commit 412a930 (P9 coordonnées exactes, P17 couleurs du panneau, P18 barre de la carte, D-100 couleurs de la carte).
- **Coordonnées N/E (P9)** : comparé au code du jeu (`MinimapArea.cs`, `FloatHexTile`, `HexCoordinates`). Le serveur donne la position du personnage en coordonnées « offset » au millième ; le jeu la convertit en case hexagonale (arrondi cubique, arrondi au pair) puis divise par 3. Le bot fait le même calcul. Seul écart : le jeu tronque au millième près une moitié de coordonnée (0,0005 case au plus), sans effet pratique.
- Raccourci « position entière = case » : juste pour les ressources et bâtiments. Pour un personnage pile sur un nombre entier d'une ligne impaire, il est sur la frontière de deux cases : le jeu peut afficher l'une ou l'autre (±1), acceptable.
- Cas des tests recalculés à la main (ligne impaire, position flottante dans la case) : justes.
- **Couleurs (P17, D-100)** : les 19 couleurs des biomes et l'eau correspondent à la liste officielle (`resume-technique.md` §13). Panneau sombre : même valeur qu'avant. Panneau crème : la reconnaissance large existante accepte bien `#E9DFC4` (testé).
- **Barre de la carte (P18)** : renommage sans changement de comportement ; région seulement notée dans le journal.
- Mémoire : D-111, index des décisions, architecture (§57), résumé global : complets.
- **Rien à corriger, pas de nouvelle version** (reste v0.4.55).

## Testé
- `dotnet build -c Release` : 0 avertissement, 0 erreur.
- `dotnet test` : **972 / 972** réussis.

## Pas fait, problèmes
- Le relevé de novembre (E 6699 contre 6698 calculé) reste inexpliqué ; à confirmer en jeu.
- Petit point sans risque : la constante `CreamPanelColor` ne sert qu'aux tests (la reconnaissance du thème crème garde sa règle large). Laissé tel quel.
- Fichier du plan : un BOM ajouté par erreur au début de cette tâche, retiré.

## À essayer en jeu par Julien
- Les mêmes que la ligne 11 : coordonnées du bot = celles sous la mini-carte (arrêté) ; couleurs de l'onglet CARTE ; « Région sous la souris » dans le journal en mode détail.

## Questions pour Julien
1. (ligne 11) Carte du bot : garder l'ombrage du relief du bot, ou prendre le relief de la carte officielle ?
2. (ligne 9) Reprise après l'endurance : relancer dès que 5 coups sont possibles, au lieu d'attendre 95 % ?

## Consignes pour les tâches suivantes
- Ligne 13 : P12 + P13. Prochaine version **v0.4.56**, prochaine décision **D-112**.
- Quota de la semaine à 85 % : rester court.

## Quota (14 h 10)
- 5 h : 13 % (remise à zéro à 18 h 00).
- Semaine : 85 % (remise à zéro le 09/12 à 22 h).

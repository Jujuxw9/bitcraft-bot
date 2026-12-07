# D-111 — Coordonnées exactes, couleurs officielles, barre de la grande carte (P9, P17, P18, D-100)

- **Statut** : Validée
- **Date** : 2026-12-07
- **Validée par** : Julien (propositions validées le 06/12, plan du 07/12), ligne 11
- **Liens** : D-100, D-070, D-074, Q-034, Q-033, `technique/jeu-open-source/resume-technique.md` (§ 4, 12, 13), `taches-planifiees/2026-12-07/T11-13h00-coordonnees-couleurs-carte.md`

## Contexte
Le bot calculait les coordonnées N et E du HUD par x ÷ 3 et z ÷ 3 arrondis (écart de ±1 noté en novembre). Le code du jeu (`MinimapArea.cs`, `HexCoordinates.FromPosition`) donne la formule exacte. Le panneau de la cible a deux thèmes officiels. La barre du bas de la grande carte était appelée « échelle » dans le code. La carte du bot avait ses propres couleurs (D-100 demande les couleurs officielles).

## Décision
1. **P9** : N et E affichés par le bot = formule du jeu. Position entière (case de `location_state`, ressources et bâtiments) : case ÷ 3 (division entière). Position flottante (personnage) : arrondi hexagonal cubique (arrondi au pair comme Unity), passage en coordonnées offset (`Ox = iX + iZ / 2`), puis ÷ 3 entier. Les coordonnées continues (distances, directions, carte) restent x ÷ 3, z ÷ 3.
2. **P17** : couleurs officielles nommées dans le code : crème `#E9DFC4`, sombre `#2E2B3B`. Le premier point de contrôle du panneau sombre utilise la couleur officielle (même valeur qu'avant). Aucun changement de comportement.
3. **P18** : la barre du bas = « Région (Rn) | (N, E) » sous la souris. Lecture renommée (« coordonnées sous la souris ») ; la région est lue et notée dans le journal (détail) ; elle ne sert à aucune action. L'échelle (cases par pixel) reste calculée par le bot à partir de 3 lectures.
4. **Touche de la carte** : le code utilise déjà « , » AZERTY (code 0x32), comme dit Julien. Rien changé dans le code ; notes corrigées (`reglages-du-jeu.md`).
5. **D-100** : les 19 couleurs officielles des biomes ; eau `#2F374D` en peu profond, un peu plus sombre en profondeur. Le relief ombré du bot est gardé (pas le relief de la carte officielle).

## Alternatives écartées
- Appliquer l'arrondi hexagonal aussi aux cases entières : décale d'une case E les ressources des lignes impaires (le jeu affiche la case elle-même).
- Reprendre le relief officiel (élévation moins eau) : écarté pour garder le rendu déjà vu par Julien ; à proposer.

## Conséquences
- v0.4.55. `Server/World/HudCoordinates.cs` (nouveau), `ServerPosition.RoundedEast/RoundedNorth`, `HudLayout.CreamPanelColor/DarkPanelColor`, `MapScale.ParseMouseCoordinates/ParseMouseRegion`, `TerrainColors` (couleurs officielles, `Water`). Tests : `V0455Tests` (23 cas), `H2MapTests` mis à jour.
- Un relevé de novembre (x 20095,8 → E 6699) ne colle pas avec la formule exacte (6698) : relevé fait quand la position du serveur était en retard ou arrondie (T-20261118-06). À confirmer en jeu.

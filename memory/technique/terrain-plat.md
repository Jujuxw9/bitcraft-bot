# Terrain plutôt plat (22/12)

Demande de Julien (21/12) : couper les arbres « sur des surfaces plutôt plates ». La règle existait dans le moteur et au simulateur, mais la vraie application ne donnait pas le relief au choix des zones : **jusqu'à la v0.5.15, elle ne jouait pas en jeu**. Elle est branchée depuis (`AppWorldView.TerrainAround`, même relief que pour les trajets). Jamais essayé en jeu.

## Règle
- Carré de 5 × 5 cases autour de l'arbre. Écart entre la case la plus haute et la plus basse **≥ 5** : arbre écarté. Eau profonde dans ce carré : écarté aussi.
- 5 est la hauteur d'une escalade dans le jeu. C'est une valeur de départ (`ZoneSettings.FlatMaxRise`), **à régler avec les chiffres du journal**.
- **Bois seulement** : la pierre et la cueillette ne sont pas concernées (les roches sont souvent dans les pentes).
- Seulement au **choix** de l'arbre. Un voisin sauvage du bon palier touché par erreur dans une pente se coupe normalement ; les interdits (planté, fertile, inconnu, coin dangereux) ne changent pas.

## Journal (lignes « Terrain plat »)
- Bilan : arbres à portée, permis, écartés pour la pente, près d'une eau profonde, relief pas lu, et combien d'arbres pour chaque écart mesuré.
- Une ligne par zone touchée : écartée en entier ou nombre d'arbres gardés, écarts mesurés, limite. 12 zones au plus par bilan, les plus proches d'abord.
- Écrit seulement quand ça change.

## Cas limites
| Cas | Ce que fait le bot |
|---|---|
| Relief pas encore lu au départ (v0.5.18) | Le bot attend 3 min au plus avant le premier arbre, puis fait comme la ligne suivante, avec une alerte. |
| Relief pas lu | L'arbre est permis, comme avant, et compté « relief pas lu ». Les trajets vérifient toujours l'eau et les falaises. |
| Relief lu seulement à l'arrivée | Si aucun arbre plat n'est à portée du chariot, tout le carré de 16 cases est laissé 2 h, même s'il a des arbres plats plus loin ; le bot part à la zone suivante. |
| Tous les arbres écartés | Alerte tout de suite au journal. Aucun arbre en pente n'est coupé. Le bot va voir plus loin (ci-dessous) ; s'il n'y a rien, il cherche de nouveau toutes les 10 min (ou attend la repousse), et finit au bout de 2 h sans rien trouver ; la raison donne le plus petit écart mesuré et la limite. |

## Aller voir plus loin (22/12, bois seulement, jamais essayé en jeu)
- Quand : aucun arbre connu ne convient, ou la première repousse est dans plus de 10 min.
- Où : l'endroit pas encore vu le plus proche, tous les 40 cases, à 150 cases au plus de la base ; jamais un coin dangereux, une eau profonde ou une pente connue. Un endroit vu n'est pas revu avant 3 h (gardé entre deux relances).
- Comment : même trajet que pour une zone (chariot ramené d'abord, pas de nage, pas d'escalade, coins dangereux contournés). 10 s sur place pour lire les arbres et le relief.
- Si ça rate : 3 échecs en route ou 20 endroits sans chemin de suite = il attend comme avant. Une exploration ratée ne finit jamais la nuit.
- Attaqué deux fois en explorant : plus d'exploration pendant 3 h (dix fuites en une heure finiraient la nuit).
- Tout vu sans rien trouver : retour vers la base pour attendre la repousse. Un coin dangereux est contourné si possible, mais ne ferme jamais la base (graine 3033 : retour refusé, attente au bout de la carte).

## À voir au premier essai
Lire le bilan dès le départ. Si beaucoup d'arbres que Julien juge plats sont écartés, monter la limite ; si le bot va dans des pentes, la baisser. Réponse de Julien attendue : [Q-047](../questions-ouvertes/Q-047-limite-de-pente.md).

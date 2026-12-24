# Tests corsés : famille « coupe » (24/12)

Fichier : `src/BitcraftBot.Sim/Corses/Familles/Coupe.cs`. Tests : `tests/BitcraftBot.Tests/Sim/CoupeSimTests.cs` (monde simulé) et
`tests/BitcraftBot.Tests/Engine/WoodCycleLoopTests.cs` (défauts du bot). Cadre : [tests-corses.md](tests-corses.md).
**Toutes les fréquences sont inventées** : aucune n'a été mesurée en jeu. Un test vert ne prouve rien en jeu.

## Ce que la famille imite
| Panne | Réaliste | Dur | Origine |
|---|---|---|---|
| Premier coup raté (contour vert pas vu) | 50 % | 67 % | scénarios d'avant (estimé) |
| Arbre jamais frappable (derrière un rocher) | 5 % | 15 % | scénarios d'avant (estimé) |
| Autre joueur qui coupe (l'arbre du bot une fois sur deux) | 0,05 / h | 0,3 / h | scénarios d'avant (estimé) |
| Zone vidée par d'autres joueurs | 0,02 / h | 0,1 / h | scénarios d'avant (estimé) |
| Petits objets autour d'un arbre mûr (extract.rs) | 0,45 % par point | 1,35 % | annoncé pour Mature Pine T4 ; dur inventé |
| **Mauvais arbre touché par M** (voisin à 1,5 case, ou arbre DEVANT sur la ligne, plantés compris) | 5 % des premiers coups | 20 % | inventé |
| **Arbre planté par un joueur** à 1 à 2,5 cases d'un arbre sauvage proche (une fois sur deux celui du bot) | 0,1 / h | 0,5 / h | inventé |
| **Repousse plus lente** que l'heure annoncée (10 à 45 min / 10 à 120 min de retard) | 20 % des arbres | 60 % | inventé |
| **Endurance vidée d'un coup** | 0,3 / h | 1,5 / h | inventé |
| **Outil cassé sans rechange** (le coup part, rien ne porte) | jamais | 0,01 / h | inventé |

Chariot plein au milieu d'un arbre et troncs au sol : arrivent d'eux-mêmes ; la règle « aucun objet perdu » les surveille.
Crochets ajoutés au monde (petits, dans SimWorld/SimSkills) : `AimRedirect`, `ToolBroken`, `DrainStamina`, `AddTree`, `SimTree.Delay`,
heure annoncée `AnnouncedAt` (le bot la voit dans `Regrowing`, oubliée 15 min après comme `ResourceMemory.RegrowGrace`).

## Défauts trouvés et corrigés (24/12, un test chacun)
1. **Bot** : un arbre planté près de l'arbre SAUVAGE en cours de coupe = arrêt définitif, nuit perdue (dur 74001 à 74006). Maintenant :
   coupe arrêtée, arbre écarté pour la nuit (pas compté comme un échec), la récolte continue. Un arbre planté ou fertile touché reste un arrêt définitif.
2. **Bot** : UN voisin d'un autre palier touché par erreur ramenait la limite de TOUS les échecs à 3, sans pause (dur 74007).
   Maintenant : 3 coups sur des arbres pas permis = arrêt (comptés sur toute la nuit, même après une pause) ; les contours pas vus gardent la limite de 6 et la pause.
3. **Bot** : une attente de repousse de plus de 30 min sans bouger faisait déconnecter le personnage (inactivité). Maintenant : un pas
   (clic au sol à 3 cases, puis retour) toutes les 20 min d'attente. Jamais un coup.
4. **Simulateur** : les coups ne comptaient pas comme une action : un arbre coupé plus de 30 min, puis sa chute, déconnectait tout de suite
   le personnage. Et un pas très court échappait au compte « bot figé ».
5. Conseil du rapport de nuit après « trop d'arbres ratés de suite » : regarder aussi si la hache est cassée.

## Chiffres (graines fixes, famille seule)
- Dur 74001-74008, au départ : 0/8 réussies (6 arrêts « arbre interdit touché », 2 séries d'échecs). Après : dur 74001-74016 13/16,
  réaliste 73001-73016 16/16. Restes : 2 séries de contours pas vus (67 % + mauvais arbre + arbres cachés : bruit du profil dur),
  1 escalade pendant un trajet (74014 : famille « trajets »).
- Héritage dur 74001-74010 : 9/10 avant et après (74003 réparée par le point 4 ; 74007 ratée après, mort par un ennemi : autre famille).

## Ce que le simulateur n'imite pas
La forme réelle des arbres à l'écran et la caméra (le « devant sur la ligne » est une droite au sol), la vraie usure des outils (le bot ne
lit pas la durabilité : à vérifier en jeu), les vrais délais de repousse du serveur, les vrais joueurs qui plantent. Rien vu en jeu.

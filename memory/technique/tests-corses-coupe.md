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
| **Outil cassé sans rechange** (le coup part, rien ne porte) | jamais | **jamais** (0,01 / h jusqu'au 24/12) | remis à 0, voir plus bas |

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
5. Conseil du rapport de nuit après « trop d'arbres ratés de suite » : regarder aussi si la hache est cassée. **Remplacé le 24/12**
   (PR 100 et suite) : rapport de nuit « regarder si une fenêtre, la neige, la caméra ou le feuillage cache les arbres » ; raison
   d'arrêt « si le contour vert n'est plus vu : regarde si la caméra ou le feuillage cache les arbres ».
6. **Pas changé** (coupe+trajets dur 74024) : un voisin du même palier touché par erreur est accepté même en pente (écart 5, limite 5) ;
   le simulateur compte « coupe en pente ». C'est voulu côté bot (`TerrainRuleTests.ASteepNeighbourHitByMistakeIsNotAForbiddenCut` :
   la pente ne joue qu'au choix ; le chariot est déjà à portée). Désaccord entre la règle du simulateur et le bot, laissé tel quel.

## Hache cassée remise à 0 (24/12, après la PR 100)
Données du jeu 1.1 (BitCraft_GameData, 24/12) : `tool_durability_lost` = 0 sur les 816 recettes d'extraction et `item_desc.durability` = 0
sur tous les objets. Code serveur : une pile sans usure n'est jamais usée. **Une hache ne casse donc pas dans le jeu aujourd'hui.**
`OutilParHeure` vaut 0 dans tous les profils ; le réglage et le crochet `ToolBroken` restent, si le jeu change un jour.
Fiche : [hache-usure-2026-12-24.md](hache-usure-2026-12-24.md). Le bot lit l'usure au F3 (`AxeWear`).
Avant → après (mêmes graines, simulateur du 24/12) :
- coupe+trajets dur 74010-74041 : 28/32 → 31/32, médiane 3 040 → 3 131 troncs ;
- coupe dur 74011-74022 : 10/12 → 12/12, médiane 2 842 → 3 048 troncs.
Les 5 nuits ratées « N échecs de suite : contour vert pas vu » (coupe+trajets 74018, 74031, 74037, 74040 ; coupe 74018) avaient TOUTES
une hache cassée simulée (journal : « coupe : outil cassé ») : aucune autre cause derrière. Attention : la panne à 0 ne tire plus de
hasard, la suite de la nuit change ; la coupe 74017 (tronc d'un autre arbre au sol) n'est plus ratée pour cette raison, pas parce
qu'elle est réparée. Seule nuit ratée après le changement : coupe+trajets 74024, voisin en pente accepté (point 6), pas un contour vert.

## Chiffres (graines fixes, famille seule)
- Dur 74001-74008, au départ : 0/8 réussies (6 arrêts « arbre interdit touché », 2 séries d'échecs). Après : dur 74001-74016 13/16,
  réaliste 73001-73016 16/16. Restes : 2 séries de contours pas vus (67 % + mauvais arbre + arbres cachés : bruit du profil dur),
  1 escalade pendant un trajet (74014 : famille « trajets »).
- Héritage dur 74001-74010 : 9/10 avant et après (74003 réparée par le point 4 ; 74007 ratée après, mort par un ennemi : autre famille).

## Ce que le simulateur n'imite pas
La forme réelle des arbres à l'écran et la caméra (le « devant sur la ligne » est une droite au sol), l'usure des outils (aucune dans le jeu 1.1 ;
le bot la lit au F3), les vrais délais de repousse du serveur, les vrais joueurs qui plantent. Rien vu en jeu.

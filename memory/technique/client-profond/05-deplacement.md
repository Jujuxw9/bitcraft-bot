# Fiche 5 : déplacement

Nuit du 11 au 12/12/2026, ligne 5 du [plan](../../archive/taches-planifiees/2026-12-11/plan.md). Code lu : `references/BitCraftPublic-complet/`. Complète l'étude du 27/11 ([deplacement-etude.md](../deplacement-etude.md)) et la corrige sur plusieurs points.

Abréviations : `WPF` = `GameSystems/UserInput/WorldPathFinder.cs`, `MEB` = `Entities/MobileEntityBehavior.cs`, `HTM` = `GameSystems/UserInput/HoldToMoveController.cs`, `LPA` = `GameSystems/UserInput/LocalPlayerAction.cs`, `PACI` = `GameSystems/UserInput/PlayerActionController_Internals.cs` (tous sous `Assets/_Project/Scripts/`) ; `PM` = `player_move.rs`, `MV` = `move_validation_helpers.rs`, `PC` = `player_climb.rs` (serveur, `BitCraftServer/packages/game/src/game/`).

**Unité** : « petite case » est toujours écrit en entier ici. « Case » seul = grande case, presque celle du HUD.

## 1. Résumé

1. **Le jeu calcule lui-même le chemin** et contourne seul arbres, bâtiments, falaises. Le bot n'a pas besoin d'une ligne droite libre.
2. Le trajet est coupé en **segments d'environ une case** (16,7 unités, 21,7 au plus). Le serveur reçoit un message par segment.
3. Donc la « destination » lue sur le serveur est la **fin du segment en cours**, jamais l'arrivée finale. Le bot se trompe là-dessus.
4. **`is_walking` ne veut pas dire « en marche »** : c'est le mode « marche lente » (touche `\` US). Le bot l'utilise à tort à plusieurs endroits.
5. Signe sûr d'arrêt sur le serveur : **position = destination**.
6. Vitesse à pied : 18 unités/s, soit environ une case par seconde. Route : + 35 %. Sprint : + 40 % pendant 15 s.
7. Marches de hauteur : jusqu'à **6**, le jeu passe seul, **sans endurance**. À partir de 7, il faut grimper (touche F ou M sur la falaise).
8. Le bot refuse dès 5 : trop sévère.
9. Un clic très loin fait partir le personnage, mais il s'arrête au plus près de la zone chargée (64 à 95 cases) : il faut recliquer.
10. Si le but est impossible, le jeu va **au plus près sans rien dire**. Seule la position d'arrivée le montre.
11. Le chariot roule à 15 (plus lent qu'à pied) et passe les marches jusqu'à 5.
12. Les formules sont cohérentes avec les trajets des journaux du bot (2.9).

## 2. Ce que fait le jeu

### 2.1 Les entrées qui font bouger

| Geste | Effet | Source |
|---|---|---|
| Clic gauche au sol | trajet dès l'**appui**, vers le point exact du sol | `PACI:214-223`, `AbilityMove.cs` |
| Clic gauche ou droit tenu ≥ 0,3 s | suit la souris en ligne droite, un envoi toutes les 0,2 s | `PACI:227-242`, `HTM:11` |
| Clic gauche sur la grande carte | même trajet que sur le sol ; pas de « maintien » | `MoveRecognizer.cs:68-75` |
| Clic droit ou M sur un objet | trajet jusqu'à portée, puis action | fiche [03](03-interactions.md) |
| F (Quick Climb) | grimpe la falaise la plus proche, à ≤ 2,5 petites cases | `QuickClimbController.cs:12, 129-190` |
| `\` (US) | bascule la marche lente (9 unités/s) | `BitCraft.inputactions`, `HotkeysActions.cs:952` |
| Mini-carte | **marche vers la case cliquée** (corrigé le 12/12 : `MiniMapRaycaster.cs` est bien en commentaire, mais le vrai clic est ailleurs). Réglage « Click to move on minimap », allumé par défaut. À essayer en jeu | `UI/Main/Views/Minimap/MinimapMove.cs` |

- « Set destination » (`MapKeys.cs:54`) n'est que le libellé du clic gauche. `SetDestinationMarker` n'envoie rien (`RequestManager.cs:1432-1445`, corps en commentaire).
- **Refus avant de partir** : personnage à terre ; action bloquante (escalade, montée, descente) ; position locale à plus de **25 petites cases** de celle du serveur : « Your position is out of sync… » (`PACI:57, 287-292`) ; `MovementMultiplier` ≤ 0,01 : « Can't move » (`MEB:131-136`) ; passager d'un véhicule.
- Clic pendant une animation de saut : mis en attente, joué à la fin (`PACI:510-530`).
- Clic sur un flanc de falaise : le but est écarté du mur de 2,89 unités (`AbilityMove.cs:49-64`).
- But occupé par un obstacle : le jeu va à côté (`AbilityMove.cs:124-130`).

### 2.2 Recherche de chemin, étape par étape (`WPF:17-34`)
1. **A\*** sur les petites cases (les cases de coin sont coupées en trois).
2. **Raccourcis** (Theta\*) : lignes droites si un cercle de rayon 1,44 unité passe (`WPF:394-396`). Véhicules nautiques : 2,89 (`WPF:622`).
3. **Marche d'arrêt** : au moins 0,5 unité d'une falaise infranchissable (`WPF:1481`).
4. **Transitions** : sauts, descentes, entrée et sortie de l'eau (`WPF:1560`).
5. **Coins coupés** si l'angle dépasse 10° ; coupe de 20 unités au plus (`WPF:1172`).
6. **Découpe aux routes** : un nouveau segment à chaque changement de pavage (`WPF:1878`).
7. **Découpe en longueur** : morceaux de `5 × 3,3333 = 16,67` unités tant que le reste dépasse `16,67 × 1,3 = 21,67` (`WPF:1954-1989`).

**Coût** d'un pas vers une case voisine (`WPF:2567-2582`) :
`coût = distance (petites cases) × (0,75 si route) ÷ (vitesse de la surface ÷ 13)`
- Sol : 1 ÷ (18/13) = 0,72. Route : 0,54. Rivière ou lac nagé (11) : 1,18. Autres eaux : table 2.4.
- Entrer ou sortir de l'eau ne coûte rien de plus (`WALK_SWIM_TRANSITION_PUNISHMENT = 0`, `WPF:37`).
- L'estimation du reste vaut 1 par petite case (`WPF:2137-2163`), **plus** que le vrai coût au sol (0,72). L'algorithme fonce donc vers le but : le chemin trouvé **n'est pas toujours le plus court**, et il peut ignorer une route un peu à l'écart.

**Limites** :
- 2 000 cases examinées au plus (`WPF:43`) ; 10 000 pour les bateaux (`WPF:484`).
- Zone cherchée : 0,5 fois la distance de chaque côté, 0,3 derrière et 0,3 au-delà ; la distance comptée vaut au moins 66,7 unités (`WPF:45-48, 2638-2674`). Un grand détour n'est donc **jamais** trouvé.
- Terrain non chargé : jamais traversé (`WPF:2208-2212`). Le jeu garde 5 × 5 morceaux de 32 cases (`SubscriptionQueries.cs:20`) : de **64 à 95 cases** autour du personnage selon sa place dans son morceau.
- Les obstacles ne sont connus en entier que dans les 3 × 3 morceaux du centre (fiche [01](01-boucle-et-tables.md)). Au loin, le trajet peut ignorer un arbre (À vérifier).

**But impossible** : le jeu prend la case atteinte **la plus proche** du but et y va quand même, mais **sans** l'action prévue à l'arrivée (`WPF:336-345, 413-419` ; `LPA:72-75`). Aucun message pour un simple déplacement.

### 2.3 Hauteurs et eau
Hauteur du joueur = sol, ou niveau de l'eau si la profondeur est ≥ 5 (`MIN_SWIM_DEPTH`, `Player.cs:34` ; même règle au serveur, `terrain_cell.rs`). L'écart se mesure entre deux **grandes** cases voisines. Données : `Pathfinding_Player.asset`.

| Écart | Ce que fait le personnage | Durée | Endurance |
|---|---|---|---|
| −2 à +2 | marche | — | 0 |
| +3 | petit pas (StepUp) | 0,5 s | 0 |
| +4 à +6 | se hisse (Hoist1) | 0,75 s | 0 |
| −3 à −6 | saute en bas (Down1) | 0,75 s | 0 |
| ≥ 7 ou ≤ −7 | **infranchissable en marchant** : détour, ou escalade à la demande | 2.5 | 2 à 45 |

Les transitions vers le bas et vers le haut ne sont pas interrompues : un arrêt demandé attend la fin (`MEB:507-512`).

- **Eau de 1 à 4** : marche normale, à la vitesse du **sol** (`MovementSpeed.cs:40-48`).
- **Eau ≥ 5** : nage, permise au joueur jusqu'à 100 de profondeur. Entre deux cases couvertes d'eau, l'écart de niveau doit être ≤ 2.
- Passage marche ↔ nage : 0,79 s ; plongeon d'une berge haute de 3 ou plus : 1,04 s (`MoveAnimator.cs:49-53`, `WPF:51-69, 1835-1869`).
- Nager empêche de récolter : « You cannot perform this action while swimming » (`LPA:297-300`).

### 2.4 Vitesses
Unités Unity par seconde ; `Parameters_Params.asset`, `defaultSpeed`. Une case du HUD fait 17,32 unités d'est en ouest et 15 du sud au nord.

| Surface (numéro) | À pied / à la nage | Cart | Raft (I) |
|---|---|---|---|
| Sol (0) | **18** (marche lente : 9) | 15 | 0 |
| Lac (1), rivière (2), marais (5) | 11 | 15 | 14 |
| Océan (3 et 4) | 9 | 15 | 12 |

**À pied** : `vitesse = 18 × MovementMultiplier`, puis × 1,35 sur une route (`Player.cs:372, 1629-1659`).
- `MovementMultiplier` (statistique 4) : base 1, bornes 0,001 à 2 (`CharacterStat_MovementMultiplier.asset`).
- La surface et la route comptées sont celles du **début** du segment.
- 119 des 120 pavages donnent + 35 %, quel que soit le palier (`FertileGround` : rien).
- **Sprint** : + 40 % pendant 15 s, coûte 50 d'endurance, recharge 120 s (`AbilityCustom_Sprint`, `Buff_Sprint`). Soit 25,2 unités/s au sol.
- À la nage, le client ignore le multiplicateur (`Player.cs:376`).

**Véhicule** (`DeployableEntity.cs:148-200`, même calcul au serveur) :
`vitesse = base × (1 + (CartSpeed − 1) + (MovementMultiplier − 1) + 0,35 si route + vent)`
Les bonus **s'ajoutent** au lieu de se multiplier. Vent : bateaux seulement.

**Durée d'un trajet** : `somme(longueur ÷ vitesse) + durées des transitions`.

### 2.5 Escalade (écart ≥ 7)
- **Jamais automatique.** Il faut F, ou M / clic droit sur le flanc (`AbilityClimb.cs`, priorité 1000).
- F tenu pendant la marche : grimpe la falaise située **du côté de la souris** (`QuickClimbController.cs:80-110`).
- Conditions : cases voisines ; pas les deux sous l'eau ; pieds et arrivée sans obstacle ; assez d'endurance (« Need N stamina to climb this cliff »).
- Aucune compétence exigée : `minClimbingProficiency` vaut 0 partout.

| Hauteur (valeur absolue) | Endurance | Durée |
|---|---|---|
| 7 | 2 | 0,75 s |
| 8 à 9 | 2 | 0,75 s |
| 10 | 5 | 0,75 s |
| 11 à 19 | 5 | formule |
| 20 à 40 | 10 | formule |
| 41 à 80 | 15 | formule |
| 81 à 120 / 160 / 200 / 300 | 20 / 25 / 30 / 35 | formule |
| ≥ 301 | 45 | formule |

Formule (`ClimbController.cs:69-96`, `PC:228-291`) : montée `1 + 0,2407 × (h − 7)` s ; descente `1,083 + 0,2407 × (h − 7)` s. Exemple : monter 20 = 4,13 s et 10 d'endurance.

Serveur : `player_climb_start` débite l'endurance et déplace déjà le personnage ; `player_climb` termine. Action `Climb` visible dans `player_action_state`. La case de départ doit être à ≤ 2 petites cases de la position connue ; temps contrôlé (`PC:82-169`).

### 2.6 Du chemin aux messages
1. Départ : la file d'actions du bas est vidée (récolte interrompue, fiche [02](02-actions-du-joueur.md)).
2. Au **début** de chaque segment, `player_move` part avec : origine, destination, durée, type, marche lente, heure du serveur (`MEB:377-429`, `RequestManager.cs:258-279`).
3. À l'arrivée, ou à l'arrêt, un dernier `player_move` a **origine = destination** et durée 0 (`MEB:365-370, 526-529`).
4. Changement de vitesse en route (Sprint, eau, bonus) : le reste du trajet repart du point actuel (`MEB:451-477`), donc un segment de plus.
5. Le serveur écrit dans `mobile_entity_state` (`player_state.rs:158-183`) :

| Colonne | Contenu réel |
|---|---|
| `location_x/z` | **début** du segment en cours |
| `destination_x/z` | **fin** du segment en cours |
| `timestamp` | heure de début du segment, en ms |
| `is_walking` | **marche lente** (`is_rp_walk`), et non « en marche » |
| `chunk_index` | morceau du début du segment |

`player_action_state` passe à `PlayerMove`, avec la durée du segment ; à l'arrivée, il passe à `None` (`PM:103-116`).

**Position vraie à l'instant t** :
`p = location + (destination − location) × min(1 ; (t − timestamp) ÷ durée)`
avec `durée` = longueur ÷ vitesse (2.4), ou la durée lue dans `player_action_state`. Sans ce calcul, la position lue a jusqu'à un segment de retard : **21,7 unités, 1,2 s**.

### 2.7 Contrôles du serveur
Ordre dans `player_move` (`PM`, numéros du fichier) :
1. personnage debout ; compteur d'inactivité remis à zéro ; refus s'il est sur un véhicule (`PM:17-24`) ;
2. écart de hauteur entre ancienne et nouvelle origine ≤ 6 (`PM:62-75`) ;
3. heure : 8 s de retard et 1 s d'avance au plus, jamais avant le message précédent (`MV:279-316`) ;
4. distances : 7 petites cases au plus par segment, et 7 depuis la dernière position ; vitesse absolue ≤ 100 ; mêmes dimensions ; en intérieur, case praticable (`MV:227-277`) ;
5. temps depuis le segment précédent ≥ `0,9 × durée estimée − 0,05 s` (`MV:200-225`). Pour un saut, la vitesse permise est doublée.

Seul le point 5 compte une **faute** : 10 fautes permises sur 60 s dans les données du dépôt (`PrivateParameters_PrivateParams.asset` ; valeur du serveur officiel À vérifier). Au-delà : message refusé, personnage **remis à sa dernière position**, action effacée (`MV:435-518`, `reset_mobile_entity_position.rs`). Les raisons commençant par `~` ne s'affichent pas.

Le bot passe par le vrai jeu : ces contrôles ne le touchent que si le PC ou la connexion ralentit. Un retour en arrière de la position serveur en est le signe.

### 2.8 S'approcher d'un objet
- **Arbre, portée 1** : le but est une case **voisine d'une case pleine** de l'empreinte, avec ≤ 2 de différence de hauteur (`LPA:578-632`). Si l'objet est déjà à ≤ portée + 0,5 petite case, pas de marche (`LPA:309`).
- Portée > 1 : arrêt à cette distance, différence de hauteur ≤ 30.
- Sac au sol : 1 petite case. Personnage non joueur : 2,8 (3,8 en véhicule).

Cases **pleines** (Hitbox) des arbres : chêne mûr 8, hêtre mûr 7, chêne et hêtre jeunes 4, bouleau, épicéa et pin 1, cyprès mûr 20 pleines et 6 praticables. L'empreinte tourne avec `direction_index / 2 × 60°`. Les petites cases ont 5,77 unités de large : un bosquet de chênes mûrs est presque un mur.

### 2.9 Comparaison avec les trajets du bot (journaux)
Distance en ligne droite, en unités ; durée prévue = distance ÷ 18, sans les 1 à 1,5 s d'attente d'arrivée du bot.

| Trajet | Distance | Prévu | Mesuré | Segments prévus / vus |
|---|---|---|---|---|
| 28/11, N 9382 E 6798 → N 9376 E 6800 | 96 | 5,4 s | 7,2 s | 6 / 5 |
| 01/12, N 8949 E 6748 → N 8958 E 6752 (arrivé à 1 case) | 152 | 8,4 s | 10,8 s | 9 / 8 |
| 28/11, N 9374 E 6801 → N 9382 E 6798 | 131 | 7,3 s | 11,3 s | 8 / 9 |

Les deux premiers sont cohérents, si le bot ne voit pas le premier segment. Le troisième est plus long : un détour ou des marches sont probables, non vérifiés.

### 2.10 Chariot et autres véhicules
- **Cart (I, II)** : 1 place, récolte permise au conducteur, eau ≤ 4, marches de −5 à +5, entre dans les portes (`Deployable_Cart(…).asset`, `Pathfinding_VehicleCart.asset`). Wagon (I) : vitesse 10, pas de récolte.
- **Raft (I)** : eau seulement, 2 places, vent compté.
- **Monter** : le personnage marche jusqu'à la place du conducteur, puis `deployable_mount` ; rayon 3 ; refus si le chariot est dans ≥ 5 d'eau (`AbilityDeployableMount.cs`, `deployable_mount.rs`). `mounting_state` apparaît.
- **En conduite** : `deployable_move`, mêmes contrôles ; la position du **joueur** est mise à jour avec celle du véhicule, on peut lire les deux (`deployable_helpers.rs`, `move_deployable` ; corrigé le 22/12). `player_move` est refusé.
- **Descendre** : sur place, au premier point libre (place du conducteur d'abord), à ≤ 5 petites cases et moins de 5 de hauteur (`DeployableEntity.cs:743-795`, `deployable_dismount.rs`).
- `canAutoFollow` vaut 0 pour Cart et Wagon : le chariot **ne suit pas** le joueur à pied. Il reste où il est ; s'éloigner de plus de 15 **petites** cases (**5 cases du HUD**) coupe le dépôt automatique (distance entre l'arbre et le chariot).

### 2.11 Portes, régions, téléportation
- Porte : à ≤ 2 petites cases ; change `dimension` et la position d'un coup (`portal_enter.rs`).
- Bord de région : passage demandé à ≤ 10 cases du bord ; arrivée 2 cases plus loin, dans une **autre région**, donc une autre connexion (`player_region_crossover.rs`). Un trajet normal ne sort jamais de la région (`WPF:1075`).
- Retour à la maison : 7 s d'attente, 1 énergie, interdit en combat ou avec un cargo (`player_teleport_home.rs`).

## 3. Le bot : aujourd'hui et demain

| Sujet | Aujourd'hui (`src/`) | À faire |
|---|---|---|
| « En marche » | `PlayerSnapshot.Walking` = `is_walking` (`PlayerSnapshot.cs:155`), donc presque toujours faux. Utilisé par le tableau de bord, la carte et le premier coup (`MainWindow.FirstHit.cs:75, 439, 529`) | **en marche = position ≠ destination**. Garder `is_walking` sous le nom « marche lente » |
| Après M sur un arbre éloigné | l'attente prolongée de 20 s ne se déclenche jamais (`FirstHit.cs:439`) | idem ; c'est peut-être une cause de premiers coups abandonnés trop tôt (À vérifier) |
| Destination « acceptée par le jeu » | si la destination lue est à 0,5 à 3 cases du but, le bot **change de but** (`Travel.cs:218-223`). C'est en fait la fin du 1er segment | supprimer. Peut expliquer les arrêts « bloqué » sur des trajets de 2 à 4 cases (28/11 à 14:28, 29/11 à 22:11) |
| Position | début du segment, sans correction | calculer la position vraie (2.6) avant la caméra et la visée |
| Arrivée | ≤ 1,5 case et immobile 1 s | position = destination pendant 0,3 s, puis comparer au but |
| But non atteint | « bloqué » après 5 s | immobile loin du but = « le jeu s'est arrêté au plus près » : le dire tout de suite |
| Relief | `PathCheck` : ligne droite + 2 parallèles, refus dès 5 (`Travel.cs`) | écart permis **6** ; chercher un chemin au lieu d'une ligne |
| Obstacles | ignorés | ajouter les cases pleines des ressources et bâtiments (empreinte + orientation) |
| Distance | 30 cases au plus | étapes de 50 cases ou moins ; le jeu ne dépasse pas 64 à 95 cases |
| Temps maximum | 10 s + 2 s par case | 1,5 × durée prévue + 3 s |
| Geste | grande carte, calibration, lecture de texte (≈ 25 s le 01/12) | cible visible à l'écran : **clic gauche au sol** par calcul (fiche [04](04-camera-et-projection.md)) ; garder la carte pour le loin |
| Arrêt | souris ou demande | un clic gauche sur ses pieds coupe le trajet (À vérifier) ; « Cancel Move » existe sans touche par défaut |
| Chariot monté | trajet arrêté | rester à pied ; position du véhicule à lire si un jour il conduit |

**Prévoir le trajet** : module pur « Chemin », sans écran. A\* sur les petites cases avec les coûts de 2.2, puis lignes droites, puis découpe à 16,67. Copier l'algorithme au pixel près n'est pas utile : il suffit de savoir **si** un chemin existe, sa durée approchée, et de contrôler que chaque destination lue reste à moins de 2 cases du chemin prévu ou rapproche du but.

**Condition de réussite d'un trajet** : position = destination, et distance au but ≤ 1 case (ou ≤ portée pour un objet). Sinon : raison écrite (trop loin, infranchissable, position remise en arrière, danger).

## 4. Données à lire, écran à confirmer

| Table | Colonnes | Usage |
|---|---|---|
| `mobile_entity_state` | `location_*`, `destination_*`, `timestamp`, `dimension`, `is_walking` | segment en cours, position vraie, arrêt |
| `player_action_state` | type, début, durée | `PlayerMove`, `Climb` |
| `character_stats_state` | statistiques 4 (marche) et 83 (chariot) | vitesse |
| `paved_tile_state`, `paving_tile_desc` | case, type | + 35 % |
| `terrain_chunk_state` | hauteurs, eau, type d'eau | marches, nage |
| `footprint_tile_state`, ou `resource_state` + `resource_desc` | cases, type, orientation | obstacles |
| `mounting_state` | véhicule, place | à pied ou en conduite |
| `pathfinding_desc`, `parameters_desc`, `climb_requirement_desc` | limites, vitesses, endurance | ne rien écrire en dur |

À l'écran : bandeaux « Can't move », « Your position is out of sync… », « Need N stamina to climb this cliff » ; grande carte fermée avant tout autre geste.

## 5. À vérifier en jeu
1. Pendant une marche : `is_walking` reste faux et destination ≠ position. Les journaux le montrent déjà (« marche non » à chaque départ confirmé relu).
2. Marche de 5 ou 6 : le personnage se hisse seul, sans perdre d'endurance.
3. Clic gauche à ses pieds : arrêt net ?
4. Clic à plus de 100 cases sur la carte : où s'arrête-t-il ?
5. Trajet à travers un bosquet de chênes : passage ou détour.
6. Multiplicateur de marche réel de Julien (statistique 4).

### Corrections de l'étude du 27/11
- « |écart| ≥ 5 = escalade » : faux pour la marche, la limite est 6 (5 pour le chariot).
- « `is_walking` = marche » : faux.
- « Le jeu contourne-t-il ? » : oui, dans la zone de 2.2.
- L'eau de 1 à 4 ne ralentit pas à pied.

### Questions pour Julien
1. Le bot peut-il nager si le chemin du jeu passe par de l'eau profonde, ou toujours refuser ? (Recommandé : refuser.)
2. D'accord pour qu'il passe les marches jusqu'à 6, comme le jeu, sans jamais grimper de falaise ?

### Faille
Faille possible, thème : contrôle des positions côté serveur.

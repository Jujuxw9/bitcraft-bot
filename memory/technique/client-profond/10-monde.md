# Fiche 10 : le monde (terrain, ressources, repousse, jour et nuit, régions)

Nuit du 11 au 12/12/2026, ligne 10 du [plan](../../archive/taches-planifiees/2026-12-11/plan.md). Code lu : `references/BitCraftPublic-complet/`. Rien n'a été observé en jeu. En revanche, les règles ont été **contrôlées sur les données réelles gardées par le bot** (`artifacts/release/carte/`, copie lue : 214 morceaux, 102 304 ressources, vues du 29/11 au 12/12).

Abréviations : `SRV` = `BitCraftServer/packages/game/src/` ; `CLI` = `Assets/_Project/Scripts/` ; `DATA` = `Assets/_Project/StaticData/ScriptableObjects/` ; `GEN` = `Assets/_Project/Tools/WorldGeneration4.0/Definitions/` ; `RR` = `SRV/agents/resources_regen.rs` ; `RD` = `SRV/game/entities/resource_deposit.rs` ; `TC` = `CLI/Lib/ProtobufExtensions/TerrainChunk.cs`.

## 1. Résumé

1. Le monde est fait de **morceaux** de 32 × 32 grandes cases. Pour chaque grande case, le serveur donne le sol, l'eau et le biome. Le bot lit déjà cette table.
2. **Erreur du bot** : il prend la case du HUD (N, E) pour la grande case du terrain. C'est juste **une fois sur deux** seulement. Sur les données réelles, la hauteur lue est fausse pour **10 %** des ressources.
3. Les arbres ordinaires poussent **toujours à plat** : la hauteur du sol sous un arbre est exacte, sans pente (contrôlé : 99,7 à 100 %).
4. Un arbre abattu avec un délai de repousse revient **ailleurs dans le même morceau**, presque jamais à sa place : moins de 1 fois sur 100 par repli pour un jeune arbre, environ 6 sur 100 pour un hêtre mûr.
5. **Bouleau (T2) et épicéa (T3) n'ont aucun délai de repousse.** Ils reviennent au hasard dans **toute la région**, et seulement si elle passe sous 95 % de son compte. Un bosquet coupé reste vide longtemps.
6. Le jeune pin (T4) revient en 30 min, le pin mûr en 3 h, les T1 et les fougères en 10 min.
7. Bouleau sauvage : Calm Forest (par taches), Snowy Peaks, Sapwoods, Autumn Forest. Jamais Safe Meadows ni Pine Woods.
8. Les arbres plantés ont un **minuteur public** (`resource_growth_timer`) : l'heure exacte est lisible. Le bot ne le lit pas.
9. Jour 5 700 s, puis nuit 1 200 s, calés sur l'heure Unix du serveur. La nuit n'est donc jamais à deviner.
10. Le terrain ne change que si des joueurs le creusent dans leur colonie. Le garder 24 h sur le disque est sûr.
11. Région de Julien : R18. Aucun passage automatique vers une autre région.
12. Les cartes `.gwm` ne disent pas où sont les arbres par espèce. Inutiles pour la récolte.

## 2. Ce que fait le jeu

### 2.1 Trois tailles de cases

| Nom | Taille | Où |
|---|---|---|
| Petite case (pc) | rayon 10/3 | `location_state.x`, `.z` (ressources, bâtiments) |
| Position fine | 1/1000 de petite case | `mobile_entity_state` (joueur, ennemis, chariot) |
| Grande case | 3 pc, rayon 10 | terrain |
| Morceau | 32 × 32 grandes cases = 96 × 96 pc | `chunk_index` |
| Région | 80 × 80 morceaux = 2 560 × 2 560 grandes cases | `world_region_state` |

Constantes : `SRV/game/coordinates/consts.rs`, `CLI/Lib/Game/Hex/HexMetrics.cs:6-25`. Une hauteur de 1 = 1 unité du monde.

Les tables donnent des coordonnées « décalées » (une ligne sur deux est poussée d'une demi-case). Pour calculer, passer en coordonnées hexagonales : `hx = x − z ÷ 2` (division entière), `hz = z`. Retour : `x = hx + hz ÷ 2`.

### 2.2 De la petite case à la grande case : la bonne formule

Serveur (`small_hex_tile.rs:57-63`, `hex_coordinates.rs:114-120`) :

```
hx = x − (z div 2)
X  = arrondi(hx / 3)        Z = arrondi(z / 3)
grande case : E = X + (Z div 2),  N = Z
morceau : (E div 32, N div 32)
rang dans le morceau : (N mod 32) × 32 + (E mod 32)
chunk_index = (dimension − 1) × 1 000 000 + morceauZ × 1 000 + morceauX + 1
```

Le HUD affiche, lui, `N = z div 3` et `E = x div 3` (formule de [D-111](../../decisions/D-111-coordonnees-couleurs-carte.md), `MinimapArea.cs`). Les deux ne sont pas la même chose. Comparaison sur un morceau entier, 9 216 petites cases :

| Écart « HUD − vraie grande case » (E, N) | Part |
|---|---|
| (0, 0) : juste | **50,0 %** |
| (0, −1) | 22,2 % |
| (−1, −1) | 11,1 % |
| (−1, 0) | 11,1 % |
| (+1, 0) | 5,6 % |

Effet mesuré sur 93 791 ressources dont le terrain est connu : hauteur fausse pour 9 402 (**10,0 %**), biome faux pour 406 (0,4 %). L'erreur vaut toujours une case au plus. Elle compte au bord des marches, là où se jouent « escalade ou pas » et le point à viser.

**Exemple** : x = 100, z = 101. `hx` = 50, X = 17, Z = 34, donc grande case E 34, N 34. Le HUD affiche E 33, N 33.

**Pour le personnage, les ennemis et le chariot** (position fine), la formule est **différente** (ajout du contrôle du 12/12 ; `float_hex_tile.rs:42-46, 86-96`, `hex_coordinates.rs:376-404`). Le serveur part de la position, pas de la petite case :

```
X = 5,7735 × location_x / 1000     Z = 5 × location_z / 1000
petite case : r = 10/3, i = 2,88675      grande case : r = 10, i = 8,66025
v = Z / (3r)    x = X / (2i) − v    y = −X / (2i) − v    z = −x − y
arrondir x, y, z ; si leur somme n'est pas 0, recalculer celui qui a le plus gros écart d'arrondi
E = x + (z div 2),  N = z
```

Deux petites cases sur neuf (**22 %**) sont des « coins », posés sur trois grandes cases. Là, passer par la petite case donne une autre grande case que la position **2 fois sur 3** (calculé sur un morceau entier). Donc : formule par arrondi pour une ressource, formule par position pour ce qui bouge.

### 2.3 Table `terrain_chunk_state`

Publique (`SRV/messages/components.rs:1351`). Colonnes, 1 024 valeurs chacune (`SRV/game/terrain_chunk.rs:91-160`) :

| Colonne | Type | Sens |
|---|---|---|
| `elevations` | i16 | hauteur du sol actuelle |
| `original_elevations` | i16 | hauteur d'origine, avant terrassement |
| `water_levels` | i16 | niveau de l'eau |
| `water_body_types` | u8 | 0 sol, 1 lac, 2 rivière, 3 océan, 4 biome océan, 5 marais ; à ignorer si la case est sèche |
| `biomes` | u32 | jusqu'à 4 biomes, un par octet ; le premier octet est le principal |
| `biome_density` | u32 | part de chaque biome, sur 128 |
| `zoning_types` | u8 | zonage |

- Sous l'eau : `water_level > elevation`. Profondeur = la différence. **Nage à partir de 5** (`SRV/game/mod.rs:21`) ; en dessous, le joueur marche au fond.
- Hauteur du joueur : niveau de l'eau s'il nage, sinon sol (`TC:804-812`). À l'affichage, l'eau est dessinée 0,5 plus bas (`HexTerrain.cs:32`).
- La grande case est plate sur 95 % de sa taille, puis rejoint sa voisine par une pente courte (`HexTerrainUtil.cs`, `GetElevation_Internal`). Une petite case « coin » touche **trois** grandes cases.
- Les quatre parts d'une case ne font pas toujours 128 (149 à 234 vu sur les cases mélangées). Ce ne sont pas des pourcentages à additionner.

Mesuré autour de Snowrest : hauteurs de −17 à 281 ; 21 % de cases sous l'eau, dont quatre cinquièmes à la nage ; 89 % des cases ont un seul biome.

Biomes, dans l'ordre des numéros : Dev 0, CalmForest 1, PineWoods 2, SnowyPeaks 3, BreezyPlains 4, AutumnForest 5, Tundra 6, Desert 7, Swamp 8, Canyon 9, Ocean 10, SafeMeadows 11, Cave 12, Jungle 13, Sapwoods 14, DesertedBeach 15, TropicalCanopy 16, VolcanicCrag 17, UnchartedOcean 18. Même ordre dans le bot.

**Qui change le terrain** : en jeu normal, seulement le terrassement d'une colonie par ses membres (`SRV/game/handlers/player/terraform.rs:169-288`). Le reste est réservé aux administrateurs. La forêt ne bouge donc pas.

### 2.4 Où poussent les ressources

Le monde est créé une fois à partir de définitions présentes dans le dépôt, puis entretenu par le serveur. Le fichier de R18 existe : `GEN/BigWorld/Spacetime80x80_Release1_R18.asset` (80 × 80 morceaux, mer à 25, collection « Beta World »). À vérifier : que la version en ligne est la même.

Pour chaque ressource et chaque biome : une **chance**, et un **bruit** (carte de taches de 0 à 1) avec un seuil bas et un seuil haut. Une fourchette 0 à 1 = partout. Au-dessus d'un seuil élevé = par bosquets.

| Arbre | Biome : chance, fourchette du bruit |
|---|---|
| Hêtre jeune T1 | CalmForest 2,2 %, partout ; SafeMeadows 2 %, 0,5-1 ; PineWoods et Sapwoods 0,3 % |
| Hêtre mûr T1 | CalmForest 0,24 %, partout ; SafeMeadows 1 %, **0,75-1** ; AutumnForest 0,16 % ; Sapwoods 0,16 % |
| Chêne jeune T1 | CalmForest 0,24 % ; SafeMeadows 0,5 % ; AutumnForest 0,1 % ; Jungle 0,4 % ; Sapwoods 1 % |
| Chêne mûr T1 | CalmForest 0,3 % ; SafeMeadows 0,5 % ; AutumnForest 0,14 % ; Jungle 0,8 % |
| **Bouleau jeune T2** | CalmForest 0,8 %, **0,65-1** ; Sapwoods 2 % ; AutumnForest 2 % |
| **Bouleau mûr T2** | CalmForest 2,2 %, **0,66-1** ; SnowyPeaks 1 %, 0,5-1 ; Sapwoods 2,6 % ; AutumnForest 1,8 % |
| Épicéa jeune T3 | PineWoods 2,4 %, 0-0,6 ; SnowyPeaks 2 % ; Tundra 0,2 % |
| Épicéa mûr T3 | PineWoods 0,9 %, 0-0,5 ; Tundra 0,1 % |
| Pin jeune T4 | PineWoods 2,8 % ; AutumnForest 0,8 % ; Swamp 0,25 % |
| Pin mûr T4 | PineWoods 4,4 %, 0,25-1 ; AutumnForest et Swamp 0,4 % |
| Fougères T2 | PineWoods 16 % ; Jungle 20 % ; Sapwoods 10 % ; Swamp 8 % ; AutumnForest et Tundra 4 % ; CalmForest 3 % |

À la création, la chance est multipliée par la valeur du bruit et la part du biome (`world_graph.rs:1309-1322`). Ces chances donnent l'ordre de grandeur entre espèces, pas une densité exacte.

**Réponse à la question laissée par la fiche 9** : voilà où pousse le bouleau sauvage. À croiser avec les ennemis : Calm Forest a des Jakyls jour et nuit.

Mesuré dans la mémoire du bot (ressources vues au moins une fois depuis le 29/11, certaines ont pu disparaître) :

| Espèce | Vues | Morceaux les plus fournis (cases E et N) |
|---|---|---|
| Bouleaux T2 | 320 dans 38 morceaux | **31** : E 6816-6847, N 8896-8927 ; 20 : E 6880-6911, N 8896-8927 ; 18 : E 6368-6399, N 8512-8543 ; 18 : E 6752-6783, N 9504-9535 (Snowy Peaks) |
| Épicéas T3 | 3 868 dans 48 morceaux | 120 : E 6816-6847, N 9344-9375 ; 111 : E 6848-6879, N 9312-9343 |
| T1 (hêtre, chêne) | 3 149 dans 106 morceaux | 89 : E 6816-6847, N 8992-9023 ; 86 : E 6848-6879, N 8928-8959 |

Les bouleaux sont **rares** : 8 par morceau en moyenne. Une nuit entière uniquement sur du bouleau n'est pas réaliste ici. Épicéas et pins sont dix fois plus denses.

### 2.5 À l'abattage : deux mécanismes

`RD:194-219` et `RD:114-156`, appelés par `extract.rs:668-674` :

1. événement `resource_depleted_event` (qui, quoi, où) ;
2. si la ressource était en croissance (plantée) : supprimée, rien ne repousse ;
3. sinon, dans le monde ouvert seulement, si `scheduled_respawn_time` > 0 : un minuteur part pour **ce morceau** ;
4. la ligne disparaît ; le compte de la région baisse de 1 ;
5. si la ressource laisse une autre ressource (`on_destroy_yield_resource_id`, par exemple un tronc tombé → souche) : elle apparaît aussitôt au même endroit.

Délais en ligne (table lue par le bot, `donnees-jeu/resource_desc.json`) :

| Ressource | Délai |
|---|---|
| Hêtre, chêne, jeunes et mûrs (T1), arbre mort, fougères, buissons, fleurs T1 | 600 s = 10 min |
| Dendro (T2), grande souche (T2), pin jeune (T4), argile T2 | 1 800 s = 30 min |
| Pin mûr (T4) | 10 800 s = 3 h |
| **Bouleau (T2), épicéa (T3), jeunes et mûrs** | **0 : pas de minuteur** |
| Bâtons, silex | 100 s |

Sur toutes les ressources : 707 sans délai, 151 à 10 min, 31 à 3 h, 28 à 30 min.

**Mécanisme A, le minuteur** (`respawn_resource_in_chunk.rs:29-136`). À l'échéance : 20 cases au hasard dans le morceau (`auto_respawn_attempts` = 20), puis l'ancienne place en 21e. La **première** case valable gagne. Si aucune n'est bonne, l'arbre est perdu pour ce morceau et c'est le mécanisme B qui le remplacera. Les bornes du tirage sont comprises : il peut tomber une case au-delà du bord, rarement.

Une case est valable si (`RR:658-992`) :
- sol sec, ou eau à la bonne profondeur pour les poissons ;
- biome prévu pour cette ressource, tirage selon la part du biome ; le bruit est dans la fourchette ;
- pas sur une colonie, pas sur un pavage ni un bâtiment ;
- pas sur une autre ressource, sauf si elle est « écrasable » et moins prioritaire (elle est alors supprimée : fougères et fleurs cèdent la place aux arbres) ;
- **toutes les cases touchées à la même hauteur** (`max_elevation_delta` = 0 pour les arbres ordinaires).

La **chance** du tableau 2.4 n'est pas reprise ici (`use_spawn_chance` = faux). Les joueurs et les chariots ne bloquent pas la case.

Simulation avec les règles ci-dessus sur le terrain et les ressources réels (bruit remplacé par une part fixe, donc approché) :

| Arbre | Un essai réussit | Les 20 essais échouent |
|---|---|---|
| Hêtre jeune | 41 % | 0,1 % |
| Hêtre mûr | 22 % | 6 % |
| Chêne jeune | 58 % | ~ 0 % |
| Chêne mûr | 37 % | 0,4 % |
| Pin jeune, pin mûr, fougères | 58 à 65 % | 0,1 % |

Conclusion : le retour à la même place est l'exception. La fiche [06](06-recolte-et-formules.md), 2.10, est confirmée et chiffrée.

**Mécanisme B, l'agent général** (`RR:59-287`). Chaque minute (`resources_regen_tick_millis` = 60 000), pour toute la région :
- il compare le compte de chaque ressource à **95 %** de sa cible (le compte à la création du monde) ;
- au-dessus : rien ; en dessous : le manque est calculé jusqu'à 95 %, pas 100 % ;
- 10 tours ; à chaque tour, `1 + manque ÷ 10` essais, chacun sur **une case au hasard de toute la région** (59 millions de petites cases), avec les mêmes règles de validité ;
- un groupe de ressources n'est posé que si toutes ses espèces manquent.

Donc environ `10 + manque` essais par minute et par espèce. Les bouleaux n'occupent que de petites taches : la plupart des essais ratent. `resource_count` et `resources_log` ne sont **pas publiques** : le bot ne peut pas savoir si la région est sous les 95 %.

### 2.6 Croissance (arbres plantés)

Table **publique** `resource_growth_timer` : `entity_id`, `scheduled_at` (heure exacte), `growth_recipe_id` (`growth_timer.rs:22-48`). Le client en fait l'étiquette « nom : temps restant » (`CLI/UI/WorldSpace/Views/WorldLabels/TimedResources/Label.cs`).

- Pousse plantée → arbre planté : 3 600 s. Arbre planté → arbre adulte : 10 800 s.
- À l'échéance, l'entité est supprimée et une **nouvelle** est créée, en général à la même place (`growth_timer.rs:73-144`).
- L'ancienne table `growth_state` est encore traitée chaque seconde (`growth_agent.rs`), pour les anciennes lignes.

Un changement d'entité à la même place n'est donc pas forcément un abattage.

### 2.7 Jour et nuit

`heure = (secondes Unix du serveur) mod 6 900` (`day_night_agent.rs:79-97`, `DayNightCycle.cs:22-40`). Jour si heure < 5 700, sinon nuit. Le décalage réglable du client est remis à 0 au démarrage.

| Seconde du cycle | Moment |
|---|---|
| 0 | lever |
| 2 850 | midi, lumière la plus forte |
| 5 700 | coucher, début de la nuit du serveur |
| 6 300 | minuit, moment le plus sombre |
| 6 900 = 0 | lever |

Le passage est progressif : la lumière baisse dès 2 850 s et remonte dès 6 300 s. L'intensité du soleil ne varie que de 1,2 à 0,9 (`AtmosphericManager.prefab`) ; ce sont surtout les couleurs qui changent, plus le brouillard du biome. Hors du monde ouvert, le client affiche toujours midi. Les portées des ennemis changent pile à 5 700 s (fiche [09](09-danger-et-mort.md)).

La formule du bot (`GameLight.cs`) est **juste** : ses deux « À vérifier » (ordre jour puis nuit, heure Unix) sont confirmés par le code des deux côtés.

### 2.8 Régions

- 25 régions, 5 × 5. `indice = Z × 5 + X + 1` (`region_coordinates.rs`). R18 : X = 2, Z = 3, soit morceaux 160-239 × 240-319, cases **E 5 120 à 7 679, N 7 680 à 10 239**.
- À 10 grandes cases ou moins du bord, le jeu **propose** de passer (`RegionTravelState.cs`). Il faut accepter par une touche, puis rester immobile 5 s ; tout mouvement annule (`RegionTravelState.cs:13,108-155`). Arrivée 2 cases après le bord (`player_region_crossover.rs:36-82`).
- Changer de région = changer de serveur : la liaison du bot tombe.

### 2.9 Intérieurs (dimensions)

- Dimension 1 = monde ouvert. Types : ruine, bâtiment, donjon (`DimensionType`).
- Un intérieur a un seul morceau plat, hauteur 20, biome fixé par ses données (`interior_helpers.rs:440-468`).
- Ses ressources **n'ont pas** de minuteur de repousse. L'intérieur s'effondre, les joueurs sont expulsés, puis tout réapparaît ; l'heure est dans `dimension_description_state.collapse_timestamp`.
- Le bot n'a rien à y faire. Le voir suffit : `dimension` ≠ 1 sur la position du joueur.

### 2.10 Fichiers de carte `.gwm`

Produits par un programme à part (`WorldMapClient/`), compressés en gzip. Contenu : type (1 octet), hexagones par morceau (entier), nombre (entier), puis les hexagones.

| Fichier | Par hexagone | Refait toutes les | Relu par le jeu toutes les |
|---|---|---|---|
| `TerrainMap_v1.gwm` (10 par morceau) | couleur, type (1 terre, 2 océan, 4 lac, 5 rivière, 6 marais), hauteur ramenée entre 0 et 1 | 1 h | 10 min |
| `ResourceMap_v1.gwm` (5 par morceau) | numéro du biome si les arbres y sont assez nombreux, sinon rien | 1 h | 10 min |
| `EmpireMap_v1.gwm` (10 par morceau) | empire | 5 s | 1 s |

Un hexagone de ressource couvre environ 6 × 6 grandes cases et ne donne ni espèce, ni nombre. Seul usage possible : un fond de carte de toute la région sans la lire. Les tables font mieux. **Recommandation : ne pas les utiliser.**

### 2.11 Ce qu'il faut pour un modèle local du monde

1. **Relief** : 12 Ko par morceau. Région entière : 6 400 morceaux, environ 79 Mo sur le disque. Inutile de tout prendre : 5 × 5 morceaux suffisent, comme le jeu.
2. **Ressources** : `resource_state` + `location_state` + `resource_health_state`, par `chunk_index`.
3. **Empreinte** de chaque ressource (`resource_desc.footprint`) tournée de `direction_index ÷ 2` pas de 60° : donne les cases bloquées, avec la fiche [05](05-deplacement.md).
4. **Heure** : `mod 6 900`.
5. **Mémoire** : un arbre vu puis absent d'une zone lue est mort. Ne jamais prédire sa place future ; prédire seulement « un arbre de ce type reviendra dans ce morceau vers telle heure ».

## 3. Ce que le bot fait, ce qu'il devrait faire

| Sujet | Aujourd'hui | À faire |
|---|---|---|
| Grande case | `TerrainChunk.ChunkOf(E, N)` avec les cases du HUD | **une seule fonction** « petite case → grande case » (2.2), utilisée partout |
| Contrôle du trajet | `Travel.cs`, `FromChunks` : relief lu aux cases du HUD | passer par la vraie case ; contrôler les petites cases, pas les grandes |
| Biome du personnage | `GameLight.BiomeAt(ScreenEast, ScreenNorth)` | même correction (effet faible : 0,4 %) |
| Hauteur pour viser | pas utilisée | hauteur de la vraie grande case, sans pente pour un arbre |
| Repousse | `ResourceMemory` : « abattue, revient vers HH:MM » **sur place** | « 1 hêtre jeune revient dans ce morceau vers HH:MM » ; ne pas dessiner l'arbre à son ancienne place |
| Repousse vue | cherche le même type à 2 cases de l'ancienne place | compter les nouvelles entités du même type dans le morceau après l'heure |
| Bouleau, épicéa | délai 0 : rien d'affiché | dire « ne revient pas ici » ; compter le stock restant avant de partir |
| Choix de la zone | distance et palier | par morceau : stock, délai de repousse, biome, danger |
| Arbres plantés | pas distingués | lire `resource_growth_timer` ; ne pas les couper sans accord (ils appartiennent souvent à quelqu'un) |
| Jour et nuit | `GameLight` juste | ajouter minuit à 6 300 s ; la pénombre commence avant 5 700 s |
| Bord de région | non surveillé | exclure les cases à 10 cases ou moins du bord |
| Relief gardé | 24 h sur le disque | garder, c'est sûr |
| `original_elevations`, `water_body_types` | ignorées | pas utiles pour la récolte |

**Stock nécessaire pour une nuit en boucle fermée** : un morceau rend au plus `nombre d'arbres coupés ÷ délai`. Avec les T1 (10 min), une tournée de 10 min ou plus retrouve autant d'arbres qu'au départ, mais ailleurs dans le morceau : relire la liste à chaque tour, ne jamais suivre un parcours enregistré. Avec l'épicéa ou le bouleau, il faut un stock complet devant soi et avancer.

## 4. Données à lire, et ce que l'écran doit confirmer

| Table | Colonnes | Sert à |
|---|---|---|
| `terrain_chunk_state` | `elevations`, `water_levels`, `biomes`, `biome_density` | relief, eau, biome |
| `location_state` | `x`, `z`, `chunk_index`, `dimension` | place des ressources |
| `resource_state` | `resource_id`, `direction_index` | espèce, empreinte |
| `resource_desc` | `scheduled_respawn_time`, `not_respawning`, `footprint`, `flattenable`, `spawn_priority` | repousse, cases prises |
| `resource_growth_timer` | `entity_id`, `scheduled_at` | arbres plantés |
| `world_region_state` | `region_min_chunk_x/z`, largeur, hauteur | bornes |
| `parameters_desc` | `daytime`, `nighttime`, `auto_respawn_attempts`, `region_crossover_distance_large_tiles` | valeurs en ligne, au lieu de les écrire en dur |

À l'écran : rien d'indispensable. Le panneau de la cible confirme l'espèce. Les cases N et E du HUD restent le contrôle de la position.

## 5. À vérifier, questions, failles

À vérifier :
1. Repousse ailleurs dans le morceau : abattre un hêtre jeune, rester 10 min, chercher la nouvelle entité du même type dans le morceau. Essai simple, sur le serveur seulement.
2. `parameters_desc` en ligne : 20 essais, 5 700 s et 1 200 s, 10 cases de bord (valeurs du dépôt ; le bot ne garde pas encore cette table).
3. Vitesse réelle de retour des bouleaux et des épicéas : suivre le compte d'un morceau coupé pendant plusieurs jours.
4. Définition R18 en ligne identique à celle du dépôt. Les espèces vues par biome y correspondent.
5. Bouleaux encore présents aux places du tableau 2.4.

Questions pour Julien :
1. Première nuit en boucle : T1 (repousse en 10 min, recommandé) ou épicéas (stock plus gros, pas de repousse) plutôt que bouleaux ?
2. Arbres **plantés** par des joueurs : les interdire au bot (recommandé : oui) ?

Faille possible : aucune trouvée.

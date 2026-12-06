# Client BitCraft : suite (boucle, coordonnées, intérieurs, local, pour le bot)

Suite de `client-architecture.md` (résumé, questions 1 à 4). `S/` = `Assets/_Project/Scripts/`. Chemins relatifs au dépôt `references/BitCraftPublic-complet/`.

## 5. Boucle du jeu : table SpacetimeDB vers entité affichée

1. Le SDK (`SpacetimeDBNetworkManager`, composant du SDK dans la scène Main, appelle `FrameTick` à chaque image) applique les messages WebSocket au **cache local** des tables, puis déclenche les rappels `OnInsert` / `OnUpdate` / `OnBeforeDelete` / `OnDelete`. Tout se passe sur le fil principal Unity.
2. À la connexion région (`GameInitializer.InitServerListeners`), des classes `XxxState.RegisterHandlers()` se branchent : `ResourceState`, `PavedTileState`, `PillarShapingState`, `FootprintTileState`, `FloatingPlatforms`, `LocationState`, `LootChestState`, `MobileEntityState`, `ClaimTileState`, `KnowledgeLoreState`, `ProjectSiteState`, `PathfindingDesc`, `TerrainChunkState`. Elles tiennent des **index locaux** : `LocationState.LargeTileToEntities` (grande case → liste d'entités fixes) et `MobileEntityState.LargeTileToEntities` (grande case → entités mobiles avec position flottante).
3. `VisibleEntityManager.EarlyInit` (S/GameSystems/StateRendering/VisibleEntityManager.cs, 2139 lignes) se branche sur `location_state`, `mobile_entity_state`, `building_state`, `player_state`, `inventory_state`, `resource_state`, `deployable_state_v2`, `npc_state`, `health_state`, `enemy_move_event`, `resource_depleted_event`.
4. Une insertion de `location_state` ou `mobile_entity_state` appelle `OnEntityInserted(id, coordonnée)`. Si la grande case est à moins de `EntityRadius` du joueur (30 par défaut, réglable 16 à 36), `OnEntityInsertedInternal` regarde de quel type est l'identifiant (cherche dans `EnemyState`, `NpcState`, `PlayerState` avec `signed_in`, `DeployableStateV2`, puis `ResourceState`, `BuildingState`, `LootChestState`, `PlaceableState`, `DroppedInventoryState`, `ProjectSiteState`...) et instancie le modèle (`SpawnResource`, `SpawnBuilding`, `SpawnPlayer`...). Chaque grande case a une fiche `LargeTileEntities` (listes par type).
5. Les ressources sont mises en file (`_resourceSpawnQueue`, coroutine `ProcessResourceSpawnQueue`) pour ne pas bloquer. Le client mémorise « découvrable » pour le sonar de découverte (`Discovery`).
6. Quand le joueur change de grande case : `OnPlayerMoved` calcule la différence (cases qui apparaissent et disparaissent, tableaux précalculés pour les voisins) et crée/détruit les objets.
7. Mise à jour : `OnEntityUpdated` ne recrée pas les joueurs ni les ennemis (animations), il change leur case ; pour les bâtiments il détruit et recrée.
8. Suppression : `OnBeforeDelete` (les données sont encore dans le cache) puis `OnDelete`.
9. Les réducteurs (actions) ne sont pas rendus directement : le client écoute aussi les **événements** (`player_move_event`, `extract_event`, `attack_event`, `player_teleport_event`...) pour jouer les animations.
10. Piège connu (commentaire du code) : les lignes d'un même joueur arrivent par **abonnements séparés**, donc dans un ordre non garanti (ex. `player_state` avant `inventory_state` : le client met l'apparition en attente, `PendingPlayerSpawnIds`). Le bot doit supposer la même chose pour les jointures.

Autres systèmes de S/GameSystems/ de cette partie : `GameState/GameState.cs` (deux fonctions : case d'une entité fixe ou mobile), `HexTerrain/` (maillage et colliders du terrain à partir de `terrain_chunk_state`, 3000 lignes, survolé), `AssetManagement/` (Addressables chargés depuis `addressableLoadUrl` = CDN DigitalOcean, `GameAssetManager.LoadAllAssets`), `Discovery/` (connaissances acquises en s'approchant), `ProjectSiteProjects/` (3 petites classes de chantiers), `StaticEntities/` (données de placement d'objets décoratifs du terrain, éditeur).

## 6. Coordonnées

### 6.1 Unités (S/Lib/Game/Hex/*.cs, S/Lib/ProtobufExtensions/TerrainChunk.cs)

| Notion | Valeur (code) |
|---|---|
| Grande case (« terrain », « large ») | hexagone de rayon extérieur 10 (`HexMetrics.TerrainOuterRadius`), intérieur 8,66 |
| Petite case (« small ») | hexagone de rayon extérieur 10/3 = 3,333, intérieur 2,887 ; **9 petites cases par grande case** (une grande = 3×3 en largeur) |
| Chunk | 32×32 grandes cases = 96×96 petites ; largeur 554,3 m, hauteur 480 m (`ChunkWidth`, `ChunkHeight`) |
| Région | `region_width_chunks` × `region_height_chunks` chunks (`world_region_state`, ligne unique) ; `region_count_sqrt` régions par côté ; index région = `Z*sqrt + X + 1` (0 = module global) |
| Dimension | entier ; 1 = surface (`Dimensions.OVERWORLD`) ; les autres sont des intérieurs |
| Index de chunk | `(dim-1)*1 000 000 + chunkZ*1000 + chunkX + 1` |
| Hauteur | entier par grande case dans `terrain_chunk_state.elevations` (1 unité Unity par cran, `ElevationStep = 1`), plus `water_levels` ; surface de marche = max(sol, eau) si eau assez profonde pour nager |

### 6.2 Formats serveur

- `location_state.x`, `.z` (entiers) = **coordonnées « offset » de la petite case** (`LocationState.Coordinates` = `HexCoordinates.FromOffsetCoordinates(X, Z, dim)`). Le champ `chunk_index` est fourni.
- `mobile_entity_state.location_x/z` et `destination_x/z` = les mêmes coordonnées « offset » **multipliées par 1000** (`FloatHexTile.FLOAT_COORD_PRECISION_MUL = 1000`), plus `timestamp`, `is_walking`, `dimension`, `chunk_index`.
- Coordonnées « offset » : `ox`, `oz`. Conversion vers l'axial interne : `ax = ox - oz/2`, `az = oz` (division entière pour une case entière).
- **Piège de demi-case** : pour une position flottante, la valeur serveur d'une case dont le centre est en axial `(ax, az)` est `x/1000 = ax + az/2`, `z/1000 = az`. Les lignes impaires (`az` impair) sont donc décalées de +0,5 : une entité au centre d'une case de ligne impaire a `location_x/1000` en `.5`.

### 6.3 Serveur vers monde Unity (avant décalage d'origine flottante)

Avec `xf = location_x/1000`, `zf = location_z/1000` :
- `X_unity = 2 * 2,8868 * xf` = **5,7735 × xf**
- `Z_unity = 1,5 * 3,3333 * zf` = **5,0 × zf**
- `Y_unity` = hauteur du terrain interpolée (`HexTerrainUtil.GetElevation`), pas dans les tables de position.
- Pour les grandes cases : `X = 17,32 × ox_L`, `Z = 15 × oz_L`.
- Le client ajoute un **décalage d'origine flottante** (`FloatingOriginManager.Offset`, activé en production) pour garder des nombres petits : à chaque fois que le joueur s'éloigne de plus de `ParametersDesc.FloatingOriginDistanceThreshold` grandes cases de l'origine, tout le monde est décalé. Les positions Unity brutes ne sont donc pas stables d'une session à l'autre ; seuls les offsets serveur le sont.

### 6.4 Monde vers case, et case vers grande case

- Position vers hexagone : arrondi cubique standard (`HexCoordinates.FromPosition`) : `x = X/(2*inner) - Z/(3*outer)`, `y = -x - Z/(3*outer)`, arrondi de x, y, z, la plus grande erreur est recalculée.
- Petite case vers grande : `ParentLargeTile` : pour chaque coordonnée axiale `v`, `(v + signe(v)) / 3` (division entière) soit « arrondi au plus proche multiple de 3 ». `IsCenter` : `ax%3==0 && az%3==0` ; `IsCorner` : `ax%3 == az%3 != 0` (cases partagées par trois grandes).
- Chunk : `ChunkCoordinates.FromLargeHexTile` : `chunkX = offsetX_grande / 32`, `chunkZ = offsetZ_grande / 32`.

### 6.5 HUD N / E (formule exacte)

- Mini-carte : `S/UI/Main/Views/Minimap/MinimapArea.cs` : `n = coordinates.Z / 3`, `e = coordinates.X / 3` ; `coordinates` = `Player.Local.SmallHexTileCoordinates.ToOffsetCoordinates()` ; affiché `N {n}, E {e}` (`Buttons.cs`).
- Autres affichages : étiquette des repères (`Trackers/Menu.cs`) = offset de la petite case `/ 3` (affiche `{Z}N {X}E`) ; tables d'empire idem ; **menu contextuel d'une case** (`PlayerActionController.cs`) = offset de la **grande** case, sans division (`( N {Z}, E {X} )`) ; lien de coordonnées copié (`Hyperlinks.CopyCoordHyperlink`) = offset de la grande case, format `z,x`.
- Donc HUD = `(petite case arrondie, en offset) / 3`, division entière (troncature, donc plancher en positif). Ce n'est **pas** exactement la grande case (qui utilise `(v+1)/3` en axial) : écart possible de 1.
- Recette bot : `xf, zf` = serveur/1000 ; `ax = xf - zf/2`, `az = zf`, `ay = -ax - az` ; arrondi cubique vers `(ix, iz)` ; `Oz = iz`, `Ox = ix + iz/2` (division entière) ; `N = Oz / 3`, `E = Ox / 3` (division entière). L'approximation du bot (`E ≈ x/3`) est la bonne à ±1 : l'erreur vient (a) du plancher au lieu de l'arrondi, (b) du demi-décalage des lignes impaires (6.2), (c) de l'arrondi vers la case. À valider sur quelques positions réelles : calculé depuis le code, non testé.

### 6.6 Monde vers écran

- Caméra en perspective (`CameraController`, S/GameSystems/Camera/Primary), champ de vision vertical 60°, plans proche 0,3 / lointain 12000, distance de zoom 3,5 à 60 (monde), décalage vertical 1 de la cible (+3 pour le regard), orbite libre (angle vertical 0 à 89 par défaut ; borné par l'intérieur). La carte plein écran est une autre caméra (taille 100 à 2500). Pas de projection simple monde vers écran sans connaître l'angle courant : le client utilise `ScreenPointToRay` + plan à la hauteur du joueur (`HoldToMoveController`) et un lancer de rayon contre le terrain (`MainSceneController.Raycast`). Pour le bot (captures d'écran), seule une calibration sur l'image est fiable : À vérifier.

## 7. Intérieurs, téléportations, régions

- Dimension : champ `dimension` de `location_state`/`mobile_entity_state`. 1 = monde ; autres = intérieurs (donjons/ruines, maisons de joueur). Table `dimension_description_state` (dimension_id, `interior_instance_id`, position et taille en **grandes cases**, `collapse_timestamp`, type), `dimension_network_state`. Les intérieurs occupent leur propre espace d'index de chunk (la dimension entre dans la formule).
- Entrée/sortie : le serveur change `dimension` du joueur et émet `player_teleport_event` (le client compare la dimension de `mobile_entity_state` à celle courante) ; pour une sortie forcée `server_teleport_event` avec raison (`RuinCollapse`, `InteriorDeconstructed`, `PlayerHousing*`, `PlayerDied`, `TeleportItem`). Le client : bloque les déplacements (`BlockMovement`), efface le chemin, fait `Dimensions.OnBeforeTeleport` (requête unique pour la description de la dimension cible), `StartDimensionChange`, écran « Loading resources », attend la fin des abonnements, régénère le terrain (`RefreshHexTerrain`), `OnDimensionChanged`.
- Abonnements en intérieur : un seul chunk (celui du joueur), plus les 2 requêtes de dimension (section 4.6). Les ruines qui s'effondrent ont `collapse_timestamp`.
- Autres téléportations : événements `player_teleport_home_start_event`, `player_teleport_waystone_start_event`, objets de téléportation (`teleport_item_desc`, énergie `teleportation_energy_state`). Détail du serveur : agent serveur.
- Changement de région : `player_region_transfer_event` (ligne pour mon `entity_id`, `new_region_index`) : le client vide ses entités, **ferme seulement la connexion région**, garde la connexion globale, lit `region_connection_info(new_region_index)` (hôte + module) et relance `InitGame` (nouvelle connexion, nouveaux abonnements, `player_queue_join`, `sign_in`). Annulation possible pendant l'attente : réducteur `player_cancel_region_transfer`. Les régions voisines sont des modules différents ; la limite de région vient de `world_region_state` (`region_min_chunk_x/z`, largeur, hauteur).
- Admin : `admin_broadcast` (avec `sign_out`) déconnecte le client (région) et affiche un message.

## 8. Ce que le client fait en local

- **Marche du joueur local** (S/Entities/MobileEntityBehavior.cs, Player.cs, GameSystems/UserInput/) : le client calcule lui-même le chemin (`WorldPathFinder`, A* sur la grille locale avec les données de terrain), puis l'anime localement (`MoveNextNode` : durée = distance / vitesse, vitesse selon le terrain et les stats). Pour **chaque segment** il envoie le réducteur `player_move` (`PlayerMoveRequest` : `origin`, `destination` en offset flottant ×1000, `duration`, `move_type`, `is_rp_walk`, `timestamp` = heure serveur estimée). Il n'y a pas de limitation d'envoi (`SEND_MOVE_THROTTLING_DISTANCE = 0`, car les segments perdus causent des erreurs d'état). Pas de correction par le serveur dans le code client lu (la position locale suit le chemin) ; au repos, la position fait foi = ligne `mobile_entity_state` du joueur. Aucune écriture locale dans la table (`UpdateLocalMobileEntityEntry` est vide).
- **Autres entités** : `InterpolateMove` : à chaque mise à jour de `mobile_entity_state` (ou événement `player_move_event`, `enemy_move_event`, `deployable_move_event`) le client anime de l'ancienne vers la nouvelle position pendant `duration` (ou distance/vitesse déduite). Les joueurs lointains sont donc vus avec un léger retard.
- **Heure** : `ServerTime.SyncTime` : 20 appels HTTP `GET {hôte}/v1/database/{module}/unstable/timestamp`, médiane de l'écart d'horloge ; resynchronisation au plus toutes les 60 s ; `ServerTime.CurrentTime` (ms) sert à `timestamp` des requêtes.
- **File d'actions** : `RequestManager` (S/GameSystems/UserInput/ActionQueue) met les appels de réducteurs en file par « couche » (base, haut du corps) ; en cas de reconnexion, il mémorise l'action en cours et la reprend (extraction, artisanat) mais ne rejoue pas les actions inconnues.
- Validation côté client avant d'envoyer (`PlayerActionClientValidation`) : à lire par l'agent entrées/actions.
- Prédiction d'état hors déplacement : non trouvée (pas de tables modifiées localement ; le client attend le serveur pour les inventaires, XP, etc.).

## Pour le bot

### Ce qui confirme
- `mobile_entity_state` = offset des petites cases ×1000 ; `E ≈ x/3`, `N ≈ z/3` : confirmé, avec la formule exacte du HUD en 6.5 (écart de ±1 expliqué).
- « Se connecter avant le jeu » : **confirmé et expliqué** (section 3). Le serveur garde `active_connection_state` = la connexion la plus récente de l'identité. Si le bot se connecte **après** le jeu, le jeu devient « périmé » : son prochain appel de réducteur reçoit `Stale connection` et le jeu affiche « Logged in elsewhere ». Si le bot se connecte **avant**, c'est lui le périmé, sans conséquence pour la lecture seule.
- « Pas de reconnexion automatique » : confirmé. Une reconnexion du bot le ferait redevenir la connexion active et éjecterait le jeu. (Le client officiel, lui, se reconnecte seul toutes les 1 à 5 s, et cela rend le jeu actif à nouveau.)
- Abonnement par `chunk_index` : c'est exactement la méthode du client (section 4.5).
- `terrain_chunk_state` par `chunk_index` : le client fait pareil.

### Ce qui explique ou contredit
- **Danger inattendu** : la déconnexion de la connexion *active* déclenche `sign_out` du joueur (`identity_disconnected` dans `packages/game/src/lib.rs`). Si le bot était la plus récente, fermer le bot déconnecterait le personnage du jeu. Une raison de plus de lancer le bot avant le jeu. À vérifier sur le terrain (non testé).
- Le client officiel envoie la **grappe complète par chunk** (~59 requêtes à jointure par chunk, section 4.5). Un commentaire du dépôt (`BotClient/Source/Bots/BotSubscriptions.cs`) explique pourquoi : les requêtes identiques d'un chunk sont **dédupliquées** côté SpacetimeDB, donc une requête par chunk, même chaîne pour tous les joueurs, coûte moins qu'une requête par plage de coordonnées. Utiliser les mêmes chaînes exactes que le client (format de `SubscriptionQueries.GetRegionSubscriptionForChunk`) est le plus sûr vis-à-vis de la limite des 20 millions de lignes : le client officiel les emploie sans souci. La règle des 20 millions elle-même n'est pas dans le dépôt : À vérifier.
- Le dossier `BotClient/` du dépôt (client sans fenêtre de Clockwork Labs) est un bon exemple de lecture seule ; à confier à l'agent qui couvre les services.
- Rayon : le bot à 40 petites cases couvre moins d'un chunk (96 cases). Le client reste en 3×3 chunks (288×288) ; au bord d'un chunk, le bot doit s'abonner aux chunks voisins.

### Tables et champs peu ou pas utilisés par le bot (si le bot ne les lit pas déjà)
- `mobile_entity_state.destination_x/z`, `timestamp`, `is_walking` : où va une entité et depuis quand (permet d'extrapoler comme le client).
- `player_move_event` (tous les joueurs, requête sans filtre) : contient `origin`, `destination`, `duration`. Volume possiblement lourd : À vérifier avant de s'y abonner.
- `player_action_state` (par `chunk_index`) : ce que font les autres joueurs. Pour le joueur local : `extract_outcome_state`, `extract_start_event`, `extract_event`, `resource_depleted_event`.
- `terrain_chunk_state` : `elevations`, `water_levels`, `biomes`, `zoning_types`, `biome_density` (1024 valeurs par chunk) : tout le relief et l'eau, exploitable pour la marche et la navigation.
- `distant_visible_entity` (région entière) : entités visibles de loin (grandes structures), avec leur `chunk_index`.
- `signed_in_player_state`, `player_state.signed_in` : qui est connecté ; `user_state.can_sign_in`, `player_queue_state` : état de la file.
- `world_region_state`, `dimension_description_state`, `region_connection_info`, `user_region_state` (global) : région, dimension, et hôte/module de chaque région.
- `parameters_desc` : vitesse par défaut, portée de découverte, seuil d'origine flottante, etc. (table statique).
- `health_state`, `stamina_state`, `character_stats_state` (vitesse de déplacement), `inventory_state`/`toolbar_state` (ceinture d'outils), `knowledge_*_state`.
- `exploration_chunks_state_v2` : chunks explorés par le joueur.

## Statut des dossiers confiés

| Dossier | Statut |
|---|---|
| `GameSystems/Initialization/` | lu en entier (GameInitializer, SubscriptionQueries, SubscriptionTask, ApiServerManager) ; DisconnectReporter, SteamManager, DisableECSOnStart survolés |
| `GameSystems/GameState/` | lu en entier (16 lignes) |
| `GameSystems/HexTerrain/` | survolé (rôle seulement) |
| `GameSystems/AssetManagement/` | survolé |
| `GameSystems/Discovery/` | survolé |
| `GameSystems/ProjectSiteProjects/`, `StaticEntities/` | survolés |
| `Lib/Game/` (Hex, Dimensions) | lu (HexMetrics, SmallHexTile, FloatHexTile, HexCoordinates, ChunkCoordinates, RegionCoordinates, Dimensions) ; autres fichiers survolés |
| `Lib/Generic/` (ServerTime), `Lib/SpacetimeService.cs` | lu en entier ; le reste de `Lib/Generic`, `Lib/Multiplatform` survolé ; `Lib/ProtobufExtensions/` : MobileEntityState, LocationState, TerrainChunk, WorldRegionState, DimensionDescription lus ; reste (≈150 fichiers de petits utilitaires par table) ignoré (sans lien avec la connexion) |
| `Entities/` | survolé (MobileEntityBehavior lu, Player.cs lu en partie) |
| `Config/` | Config.cs et la partie serveur de UserPrefs lus ; réglages de touches ignorés (agent 2) |
| `Editor/` | survolé (Cheats : réservé à l'éditeur, exécute `docker exec ... cheats` dans un conteneur local ; `ServerSetupWindow` publie des modules sur un serveur local) |
| `Discord/` | survolé (présence riche Discord seulement) |
| `Utils/` | survolé ; `NetworkMessageRecorder` lu (éditeur seulement : enregistre les octets bruts du WebSocket pour les rejouer) ; `CheatCommands.cs` : actif seulement hors production |
| `Scenes/`, `WorldController` | survolé (une seule scène dans le build ; WorldController = outil éditeur) |
| `Cinematics/` | survolé (introduction « WakeUp ») |
| `Json/` | lu (4 petites classes ; `ReducerCallRequest` = ancien format JSON, plus utilisé par la connexion) |
| `Assets/SpacetimeDB/`, `StreamingAssets/`, `Resources/`, `Packages/` | lus (config des serveurs, `BillingMode.json`, manifeste : SDK v2.13.0) ; SDK lui-même absent du dépôt |
| `autogen/`, `autogen-global/` | non relus (consigne) ; utilisation vue dans `SpacetimeService.cs` (`RemoteTables`, `Reducers`) |

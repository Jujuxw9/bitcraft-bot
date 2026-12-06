# Services (suite) : WorldMapClient, MobMonitorClient, BotClient (agent 6, 06/12)

Début : [services.md](services.md). Même source (`references/BitCraftPublic-complet/`, commit `2b54b02`). Lecture seule, rien lancé.

## 5. WorldMapClient (`WorldMapClient/`, 140 fichiers dont 47 images)

**Trois projets** : `WorldMapClientCommon` (bibliothèque : coordonnées hexagonales, lecture des tables, dessin SkiaSharp, étiquettes), `EnvironmentMapperClient` (programme : carte du **terrain** et des **ressources**), `EmpireMapperClient` (programme : carte des **empires** et des colonies). Documentation des réglages : `WorldMapClientCommon/Documentation.md`.

**Fonctionnement** (commun) : se connecte au module global avec un jeton de service (champ `AuthToken` de la config), lit `region_connection_info` et `world_region_state`, se connecte à **chaque région**, s'abonne, puis redessine une image **PNG de 4096 × 4096 px** à intervalle fixe, l'enregistre en local et/ou l'envoie dans un stockage S3 (réglages `AWSSettings`, valeurs « TODO » dans le dépôt). Les cartes d'empire donnent aussi un fichier de données `EmpireMap_v1.gwm` (message d'erreur du jeu dans `DEVELOP.md`).

| Programme | Mappers | Abonnements (tous `SELECT *` sauf mention) | Fréquence |
|---|---|---|---|
| EnvironmentMapper | Terrain, Ressources | global : `region_connection_info`, `world_region_state` ; région : `exploration_chunks_state`, `terrain_chunk_state`, `dimension_description_state`, `resource_desc`, `world_region_name_state`, `world_region_state`, `globals`, `dimension_network_state` ; icônes de forêt (désactivées par défaut) : `resource_state` + **une requête par morceau** `SELECT location_state.* FROM location_state JOIN resource_state … WHERE location_state.chunk_index = N`, par paquets de 32, 100 ms entre paquets | Terrain et ressources : **3 600 s** |
| EmpireMapper | Empire, Colonies | global : `empire_state`, `empire_emblem_state`, `empire_settlement_state`, `empire_chunk_state` ; région : `exploration_chunks_state`, `terrain_chunk_state`, `building_state`, `building_nickname_state`, `claim_state`, `claim_local_state`, `empire_color_desc`… | Empire : **5 s** ; colonies : 10 s |

**Dessin du terrain** (`TerrainMapper.cs`, `ColorUtilities.cs`, `appsettings.json`) :
- Un point = une grande case (1 morceau = 32 × 32 grandes cases). Taille du monde en morceaux = racine carrée de `ExplorationChunksState.TotalChunks` (définition non relue) ; chaque morceau est découpé en « méga-hexagones » (10 par côté pour le terrain, 5 pour les ressources).
- Couleur de base = `BiomeColors[numéro du biome]` si la case est du **sol**, sinon `WaterColor` `#2F374D`. Seul le type de surface « sol » compte comme terre ; lac, rivière, océan, biome océan et marais prennent la couleur de l'eau (`GetLandTypeFromSurfaceType`).
- **Mélange** des couleurs voisines dans un rayon de 4 méga-hexagones (pondéré par la distance).
- **Relief** : élévation moins niveau de l'eau, bornée à −300 … +300. Sous l'eau : assombrissement `1 − (1 + n)^1,25`. Sur terre : éclaircissement `1 − (1 − n)^0,25`, plafonné à 0,55.
- Contour des terres `#1B2424`, épaisseur 3. Icônes d'arbres par biome si la part d'arbres dépasse 20 % (5 % pour le Désert et la Plage déserte).

**Couleurs des biomes** (`TerrainMapperSettings.BiomeColors`, ordre de l'énumération `Biome` du serveur, **19 valeurs** ; l'ancienne version `appsettings_v1.json` n'en avait que 13) :

| N° | Biome | Couleur | N° | Biome | Couleur |
|---|---|---|---|---|---|
| 0 | Dev | `#9C8D54` | 10 | Ocean | `#2F374D` |
| 1 | CalmForest | `#3D462F` | 11 | SafeMeadows | `#626A4F` |
| 2 | PineWoods | `#343A28` | 12 | Cave | `#9C8D54` |
| 3 | SnowyPeaks | `#8B8B89` | 13 | Jungle | `#37482F` |
| 4 | BreezyPlains | `#5D5D42` | 14 | Sapwoods | `#423B4A` |
| 5 | AutumnForest | `#413A2B` | 15 | DesertedBeach | `#937834` |
| 6 | Tundra | `#4D3D41` | 16 | TropicalCanopy | `#2D4C1B` |
| 7 | Desert | `#6F654B` | 17 | VolcanicCrag | `#402323` |
| 8 | Swamp | `#354540` | 18 | UnchartedOcean | `#47457B` |
| 9 | Canyon | `#383645` | | | |

Eau : `#2F374D` (identique à Ocean). Ancienne eau (v1) : `#293435`. Types de surface (`SurfaceType`) : 0 Ground, 1 Lake, 2 River, 3 Ocean, 4 OceanBiome, 5 Swamp.

**Empires** : couleurs de l'emblème (`Color1Id`, `Color2Id` de `empire_emblem_state` → `empire_color_desc`) ; surface remplie à `LabelFillAlpha` 0,5, contour à 0,5 ; zones de plus de 17 grandes cases ; regroupement à 65 cases ; étiquettes courbes par diagramme de Voronoï (taille 14 à 64) ; colonies affichées au-delà de 30 cases de territoire (les capitales toujours).

## 6. MobMonitorClient (`MobMonitorClient/`, 72 fichiers ; lus : abonnements, arguments, états Awareness, appels de reducers ; survolés : déplacement, troupeaux, combat ; maths non lues)

- **Cerveau des ennemis** : un programme par région (et un mode `-interior` pour les donjons), lancé avec l'adresse du serveur, le module global et le numéro de région. Les ennemis ne sont **pas** animés par un agent du serveur.
- Il tourne avec une identité de rôle **admin** (les reducers `enemy_move`, `enemy_spawn`, `enemy_despawn_from_mob_monitor` exigent `Role::Admin`).
- Abonnements : `globals`, `world_region_state`, joueurs connectés (`user_state JOIN signed_in_player_state`), données statiques (`enemy_desc`, `enemy_ai_params_desc`, `parameters_desc`, `targeting_matrix_desc`, `pathfinding_desc`, `building_desc`, `buff_desc`, `combat_action_desc`, intérieurs, `attack_timer`), événements `player_move_event` et `enemy_despawn_event`, puis **pour chaque morceau de la région** : `mobile_entity_state`, `location_state`, `terrain_chunk_state` (avec `WHERE chunk_index = N`) et des jointures (`enemy_mob_monitor_state`, `signed_in_player_state`, `health_state`, `active_buff_state`, `character_stats_state`, `combat_immunity_state`, `building_state`, `herd_state`, `light_source_state`, `footprint_tile_state`, `threat_state`…), une rangée de morceaux à la fois.
- Machine à états de chaque ennemi : **Idle** (rôde), **Awareness** (conscient d'un envahisseur : se rapproche ou s'éloigne selon qu'il est proie ou menace), **Evasion**, **Combat** (cible, attaque), **AvoidingLight** (évite les sources de lumière). Portées d'agro, de détection et de désagro données par `enemy_desc` (**jour et nuit séparés** : `daytime_*` et `nighttime_*`), `evade_range`, `min/max_speed`, `deaggro_health_threshold`.
- Reducers appelés : `enemy_spawn(_batch)`, `enemy_move(_batch)`, `enemy_despawn_from_mob_monitor(_batch)`, `enemy_spawn_loot`, `enemy_clear_aggro`, `target_update`, `attack_start`.
- Pour un lecteur : les mouvements d'ennemis arrivent par l'événement public `enemy_move_event` et par `mobile_entity_state` ; la table `enemy_mob_monitor_state` (publique) donne type, troupeau, position du troupeau.

## 7. BotClient (`BotClient/`, 77 fichiers)

Programme de **test de charge interne** de Clockwork Labs (plusieurs « robots » : Wanderer, Gatherer, Crafter, WildernessBuilder, CirclePaver, WaystoneTeleporter). Il se connecte comme un vrai joueur, puis joue au hasard. **Rien n'est à réutiliser contre les serveurs officiels** ; le bot de Julien n'envoie jamais de reducer. On en retient seulement le protocole.

**Connexion** (`SignInManager.cs`, `ApiServerManager.cs`) :
1. (si l'ApiServer est utilisé) `authenticate` puis `authenticate-steam`, puis `get-connection-info` (voir [services.md](services.md)).
2. Connexion WebSocket au **global** avec le jeton, nom du module ; la réponse rend un jeton (le même).
3. Requête **ponctuelle** (`RemoteQuery`, une seule réponse, pas d'abonnement) : `user_region_state WHERE identity = …` puis `region_connection_info WHERE id = …`. Sans ligne `user_region_state` le compte n'existe pas : il crée le personnage avec le reducer `player_create`.
4. Connexion à la **région** avec le **même jeton**. Abonnement `SELECT * FROM user_state` pour retrouver son `entity_id`.
5. Si `user_state.can_sign_in` est faux : reducer `player_queue_join`, puis attente de la mise à jour de `user_state` (`can_sign_in` devient vrai).
6. Reducer `sign_in` (corps : `PlayerSignInRequest { owner_entity_id }`), puis abonnements de jeu.
- Le robot se donne le rôle GM sur un serveur local (réglage de développement) : sans effet sur un serveur de production.

**Abonnements d'un joueur** (`BotSubscriptions.cs`, 528 lignes) : c'est le modèle exact du jeu.
- *Statique* : une centaine de `SELECT * FROM …_desc` + des tables régionales (`claim_state`, `claim_local_state`, `claim_member_state`, `permission_state`, `bank_state`, `marketplace_state`, `waystone_state`, `dungeon_state`, `distant_visible_entity`, `rent_state`, `trade_session_state`…).
- *Joueur* : une requête par table avec `WHERE entity_id = <moi>` ou `owner_entity_id = <moi>` : `player_state`, `mobile_entity_state`, `exploration_chunks_state`, 20 tables `knowledge_*_state`, `satiation_state`, `stamina_state`, `health_state`, `experience_state`, `character_stats_state`, `inventory_state` (par propriétaire), `equipment_state`, `vault_state`, `toolbar_state`, `action_state`, `player_action_state`, `extract_outcome_state`, `teleportation_energy_state`, `traveler_task_state`, `alert_state`, `lost_items_state`, `buy_order_state`, `sell_order_state`, `deployable_collectible_state`, `player_housing_state`, `player_prefs_state`, `onboarding_state`, `global_search_state`, `player_username_state`, `player_region_transfer_event`, `player_set_name_outcome_event`.
- *Global* : `admin_broadcast`, `region_connection_info`, `region_population_info`, `world_region_name_state`, `player_vote_state`, tables d'empire (`empire_*`), `chat_message_state` et `direct_message_state` (les filtres serveur gardent les bons messages), `player_shard_state`, `empire_player_log_state`, `user_moderation_state`.
- *Autour du joueur*, **recalculé quand le morceau change** (on s'abonne au nouveau, puis on retire l'ancien) : entités sur 3 × 3 morceaux (`EntityChunkRadius = 1`), grandes empreintes (chantiers) sur 5 × 5, terrain sur 5 × 5, entités « visibles de loin » sur l'anneau entre le rayon 1 et 2. Une requête **par morceau** (`WHERE … chunk_index = N`), jointe à `location_state` ou `mobile_entity_state`, pour : bâtiments, noms, actions en cours, inventaires (coffres, sacs tombés), pièges de loot, portails, dalles, piliers, empreintes, **ressources** et leur santé, notes, lumières, colonies (`claim_tile_state`), PNJ, cibles (`target_state`), combat, attaques, véhicules, montures, ennemis, buffs, caractéristiques et équipement des **autres** joueurs, `player_action_state`, `player_state`, noms, menaces, `mobile_entity_state`.
- Événements par joueur : `player_region_transfer_event`, `player_set_name_outcome_event`, `player_notification_event` (dans les requêtes de morceau).
- Commentaire du code : on s'abonne par **morceau individuel** et non par plage, parce que SpacetimeDB regroupe les abonnements identiques ; les plages ne se regroupent pas.

**Actions** (`BotActions.cs`, 1 029 lignes) : suit le schéma « *start* puis *action* » : par exemple `extract_start`, attente de la durée de la recette (`CalculateExtractDuration`), puis `extract` ; idem `craft_*`, `project_site_*`, `paving_*`, `eat`. Les retours des reducers arrivent par les rappels `OnExtractStart` / `OnExtract` ; une erreur sur le *start* annule l'attente. Déplacement : `player_move` par segments (`BotMovement.cs`, `WorldPathFinder`, 2 510 lignes, semble reprendre le code de recherche de chemin du jeu : à vérifier). Quelques commandes de **triche** (`cheat_*`) ne fonctionnent que sur un serveur de développement. `ServerTime.cs` : synchronisation de l'heure avec le serveur.

**Config** (`appsettings.json`) : nombre de robots par type, durées de connexion (60 à 300 s), délai de reconnexion 10 s, listes d'identifiants de ressources, de recettes, de collections. Adresses : `http://localhost:8080`, module `bitcraft-global` (local).

## Pour le bot (WorldMapClient, MobMonitorClient, BotClient)

**Confirme** :
- Le schéma d'abonnements du bot (une requête par morceau, jointure `location_state`/`resource_state`, filtre sur `chunk_index`) est celui du jeu et des services officiels.
- Les tables que le bot lit existent et sont publiques ; la lecture de `terrain_chunk_state` par morceau (bot : 4 à 9 morceaux, `skip` 24 h) est plus prudente que celle des cartes (toute la région).
- La connexion à la région se fait avec **le même jeton** que le global (le bot le fait déjà).

**Explique** :
- Les cartes officielles lisent **toute** la table `terrain_chunk_state` de chaque région avec un jeton de service (probablement une identité « développeur », qui passe sans l'authentification des joueurs : à vérifier). Le bot, lui, doit rester sous la limite de coût de requête de l'hébergeur : ne pas copier cette méthode.
- Les ennemis sont pilotés par un service (admin) : leur position réelle arrive par `enemy_move_event` / `mobile_entity_state` ; aucun « agent » du serveur n'y touche.

**Contredit** : rien.

**Propositions** :
1. **Couleurs de la carte du bot** : adopter la table des 19 biomes ci-dessus (identique à la carte officielle) + eau `#2F374D` + relief (assombrir sous l'eau, éclaircir sur terre) pour que la mini-carte ressemble à la carte du jeu. À valider avec Julien (choix visuel).
2. Pour la zone lointaine : s'abonner à `distant_visible_entity` du morceau (anneau de rayon 2, comme le jeu) plutôt qu'à de grandes zones de ressources.
3. `enemy_state` / `enemy_mob_monitor_state` / `enemy_move_event` sur la fenêtre 3 × 3 : prévenir quand un ennemi approche (portées `enemy_desc` jour/nuit).
4. Journal de connexion du bot : reprendre les champs du rapport de coupure du jeu (code de fermeture WebSocket, durée de connexion, état du réseau).
5. La séquence officielle (requête ponctuelle sur `user_region_state` et `region_connection_info`, puis région avec le même jeton) confirme que le bot n'a pas besoin de s'abonner au global en entier.

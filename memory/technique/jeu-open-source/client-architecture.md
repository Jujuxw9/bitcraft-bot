# Client BitCraft : architecture, connexion, abonnements, coordonnées (agent 1)

Source : `references/BitCraftPublic-complet/` (client Unity). Chemins relatifs au dépôt. Tout est tiré du code lu ; ce qui n'est pas vérifié est marqué « À vérifier ». Suite (questions 5 à 8 et « Pour le bot ») : `client-architecture-suite.md`.

Abréviation : `S/` = `Assets/_Project/Scripts/`.

## Résumé (10 lignes)

1. Une seule scène dans le build : `Assets/_Project/Scenes/Main.unity`. `GameInitializer` (S/GameSystems/Initialization) pilote tout.
2. Le client ouvre **deux connexions SpacetimeDB** : le module global (`SpacetimeService.global`) puis le module de la région (`SpacetimeService.conn`). Le bot ne parle qu'à ces mêmes modules.
3. Le joueur ne choisit pas sa région : c'est la table globale `user_region_state` (identité → `region_id`) puis `region_connection_info` (hôte + module) qui la donnent. Il choisit seulement le « monde » (Starfell / Legacy) = l'ApiServer.
4. Le jeton est un jeton d'identité SpacetimeDB (JWT, claim `hex_identity`), fabriqué par SpacetimeDB, stocké par l'ApiServer et renvoyé tel quel à chaque connexion. Aucune durée de vie trouvée dans le code.
5. Les abonnements du client : ~100 requêtes statiques `SELECT * FROM xxx_desc`, ~30 requêtes globales, ~110 requêtes « joueur » (filtrées sur son `entity_id`) et **une grappe de ~55 requêtes par chunk** pour une fenêtre de **5×5 chunks** (3×3 en version complète, couronne extérieure en version réduite). Un chunk = 32×32 grandes cases = 96×96 petites cases.
6. Le serveur applique « le plus récent gagne » : toute nouvelle connexion de la même identité rend les anciennes « Stale connection » pour les appels de réducteurs. Le jeu affiche alors « Logged in elsewhere ».
7. Coordonnées : `location_state.x/z` = coordonnées « offset » de la petite case (entiers). `mobile_entity_state.location_x/z` = la même chose **× 1000**. Le HUD affiche `N = offsetZ / 3`, `E = offsetX / 3` (division entière) de la petite case. Le bot avait raison.
8. Le client est **maître de sa propre marche** : il calcule le chemin, l'anime en local et envoie un `player_move` par segment. Les autres entités sont interpolées entre deux positions serveur.

---

## 1. Démarrage

- Scène unique : `ProjectSettings/EditorBuildSettings.asset` ne liste que `Main.unity`. D'autres scènes existent (`Diorama`, `Character Viewer`, `RishPlayground`, `FXBench`, `WorldController`) mais ce sont des outils de développement hors build.
- `WorldController` (S/../Scenes/WorldController) = outil éditeur de génération de monde (placement de ressources, bâtiments, pinceaux, export de cartes). Il a son propre `T_LoginManager` et `T_SpacetimeDBNetworkManager`. Aucun rapport avec le jeu joueur.
- Ordre (`GameInitializer.Awake` puis `Init` puis `InitGame` puis `AwaitInitialization`) :
  1. `Config.Load()` lit `Assets/StreamingAssets/Config/production.json` (ou `development.json` hors production).
  2. Écoute des événements de connexion (région et global), puis écran titre (UI : `UI/Main/Views/TitleScreen/`).
  3. Au clic sur « entrer » (`LoggedIn.cs`) : `GET status/can-sign-in` (production seulement), authentification Steam, `GET global-module/get-connection-info`, puis `InitGame(uri, name)`.
  4. `AwaitInitialization` : connexion globale, attente de `user_region_state`, connexion région, attente de l'abonnement `user_state`, synchro de l'heure, `player_queue_join`, attente `can_sign_in`, abonnements statiques, chargement des assets, abonnements monde (5×5 chunks), création du joueur local, terrain, `sign_in` sur les deux modules, attente de la confirmation, fin du chargement.
- Choix de région : pas de choix joueur. `AwaitRegionConnectionInfo` lit `user_region_state` par identité ; si la ligne n'existe pas, le client appelle le réducteur global `player_create` (nouveau joueur). Puis `region_connection_info.Find(region_id)` donne `Host` et `Module`.
- Choix de monde : `Config.Servers` (production.json) propose deux mondes : « Release » (affiché « Starfell », `https://api-release.bitcraftonline.com`) et « Early Access » (« Starfell – Legacy World », `https://api.bitcraftonline.com`). Sélecteur : `UI/Main/Views/TitleScreen/LoginScreen/ServerPicker.cs`. Le jeton est mémorisé par monde et par e-mail (clé de `PlayerPrefs` contenant l'URL de l'API et l'e-mail ; **le jeton est donc dans le registre Windows**, en clair — à vérifier si c'est là que le bot le lit).
- Les hôtes SpacetimeDB ne sont PAS écrits dans le dépôt côté client : ils viennent de l'ApiServer (`GlobalModuleUri`, `GlobalModuleName` dans sa config) et de `region_connection_info`. `bitcraft-release.spacetimedb.com` n'apparaît donc pas : À vérifier (la config réelle n'est pas publiée).
- Transfert de région en cours de jeu : voir section 7.

## 2. Authentification (ApiServer)

Code client : `S/GameSystems/Initialization/ApiServerManager.cs`. Code serveur : `ApiServer/Program.cs` et `ApiServer/Source/Services/`.

| Étape | Appel | Détail |
|---|---|---|
| Config | `GET {api}/config-get` | indique si l'e-mail et/ou Steam sont autorisés |
| Code par e-mail | `POST /authentication/request-access-code?email=` | code de 6 caractères (alphabet sans 0/O/1/I), envoyé par SendGrid, stocké en base par e-mail |
| Jeton (e-mail) | `POST /authentication/authenticate?email=&accessCode=` | compare au code stocké ; renvoie le jeton déjà associé au compte, sinon en crée un |
| Jeton (Steam) | `POST /authentication/authenticate-steam?email=&authTicket=` ou `authenticate-without-email?authTicket=` | ticket Steam |
| Autorisation d'entrer | `GET /status/can-sign-in?authToken=&platform=&buildNumber=` | production : refuse si « Your game is out of date » (version minimale `minimum_client_version`) |
| Module global | `GET /global-module/get-connection-info` | renvoie `uri` et `name` du module global |
| Heure | `GET {host}/v1/database/{module}/unstable/timestamp` | 20 requêtes, médiane de l'écart d'horloge (voir section 8) |
| Diagnostic | `POST /client-disconnect/report` | le client rapporte ses déconnexions |

- Fabrication du jeton : l'ApiServer appelle `POST {GlobalModuleUri}/v1/identity` sur SpacetimeDB, reçoit identité + jeton, les enregistre en base et renvoie le jeton. Vérification d'un jeton : `GET /v1/identity/{identity}/verify` (204 = valide).
- Durée de vie : **aucune expiration trouvée** dans l'ApiServer ; le jeton stocké est renvoyé tel quel (« token already stored »). Expiration côté SpacetimeDB : À vérifier (non lisible ici).
- Le jeton passe en clair dans l'URL de plusieurs appels (`authToken=`) : c'est le comportement du client, pas à reproduire dans un journal.
- Le jeton est ensuite donné au SDK : `DbConnection.Builder().WithToken(AuthToken)` (`S/Lib/SpacetimeService.cs`).

## 3. Connexion SpacetimeDB

Fichier : `S/Lib/SpacetimeService.cs`.

- SDK : `com.clockworklabs.spacetimedbsdk` **v2.13.0** (`Packages/manifest.json`), installé depuis GitHub (le code du SDK n'est pas dans le dépôt).
- Protocole : le client ne choisit rien (pas de « json » ni de « bsatn » dans le code client). Le SDK C# utilise le binaire BSATN par défaut ; sous-protocole exact : À vérifier. Le dossier `S/Json/` ne sert qu'aux appels HTTP, pas au WebSocket. `NetworkMessageRecorder` (éditeur seulement) enregistre les octets bruts du WebSocket.
- Deux connexions indépendantes avec le **même jeton** :
  - global : `SpacetimeService.GlobalConnect(host, module)` (module de `get-connection-info`) ;
  - région : `SpacetimeService.Connect(host, module)` (de `region_connection_info`).
- Options des deux connexions : `WithAutomaticReconnect(MinDelay 1 s, MaxDelay 5 s)` et `WithConfirmedReads(false)`.
- **Reconnexion automatique : OUI dans le client officiel** (contrairement au bot). Pendant la reconnexion, `GameInitializer` met `IsReconnecting`, interrompt les actions, attend que les abonnements soient rejoués, rappelle `player_queue_join` si besoin puis `sign_in` (idempotent côté serveur). Avertissement après 10 s, écran « Reconnecting » après 180 s.
- Déconnexion définitive ou erreur de connexion : fenêtre « Failed to connect » puis retour à l'écran titre (`DisconnectToTitleScreen`, qui vide les tables locales).
- « Logged in elsewhere » : `TransactionHandler.cs` (S/GameSystems/StateRendering/TransactionHandlers) surveille l'erreur de réducteur contenant `Stale connection` ; il coupe la connexion et affiche « Logged in elsewhere / Your account signed in from another location ». Côté serveur (`BitCraftServer/packages/game/src/game/game_state/mod.rs`, `ensure_signed_in`, et `lib.rs`) : table privée `active_connection_state` (entité → dernière `connection_id`). Elle est mise à jour à **chaque** connexion (`client_connected`), même sans `sign_in`. Un réducteur appelé depuis une connexion plus ancienne est refusé « Stale connection ». La déconnexion d'une connexion périmée est ignorée ; la déconnexion de la connexion active déclenche `sign_out`.
- Conséquence pour le bot : voir « Pour le bot » (suite).
- Heure du serveur : `ServerTime` (S/Lib/Generic/ServerTime.cs) ; voir section 8.

## 4. Abonnements (tout `SELECT` envoyé par le client)

Fichiers : `S/GameSystems/Initialization/SubscriptionQueries.cs` (fichier central), `SubscriptionTask.cs`, `GameInitializer.cs`. Autres cas isolés en fin de section.

### 4.1 Séquence et fenêtre

| Quand | Module | Contenu |
|---|---|---|
| Connexion globale (`InitGlobalServerListeners`) | global | `user_region_state` (où `identity` = la mienne), `region_connection_info` |
| Connexion région (`InitServerListeners`) | région | `user_state` (où `identity` = la mienne), `player_queue_state` |
| `SubscriptionQueries.Init` (une fois par connexion région) | région | ~95 tables `_desc` (données statiques) + « région entière » (4.2) + `chat_message_state` récents ; une requête par `Subscribe`, toutes attendues |
| idem, juste après | région | requêtes « joueur » (4.3), puis attente de la ligne `mobile_entity_state` du joueur |
| idem, ensuite | **global** | requêtes globales (4.4) |
| `SubscribeToWorld` (après chargement des assets) | région | grappes par chunk (4.5) autour du chunk du joueur |
| Changement de chunk du joueur (`OnPlayerLocationChanged` sur `mobile_entity_state`) | région | on recalcule la fenêtre : on **garde** les chunks communs, on ajoute les nouveaux, puis on retire les anciens **seulement après** que les nouveaux sont appliqués (`UnsubscribeThen`) |
| Changement de dimension (intérieur) | région | on ajoute 2 requêtes « dimension » (4.6) et on retire les précédentes |

- Les requêtes sont envoyées **une par abonnement** (un `Subscribe` avec une seule chaîne pour les statiques ; un tableau de ~59 chaînes par chunk pour le monde).
- Rayon : constantes `EntityChunkRadius = 1` (3×3 chunks = 9, version complète), `TerrainChunkRadius = 2` (5×5 = 25 chunks), `ExtendedEntityChunkRadius = 2`. Un chunk = 32×32 grandes cases = 96×96 petites cases (`TerrainChunkState.Width/Height = 32`, `S/Lib/ProtobufExtensions/TerrainChunk.cs`). Donc la fenêtre complète couvre 288×288 petites cases autour du joueur, et la fenêtre étendue 480×480.
- En **intérieur** (dimension ≠ 1) : une seule fenêtre = le chunk du joueur, version complète.
- `chunk_index` = `(dimension-1)*1 000 000 + chunkZ*1000 + chunkX + 1` (`TerrainChunkState.CalculateChunkIndex`). Le jeu surveille le chunk par la position de `mobile_entity_state` du joueur (champ `chunk_index` de la ligne).
- En cas d'erreur d'un abonnement monde : le client journalise « World subscription error », réinitialise et **retourne à l'écran titre** (« Do not publish a partially loaded world »).
- Rendu : indépendant des abonnements. Distance d'affichage par défaut 30 grandes cases (réglable 16 à 36, `UserPrefs.EntityRadius`), soit environ 1 chunk, donc largement dans la fenêtre 3×3.

### 4.2 « Région entière » (indépendantes du joueur, région)

`user_state` joint à `signed_in_player_state` ; `building_state` joint à `building_map_icon_desc` (bâtiments à icône de carte) ; `player_housing_customization_state` joint à `player_housing_state` ; `building_state` joint à `dungeon_state` ; et en `SELECT *` : `admin_broadcast`, `world_region_state`, `region_exploration_info`, `trade_session_state`, `claim_state`, `claim_local_state`, `claim_local_supply_security_threshold_state`, `claim_member_state`, `rent_state`, `claim_tech_state`, `dimension_network_state`, `permission_state`, `traveler_task_loop_timer`, `distant_visible_entity`, `claim_recruitment_state`, `player_vote_state`, `dungeon_state`, `interior_player_count_state`, `waystone_state`, `bank_state`, `regional_bank_state`, `marketplace_state`, `buy_order_state`, `sell_order_state`.

### 4.3 « Joueur » (région, filtrées sur son `entity_id` ou `player_entity_id`/`owner_entity_id`)

- États du joueur : `player_state`, `mobile_entity_state`, `exploration_chunks_state_v2`, `satiation_state`, `stamina_state`, `health_state`, `experience_state`, `character_stats_state`, `player_action_state`, `extract_outcome_state`, `teleportation_energy_state`, `player_prefs_state`, `player_settings_state`, `onboarding_state`, `global_search_state`, `player_housing_state`, `player_housing_moving_cost_state`, `player_username_state`, `user_state`.
- Savoirs (`knowledge_*_state` : achievement, battle_action, building, cargo, claim, construction, craft, enemy, extract, item, lore, npc, paving, pillar_shaping, resource_placement, resource, ruins, secondary, vault, deployable).
- Inventaires et équipement : `inventory_state` (3 requêtes : par propriétaire, propriétaire 0 + `player_owner_entity_id`, doublon), `equipment_state`, `equipment_preset_state`, `toolbar_state`, `vault_state`, `lost_items_state`, `closed_listing_state`, `action_bar_state`, `ability_state`.
- Autres : `traveler_task_state`, `traveler_task_credit_state`, `alert_state`, `duel_state` (2), `deployable_collectible_state`, `placeable_state` + `location_state` des placeables du joueur, `threat_state` (cible = moi), `quest_chain_state`, `crumb_trail_contribution_spent_state`, `player_notification_event`.
- **Événements, sans aucun filtre** : `player_move_event`, `entity_attack_start_event`, `extract_start_event`, `craft_initiate_start_event`, `craft_continue_start_event`, `project_site_advance_project_start_event`, `terraform_start_event`, `building_repair_start_event`, `building_deconstruct_start_event`, `claim_resupply_start_event`, `empire_resupply_node_start_event`, `item_convert_start_event`, `emote_start_event`, `deployable_deploy_start_event`, `deployable_store_start_event`, `placeable_place_start_event`, `placeable_interact_start_event`, `paving_place_tile_start_event`, `paving_destroy_tile_start_event`, `pillar_shaping_place_pillar_start_event`, `pillar_shaping_destroy_start_event`, `player_climb_start_event`, `player_teleport_home_start_event`, `player_teleport_waystone_start_event`, `prospect_start_event`, `sleep_event`, `set_home_event`, `player_death_start_event`, `attack_impact_event`, `attack_event`, `enemy_move_event`, `extract_event`, `resource_depleted_event`, `deployable_move_event`, `player_teleport_event`, `player_death_event`, `deployable_disembark_event`, `deployable_mount_event`, `server_teleport_event`, `prospecting_participants`, `exposed_breadcrumbs`. Avec filtre : `player_region_transfer_event`, `player_set_name_outcome_event`, `player_signed_out_event` (mon identité).
- Ces tables « événement » sont des lignes temporaires : le serveur y insère une ligne que les clients proches voient, puis la supprime (À vérifier : durée de vie exacte, voir l'agent serveur).

### 4.4 Globales (module global, après la ligne `mobile_entity_state` du joueur)

`admin_broadcast`, `region_connection_info`, `player_vote_state`, `region_population_info`, `world_region_name_state`, `region_control_info`, `empire_state`, `empire_emblem_state`, `empire_directive_state`, `empire_node_state`, `empire_settlement_state`, `empire_chunk_state`, `empire_player_data_state`, `empire_rank_state`, `empire_node_siege_state`, `empire_notification_state`, `empire_foundry_state`, `empire_siege_engine_state`, `chat_message_state`, `direct_message_state`, `official_translators`, `translation_corrections` ; filtrées sur moi : `player_shard_state`, `player_developer_notification_state`, `empire_player_log_state`, `player_username_state`, `friends_state` (2), `blocked_player_state` (2), `visibility_state`, `claim_member_state`, `chat_channel_permission_state`, `chat_channel_state` (jointure avec mes permissions). Commentaire du code : « RLS filters irrelevant messages » (filtre de ligne côté serveur pour le chat).

### 4.5 Grappe par chunk (région) : 59 requêtes « complètes » et 7 « étendues »

Chaque requête est de la forme `SELECT t.* FROM t JOIN location_state ON t.entity_id = location_state.entity_id WHERE location_state.chunk_index = N` (ou jointure sur `mobile_entity_state`, ou colonne directe). Tables jointes à `location_state` : `building_state`, `building_nickname_state`, `progressive_action_state`, `public_progressive_action_state`, `passive_craft_state` (par `building_entity_id`), `inventory_state` (par `owner_entity_id`), `loot_chest_state`, `dropped_inventory_state` et ses deux minuteurs, `portal_state`, `paved_tile_state`, `pillar_shaping_state`, `footprint_tile_state`, `placeable_state`, `resource_state`, `player_note_state`, `light_source_state`, `health_state`, `resource_health_state`, `resource_growth_timer`, `placeable_growth_timer`, `claim_tile_state`, `player_use_elevator_timer`, `crumb_trail_contribution_lock_state`, `project_site_state`, `attack_outcome_state`, `trade_order_state`, `barter_stall_state`, `threat_state`. Plus `location_state` lui-même et `terrain_chunk_state` (`chunk_index` direct).
Jointes à `mobile_entity_state` (même `chunk_index`) : `health_state`, `inventory_state`, `combat_immunity_state`, `on_durability_zero_timer`, `npc_state`, `target_state`, `combat_state`, `attack_outcome_state`, `deployable_state_v2`, `mounting_state`, `enemy_state`, `targetable_state`, `active_buff_state`, `prospecting_state`, `trade_order_state`, `barter_stall_state`, `character_stats_state`, `experience_state`, `vault_state`, `equipment_state`, `equipment_preset_state`, `player_state`, `player_username_state`, `threat_state`, `attack_impact_timer_migrated`. Directes : `mobile_entity_state`, `player_action_state` (`chunk_index`).
Version « étendue » (couronne extérieure du 5×5, 7 requêtes) : `terrain_chunk_state`, `project_site_state`, `deployable_state_v2`, et les `location_state` / `building_state` / `resource_state` / `resource_health_state` des seules entités listées dans `distant_visible_entity` (par `chunk_index`).

### 4.6 Dimension (intérieur)

`dimension_description_state WHERE dimension_id = D` et `player_housing_state` joint à `dimension_description_state` (par `network_entity_id`).

### 4.7 Autres abonnements isolés

- `UI/Main/Views/Waystone/Content.cs`, `PlayerHousing/*`, `Storage/StorageLogList.cs`, `Social/Channels/*` et `Claim/*` : abonnements ponctuels à l'ouverture d'une fenêtre (À vérifier un par un si utile). `GameSystems/QuestChains/.../PromptForSkillRecovery.cs` : abonnement global ponctuel.
- Requêtes uniques `RemoteQuery("WHERE ...")` : `dimension_description_state`, `trade_order_state`, `inventory_state` d'une boutique, `building_state`, `player_username_state`, `visibility_state`, `player_action_state`, `signed_in_player_state` (global) ; pas d'abonnement durable.
- `S/UI/Playground/PlaygroundSession.cs` : outil de démonstration (non analysé).

### 4.8 Comparaison avec le bot

| Sujet | Client officiel | Bot |
|---|---|---|
| Unité d'abonnement | `chunk_index` (comme le bot), mais **un abonnement par chunk** avec une jointure par table | `chunk_index` sur `location_state`, `resource_state`, etc. |
| Rayon | 3×3 chunks complets (±1) + 5×5 pour terrain/chantiers/« distants » = 288×288 à 480×480 petites cases | 40 petites cases autour du joueur (inférieur à 1 chunk) |
| Tables monde | ~59 (voir 4.5) | 5 à 8 |
| Joueurs voisins | `player_state` + `player_username_state` par jointure sur `mobile_entity_state.chunk_index` | À vérifier côté bot |
| Statique | ~95 `_desc` | le bot a déjà ses données |
| Estimation du serveur (20 millions de lignes) | Aucune trace dans le dépôt (limite appliquée par l'hôte SpacetimeDB, pas par le code du jeu) : À vérifier | 40 cases donne une fenêtre bien plus petite que la fenêtre du client |

Pourquoi le client passe : chaque requête joint une table à `location_state` ou `mobile_entity_state` **par un index** (`chunk_index`) et un seul chunk à la fois. Comment le serveur estime le coût d'une jointure : À vérifier (non lisible dans le dépôt). Hypothèse : il dépend du nombre de lignes de la table de gauche. Une requête sans index (par exemple `WHERE x BETWEEN ...` sur `location_state`) est plus risquée. Les index disponibles sur `location_state` : `chunk_index` et `(x, z, chunk_index)` (`messages/components.rs` l.228-229).

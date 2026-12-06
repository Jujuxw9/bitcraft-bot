# Interface — tableau des panneaux et fenêtres (agent 4, 06/12)

Source : `Assets/_Project/Scripts/UI/Main/Views/` (un dossier par panneau). Les données viennent soit d'une **table serveur** (`SpacetimeService.conn.Db.X` = serveur de la région ; `SpacetimeService.global.Db.X` = module global), soit d'une **donnée statique** (`...Desc`, chargée au démarrage). Tailles données en « px de référence » (grille 3840×2160) : **diviser par 2 à 1920×1080** (UIScale = 1). Voir `interface.md`, question 1.

Une « fenêtre » = classe `*Modal` (hérite de `Modal` / `UniqueModal`, fond « paper » crème ou « raisin » sombre selon le thème). Une fenêtre liée à un bâtiment ou une entité = « Interior » (choisie par `Modals/Interior.cs`).

## HUD (toujours à l'écran, assemblé dans `HUD.cs`)

| Classe | Affiche | Données |
|---|---|---|
| `HUD` | assemble tout ; masqué tant que l'étape « MainHUD » du tutoriel n'est pas active | `OnboardingFeatures`, `CameraController.OnMap` |
| `MinimapArea` (+ `Buttons`, `MinimapMove`, `Clock`, `WindArrow`, `DayNightIndicator`) | cadre de la mini-carte, texte `N {n}, E {e}`, biome, région `(R{idx})`, horloge, boutons zoom / carte / téléport | position du joueur (client), `WorldRegionNameState` (global), `BiomeDesc`, `TerrainChunks` |
| `WorldSpace/Minimap` (+ `MinimapImage`, `MinimapTexture`, `MinimapContext`) | le disque de terrain tournant + marqueurs | `MinimapRenderer` (caméra du client qui rend le terrain), `MinimapRotation` |
| `Tracking` (sous la mini-carte) | suivi de quêtes, prospection, compendium | `QuestChainState`, `ProspectingState`… |
| `PlayerStatusHUD` (`HealthBar`, `StaminaBar`, `SatiationBar`, `TeleportBar`, `Buffs`, `Debuffs`, `Portrait`) | barres vie / endurance / satiété / énergie de téléportation, effets | `HealthState`, `StaminaState`, `SatiationState`, `TeleportationEnergyState`, `CharacterStatsState` (maximums), `ActiveBuffState` |
| `ActionBar` (`ActionsDrawer`, `ActionsRow`, `ActionPocket`, `*ActionButton`, `LockButton`, `PageButton`) | 4 tiroirs × 12 emplacements (touches 1-9, 0, -, =) | `ActionBarState` + `AbilityState` (recharge) + `AbilityDesc` |
| `ActionStatus` (+ `Progressive/*`, `Timed/*`) | barre de l'action en cours (récolte, craft, construction, téléport, mort…) | `PlayerActionState` (couche Base), `ResourceHealthState`, `ProgressiveActionState` |
| `TargetHUD` (+ `ResourceTarget`, `EnemyTarget`, `PlayerTarget`, `BuildingTarget`, `TravelerTarget`, `PouchTarget`, `DeployableTarget`, `PlaceableTarget`, `ConstructionSiteTarget`) | carte de la cible, en haut au centre | selon l'entité : `ResourceState` + `ResourceHealthState` + `ResourceDesc`, `EnemyState`, `PlayerState`, `BuildingState`… |
| `Chat/ChatArea` | chat en bas à gauche, onglets | `ChatMessageState` (région + global), `DirectMessageState` |
| `ModalHUDButton` (~17) | rangée en bas à gauche (Chat, Social, Claim, Build, Empire, Trade Finder, News) et en bas à droite (Abilities, Character, Inventory, Vault, Traveler Tasks, Quest Log, Achievements, Compendium, Hexite Exchange, Options) | ouvre un `ModalType` |
| `Notifications` (`BannerNotifications`, `Loot`, `Queued`, `Hero`, `XP`, `TradeRequests`, `Location`, événements) | bandeaux et pastilles, voir `interface.md` question 6 | événements serveur, `UIState` |
| `WorldSpace/Views/*` (`ChatBubbles`, `NameTags`, `FloatingNumbers`, `WorldLabels`, `QuickClimbHint`) | bulles de chat au-dessus des têtes (3 s), noms, dégâts/XP flottants, étiquettes de bâtiments | `ChatMessageState`, `PlayerState`… |

## Fenêtres à raccourci (`Modals/Modals.cs`, une instance chacune)

| Classe | Touche par défaut | Affiche | Données |
|---|---|---|---|
| `InventoryModal` (taille XS) | I | sac du joueur + portefeuille (hexcoins) | `InventoryState` (sac = `Player.MainInventoryIndex`, ceinture d'outils = index 1), `PlayerSettingsState` |
| `CharacterModal` | H | équipement, stats, métiers, préréglages | `EquipmentState`, `CharacterStatsState`, `ExperienceState`, `EquipmentPresetState` |
| `VaultModal` | V | collectibles (montures, titres, familiers) | `VaultState`, `DeployableCollectibleState` |
| `CompendiumModal` | C | connaissances (objets, ressources, recettes, biomes) | `Knowledge*State` + `*Desc` |
| `AbilitiesModal` | N | capacités à glisser sur la barre | `AbilityState`, `AbilityCustomDesc`, `VaultState` |
| `AchievementsModal` | Y | succès, exploration | `KnowledgeAchievementState`, `ExplorationChunksState` |
| `QuestLogModal` | G | quêtes | `QuestChainState`, `QuestChainDesc` |
| `TravelerTasksModal` | T | tâches des voyageurs (PNJ) | `TravelerTaskState`, `TravelerTaskCreditState`, `NpcDesc`, `NpcState` |
| `SocialModal` | O | amis, canaux de chat | `FriendsState`, `ChatChannelState`, `ChatChannelPermissionState` (global) |
| `ClaimUniqueModal` / `ArbitraryClaimUniqueModal` | L | colonie (claim) : membres, technologies, location | `ClaimState`, `ClaimMemberState`, `ClaimTechState`, `ClaimRecruitmentState`, `RentState` |
| `EmpireModal` / `ArbitraryEmpireModal` | P | empire : rangs, nœuds, sièges | `Empire*State` (global) |
| `TradeFinderModal` | (bouton) | recherche d'objets sur les marchés | `SellOrderState`, `BuyOrderState`, `ClaimState` |
| `HexiteExchange` | K | boutique hexite | `PlayerShardState`, `PremiumItemDesc` |
| `OptionsModal` | Échap (si rien d'autre à fermer) | réglages graphismes, son, touches, interface | `UserPrefs` (PlayerPrefs locaux) |
| `NewsModal`, `EmblemEditorModal`, `PlayerVoteWindow`, `UserModerationModal` (Maj+M), `PlayerUsernameModal`, `SkillRecoveryModal`, `LabelInspectionModal`, `Alerts`, modales d'intégration | — | secondaires | divers |

## Fenêtres liées à une entité (`Modals/Interior.cs`)

L'ordre de test du code (de haut en bas) donne le type de fenêtre ouvert quand on interagit avec une entité.

| Entité / catégorie de bâtiment | Classe | Affiche | Données |
|---|---|---|---|
| `TradeSessionState` | `TradeModal` | échange entre deux joueurs | `TradeSessionState` |
| `ProjectSiteState` | `ConstructionModal` | chantier : matériaux, avancement | `ProjectSiteState`, `InventoryState` |
| `DroppedInventoryState` | `DroppedInventoryModal` | sac au sol | `DroppedInventoryState` |
| `LootChestState` | `ChestModal` | coffre de butin | `InventoryState` |
| déployable (marchand ou non) | `ShopModal` / `DeployableModal` / `SiegeEngineModal` | stock du véhicule, échange | `DeployableStateV2`, `DeployableDesc` |
| `RecoveryChest` | `LostItemsModal` | objets perdus | `LostItemsState` |
| `PlayerHousing` | `PlayerHousingModal` | maison de joueur | `PlayerHousingState`, `PermissionState` |
| `ClaimTotem` | `ClaimInteriorModal` | totem de colonie | `ClaimState` |
| `Waystone` | `WaystoneModal` | téléportation entre pierres | `TeleportationEnergyState`, `RegionPopulationInfo` |
| `RentTerminal` | `RentalTerminalModal` | location | `RentState` |
| **`TownMarket`** | **`MarketplaceModal`** (XXXL) | **marché : onglets Buy / Sell / Orders** | `SellOrderState`, `BuyOrderState`, `ClosedListingState` |
| `TradingPost`, `Barter` | `ShopModal` | comptoir, étal | `BarterStallState`, `TradeOrderState` |
| `Watchtower` | `WatchtowerModal` | tour de guet | `EmpireNodeSiegeState`… |
| **`Crafting`** | **`CraftingModal`** | **établi : recettes, file, aide** | `PassiveCraftState`, `ProgressiveActionState`, `PublicProgressiveActionState`, `InventoryState` |
| `EmpireFoundry` | `FoundryModal` | fonderie d'empire | `EmpireFoundryState` |
| `Storage` | `StorageModal` | coffre / stockage de colonie | `InventoryState`, `StorageLogState` |
| **`Bank`, `RegionalBank`** | **`StorageModal(isPersonal)`** | **banque** | `InventoryState` |
| `TerrraformingBase` | `DigSiteModal` | chantier de terrassement | `TerraformProgressState` |
| `Sign` | `SignModal` | panneau | — |
| mode construction | `BuildingHUD` (`BuildingPanel`) | plans, catalogue | `Knowledge*State`, `ClaimTechState` |
| `Wall`, `AncientRuins` | rien | pas de fenêtre | — |

## Écrans d'accueil et plein écran

| Classe | Affiche | Note |
|---|---|---|
| `TitleScreen` (+ `LandingScreen`, `LoginScreen/*`, `QueueOverlay`, `ErrorOverlay`, `LoadingScreen`, `ExitOverlay`) | connexion par e-mail, file d'attente, chargement, erreurs | avant l'entrée dans le monde |
| `TakeoverAlert` (+ `SimpleTakeover`) | **voile plein écran** + panneau central : mort (« Knocked Out »), « Logged in elsewhere », « Failed to connect »… | voir `interface.md` questions 6 et 10 |
| `StoryIntro`, `ScreenshotMode`, `BackgroundMode` | intro, mode capture (cache l'interface), mode arrière-plan | `UIState.OnModeChanged` |
| `FullScreenWindow` | fenêtres plein écran | `FullScreenContext.IsOpen` |

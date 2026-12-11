# Boucle du client (suite) : carte complète « table → qui la lit »

Fiche principale : [01-boucle-et-tables.md](01-boucle-et-tables.md). Liste produite par un script sur tous les `.cs` de `Assets/_Project/Scripts` (hors `Editor`), le 11/12/2026, puis contrôlée sur les tables utiles au bot.

- **Abonnement** : « joueur » = filtré sur le personnage (ou événement, reçu pour tout le monde) ; « chunks 3 × 3 » = une requête par morceau de carte ; « couronne 5 × 5 » = version réduite. Requêtes : `SubscriptionQueries.cs:304-719`.
- **Bot** : le nom de la table apparaît dans le code du bot (`src/`).
- **Lecteurs** : nombre de fichiers par usage. Les accès indirects (par une méthode d'une autre classe) ne sont pas comptés : « personne » veut dire « aucun accès direct trouvé ».
- Les fichiers qui **réagissent** à la table (`OnInsert`, `OnUpdate`, `OnDelete`) sont cités en premier.

## Tables d'état (137)

| Table | Abonnement | Bot | Lecteurs (fichiers) par usage | Principaux fichiers |
|---|---|---|---|---|
| `ability_state` | joueur | oui | action 2, code commun 2, interface 2, entités 1 | Player, ActionPocket, AutoAttackActionButton, AbilityState, AbilityCombatAction, AbilityCustom, ActionBarState |
| `action_bar_state` | joueur | oui | action 3, code commun 1, interface 1 | ActionPocket, AbilityCombatAction, RequestManager, HotkeysActions, ActionBarState |
| `active_buff_state` | chunks 3 × 3 | oui | interface 5, quêtes 2, effets 2, code commun 2 | OnBuffGained, OnBuffTypeGained, BuffVfxManager, BasicStat, BasicStatEffect, Buffs, Debuffs … (+7) |
| `admin_broadcast` | toute la région, module global | — | action 1 | MainSceneController |
| `alert_state` | joueur | — | interface 2, code commun 1 | Alerts, AlertModal, AlertState |
| `attack_impact_timer_migrated` | chunks 3 × 3 | — | effets 1 | ProjectileLauncher |
| `attack_outcome_state` | chunks 3 × 3 | — | rendu 1 | AttackHandler |
| `bank_state` | toute la région | oui | **personne** |  |
| `barter_stall_state` | chunks 3 × 3 | — | interface 2, code commun 1 | ShopModal, SharedState, BarterStallState |
| `blocked_player_state` | module global | — | interface 4, action 2 | Mutes, AbilityPlayerDuel, AbilityPlayerOpenTrade, PlayerVoteWindow, TradeRequests, BlockedPlayers |
| `building_nickname_state` | chunks 3 × 3 | — | interface 10, étiquettes 3D 5, entités 1, action 1 | VisibleEntityManager, ShopModal, SignModal, StorageModal, BuildingTarget, WatchtowerModal, WaystoneModal … (+12) |
| `building_state` | toute la région, chunks 3 × 3, couronne 5 × 5 | — | interface 40, action 25, étiquettes 3D 13, rendu 8 | HexTileTerrainBuilder, OnBuildingConstructed, OnBuildingNearby, OnBuildingOfTypeNearby, NearestBuildingOfTypeTracker, NearestBuildingTracker, EmpireEmblem … (+94) |
| `buy_order_state` | toute la région | oui | interface 10 | OrdersTable, Inspection, MarketplaceOrdersTab, OpenListing, Listing, Listings, QueuedNotifications … (+1) |
| `character_stats_state` | joueur, chunks 3 × 3 | oui | interface 10, code commun 4, entités 3, action 3 | Player, Tooltip, AbstractAction, BasicStat, CombinedStat, HealthBar, StaminaBar … (+16) |
| `chat_channel_permission_state` | module global | — | interface 4, code commun 1 | ChannelInspection, ChannelInviteItem, ChannelItem, JoinTabContent, PlayerChatChannels |
| `chat_channel_state` | module global | — | interface 4, code commun 2 | Message, ChannelInspection, ChannelInviteItem, JoinTabContent, PlayerChatChannels, ChatChannelState |
| `chat_message_state` | module global, toute la région | oui | interface 2, code commun 1, étiquettes 3D 1 | GlobalState, ChatBubbles, PlayerReport, ChatMessageState |
| `claim_local_state` | toute la région | oui | interface 8, action 1, quêtes 1, rendu 1 | OnClaimSupplied, BorderRenderer, ActiveView, Treasury, ClaimStatusTab, CraftingSide, SuppliesRequirement … (+6) |
| `claim_local_supply_security_threshold_state` | toute la région | — | interface 3 | Research, PurchaseSupplies, CraftingSide |
| `claim_member_state` | toute la région, module global | — | interface 14, code commun 3, quêtes 2 | OnClaimJoined, ActiveView, ClaimInteriorModal, ClaimModalView, ClaimUniqueModal, Grid, ClaimButton … (+12) |
| `claim_recruitment_state` | toute la région | — | interface 4, code commun 1 | ClaimRecruitmentTab, Openings, AcceptOpeningOverlay, AddEditOpeningOverlay, ClaimRecruitmentState |
| `claim_state` | toute la région | oui | interface 48, action 16, rendu 4, code commun 3 | BorderRenderer, ActiveView, ArbitraryClaimUniqueModal, ClaimInteriorModal, ClaimModalView, ClaimUniqueModal, CoOwnershipOverlay … (+66) |
| `claim_tech_state` | toute la région | — | interface 13, code commun 3, son 1, rendu 1 | BuildingUpgrades, ActiveView, ClaimStatus, Header, ResearchTile, TierContainer, TierContainerHeader … (+11) |
| `claim_tile_state` | chunks 3 × 3 | — | action 3, interface 3, rendu 2, étiquettes 3D 2 | BorderRenderer, Text, ClaimTileState, AbilityDeployableMoveOffClaim, AbilityPavingRemove, FootprintRenderer, PlayerActionController … (+4) |
| `closed_listing_state` | joueur | — | interface 2 | Content, ClosedListing |
| `combat_immunity_state` | chunks 3 × 3 | — | action 1, interface 1 | AbilityCombatAction, HealthProgressBar |
| `combat_state` | chunks 3 × 3 | — | code commun 2, entités 1, rendu 1, interface 1 | Player, CombatActionButton, AbilityState, AttackHandler, CombatState |
| `crumb_trail_contribution_lock_state` | chunks 3 × 3 | — | action 2 | AbilityCombatAction, AbilityExtract |
| `crumb_trail_contribution_spent_state` | joueur | — | action 2 | AbilityCombatAction, AbilityExtract |
| `deployable_collectible_state` | joueur | — | entités 3, action 3, interface 3, animation 1 | DeployableEntity, DeployableTarget, DeployablePocket, DeployablesTrackers, MobileEntityBehavior, Player, AbilityDeployableToggle … (+5) |
| `deployable_state_v2` | chunks 3 × 3, couronne 5 × 5 | oui | interface 14, action 12, code commun 4, rendu 3 | VisibleEntityManager, ShopModal, SiegeEngineModal, DeployableLabels, Label, DeployableEntity, AbilityDeployableDeploy … (+32) |
| `dimension_description_state` | dimension | — | code commun 4, interface 2, son 1, terrain 1 | Dimensions, GroundMaterial, HexTerrain, Hyperlinks, Interior, DimensionDescription, DimensionNetworkState … (+1) |
| `dimension_network_state` | toute la région | — | code commun 4, action 2, interface 2, étiquettes 3D 1 | DungeonTrackers, AbilityBuildingOpenMoveUI, MainSceneController, Tile, RentalTerminalModal, BuildingState, ClaimState … (+2) |
| `direct_message_state` | module global | oui | code commun 1, interface 1, étiquettes 3D 1 | GlobalState, ChatBubbles, DirectMessageState |
| `distant_visible_entity` | toute la région | — | rendu 1 | VisibleEntityManager |
| `dropped_inventory_despawn_timer` | chunks 3 × 3 | oui | code commun 1 | DroppedInventoryState |
| `dropped_inventory_ownership_timer` | chunks 3 × 3 | oui | code commun 1 | DroppedInventoryState |
| `dropped_inventory_state` | chunks 3 × 3 | oui | action 6, interface 4, rendu 2, étiquettes 3D 2 | DroppedInventoryEntity, HexTileTerrainBuilder, ItemPileNotification, DroppedInventoryModal, PouchTarget, ItemPileLabels, Label … (+10) |
| `duel_state` | joueur | — | entités 1, combat 1, code commun 1 | Player, TargetManager, DuelState |
| `dungeon_state` | toute la région | — | étiquettes 3D 1 | DungeonTrackers |
| `empire_chunk_state` | module global | — | interface 3, action 2, code commun 2, étiquettes 3D 2 | MapOverlayEmpires, AuthoritiesState, Stats, ChunkCoverage, AbilityBuildingActivateBuff, AbilityExtract, UpkeepTooltip … (+3) |
| `empire_directive_state` | module global | — | code commun 2, interface 1 | DirectiveMessage, EmpireDirectiveState, EmpireState |
| `empire_emblem_state` | module global | — | carte 2, code commun 2, rendu 1, interface 1 | MapOverlayEmpires, EmpireEmblemMaterialCache, EmpireEmblem, GlobalWorldMapRenderer, EmpireEmblemState, EmpireState |
| `empire_foundry_state` | module global | — | interface 2, code commun 1 | Queue, QueueAndClaimSide, EmpireFoundryState |
| `empire_node_siege_state` | module global | — | interface 6, action 1, code commun 1, étiquettes 3D 1 | NodesState, SiegedNodeTableRow, Stats, NoSiegeContent, SiegeContent, WatchtowerModal, Tracker … (+2) |
| `empire_node_state` | module global | — | interface 9, action 3, code commun 3, étiquettes 3D 2 | EmpireEmblem, NodeTableRow, NodesState, SiegedNodeTableRow, Stats, Energy, SiegeContent … (+11) |
| `empire_notification_state` | module global | — | interface 4, code commun 1 | ContributionsState, EmpireEventNotification, LootNotifications, QueuedNotifications, EmpireNotificationState |
| `empire_player_data_state` | module global | — | interface 30, étiquettes 3D 6, code commun 3, action 2 | OnEmpireJoined, EmpireEmblem, EmpireCallToAction, ClaimStatusEmpire, ArbitraryEmpireModal, Content, EmpireModal … (+35) |
| `empire_player_log_state` | module global | — | interface 3 | EmpireEventNotification, LootNotifications, QueuedNotifications |
| `empire_rank_state` | module global | — | interface 13, code commun 3, étiquettes 3D 1 | EmpireCallToAction, AddAuthorityView, MemberView, RankView, AuthorityListItem, AuthorityTile, EmpireCurrency … (+10) |
| `empire_settlement_state` | module global | — | interface 7, code commun 2, rendu 1, étiquettes 3D 1 | EmpireEmblem, ClaimStatusEmpire, ContributionsSettlementsRow, ContributionsState, NodesState, Stats, SettlementNotification … (+4) |
| `empire_siege_engine_state` | module global | — | action 5, code commun 1 | AbilityDeployableMoveOffBounds, AbilityDeployableMoveOffClaim, AbilityDeployableOpenSiege, AbilityDeployableStore, AbilityDeployableToggle, EmpireSiegeEngineState |
| `empire_state` | module global | — | interface 19, étiquettes 3D 3, carte 2, code commun 1 | MapOverlayEmpires, ClaimStatusEmpire, EmpireModal, RankView, EmpireCurrency, Shards, WithdrawEmpireCurrencyOverlay … (+18) |
| `enemy_state` | chunks 3 × 3 | — | action 6, étiquettes 3D 5, interface 4, code commun 3 | EnemyTrackers, HuntableTrackers, Tracker, PlayerGhostTool, EnemyEntity, AbilityCheatDespawnEnemy, AbilityCombatAction … (+20) |
| `equipment_preset_state` | joueur, chunks 3 × 3 | — | interface 6, action 4, quêtes 2, code commun 2 | Player, AbilityProspect, AbilityUnequip, OnItemEquipped, OnSlotEquipped, CharacterPreview, EquipmentPresetTab … (+8) |
| `equipment_state` | joueur, chunks 3 × 3 | — | interface 6, action 3, quêtes 2, entités 1 | Player, AbilityProspect, AbilityUnequip, OnItemEquipped, OnSlotEquipped, CharacterPreview, Pocket … (+6) |
| `experience_state` | joueur, chunks 3 × 3 | oui | interface 21, code commun 6, action 3, entités 1 | Player, AbilityAddToToolbelt, AbilityRemoveFromToolbelt, OnSkillLevelReached, MainSceneController, LevelUpEffectManager, PrimaryProfession … (+27) |
| `exploration_chunks_state_v2` | joueur | oui | carte 3, code commun 2, entités 1, action 1 | GlobalWorldMapRenderer, MapOverlayEmpires, PlayerCachedExplorationMap, MainSceneController, AchievementItem, Tracker, Player … (+2) |
| `exposed_breadcrumbs` | joueur | — | entités 1 | Player |
| `extract_outcome_state` | joueur | oui | **personne** |  |
| `footprint_tile_state` | chunks 3 × 3 | — | action 8, code commun 6, entités 2, rendu 2 | FootprintTileState, DeployableEntity, PetEntity, AbilityClimb, AbilityDeployableMoveOffBounds, AbilityDrop, AbilityPavingAdd … (+12) |
| `friends_state` | module global | — | interface 2, action 1 | FriendsList, AbilityPlayerAddFriend, Message |
| `global_search_state` | joueur | — | quêtes 2 | NearestBuildingOfTypeTracker, NearestBuildingTracker |
| `health_state` | joueur, chunks 3 × 3 | oui | interface 7, action 4, rendu 4, entités 2 | EnemyEntity, Player, DeathAudio, AnimationAudio, TargetManager, OnKnockedOut, VisibleEntityManager … (+19) |
| `interior_player_count_state` | toute la région | — | étiquettes 3D 1 | DungeonTrackers |
| `inventory_state` | joueur, chunks 3 × 3 | oui | interface 74, action 32, quêtes 12, code commun 6 | Player, AbilityAddMaterial, AbilityAddToToolbelt, AbilityConvert, AbilityDrop, AbilityEat, AbilityEquip … (+117) |
| `light_source_state` | chunks 3 × 3 | — | code commun 2 | LightCache, LightFootprintRenderer |
| `location_state` | joueur, chunks 3 × 3, couronne 5 × 5 | oui | action 22, interface 19, code commun 15, étiquettes 3D 10 | AbilityDrop, HexTileTerrainBuilder, ElevatorRenderer, VisibleEntityManager, WallRenderer, ArbitraryClaimUniqueModal, Interiors … (+68) |
| `loot_chest_state` | chunks 3 × 3 | — | action 4, rendu 1, code commun 1, interface 1 | LootChestState, AbilityOpenChest, AbilityTransfer, VisibleEntityManager, MouseHover, PlayerActionController, Interior |
| `lost_items_state` | joueur | — | quêtes 1, interface 1 | OnRecoveryChest, LostItemsModal |
| `marketplace_state` | toute la région | — | étiquettes 3D 1 | Menu |
| `mobile_entity_state` | joueur, chunks 3 × 3 | oui | action 14, interface 12, étiquettes 3D 11, code commun 9 | MobileEntityBehavior, Player, AbilityDrop, AbilityProspect, VisibleEntityManager, MainSceneController, GlobalState … (+51) |
| `mounting_state` | chunks 3 × 3 | oui | action 5, rendu 4, entités 3, code commun 3 | Player, AbilityPlaceablePlace, ActiveDetails, DeployableTarget, DeployablesTrackers, DestinationTracker, Label … (+13) |
| `npc_state` | chunks 3 × 3 | — | action 5, interface 5, étiquettes 3D 4, entités 2 | NpcEntity, VisibleEntityManager, Tracker, TravelerTrackers, Label, TravelerLabels, TravelerEntity … (+12) |
| `official_translators` | module global | — | interface 1 | LabelInspectionModal |
| `on_durability_zero_timer` | chunks 3 × 3 | — | entités 1 | Player |
| `onboarding_state` | joueur | — | **personne** |  |
| `passive_craft_state` | chunks 3 × 3 | — | interface 6, action 1, quêtes 1, rendu 1 | OnPassiveCraftStarted, WorldSpaceCraftingTooltips, ProcessingDetails, UnstartedDetails, Interior, ProcessingItem, ProcessingProjects … (+4) |
| `paved_tile_state` | chunks 3 × 3 | — | action 5, entités 3, rendu 2, code commun 2 | HexTileTerrainBuilder, PavedTileState, DeployableEntity, PetEntityPathfinding, Player, AbilityCheatRemovePaving, AbilityPavingAdd … (+7) |
| `permission_state` | toute la région | — | interface 6, action 2, code commun 2 | DirectoryList, TopCallToAction, PermissionRole, Permissions, TenantTile, VisitorsRequestsList, AbilityBuildingDeconstruct … (+3) |
| `pillar_shaping_state` | chunks 3 × 3 | — | action 2, terrain 1, rendu 1, code commun 1 | PillarShapingState, AbilityCheatRemovePillarShaping, AbilityPillarShapingRemove, HexTileTerrainBuilder, FootprintRenderer |
| `placeable_growth_timer` | chunks 3 × 3 | — | étiquettes 3D 1 | Label |
| `placeable_state` | joueur, chunks 3 × 3 | — | action 4, interface 3, étiquettes 3D 3, quêtes 2 | OnPlaceableNearby, NearestPlaceableTracker, PlaceablesTrackers, Label, PlaceableLabels, VisibleEntityManager, LocalPlayerAction … (+7) |
| `player_action_state` | joueur, chunks 3 × 3 | oui | interface 6, action 5, son 3, quêtes 2 | Player, PlayerAnimator, RecipePerformanceAudio, CraftingAnimationTarget, ExtractionMaterial, CombatManager, OnClaimSupplied … (+15) |
| `player_developer_notification_state` | module global | — | interface 1 | PlayerNotifications |
| `player_housing_customization_state` | toute la région | — | rendu 1, code commun 1 | HouseCustomization, PlayerHousingState |
| `player_housing_moving_cost_state` | joueur | — | interface 2 | Home, HomeMainContent |
| `player_housing_state` | joueur, dimension | — | interface 7, action 2, code commun 2, étiquettes 3D 2 | Content, DirectoryList, Home, RelocationCountdown, TopCallToAction, ManageList, ClaimTrackers … (+6) |
| `player_note_state` | chunks 3 × 3 | — | action 1, code commun 1, interface 1, étiquettes 3D 1 | Text, GenericLabel, AbilityBuildingReportName, PlayerNoteState |
| `player_notification_event` | joueur | oui | démarrage 1 | GameInitializer |
| `player_prefs_state` | joueur | — | entités 1, interface 1 | DeployablePocket, Player |
| `player_region_transfer_event` | joueur | — | démarrage 1 | GameInitializer |
| `player_set_name_outcome_event` | joueur | — | **personne** |  |
| `player_settings_state` | joueur | — | interface 1 | Settings |
| `player_shard_state` | module global | — | interface 4, code commun 1 | DonateShardsOverlay, HexiteExchange, LootNotifications, ShardsWalletScreen, PlayerShardState |
| `player_state` | joueur, chunks 3 × 3 | oui | interface 11, action 10, rendu 6, étiquettes 3D 3 | OnTeleportLocationChanged, VisibleEntityManager, CharacterPreview, ClaimTrackers, PlayerTrackers, TeleportTracker, PlayerState … (+30) |
| `player_use_elevator_timer` | chunks 3 × 3 | — | rendu 1 | ElevatorRenderer |
| `player_username_state` | module global, joueur, chunks 3 × 3 | — | interface 33, action 8, étiquettes 3D 4, quêtes 2 | PromptForUsername, PlayerPermissions, Message, CoOwnershipOverlay, MemberContainer, OwnershipTransferOverlay, RemoveMemberOverlay … (+41) |
| `player_vote_state` | toute la région, module global | — | interface 1 | PlayerVoteWindow |
| `portal_state` | chunks 3 × 3 | — | action 5, code commun 2 | AbilityBuildingActivateBuff, AbilityBuildingDeconstruct, AbilityBuildingUse, MainSceneController, MouseHover, DimensionNetworkState, PortalState |
| `progressive_action_state` | chunks 3 × 3 | oui | interface 8, action 2, rendu 2, code commun 2 | OnActiveCraftProgress, WorldSpaceCraftingTooltips, CraftProgressiveAction, ActiveDetails, UnstartedDetails, ActiveItem, ActiveProjects … (+12) |
| `project_site_state` | chunks 3 × 3, couronne 5 × 5 | — | action 9, interface 9, étiquettes 3D 3, rendu 2 | HexTileTerrainBuilder, ConstructionController, BuildProgressiveAction, RepairProgressiveAction, ConstructionModal, ConstructionRequirements, Content … (+22) |
| `prospecting_participants` | joueur | — | interface 1 | ProspectingItem |
| `prospecting_state` | chunks 3 × 3 | — | action 3, interface 3, entités 1, quêtes 1 | Player, OnProspectingStarted, ProspectingList, AbilityCombatAction, AbilityExtract, AbilityProspect, ProspectHandler … (+2) |
| `public_progressive_action_state` | chunks 3 × 3 | — | interface 2, étiquettes 3D 1 | ActiveDetails, ActiveProjects, CraftingStationLabel |
| `quest_chain_state` | joueur | — | interface 9, code commun 4, quêtes 1, action 1 | QuestChainManager, QuestLogButton, QuestItem, QuestList, Content, HotkeysActions, Info … (+7) |
| `region_connection_info` | module global | oui | démarrage 1 | GameInitializer |
| `region_control_info` | module global | — | caméra 1, code commun 1 | MapCameraState, RegionControlInfo |
| `region_exploration_info` | toute la région | — | code commun 1 | RegionExplorationInfo |
| `region_population_info` | module global | — | interface 3, action 1, étiquettes 3D 1 | RegionTravelEventNotification, ExtraInfo, WaystoneEntry, Menu, RequestManager |
| `regional_bank_state` | toute la région | — | étiquettes 3D 1 | Menu |
| `rent_state` | toute la région | — | interface 12, code commun 3, action 1 | ActiveView, EvictOverlay, Openings, PlayerRentals, Tile, Treasury, RentalTerminalModal … (+9) |
| `resource_growth_timer` | chunks 3 × 3 | — | étiquettes 3D 1 | Label |
| `resource_health_state` | chunks 3 × 3, couronne 5 × 5 | oui | action 2, rendu 2, interface 2, combat 1 | ExtractProgressiveAction, ResourceTarget, AbilityClearOnClaim, AbilityExtract, TargetManager, ExtractionTutorial, ExtractHandler … (+2) |
| `resource_state` | chunks 3 × 3, couronne 5 × 5 | oui | action 11, quêtes 3, rendu 3, interface 3 | HexTileTerrainBuilder, ExtractionTutorial, OnResourceNearby, NearestResourceTracker, VisibleEntityManager, ResourceTracker, TimedResourceLabels … (+22) |
| `satiation_state` | joueur | oui | interface 2, quêtes 1, code commun 1 | OnSatiationReached, SatiationBar, StatTooltip, SatiationState |
| `sell_order_state` | toute la région | oui | interface 10 | OrdersTable, Inspection, Listing, Listings, MarketplaceOrdersTab, OpenListing, QueuedNotifications … (+1) |
| `stamina_state` | joueur | oui | interface 4, code commun 2, entités 1, quêtes 1 | SprintingTutorial, CombatActionButton, Controls, StaminaBar, StatTooltip, Player, PlayerState … (+1) |
| `target_state` | chunks 3 × 3 | oui | entités 1, combat 1, code commun 1, étiquettes 3D 1 | EnemyEntity, EnemyNameTag, TargetManager, TargetState |
| `targetable_state` | chunks 3 × 3 | — | **personne** |  |
| `teleportation_energy_state` | joueur | oui | interface 6, code commun 1, étiquettes 3D 1 | TeleportBar, StatTooltip, EnergyContainer, ExtraInfo, TeleportOverlay, WaystoneEntry, Menu … (+1) |
| `terraform_progress_state` | toute la table | — | interface 3, son 1, rendu 1, action 1 | TerraformAudioMap, TerraformHandler, TerraformProgressiveAction, DigSiteModal, DigSiteBuildingTarget, RequestManager, TerraformProgressState |
| `terrain_chunk_state` | chunks 3 × 3, couronne 5 × 5 | oui | action 3, rendu 3, interface 2, étiquettes 3D 2 | MainSceneController, RegionBoundaryVfxManager, WorldSpaceContext, TerrainChunk, ProjectSiteEntity, AbilityProspect, PlayerTraversalAnimator … (+8) |
| `threat_state` | joueur, chunks 3 × 3 | — | interface 3, entités 2, animation 1, combat 1 | EnemyEntity, Player, PlayerAnimator, TargetManager, TakeoverDialogueChain, PlayerStatusHUD, Portrait … (+2) |
| `toolbar_state` | joueur | — | code commun 1 | ToolbarState |
| `trade_order_state` | chunks 3 × 3 | — | interface 8, découvertes 1, code commun 1 | BarterShopListing, MarketShopListing, Listings, ShopTradeView, Discovery, UIState, AddEditListingView … (+3) |
| `trade_session_state` | toute la région | — | interface 6, rendu 4, action 1, découvertes 1 | TradeAcceptHandler, TradeAcceptSessionHandler, TradeRequests, TradeModal, TradeOffer, TradePocket, AbilityTrade … (+6) |
| `translation_corrections` | module global | — | code commun 1 | Language |
| `traveler_task_credit_state` | joueur | — | interface 3 | Content, TravelerSelect, TravelerTile |
| `traveler_task_loop_timer` | toute la région | — | interface 2, code commun 1 | TravelerTarget, RefreshTimer, TravelerTaskState |
| `traveler_task_state` | joueur | oui | interface 3, quêtes 1, code commun 1 | OnTravelerTaskFulfilled, Content, Task, TravelerTarget, TravelerTaskState |
| `user_state` | toute la région, joueur | oui | code commun 2, démarrage 1, quêtes 1, rendu 1 | GameInitializer, OnFoodEaten, TransactionHandler, ConstructionController, FriendsList, UserState, CheatCommands |
| `vault_state` | joueur, chunks 3 × 3 | — | interface 15, action 6, quêtes 4, code commun 4 | Player, OnCollectibleActivated, OnCollectibleAddedToVault, OnCollectibleDeactivated, CompletionConditionListener, CrownEffects, CharacterPreview … (+28) |
| `visibility_state` | module global | — | interface 3 | FriendsList, PlayerStatus, PlayerPermissions |
| `waystone_state` | toute la région | — | étiquettes 3D 2 | AbstractTracker, Menu |
| `world_region_name_state` | module global | oui | interface 6, action 1 | MinimapArea, RegionTravelEventNotification, RequestManager, MapKeys, FriendItem, ClaimState, WaystoneState |
| `world_region_state` | toute la région | oui | code commun 4, interface 2, caméra 1, action 1 | RegionBoundaryVfxManager, MapCameraState, RequestManager, RegionTravelState, DeployablePocket, HexCoordinates, RegionCoordinates … (+2) |

## Tables d'événements vraies (40)

| Table | Abonnement | Bot | Lecteurs (fichiers) par usage | Principaux fichiers |
|---|---|---|---|---|
| `attack_event` | joueur | — | combat 1, quêtes 1, étiquettes 3D 1 | TargetManager, OnEnemyAttacked, DamageDrops |
| `attack_impact_event` | joueur | — | rendu 1 | AttackHandler |
| `building_deconstruct_start_event` | joueur | — | animation 1 | PlayerAnimator |
| `building_repair_start_event` | joueur | — | animation 1, rendu 1 | PlayerAnimator, RepairBuildingHandler |
| `claim_resupply_start_event` | joueur | — | animation 1 | PlayerAnimator |
| `craft_continue_start_event` | joueur | — | animation 1, rendu 1 | PlayerAnimator, CraftHandler |
| `craft_initiate_start_event` | joueur | — | animation 1, rendu 1 | PlayerAnimator, CraftHandler |
| `deployable_deploy_start_event` | joueur | — | animation 1 | PlayerAnimator |
| `deployable_disembark_event` | joueur | — | rendu 1 | TransactionHandler |
| `deployable_mount_event` | joueur | — | rendu 1 | TransactionHandler |
| `deployable_move_event` | joueur | — | rendu 1 | DeployableMoveHandler |
| `deployable_store_start_event` | joueur | — | animation 1 | PlayerAnimator |
| `emote_start_event` | joueur | — | animation 1 | PlayerAnimator |
| `empire_resupply_node_start_event` | joueur | — | animation 1 | PlayerAnimator |
| `enemy_move_event` | joueur | — | rendu 1, code commun 1 | VisibleEntityManager, PlayerGhostTool |
| `entity_attack_start_event` | joueur | — | animation 1, rendu 1 | PlayerAnimator, AttackHandler |
| `extract_event` | joueur | — | étiquettes 3D 1 | DamageDrops |
| `extract_start_event` | joueur | — | animation 1, rendu 1, effets 1 | PlayerAnimator, ExtractHandler, VfxEvents_Initializer |
| `item_convert_start_event` | joueur | — | animation 1 | PlayerAnimator |
| `paving_destroy_tile_start_event` | joueur | — | animation 1 | PlayerAnimator |
| `paving_place_tile_start_event` | joueur | — | animation 1 | PlayerAnimator |
| `pillar_shaping_destroy_start_event` | joueur | — | animation 1 | PlayerAnimator |
| `pillar_shaping_place_pillar_start_event` | joueur | — | animation 1 | PlayerAnimator |
| `placeable_interact_start_event` | joueur | — | animation 1 | PlayerAnimator |
| `placeable_place_start_event` | joueur | — | animation 1 | PlayerAnimator |
| `player_climb_start_event` | joueur | — | animation 1 | PlayerAnimator |
| `player_death_event` | joueur | oui | rendu 1 | TransactionHandler |
| `player_death_start_event` | joueur | — | animation 1 | PlayerAnimator |
| `player_move_event` | joueur | — | rendu 1, code commun 1 | MoveHandler, PlayerGhostTool |
| `player_signed_out_event` | joueur | oui | action 1 | MainSceneController |
| `player_teleport_event` | joueur | — | rendu 1 | TransactionHandler |
| `player_teleport_home_start_event` | joueur | — | animation 1 | PlayerAnimator |
| `player_teleport_waystone_start_event` | joueur | — | animation 1 | PlayerAnimator |
| `project_site_advance_project_start_event` | joueur | — | animation 1, rendu 1 | PlayerAnimator, ProjectSiteAdvanceProjectHandler |
| `prospect_start_event` | joueur | — | animation 1 | PlayerAnimator |
| `resource_depleted_event` | joueur | — | rendu 1 | VisibleEntityManager |
| `server_teleport_event` | joueur | oui | son 1, rendu 1 | RuinsCollapseAudio, ServerTeleportPlayer |
| `set_home_event` | joueur | — | animation 1 | PlayerAnimator |
| `sleep_event` | joueur | — | animation 1 | PlayerAnimator |
| `terraform_start_event` | joueur | — | animation 1, rendu 1 | PlayerAnimator, TerraformHandler |

## Connaissances du personnage (20)

| Table | Abonnement | Bot | Lecteurs (fichiers) par usage | Principaux fichiers |
|---|---|---|---|---|
| `knowledge_achievement_state` | joueur | — | interface 7, découvertes 1, quêtes 1, code commun 1 | OnAchievementPoints, AchievementItem, AchievementsOverviewTab, SkillTile, TotalPoints, AchievementsButton, Listings … (+3) |
| `knowledge_battle_action_state` | joueur | — | code commun 1 | KnowledgeBattleActionState |
| `knowledge_building_state` | joueur | — | interface 3, découvertes 1, code commun 1 | BuildingConcept, BuildingConstructionTab, StructuresScreen, Discovery, KnowledgeBuildingState |
| `knowledge_cargo_state` | joueur | — | interface 6, découvertes 1, code commun 1 | CargoConcept, CargoInstance, AchievementItem, CargoScreen, AchievementsButton, HeroNotifications, Discovery … (+1) |
| `knowledge_claim_state` | joueur | — | découvertes 1, code commun 1, étiquettes 3D 1 | AbstractTracker, Discovery, KnowledgeClaimState |
| `knowledge_construction_state` | joueur | — | interface 2, découvertes 1, code commun 1 | EntityDetails, QueuedNotifications, Discovery, KnowledgeConstructionState |
| `knowledge_craft_state` | joueur | — | interface 6, découvertes 1, quêtes 1, code commun 1 | OnCraftRecipeDiscovered, AchievementItem, EntityDetails, RecipeSelector, AchievementsButton, HeroNotifications, QueuedNotifications … (+2) |
| `knowledge_deployable_state` | joueur | — | découvertes 1, code commun 1 | Discovery, KnowledgeVehicleState |
| `knowledge_enemy_state` | joueur | — | découvertes 1, code commun 1, interface 1 | CreaturesScreen, Discovery, KnowledgeEnemyState |
| `knowledge_extract_state` | joueur | — | découvertes 1, code commun 1, interface 1 | EntityDetails, Discovery, KnowledgeExtractState |
| `knowledge_item_state` | joueur | — | interface 6, découvertes 1, quêtes 1, code commun 1 | OnItemAcquired, ItemConcept, ItemInstance, AchievementItem, ItemsScreen, AchievementsButton, HeroNotifications … (+2) |
| `knowledge_lore_state` | joueur | — | découvertes 1, code commun 1, interface 1 | KnowledgeScreen, KnowledgeLoreState, Discovery |
| `knowledge_npc_state` | joueur | — | découvertes 1, code commun 1 | Discovery, KnowledgeNpcState |
| `knowledge_paving_state` | joueur | — | interface 2, découvertes 1, code commun 1 | BuildingPavingTab, QueuedNotifications, Discovery, KnowledgePavingState |
| `knowledge_pillar_shaping_state` | joueur | — | découvertes 1, code commun 1, interface 1 | BuildingPillarShapingTab, Discovery, KnowledgePillarShapingState |
| `knowledge_resource_placement_state` | joueur | — | découvertes 1, interface 1 | EntityDetails, Discovery |
| `knowledge_resource_state` | joueur | — | interface 5, découvertes 1, code commun 1 | Discovery, AchievementItem, BuildingPlantingTab, ResourcesScreen, AchievementsButton, HeroNotifications, KnowledgeResourceState |
| `knowledge_ruins_state` | joueur | — | code commun 1 | KnowledgeRuinsState |
| `knowledge_secondary_state` | joueur | — | quêtes 2, interface 2, découvertes 1, code commun 1 | OnSecondaryKnowledgeGained, CompletionConditionListener, EntityDetails, TopCallToAction, Discovery, KnowledgeSecondaryState |
| `knowledge_vault_state` | joueur | — | code commun 1, interface 1 | CollectionScreen, KnowledgeVaultState |

## Données du jeu (93)

| Table | Abonnement | Bot | Lecteurs (fichiers) par usage | Principaux fichiers |
|---|---|---|---|---|
| `ability_custom_desc` | toute la table | oui | interface 9, action 2, code commun 1 | AbilityCustom, RequestManager, Hyperlinks, AbilityCustomInfo, CustomActionTooltip, CustomAction, InlineAbilityCustom … (+4) |
| `ability_unlock_desc` | toute la table | — | interface 4, code commun 2 | EmoteTooltip, ProspectingTooltip, ProgressionUnlockAction, ProgressionUnlocksList, AbilityUnlock, AbilityUnlockDesc |
| `achievement_desc` | toute la table | — | interface 9, code commun 3 | Hyperlinks, ItemInfo, AchievementItem, AchievementsOverviewTab, SkillTile, ChatTab, AchievementsButton … (+5) |
| `alert_desc` | toute la table | — | code commun 1, interface 1 | AlertModal, AlertDesc |
| `biome_desc` | toute la table | oui | interface 5, code commun 2, rendu 1 | FootprintRenderer, ItemInfo, ProspectingTooltip, EntityConcept, BiomesScreen, MinimapArea, BiomeDesc … (+1) |
| `buff_desc` | toute la table | oui | interface 8, code commun 4, action 3, quêtes 1 | AbilityBuildingActivateBuff, AbilityCustom, AbilityExtract, OnBuffTypeGained, EntityBuffVfx, EntityBuffsAndDebuffs, ItemInfo … (+10) |
| `buff_type_desc` | toute la table | oui | action 1, code commun 1 | AbilityExtract, BuffDesc |
| `building_buff_desc` | toute la table | — | action 1 | AbilityBuildingActivateBuff |
| `building_claim_desc` | toute la table | — | action 3, rendu 1, code commun 1 | FootprintRenderer, MouseHover, PlaceProjectSiteController, PseudoBuilding, BuildingClaim |
| `building_desc` | toute la table | — | interface 32, étiquettes 3D 9, code commun 6, action 4 | BuildingEntity, AbilityBuildingUpgrade, Discovery, OnBuildingOfTypeNearby, NearestBuildingOfTypeTracker, TextWildcards, FootprintRenderer … (+51) |
| `building_map_icon_desc` | toute la table | — | étiquettes 3D 2, code commun 1 | BuildingTrackers, Tracker, BuildingMapIconDesc |
| `building_portal_desc` | toute la table | — | action 1, code commun 1, interface 1 | AbilityBuildingUse, BuildingInfo, BuildingPortalDesc |
| `building_repairs_desc` | toute la table | — | interface 4, code commun 2, action 1 | AbilitySupplyClaim, CargoInfo, SuppliesDropContainer, SuppliesPurchaseOverlay, ShopInventoryView, BuildingRepairs, Item |
| `building_type_desc` | toute la table | oui | interface 5, code commun 2 | BuildingInfo, BuildingRequirement, StructuresScreen, Content, Requirements, BuildingDesc, BuildingType |
| `cargo_desc` | toute la table | oui | interface 37, action 7, code commun 6, animation 2 | AbilityCustom, AbilityExtract, AbilityFindTrades, AbilityPickUp, AbilityPlaceableInteract, PickUpCargoAnimator, SpawnCargoAnimator … (+46) |
| `character_stat_desc` | toute la table | — | code commun 4, interface 2, entités 1 | Player, ItemInfo, CharacterStatsExtensions, BuffDesc, CharacterStats, Item, PavingTileDesc |
| `claim_tech_desc` | toute la table | — | interface 15, code commun 2 | EntityStats, ClaimStatus, ClaimStatusEmpire, CancelResearchOverlay, Header, ResearchTile, ResearchTileTooltip … (+10) |
| `claim_tile_cost` | toute la table | — | code commun 1 | ClaimState |
| `climb_requirement_desc` | toute la table | — | action 1 | ClimbController |
| `clothing_desc` | toute la table | — | code commun 2, interface 1 | ShopInventoryView, CustomizationManager, Clothing |
| `collectible_desc` | toute la table | — | interface 30, code commun 7, rendu 2, action 2 | CrownEffects, EquipmentRendering, RequestManager, LocalPlayerAction, CharacterPreview, Hyperlinks, CollectibleConcept … (+34) |
| `combat_action_desc` | toute la table | oui | interface 6, action 3, entités 2, code commun 2 | EnemyEntity, Player, AbilityCombatAction, AbilityStageAttack, AttackAnimator, CombatManager, AttackHandler … (+10) |
| `construction_recipe_desc` | toute la table | — | interface 11, code commun 2, entités 1, son 1 | ProjectSiteEntity, RecipePerformanceAudio, OnMaterialsForBuildingGathered, PlayerActionController, BuildingInfo, EntityConstructionList, BuildProgressiveAction … (+11) |
| `contribution_loot_desc` | toute la table | — | interface 1 | CompendiumModalExtensions |
| `crafting_recipe_desc` | toute la table | oui | interface 18, code commun 3, action 2, animation 1 | AbilityCustom, CraftAnimator, RecipePerformanceAudio, Discovery, OnActiveCraftProgress, CraftHandler, RequestManager … (+21) |
| `deconstruction_recipe_desc` | toute la table | — | animation 1, son 1, action 1, code commun 1 | DeconstructAnimator, RecipePerformanceAudio, RequestManager, DeconstructTimedAction, DeconstructionRecipeDesc |
| `deployable_appearance_override_desc` | toute la table | — | code commun 3 | DeployableAppearanceOverrideDesc, DeployableDesc, DeployableState |
| `deployable_desc` | toute la table | — | interface 12, action 8, étiquettes 3D 5, code commun 3 | DeployableEntity, AbilityDeployableDeploy, AbilityDeployableDismount, AbilityDeployableMount, AbilityDeployableToggle, StoreVehicleAnimator, VisibleEntityManager … (+24) |
| `distant_visible_entity_desc` | toute la table | — | **personne** |  |
| `elevator_desc` | toute la table | — | rendu 1, code commun 1 | ElevatorRenderer, ElevatorDesc |
| `emote_desc` | toute la table | — | action 5, interface 5, animation 3, code commun 1 | AbilityEmote, AbilityFurnitureEmote, EmoteAnimator, PlayerAnimator, SetHomeAnimator, RequestManager, ChatCommands … (+7) |
| `empire_color_desc` | toute la table | — | interface 7, carte 2, code commun 2, rendu 1 | GlobalWorldMapRenderer, MapOverlayEmpires, EmpireEmblemMaterialCache, AbstractEmpireEmblem, StartEmpireOverlay, EmblemEditorModal, EmblemPreview … (+6) |
| `empire_icon_desc` | toute la table | — | interface 5, rendu 1, code commun 1 | EmpireEmblemMaterialCache, AbstractEmpireEmblem, StartEmpireOverlay, EmblemEditorModal, IconScreen, ShapeScreen, EmpireIconDesc |
| `empire_notification_desc` | toute la table | — | interface 3, code commun 2 | EmpireEventNotification, LootNotifications, QueuedNotifications, EmpireNotificationDesc, EmpireNotificationState |
| `empire_rank_desc` | toute la table | — | **personne** |  |
| `empire_supplies_desc` | toute la table | — | action 1, code commun 1 | AbilityWatchtowerStartSiege, EmpireSupplies |
| `empire_territory_desc` | toute la table | — | interface 2, code commun 1 | AuthoritiesState, RankUnlockInfo, EmpireTerritoryDesc |
| `enemy_desc` | toute la table | — | interface 13, étiquettes 3D 5, code commun 2, action 1 | PlayerActionController, Hyperlinks, CreatureConcept, CreatureInfo, AutoAttackAction, InlineEnemy, AutoAttackActionButton … (+14) |
| `environment_debuff_desc` | toute la table | — | code commun 2 | BuffDesc, EnvironmentDebuff |
| `equipment_desc` | toute la table | — | interface 7, action 4, code commun 2, rendu 1 | AbilityAddToToolbelt, AbilityEquip, AbilityRemoveFromToolbelt, AbilityUnequip, EquipmentRendering, ItemInfo, ActionPocket … (+7) |
| `extraction_recipe_desc` | toute la table | oui | interface 8, action 4, son 2, effets 2 | AbilityClearOnClaim, AbilityCustom, AbilityExtract, ExtractAnimator, RecipePerformanceAudio, ExtractionMaterial, Discovery … (+14) |
| `floating_platform_desc` | toute la table | — | action 3, rendu 1, code commun 1 | AbilityPavingAdd, FootprintRenderer, MouseHover, PseudoBuilding, FloatingPlatformDesc |
| `food_desc` | toute la table | oui | interface 5, action 2, code commun 2, entités 1 | Player, AbilityAddToActionBar, AbilityEat, OnFoodPickedUp, ItemInfo, ActionPocket, Listings … (+4) |
| `furniture_emote_desc` | toute la table | — | animation 1, action 1, code commun 1 | EmoteAnimator, RequestManager, FurnitureEmoteDescription |
| `gate_desc` | toute la table | — | rendu 1, code commun 1 | WallRenderer, GateDesc |
| `hexite_exchange_entry_desc` | toute la table | — | interface 1 | HexiteShards |
| `interior_environment_desc` | toute la table | — | caméra 1, code commun 1 | CameraController, InteriorEnvironment |
| `interior_instance_desc` | toute la table | — | action 3, caméra 2, ambiance 1, son 1 | AtmosphericManager, GroundMaterial, CameraController, WorldCameraState, InteriorMeshGenerator, PlaceProjectSiteController, PseudoPlaceable … (+3) |
| `interior_network_desc` | toute la table | — | code commun 1, interface 1 | CollapsingRuinNotification, InteriorDescriptor |
| `interior_portal_connections_desc` | toute la table | — | action 1, code commun 1, interface 1 | AbilityBuildingUse, BuildingInfo, InteriorPortalConnections |
| `interior_shape_desc` | toute la table | — | rendu 1, action 1, code commun 1, interface 1 | InteriorMeshGenerator, WorldPathFinder, BuildingInfo, InteriorShapes |
| `interior_spawn_desc` | toute la table | — | interface 1 | BuildingInfo |
| `item_conversion_recipe_desc` | toute la table | oui | interface 3, action 2, animation 1, son 1 | AbilityConvert, ConvertItemsAnimator, RecipePerformanceAudio, RequestManager, ConvertItemsTimedAction, ConvertContent, InventoryConvertItemInsetOverlay … (+1) |
| `item_desc` | toute la table | oui | interface 48, action 8, code commun 8, rendu 2 | Player, AbilityCustom, AbilityEat, AbilityExtract, AbilityFindTrades, AbilityPickUp, AbilityPlaceableInteract … (+59) |
| `item_list_desc` | toute la table | — | code commun 2 | ItemListDesc, ItemListPossibility |
| `knowledge_scroll_desc` | toute la table | — | interface 9, code commun 3, action 1 | AbilityRead, Hyperlinks, ItemInfo, InlineKnowledgeScroll, ChatTab, KnowledgeDetails, KnowledgeTag … (+6) |
| `knowledge_stat_modifier_desc` | toute la table | — | interface 1 | ProgressionUnlockAction |
| `loot_chest_desc` | toute la table | — | rendu 1, action 1, code commun 1, interface 1 | VisibleEntityManager, PlayerActionController, Find, LootChest |
| `loot_table_desc` | toute la table | — | interface 1 | Find |
| `npc_desc` | toute la table | oui | interface 7, code commun 2, étiquettes 3D 2, entités 1 | TravelerEntity, Portrait, BuyOrSellContent, TravelerTarget, Content, TravelerInfo, TravelerSelect … (+5) |
| `parameters_desc` | toute la table | — | interface 27, action 8, code commun 6, animation 4 | FloatingOriginManager, DeployableEntity, PetEntityPathfinding, Player, AbilityBuildingRepair, AbilityDeployableOpenStorage, DeathAnimator … (+46) |
| `pathfinding_desc` | toute la table | — | entités 2, action 2, code commun 2 | PathfindingDesc, MobileEntityBehavior, PetEntityPathfinding, PseudoDeployable, WorldPathFinder_Settings, DeployableDesc |
| `paving_tile_desc` | toute la table | — | interface 8, entités 3, action 2, son 1 | DeployableEntity, PetEntityPathfinding, Player, GroundMaterial, HexTileTerrainBuilder, RequestManager, PseudoPlaceable … (+9) |
| `pillar_shaping_desc` | toute la table | — | interface 5, terrain 1, action 1, code commun 1 | HexTileTerrainBuilder, RequestManager, PillarShapingConcept, EntityPillarShapingList, PillarShapingInfo, PillarShapingTimedAction, BuildingPillarShapingTab … (+1) |
| `placeable_desc` | toute la table | — | interface 7, étiquettes 3D 4, action 2, code commun 1 | AbilityPlaceablePlace, PseudoPlaceable, PlaceableConcept, PlaceableInteractProgressiveAction, PlaceablePlaceTimedAction, InfoScreen, PlaceablesScreen … (+6) |
| `placeable_group_desc` | toute la table | — | action 1, interface 1 | LocalPlayerAction, ItemInfo |
| `placeable_growth_desc` | toute la table | — | interface 1, étiquettes 3D 1 | PlaceableMethods, Label |
| `placeable_interaction_desc` | toute la table | — | action 2, animation 1, son 1, rendu 1 | AbilityCustom, PlaceableInteractAnimator, RecipePerformanceAudio, PlaceableInteractHandler, PlayerActionController, PlaceableInteractProgressiveAction, PlaceableInteractionDesc |
| `placeable_placement_desc` | toute la table | — | interface 3, action 1, animation 1, son 1 | AbilityPlaceablePlace, PlaceablePlaceAnimator, RecipePerformanceAudio, ItemInfo, PlaceablePlaceTimedAction, PlaceableMethods |
| `player_action_desc` | toute la table | — | action 1, code commun 1 | AbilityCombatAction, PlayerActionTypeExtension |
| `player_housing_desc` | toute la table | — | code commun 1 | PlayerHousingDesc |
| `premium_item_desc` | toute la table | — | interface 2 | Details, PremiumItems |
| `premium_service_desc` | toute la table | — | interface 2 | Details, Services |
| `prospecting_desc` | toute la table | — | interface 8, action 2, entités 1, animation 1 | Player, AbilityProspect, ProspectAnimator, RequestManager, ProspectingTooltip, ProspectAction, AbilityItem … (+6) |
| `quest_chain_desc` | toute la table | — | interface 8, quêtes 1, code commun 1 | QuestChainManager, Hyperlinks, QuestLogButton, Content, Info, QuestLogModal, RewardsPanel … (+3) |
| `quest_stage_desc` | toute la table | — | quêtes 1, code commun 1, interface 1 | OnNpcDialogue, QuestItemHandInConfirmationModal, QuestStageDesc |
| `resource_clump_desc` | toute la table | — | interface 2, code commun 1 | ProgressionUnlockAction, ProgressionUnlocksList, ResourceClumpDesc |
| `resource_desc` | toute la table | oui | interface 17, code commun 7, action 4, rendu 2 | AbilityCheatDespawnResource, TextWildcards, FootprintRenderer, ExtractHandler, PlayerActionClientValidation, PlayerActionController, PseudoResource … (+25) |
| `resource_placement_recipe_desc` | toute la table | — | interface 6, code commun 2, son 1, rendu 1 | RecipePerformanceAudio, ProjectSiteAdvanceProjectHandler, PlayerActionController, EntityResourcePlacementList, ResourceInfo, BuildProgressiveAction, BuildingPlantingTab … (+4) |
| `secondary_knowledge_desc` | toute la table | — | interface 4 | CollectibleInfo, ItemInfo, ProgressionUnlockAction, ProgressionUnlocksList |
| `skill_desc` | toute la table | oui | interface 39, action 6, code commun 4, effets 1 | AbilityAddToToolbelt, AbilityEquip, AbilityExtract, AbilityPlaceablePlace, AbilityRemoveFromToolbelt, PlayerActionClientValidation, LevelUpEffectManager … (+44) |
| `skill_level_knowledge_desc` | toute la table | — | interface 1 | ProgressionUnlocksList |
| `teleport_item_desc` | toute la table | — | action 1, code commun 1 | AbilityTeleportFromItem, TeleportItem |
| `terraform_recipe_desc` | toute la table | — | interface 3, son 1, rendu 1, code commun 1 | RecipePerformanceAudio, TerraformHandler, TerraformProgressiveAction, Controls, DigSiteModal, TerraformRecipeDesc |
| `tool_desc` | toute la table | oui | interface 9, code commun 3, quêtes 2, rendu 2 | OnItemOfTierObtained, OnToolEnteredToolbelt, EquipmentRendering, RepairBuildingHandler, ItemInfo, Pocket, Tooltip … (+9) |
| `tool_type_desc` | toute la table | oui | interface 13, code commun 6, action 4, animation 2 | AbilityExtract, AbilityPlaceablePlace, ExtractAnimator, TerraformAnimator, CraftHandler, MouseHover, PlayerActionClientValidation … (+18) |
| `traveler_task_desc` | toute la table | oui | interface 2, code commun 1 | TravelerTarget, Task, TravelerTaskDesc |
| `traveler_trade_order_desc` | toute la table | — | interface 8, code commun 2 | Listings, CargoInfo, ItemInfo, BarterShopListing, BuyOrSellContent, Buy, Sell … (+3) |
| `wall_desc` | toute la table | — | rendu 1, code commun 1 | WallRenderer, WallDesc |
| `weapon_desc` | toute la table | — | interface 7, code commun 4, action 2, entités 1 | Player, AbilityAddToToolbelt, EquipmentRendering, PlayerActionController, ItemInfo, CombatTooltip, AutoAttackAction … (+8) |
| `weapon_type_desc` | toute la table | — | interface 4, code commun 3, action 1 | AbilityAddToToolbelt, ItemInfo, CombatTooltip, AbilitiesCombatTab, CombatActionButton, CombatAction, Item … (+1) |
| `wind_dbg_desc` | toute la table | — | code commun 1 | WindSystem |
| `wind_params_desc` | toute la table | — | code commun 1, rendu 1 | WindMapOverlayManager, WindSystem |

## Lues par un abonnement à part ou jamais reçues (14)

| Table | Abonnement | Bot | Lecteurs (fichiers) par usage | Principaux fichiers |
|---|---|---|---|---|
| `empire_blacklist_state` |  | — | interface 1 | BlacklistScreen |
| `enemy_ai_params_desc` |  | — | code commun 2, interface 2 | ProgressionUnlockAction, ProgressionUnlocksList, Enemy, EnemyAiParamsDesc |
| `growth_state` |  | — | étiquettes 3D 1 | Label |
| `knowledge_scroll_type_desc` |  | — | code commun 1 | KnowledgeScrollType |
| `player_housing_evict_player_timer` |  | — | interface 3, code commun 1 | EvictionCountdown, TopCallToAction, TenantTile, PlayerHousingEvictPlayerTimer |
| `player_lowercase_username_state` |  | — | interface 10, code commun 1 | PortraitImage, ChatTab, AddMemberOverlay, BlacklistPlayerOverlay, NewPermission, InviteMemberOverlay, NewFriendOverlay … (+3) |
| `player_queue_state` |  | — | interface 2 | QueueOverlay, TitleScreen |
| `previous_empire_name` |  | — | interface 1 | StartEmpireOverlay |
| `previous_player_skills` |  | — | quêtes 1 | PromptForSkillRecovery |
| `previous_username` |  | — | interface 1 | Content |
| `signed_in_player_state` |  | oui | interface 2 | FriendsList, ChatTab |
| `storage_log_state` |  | — | interface 1 | StorageLogList |
| `user_moderation_state` |  | — | code commun 1 | UserModerationState |
| `user_region_state` |  | oui | démarrage 1, interface 1 | FriendsList, GameInitializer |

Abonnements à part : `player_queue_state` (`GameInitializer.cs:243`), `user_region_state` (`GameInitializer.cs:291`), `storage_log_state` (`StorageLogList.cs:40`), `empire_blacklist_state` (`BlacklistScreen.cs:55`), `player_housing_evict_player_timer` (`StateManager.cs:41`), `previous_*` (`PromptForSkillRecovery.cs:27`, `StartEmpireOverlay.cs:43`, `PlayerUsername/Content.cs:43`). Les autres tables de cette liste : aucun abonnement trouvé, code ancien ou lecture vide (à vérifier).

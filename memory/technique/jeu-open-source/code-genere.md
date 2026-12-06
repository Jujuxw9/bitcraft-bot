# Code généré : tables et reducers (module de région et module global)

Source : `Assets/_Project/autogen/` (module de région, `idc-N`) et `autogen-global/` (module global, `idc-global`), fichiers `*.g.cs` produits par SpacetimeDB. Liste extraite par script le 06/12 (noms `RemoteTableName` et `ReducerName`), sans relire chaque fichier.

- Région : **544 tables** (237 tables `*_desc` de données statiques, 307 autres) et **780 reducers**.
- Global : **468 tables** et **423 reducers**. 429 tables portent le même nom dans les deux modules.
- Le client ne fait qu'appeler ces reducers ; le bot, lui, n'en appelle **aucun** (D-039 : lecture seule). Liste utile pour savoir quelles tables lire et comment le jeu nomme ses actions.
- Index : chaque table générée déclare ses index (unique ou B-tree). Ex. `resource_state` : unique sur `entity_id`, B-tree sur `resource_id`. Un abonnement filtré sur une colonne indexée est moins coûteux (cf. D-071, `chunk_index`).
- Suite : [code-genere-reducers.md](code-genere-reducers.md) (reducers) et [code-genere-global.md](code-genere-global.md) (module global).

## Tables du module de région

### Tables d'état et autres (307)

- **active** (3) : `active_buff_state`, `active_connection_state`, `active_environment_buff_state`
- **admin** (3) : `admin_broadcast`, `admin_clear_resource_timer`, `admin_restore_player_state_timer`
- **attack** (6) : `attack_event`, `attack_impact_event`, `attack_impact_timer`, `attack_impact_timer_migrated`, `attack_outcome_state`, `attack_timer`
- **building** (7) : `building_buff_activate_event`, `building_decay_loop_timer`, `building_deconstruct_start_event`, `building_despawn_timer`, `building_nickname_state`, `building_repair_start_event`, `building_state`
- **claim** (12) : `claim_local_state`, `claim_local_supply_security_threshold_state`, `claim_lowercase_name_state`, `claim_member_state`, `claim_recruitment_state`, `claim_resupply_start_event`, `claim_state`, `claim_tech_state`, `claim_tech_unlock_timer`, `claim_tile_cost`, `claim_tile_state`, `claim_treasury_event`
- **combat** (3) : `combat_dimension_state`, `combat_immunity_state`, `combat_state`
- **craft** (4) : `craft_completed_event`, `craft_continue_start_event`, `craft_event`, `craft_initiate_start_event`
- **crumb** (5) : `crumb_tail_cleanup_timer`, `crumb_trail_contribution_lock_state`, `crumb_trail_contribution_spent_state`, `crumb_trail_exposed_state`, `crumb_trail_state`
- **deployable** (9) : `deployable_collectible_state`, `deployable_deploy_start_event`, `deployable_disembark_event`, `deployable_dismount_timer`, `deployable_mount_event`, `deployable_move_event`, `deployable_state`, `deployable_state_v2`, `deployable_store_start_event`
- **dropped** (3) : `dropped_inventory_despawn_timer`, `dropped_inventory_ownership_timer`, `dropped_inventory_state`
- **duel** (3) : `duel_agent_timer`, `duel_despawn_timer`, `duel_state`
- **empire** (9) : `empire_chunk_state`, `empire_lowercase_name_state`, `empire_node_siege_state`, `empire_node_state`, `empire_player_data_state`, `empire_rank_state`, `empire_resupply_node_start_event`, `empire_settlement_state`, `empire_state`
- **enemy** (7) : `enemy_despawn_event`, `enemy_despawn_timer`, `enemy_mob_monitor_state`, `enemy_move_event`, `enemy_regen_loop_timer`, `enemy_scaling_state`, `enemy_state`
- **extract** (4) : `extract_event`, `extract_outcome_state`, `extract_outcome_state_v1`, `extract_start_event`
- **inter** (8) : `inter_module_message`, `inter_module_message_counter`, `inter_module_message_errors`, `inter_module_message_v2`, `inter_module_message_v3`, `inter_module_message_v4`, `inter_module_message_v5`, `inter_module_response_message_counter`
- **interior** (4) : `interior_collapse_trigger_state`, `interior_player_count_state`, `interior_set_collapsed_timer`, `interior_spawned_resource_state`
- **knowledge** (20) : `knowledge_achievement_state`, `knowledge_battle_action_state`, `knowledge_building_state`, `knowledge_cargo_state`, `knowledge_claim_state`, `knowledge_construction_state`, `knowledge_craft_state`, `knowledge_deployable_state`, `knowledge_enemy_state`, `knowledge_extract_state`, `knowledge_item_state`, `knowledge_lore_state`, `knowledge_npc_state`, `knowledge_paving_state`, `knowledge_pillar_shaping_state`, `knowledge_resource_placement_state`, `knowledge_resource_state`, `knowledge_ruins_state`, `knowledge_secondary_state`, `knowledge_vault_state`
- **loot** (3) : `loot_chest_despawn_timer`, `loot_chest_spawn_timer`, `loot_chest_state`
- **pillar** (3) : `pillar_shaping_destroy_start_event`, `pillar_shaping_place_pillar_start_event`, `pillar_shaping_state`
- **placeable** (4) : `placeable_growth_timer`, `placeable_interact_start_event`, `placeable_place_start_event`, `placeable_state`
- **player** (34) : `player_action_state`, `player_climb_start_event`, `player_death_event`, `player_death_start_event`, `player_death_timer`, `player_housing_customization_state`, `player_housing_evict_player_timer`, `player_housing_income_loop_timer`, `player_housing_moving_cost_state`, `player_housing_state`, `player_lowercase_username_state`, `player_move_event`, `player_note_state`, `player_notification_event`, `player_prefs_state`, `player_queue_state`, `player_regen_loop_timer`, `player_region_transfer_event`, `player_report_state`, `player_report_state_timestamp`, `player_session_log`, `player_session_log_cleanup_loop_timer`, `player_set_name_outcome_event`, `player_settings_state`, `player_signed_out_event`, `player_state`, `player_teleport_event`, `player_teleport_home_start_event`, `player_teleport_waystone_start_event`, `player_timestamp_state`, `player_use_elevator_timer`, `player_username_state`, `player_vote_conclude_timer`, `player_vote_state`
- **previous** (3) : `previous_empire_name_state`, `previous_player_skills_state`, `previous_player_username_state`
- **region** (7) : `region_connection_info`, `region_control_info`, `region_exploration_info`, `region_moderation_config_state`, `region_population_info`, `region_popuplation_loop_timer`, `region_sign_in_parameters`
- **rent** (3) : `rent_collector_loop_timer`, `rent_evict_timer`, `rent_state`
- **resource** (6) : `resource_count`, `resource_depleted_event`, `resource_growth_timer`, `resource_health_state`, `resource_spawn_timer`, `resource_state`
- **trade** (3) : `trade_order_state`, `trade_session_loop_timer`, `trade_session_state`
- **traveler** (3) : `traveler_task_credit_state`, `traveler_task_loop_timer`, `traveler_task_state`
- **user** (4) : `user_authentication_state`, `user_moderation_state`, `user_previous_region_state`, `user_state`
- **world** (3) : `world_entity_placement_results`, `world_region_name_state`, `world_region_state`
- **autres en « a »** (8) : `a_i_debug_state`, `ability_state`, `action_bar_state`, `action_state`, `alert_state`, `attached_herds_state`, `auto_claim_state`, `auto_logout_loop_timer`
- **autres en « b »** (5) : `bank_state`, `barter_stall_inventory_event`, `barter_stall_state`, `blocked_identity`, `buy_order_state`
- **autres en « c »** (7) : `character_stats_state`, `chat_cleanup_timer`, `chat_message_state`, `closed_listing_state`, `collect_stats_timer`, `config`, `contribution_state`
- **autres en « d »** (7) : `day_night_loop_timer`, `destroy_dimension_network_timer`, `developer`, `dimension_description_state`, `dimension_network_state`, `distant_visible_entity`, `dungeon_state`
- **autres en « e »** (10) : `emote_start_event`, `end_grace_period_timer`, `entity_attack_start_event`, `environment_debuff_loop_timer`, `equipment_preset_state`, `equipment_state`, `experience_state`, `exploration_chunks_state`, `exploration_chunks_state_v2`, `exposed_breadcrumbs`
- **autres en « f »** (2) : `footprint_tile_state`, `force_generate_types`
- **autres en « g »** (5) : `gated_features`, `global_search_state`, `globals`, `growth_loop_timer`, `growth_state`
- **autres en « h »** (3) : `health_state`, `herd_state`, `hide_deployable_timer`
- **autres en « i »** (3) : `identity_role`, `inventory_state`, `item_convert_start_event`
- **autres en « l »** (4) : `light_source_state`, `location_cache`, `location_state`, `lost_items_state`
- **autres en « m »** (8) : `market_trade_event`, `marketplace_state`, `migration_achievements_params`, `migration_building_desc_params`, `mobile_entity_state`, `moderation_action_log_entry`, `mounting_state`, `move_validation_strike_counter_state`
- **autres en « n »** (2) : `npc_ai_loop_timer`, `npc_state`
- **autres en « o »** (2) : `on_durability_zero_timer`, `onboarding_state`
- **autres en « p »** (15) : `partial_experience_state`, `passive_craft_state`, `passive_craft_timer`, `paved_tile_state`, `paving_destroy_tile_start_event`, `paving_place_tile_start_event`, `permission_state`, `portal_state`, `progressive_action_state`, `project_site_advance_project_start_event`, `project_site_state`, `prospect_start_event`, `prospecting_participants`, `prospecting_state`, `public_progressive_action_state`
- **autres en « q »** (1) : `quest_chain_state`
- **autres en « r »** (8) : `refresh_player_knowledges_timer`, `regional_bank_state`, `reset_chunk_index_timer`, `reset_mobile_entity_timer`, `resources_log`, `resources_regen_loop_timer`, `respawn_resource_in_chunk_timer`, `rez_sick_long_term_state`
- **autres en « s »** (15) : `satiation_state`, `sell_order_state`, `server_identity`, `server_teleport_event`, `set_home_event`, `signed_in_player_state`, `single_resource_clump_info`, `sleep_event`, `staged_claim_tile_cost`, `stamina_state`, `starving_loop_timer`, `starving_player_state`, `storage_log_cleanup_loop_timer`, `storage_log_state`, `sytem_chat_broadcast_timer`
- **autres en « t »** (12) : `target_state`, `targetable_state`, `teleport_player_timer`, `teleportation_energy_regen_loop_timer`, `teleportation_energy_state`, `terraform_progress_state`, `terraform_start_event`, `terrain_chunk_state`, `the_great_placeholder_table`, `threat_state`, `toolbar_state`, `transfer_player_timer`
- **autres en « u »** (2) : `unclaimed_collectibles_state`, `unclaimed_shards_state`
- **autres en « v »** (1) : `vault_state`
- **autres en « w »** (1) : `waystone_state`

### Tables de données statiques `*_desc` (237)

- **building** (9) : `building_buff_desc`, `building_claim_desc`, `building_desc`, `building_function_type_mapping_desc`, `building_map_icon_desc`, `building_portal_desc`, `building_repairs_desc`, `building_spawn_desc`, `building_type_desc`
- **construction** (4) : `construction_recipe_desc`, `construction_recipe_discovery_cargo_desc`, `construction_recipe_discovery_item_desc`, `construction_recipe_discovery_knowledge_desc`
- **crafting** (4) : `crafting_recipe_desc`, `crafting_recipe_discovery_cargo_desc`, `crafting_recipe_discovery_item_desc`, `crafting_recipe_discovery_knowledge_desc`
- **empire** (6) : `empire_color_desc`, `empire_icon_desc`, `empire_notification_desc`, `empire_rank_desc`, `empire_supplies_desc`, `empire_territory_desc`
- **enemy** (3) : `enemy_ai_params_desc`, `enemy_desc`, `enemy_scaling_desc`
- **interior** (8) : `interior_environment_desc`, `interior_instance_desc`, `interior_network_desc`, `interior_portal_connections_desc`, `interior_shape_desc`, `interior_spawn_desc`, `interior_spawn_destroy_trigger_desc`, `interior_spawn_random_group_desc`
- **item** (3) : `item_conversion_recipe_desc`, `item_desc`, `item_list_desc`
- **knowledge** (3) : `knowledge_scroll_desc`, `knowledge_scroll_type_desc`, `knowledge_stat_modifier_desc`
- **loot** (3) : `loot_chest_desc`, `loot_rarity_desc`, `loot_table_desc`
- **paving** (4) : `paving_recipe_discovery_cargo_desc`, `paving_recipe_discovery_item_desc`, `paving_recipe_discovery_knowledge_desc`, `paving_tile_desc`
- **pillar** (4) : `pillar_shaping_desc`, `pillar_shaping_recipe_discovery_cargo_desc`, `pillar_shaping_recipe_discovery_item_desc`, `pillar_shaping_recipe_discovery_knowledge_desc`
- **placeable** (5) : `placeable_desc`, `placeable_group_desc`, `placeable_growth_desc`, `placeable_interaction_desc`, `placeable_placement_desc`
- **quest** (3) : `quest_chain_desc`, `quest_drop_desc`, `quest_stage_desc`
- **resource** (7) : `resource_clump_desc`, `resource_desc`, `resource_growth_recipe_desc`, `resource_placement_recipe_desc`, `resource_placement_recipe_discovery_cargo_desc`, `resource_placement_recipe_discovery_item_desc`, `resource_placement_recipe_discovery_knowledge_desc`
- **staged** (109) : `staged_ability_custom_desc`, `staged_ability_unlock_desc`, `staged_achievement_desc`, `staged_alert_desc`, `staged_biome_desc`, `staged_buff_desc`, `staged_buff_type_desc`, `staged_building_buff_desc`, `staged_building_claim_desc`, `staged_building_desc`, `staged_building_map_icon_desc`, `staged_building_portal_desc`, `staged_building_repairs_desc`, `staged_building_spawn_desc`, `staged_building_type_desc`, `staged_cargo_desc`, `staged_character_stat_desc`, `staged_chest_rarity_desc`, `staged_claim_tech_desc`, `staged_climb_requirement_desc`, `staged_clothing_desc`, `staged_collectible_desc`, `staged_combat_action_desc`, `staged_combat_action_multi_hit_desc`, `staged_construction_recipe_desc`, `staged_contribution_loot_desc`, `staged_crafting_recipe_desc`, `staged_deconstruction_recipe_desc`, `staged_deployable_appearance_override_desc`, `staged_deployable_desc`, `staged_distant_visible_entity_desc`, `staged_elevator_desc`, `staged_emote_desc`, `staged_empire_colors_desc`, `staged_empire_icon_desc`, `staged_empire_notification_desc`, `staged_empire_rank_desc`, `staged_empire_supplies_desc`, `staged_empire_territory_desc`, `staged_enemy_ai_params_desc`, `staged_enemy_desc`, `staged_enemy_scaling_desc`, `staged_environment_debuff_desc`, `staged_equipment_desc`, `staged_equipment_preset_knowledge_desc`, `staged_extraction_recipe_desc`, `staged_floating_platform_desc`, `staged_food_desc`, `staged_furniture_emote_desc`, `staged_gate_desc`, `staged_hexite_exchange_entry_desc`, `staged_interior_environment_desc`, `staged_interior_instance_desc`, `staged_interior_network_desc`, `staged_interior_portal_connections_desc`, `staged_interior_shape_desc`, `staged_interior_spawn_desc`, `staged_interior_spawn_destroy_trigger_desc`, `staged_interior_spawn_random_group_desc`, `staged_item_conversion_recipe_desc`, `staged_item_desc`, `staged_item_list_desc`, `staged_knowledge_scroll_desc`, `staged_knowledge_scroll_type_desc`, `staged_knowledge_stat_modifier_desc`, `staged_loot_chest_desc`, `staged_loot_rarity_desc`, `staged_loot_table_desc`, `staged_npc_desc`, `staged_onboarding_reward_desc`, `staged_parameters_desc`, `staged_pathfinding_desc`, `staged_paving_tile_desc`, `staged_pillar_shaping_desc`, `staged_placeable_desc`, `staged_placeable_group_desc`, `staged_placeable_growth_desc`, `staged_placeable_interaction_desc`, `staged_placeable_placement_desc`, `staged_player_action_desc`, `staged_player_housing_desc`, `staged_premium_item_desc`, `staged_premium_service_desc`, `staged_private_parameters_desc`, `staged_prospecting_desc`, `staged_quest_chain_desc`, `staged_quest_drop_desc`, `staged_quest_stage_desc`, `staged_reserved_name_desc`, `staged_resource_clump_desc`, `staged_resource_desc`, `staged_resource_growth_recipe_desc`, `staged_resource_placement_recipe_desc`, `staged_secondary_knowledge_desc`, `staged_skill_desc`, `staged_skill_level_knowledge_desc`, `staged_stage_rewards_desc`, `staged_targeting_matrix_desc`, `staged_teleport_item_desc`, `staged_terraform_recipe_desc`, `staged_tool_desc`, `staged_tool_type_desc`, `staged_traveler_task_desc`, `staged_traveler_task_knowledge_requirement_desc`, `staged_traveler_trade_order_desc`, `staged_wall_desc`, `staged_weapon_desc`, `staged_weapon_type_desc`, `staged_wind_params_desc`
- **traveler** (3) : `traveler_task_desc`, `traveler_task_knowledge_requirement_desc`, `traveler_trade_order_desc`
- **autres en « a »** (4) : `ability_custom_desc`, `ability_unlock_desc`, `achievement_desc`, `alert_desc`
- **autres en « b »** (3) : `biome_desc`, `buff_desc`, `buff_type_desc`
- **autres en « c »** (10) : `cargo_desc`, `character_stat_desc`, `chest_rarity_desc`, `claim_tech_desc`, `climb_requirement_desc`, `clothing_desc`, `collectible_desc`, `combat_action_desc`, `combat_action_multi_hit_desc`, `contribution_loot_desc`
- **autres en « d »** (4) : `deconstruction_recipe_desc`, `deployable_appearance_override_desc`, `deployable_desc`, `distant_visible_entity_desc`
- **autres en « e »** (6) : `elevator_desc`, `emote_desc`, `environment_debuff_desc`, `equipment_desc`, `equipment_preset_knowledge_desc`, `extraction_recipe_desc`
- **autres en « f »** (3) : `floating_platform_desc`, `food_desc`, `furniture_emote_desc`
- **autres en « g »** (1) : `gate_desc`
- **autres en « h »** (1) : `hexite_exchange_entry_desc`
- **autres en « n »** (1) : `npc_desc`
- **autres en « o »** (1) : `onboarding_reward_desc`
- **autres en « p »** (9) : `parameters_desc`, `parameters_player_move_desc`, `pathfinding_desc`, `player_action_desc`, `player_housing_desc`, `premium_item_desc`, `premium_service_desc`, `private_parameters_desc`, `prospecting_desc`
- **autres en « r »** (1) : `reserved_name_desc`
- **autres en « s »** (5) : `secondary_knowledge_desc`, `single_resource_to_clump_desc`, `skill_desc`, `skill_level_knowledge_desc`, `stage_rewards_desc`
- **autres en « t »** (5) : `targeting_matrix_desc`, `teleport_item_desc`, `terraform_recipe_desc`, `tool_desc`, `tool_type_desc`
- **autres en « w »** (5) : `wall_desc`, `weapon_desc`, `weapon_type_desc`, `wind_dbg_desc`, `wind_params_desc`

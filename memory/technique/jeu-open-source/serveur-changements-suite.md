# Serveur : suite (déplacement, récolte, visibilité, agents, tables) — agent 6, 06/12

Début : [serveur-changements.md](serveur-changements.md). Même source (commit `2b54b02`, `BitCraftServer/packages/game/src/`). Valeurs chiffrées « Parameters » = fichier `Assets/_Project/StaticData/ScriptableObjects/Parameters/Parameters_Params.asset` du dépôt : **valeurs du dépôt, serveur en ligne à vérifier**.

## 6. Déplacement (`handlers/player/player_move.rs`, `reducer_helpers/move_validation_helpers.rs`)

Le bot n'envoie aucun déplacement : c'est le jeu. Ce qui suit explique ce que le serveur accepte et ce que `mobile_entity_state` contient.

- Requête `PlayerMoveRequest` : `origin`, `destination` (coordonnées flottantes), `duration`, `timestamp` (heure du **client**, ms), `move_type`, `is_rp_walk`.
- Refusé si : joueur mort (`check_incapacitated`), monté sur un véhicule (« Can't walk while in a deployable »), origine ou destination hors du monde (`move_player_and_explore`), destination hors de l'intérieur praticable (dimension d'intérieur), dénivelé > 6 en changeant de morceau (« Origin elevation mismatch »), dimension qui ne colle pas.
- Heure : la requête ne peut pas être plus de **1 s dans le futur** ni plus de **8 s dans le passé** par rapport à l'heure serveur, ni antérieure à l'heure déjà enregistrée dans `mobile_entity_state`. Le jeu se resynchronise sur « Invalid timestamp » (`ServerTime.ResyncTime`).
- Limites « grossières » par segment : durée de 0 à 100 s, longueur (origine → destination) ≤ 7 cases, écart avec la position connue ≤ 7 cases, vitesse ≤ 100.
- Contrôle de vitesse : temps écoulé depuis la dernière position ≥ 0,9 × temps de trajet − 0,05 s, avec la vitesse du sol sous le joueur (Parameters `defaultSpeed` : sol 18, lac 11, rivière 11, océan 9, biome océan 9, marais 11 ; × `MovementMultiplier` du personnage ; × 2 pour les transitions `move_type > 2` ; modifié par les dalles). En dessous de 5 cases de profondeur d'eau, le sol compte comme « sol ».
- Sanction : un compteur d'infractions (`move_validation_strike_counter_state`, table privée) avec fenêtre en secondes et nombre maximal tirés de `private_parameters_desc` (**non publique, valeurs à vérifier**). Au-delà : refus + remise du joueur à sa dernière position par `reset_mobile_entity_timer` (téléportation arrière).
- Les véhicules (`deployable_move`) ont leur propre vitesse (`deployable_desc.speed`).
- Téléportation (`player_teleport_home`, `player_teleport_waystone`, `player_use_elevator`, `portal_enter`) : action en deux temps (`*_start_event`), temps de canalisation 7 s (home et waystone), énergie `teleportation_energy_state` ; téléportations imposées par le serveur : `server_teleport_event` avec raison (effondrement de ruine, mort, objet de téléportation, logement…).
- Changement de région (`player_region_crossover`) : possible seulement en surface et à ≤ 10 grandes cases d'un bord (Parameters `regionCrossoverDistanceLargeTiles`). Le personnage change de **module de région** : le bot doit lire `user_region_state` (global) et se reconnecter à la bonne région ; événement `player_region_transfer_event {player_entity_id, new_region_index}`.
- `mobile_entity_state` : `location_x/z` (départ), `destination_x/z`, `timestamp` (début du segment, ms), `is_walking`, `chunk_index`, `dimension`. La position réelle à l'instant t se déduit du segment (départ → destination à la vitesse du sol) : c'est ce que fait le bot.

## 7. Récolte (`handlers/player/extract.rs`)

Deux appels : `extract_start` (« à blanc » : valide, démarre l'action, enregistre `PlayerActionState` avec `duration`) puis `extract` (le **coup** : endurance, outil, dégâts). Le BotClient officiel fait pareil : start, attend la durée, extract.

Durée d'un coup : `recipe.time_requirement / (GatheringSpeed + vitesse du métier − 1)` secondes.

Conditions (dans l'ordre du code) :
1. Pas mort ; joueur connecté (connexion la plus récente).
2. **Cadence** : à l'`extract`, depuis le début de l'action, temps écoulé ≥ **95 %** de `duration` : accepté. Entre **80 % et 95 %** : accepté mais compte une « infraction » (mêmes compteur et limites que le déplacement). **< 80 %** : refus « Tried to Extract too quickly » (résultat `TimingFail`). Le temps est mesuré avec les `timestamp` des requêtes (clients), eux-mêmes bornés par l'heure serveur (−8 s / +1 s).
3. Endurance : `stamina ≥ recipe.stamina_requirement` et elle est **déduite à chaque coup réel** (même si le niveau est insuffisant, voir 6).
4. Cible : la ressource existe, pas déjà épuisée, bon `resource_id`. Verrou de « contribution » pour les trésors de piste (il faut avoir participé).
5. Pas en eau profonde (`player_should_swim`) sans véhicule (« Action disallowed while swimming »).
6. **Distance** : distance (en petites cases) du joueur à la case de la ressource ≤ `recipe.range + rayon du véhicule + 1`. Si la ressource a une empreinte, c'est la case d'empreinte (hors périmètre) la plus proche qui compte.
7. Permission d'usage sur la colonie / de l'empire de la case.
8. **Outil** : `ToolDesc::get_required_tool` : un outil du bon type et du bon niveau sur la **ceinture** (« You must have … on your toolbelt »). Sans outil : seulement si `allow_use_hands` (puissance 1). Puissance du coup = puissance de l'outil + puissance du métier. `tool_durability_lost` retiré à chaque coup.
9. **Niveau** : si `niveau du métier < niveau requis de la ressource`, le coup « réussit » sans dégât (`damage = 0`) : l'endurance est quand même consommée.
10. Savoirs requis / bloquants, empire, objets consommés (`consumed_item_stacks`, avec chance), **nouveau 04/12** : buffs requis (`required_buffs`).
11. Effet : dégâts = arrondi(puissance × multiplicateur de critique) ; santé de la ressource (`resource_health_state`) diminuée ; expérience ∝ dégâts de base ; produits tirés par `roll(dégâts)` ; à 0 de santé : événement `resource_depleted_event`, suppression, éventuel remplaçant (`produce_offspawn`). Tables écrites : `extract_outcome_state` (dernier coup : cible, dégâts, critique, heure) et événement `extract_event`.
- Le code ne contrôle pas que le joueur soit à l'arrêt (à vérifier côté client : le jeu peut l'imposer).

## 8. Visibilité des tables, abonnements, limites

- **Tables** (comptage par script, hors tables partagées par lien) : région `game` = 323 publiques, 105 privées ; global = 21 publiques, 19 privées ; plus le schéma partagé (identique). Les tables **statiques** `…_desc` et les **événements** sont publics.
- **Privées utiles à savoir** (le bot ne peut pas les lire) : `player_timestamp_state` (dernière activité), `active_connection_state`, `user_authentication_state`, `resource_count`, `move_validation_strike_counter_state`, `private_parameters_desc`, `parameters_player_move_desc`, `config` (agents actifs, env), `player_session_log`, `starving_player_state`, `crumb_trail_state`, `resources_log` (cibles de population), `blocked_identity`, `developer`, tables de modération.
- **Filtres par joueur (RLS, `client_visibility_filter`)** : 3 seulement, dans le global (`game/filters.rs`) : messages privés `direct_message_state` (si on est l'expéditeur, puis si on est le destinataire) ; `chat_message_state` visible seulement si on a un droit de lecture sur le canal (`chat_channel_permission_state`, rang ≥ 2 et ≠ 4). C'est pourquoi le bot lit ses chats avec un simple `SELECT`.
- **Vues par joueur** (`#[view]`, publiques mais filtrées par l'appelant) : `prospecting_participants`, `exposed_breadcrumbs` (région) ; `previous_username`, `previous_empire_name`, `previous_player_skills` (global).
- **« Loin du joueur »** : aucune règle serveur dans ce code. C'est le **jeu** qui limite ses abonnements : 3 × 3 morceaux (1 morceau de rayon) pour les entités, 5 × 5 pour le terrain et pour les entités à grande empreinte, et un anneau (rayon 2) pour `distant_visible_entity`. Un morceau = 32 × 32 grandes cases = 96 × 96 petites cases. Table `distant_visible_entity` (entity_id, chunk_index) : liste les ressources et bâtiments voulus « visibles de loin » (`DistantVisibleEntityDesc`), remplie à l'apparition.
- **Limite d'abonnement** : rien dans le dépôt (ni « 20 millions », ni constante). Ce que le dépôt montre : (a) le jeu et tous les services filtrent par **`chunk_index` indexé**, une requête **par morceau** (commentaire du `BotSubscriptions.cs` : SpacetimeDB regroupe les abonnements identiques, les plages ne sont pas regroupées) ; (b) l'erreur « Estimated cardinality … exceeds limit » vue par le bot le 26/11 vient de l'hébergeur ; (c) l'index ajouté le 27/11 sur `distant_visible_entity.chunk_index` sert à ce contrôle. Limite exacte : **à vérifier**.
- Index utiles pour un filtre : `location_state` (`chunk_index`, `x+z+chunk_index`), `mobile_entity_state` (`chunk_index`, `dimension`), `player_action_state` (`entity_id`, `chunk_index`), `progressive_action_state` (`owner_entity_id`, `building_entity_id`), `target_state` (`target_entity_id`), `resource_state` (`resource_id`), `user_state` (`entity_id`), `ability_state`/`action_state`/`toolbar_state`/`lost_items_state` (`owner_entity_id`), `alert_state` (`player_entity_id`), `enemy_state` (`herd_entity_id`).

## 9. Agents du serveur (`agents/`, 21 fichiers côté région + 3 côté global)

Tous exigent l'identité du serveur ou un admin, et ne tournent que si `config.agents_enabled`. Délais = Parameters du dépôt (en ligne : à vérifier).

| Agent | Rôle | Délai |
|---|---|---|
| `auto_logout_agent` | Déconnecte après 30 min sans action | boucle 30 s |
| `resources_regen` | Remet des ressources par paquets (clumps) à des tuiles tirées au hasard dans la région, **quand le total mondial d'un type tombe sous 95 %** de sa cible (`resources_log`) ; jusqu'à 10 passes par tick ; ignore les types `not_respawning` ; pas sur les tuiles de colonie | 60 s |
| `respawn_resource_in_chunk` (timer par ressource) | Si la ressource a `scheduled_respawn_time > 0` et un « clump » à ressource unique : une repousse dans le **même morceau** après ce délai, 20 essais à des tuiles au hasard (Parameters `autoRespawnAttempts`), le dernier au même endroit | par ressource (donnée statique `resource_desc`) |
| `growth_agent` + `resource_growth_timer` | Croissance : à l'échéance `growth_state.end_timestamp`, remplace la ressource par la « grandie » (probabilité, rayon) ; idem pour les objets posés | tick 1 s ; échéance propre à chaque recette |
| `day_night_agent` | Ne fait rien d'autre que se replanifier au lever et au coucher ; phase = temps Unix mod (5 700 + 1 200 s) : **jour 5 700 s, nuit 1 200 s**, cycle 6 900 s (≈ 1 h 55) ; nuit quand le reste ≥ 5 700 (unités à vérifier) | à chaque bascule |
| `environment_debuff_agent` | Dégâts par seconde de froid (biome Pics enneigés) ou de chaleur (Désert) si la protection du joueur est trop basse ; buff d'environnement | 1 s |
| `player_regen_agent` | Régénère vie et endurance (seulement 3 s après la dernière baisse) ; applique aussi la stat `SatiationRegenRate` à la satiété | 1 s (seuil 3 s) |
| `starving_agent` | Dégâts de famine : 1 point par tick | 1 s |
| `enemy_regen_agent` | Régénération de santé des ennemis (seuil 3 s) | 10 s |
| `teleportation_energy_regen_agent` | Recharge l'énergie de téléportation | 60 s |
| `building_decay_agent` | Usure des bâtiments hors colonie ; colonies approvisionnées réparent, vides dégradent ; plateformes flottantes | 1 h |
| `npc_ai_agent` | Fait apparaître et déplacer les PNJ voyageurs entre ruines selon la population des données | 300 s |
| `duel_agent` | Fin des duels (hors de portée plus de 5 s, mort, déconnexion) | 1 s |
| `trade_sessions_agent` | Annule les sessions d'échange après 45 s | 5 s |
| `traveler_task_agent` | Renouvelle les tâches de voyageurs : reset hebdomadaire (7 jours) ; heures de renouvellement 0, 4, 8, 12, 16, 20 (Parameters `travelerTasksTimesOfDay`, à vérifier) | hebdo |
| `region_population_agent` | Met à jour `region_population_info` (joueurs connectés, en file) | 5 s |
| `rent_collector_agent`, `player_housing_income_agent` | Loyers et revenus de logement, une fois par jour (`rentCollectionTimeOfDay` 16, fuseau à vérifier) | 24 h |
| `crumb_trail_clean_up_agent` | Nettoie les pistes de prospection non suivies | 10 min |
| `chat_cleanup_agent` | Efface les messages de chat de plus de 2 jours | 1 h |
| `player_session_log_cleanup_agent`, `storage_log_cleanup_agent` | Purges de journaux | 1 h ; 24 h |
| global : `empire_decay_agent`, `empire_siege_agent`, `chat_cleanup_agent` | Usure des empires (1 h), sièges (10 min) | — |

Les **ennemis** ne sont pas animés par un agent : c'est `MobMonitorClient` (voir [services-suite.md](services-suite.md)).

## 10. Tables utiles que le bot ne lit pas encore

Déjà lues par le bot (grep de `src/`) : mobile_entity_state, location_state, resource_state, resource_health_state, health_state, stamina_state, satiation_state, experience_state, player_state, signed_in_player_state, inventory_state, bank_state, terrain_chunk_state, exploration_chunks_state_v2, progressive_action_state, player_action_state, extract_outcome_state, target_state, ability_state, action_bar_state, active_buff_state, character_stats_state, teleportation_energy_state, traveler_task_state, deployable_state_v2, claim_state, claim_local_state, dropped_inventory_*, ordres du marché, chat, messages privés, region_connection_info, user_region_state, user_state, world_region_*. (`equipment_state` et `toolbar_state` : **pas** lues ; la ceinture vient d'`inventory_state`.)

| Table (public) | Contenu | Intérêt |
|---|---|---|
| **`player_signed_out_event`** (événement) | `identity`, `reason` (Inactivity / AdminAction / ServerAction) | Savoir **pourquoi** le jeu a perdu le personnage (inactivité 30 min). Priorité 1. |
| **`player_notification_event`** (événement, par joueur) | `message`, `severity` (Info / ActionDenied / ReducerError) | Raisons d'échec côté serveur (« Not enough stamina », etc.) pour **ce** joueur. Le jeu les affiche en bandeau. |
| **`extract_event`**, **`resource_depleted_event`** | coup (cible, dégâts, critique) ; ressource épuisée (cible, case) | Voir les coups des autres joueurs et l'épuisement sans lire la santé de chaque ressource. |
| `player_death_event`, `server_teleport_event {reason}`, `player_region_transfer_event` | mort, téléportation imposée, changement de région | Détecter l'arrêt de toute action et la raison d'un saut de position. |
| `player_action_state` (déjà lu) : champs `last_action_result` (Success, TimingFail, Fail, Cancel), `client_cancel`, `was_consumed` | état de l'action en cours | Les « Fail / TimingFail » indiquent un refus serveur de la cadence. |
| `mounting_state` | joueur ↔ véhicule (`deployable_entity_id`, `deployable_slot`) | Sait si le personnage est monté (chariot, chèvre) : la récolte à pied et le déplacement ne marchent pas. |
| `equipment_state`, `toolbar_state` | équipement, barres de raccourcis du personnage | Outils réellement équipés ; chaînes de raccourcis. |
| `alert_state` (par `player_entity_id`) | alertes : objets perdus, expulsion, colonie sans réserve… | Notifications importantes. |
| `lost_items_state` (par `owner_entity_id`) | objets perdus à la mort et où | Récupération. |
| `combat_state`, `threat_state`, `attack_event`, `attack_outcome_state` | combat, menace, dégâts | Signaler un danger autour du personnage. |
| `enemy_state`, `enemy_mob_monitor_state`, `enemy_move_event` | ennemis proches : type, troupeau, déplacements | Carte des dangers ; distance d'agro (`enemy_desc` : portées jour/nuit). |
| `distant_visible_entity` (+ jointure `location_state`) | entités « visibles de loin » | Ressources lointaines notables sans grande zone. |
| `region_population_info`, `region_sign_in_parameters` (global) | joueurs connectés, file d'attente, connexion bloquée | Avant de tenter de se connecter. |
| `growth_state`, `resource_growth_timer` | échéance de croissance des arbres/plantes | Prévoir quand une pousse devient récoltable. |
| `waystone_state`, `portal_state`, `claim_member_state`, `permission_state` | téléporteurs, portails, droits de colonie | Trajets et droits. |
| `globals` (`region_index`), `parameters_desc` | réglages | Vitesses, durées réelles du serveur en ligne (lecture au lieu des valeurs du dépôt). |
| `knowledge_*_state` (par `entity_id`) | savoirs du joueur (recettes, ressources, bâtiments…) | Savoir ce qui est récoltable/fabricable. |
| `empire_*` (global) | empires, nœuds, chunks | Carte d'empire. |

## Pour le bot

**Confirme** :
- 1 h global / 24 h région ; « connexion la plus récente gagne » (bot **avant** le jeu, jamais après) ; pas de reconnexion automatique.
- Le filtre par `chunk_index` (v0.4.19) est exactement la méthode du jeu et des services officiels.
- La ceinture d'outils décide de l'outil (code : `ToolDesc::get_required_tool`, outil sur la ceinture) et l'endurance est bien déduite à chaque coup réel.
- Ce que le bot lit (tables publiques, sans filtre de distance côté serveur) est ce que le jeu lit.

**Explique** :
- Le jeu est éjecté « au prochain appel », pas à la seconde de la connexion du bot. La règle reste « bot d'abord ».
- Si le bot est la connexion **active** quand il se ferme, le personnage est **déconnecté du monde** (avec délai de grâce). C'est la bonne raison de la règle « bot d'abord ».
- 30 min sans action = déconnexion. Pour une longue récolte, chaque coup (`extract`) rafraîchit : pas de risque tant que les coups passent. Une pause longue (menu, file d'attente de plantage) dépasse vite 30 min.
- Une récolte sans dégât peut être un niveau trop bas (la barre de vie ne bouge pas) : `extract_outcome_state.damage = 0` avec endurance consommée.

**Contredit / corrige** :
- Le commentaire du code dit « 5 min » pour l'agent de déconnexion : c'est **30 s** de boucle et **30 min** d'inactivité.
- « Éjecté aussitôt » (constats.md) : en fait au prochain appel du jeu, presque immédiat en jeu actif.

**Propositions** (à valider ; aucune ne change le fonctionnement actuel) :
1. S'abonner aux **événements** `player_signed_out_event`, `player_notification_event` et `player_death_event` du personnage (3 petites requêtes, aucune ligne persistante) : afficher la **raison** d'un arrêt dans l'overlay et le journal.
2. Lire `mounting_state` du personnage : empêcher les ordres « récolte » quand il est monté.
3. Lire `region_population_info` / `region_sign_in_parameters` avant la connexion (bouton « Connexion » grisé si le serveur est bloqué).
4. Lire `parameters_desc` en ligne (vitesses, délais) pour remplacer les chiffres du dépôt (vérifier les écarts).
5. Réutiliser la méthode de repousse : `resource_desc.scheduled_respawn_time` + morceau → estimer quand un arbre abattu repoussera (même morceau, délai de la donnée statique), utile à la mémoire de 30 jours.
6. Utiliser le modèle de l'abonnement officiel (3 × 3 morceaux, anneau de 2 pour le lointain) comme **plafond de prudence** pour la taille des fenêtres du bot.

# Inventaire : ce que le bot tire déjà du code du jeu et du serveur

Tâche 4a du week-end du 19-20/12/2026. **Inventaire de l'existant seulement**, sans nouvelle fouille. Lecture seule : aucune ligne de code ni règle changée. Code du bot au commit de `main` du 19/12 (v0.5.8).

Sources lues :
- code du bot : `src/BitcraftBot.Server/` (abonnements et lecture), `src/BitcraftBot.Engine/` (moteur F3), `src/BitcraftBot.App/` (fenêtre) ;
- analyses passées : `memory/technique/client-profond/` (fiches 01 à 13, nuit du 11-12/12), `memory/technique/jeu-open-source/` (survol du 06/12), `memory/technique/hybride/` (voie serveur, 11/2025) ;
- copie du code officiel : `references/BitCraftPublic-complet/` (client Unity `BotClient`, serveur `BitCraftServer`, `ApiServer`).

Légende **Utilisé** : **Moteur** = lu par le moteur de tâches (F3) ; **Fenêtre** = lu par l'ancienne logique de la fenêtre ou l'affichage ; **Non** = demandé au serveur ou décrit, mais rien n'en dépend. Légende **Fiabilité** : **Prouvé** = vu juste en jeu ou contrôlé sur journaux ; **Code** = lu dans le code du jeu, pas contrôlé en jeu ; **Doute** = défaut connu.

## 1. Abonnements du bot au serveur (lecture seule, D-039)

Toutes les requêtes sont dans `src/BitcraftBot.Server/World/Queries.cs` (sauf mention). Décodage dans `World/PlayerSnapshot.cs`.

| Donnée | Table (colonnes) | Source bot | Fiabilité | Utilisé |
|---|---|---|---|---|
| Compte, région | `user_state`, `world_region_state`, `world_region_name_state` | `Queries.cs:11-13`, `RegionFinder.cs:16-19` | Prouvé (lecture marche depuis v0.3.7, `hybride/constats.md`) | Moteur (connexion) |
| **Position, destination** | `mobile_entity_state` (`location_*`, `destination_*`, `timestamp`, `dimension`, `is_walking`) | `Queries.cs:22`, `PlayerSnapshot.cs:156-158` | Prouvé (premier coup 5/5 le 14/12) | Moteur (`HarvestWoodLoop.cs:179`) |
| « En marche » | position ≠ destination (pas `is_walking`, qui = marche lente) | `PlayerSnapshot.cs:19`, `:172` | Code ; corrigé en v0.5.0 (D-116) | Moteur |
| Vie | `health_state.health` | `Queries.cs:23`, `PlayerSnapshot.cs:173` | Prouvé | Moteur (garde « vie en baisse », `Guards.cs:73-83`) |
| **Endurance** | `stamina_state.stamina`, `last_stamina_decrease_timestamp` | `Queries.cs:24`, `PlayerSnapshot.cs:174`, `ServerStamps.cs:14-16` | Prouvé (journal 07/12 : + 7,25/s, fiche 06 §2.4) | Fenêtre seulement (tableau de bord, reprise `HarvestResume.cs`, capacités). **Pas le moteur** |
| **Faim** | `satiation_state.satiation` | `Queries.cs:25`, `PlayerSnapshot.cs:175` | Prouvé (100 → 40 en 60 min, fiche 06 §2.5) | Moteur : seulement « affamé ⇒ baisse de vie normale » (`Guards.cs:75`). Repas automatique : Fenêtre (`MainWindow.Meals.cs`) |
| Faim max, vie max, endurance max | `character_stats_state.values` | `Queries.cs:41`, `PlayerBuffs.cs` | Code | Fenêtre (repas, barres) |
| Bonus de repas | `active_buff_state` | `Queries.cs:40`, `MealPlanner.FoodRegenSeconds` | Prouvé (repas auto v0.3.15) | Fenêtre |
| Connecté | `signed_in_player_state` | `Queries.cs:26`, `PlayerSnapshot.cs:168` | Prouvé | Fenêtre / garde |
| Temps en ligne | `player_state` (`time_played`, `time_signed_in`, `sign_in_timestamp`) | `Queries.cs:53`, `PlayerSnapshot.cs:185-187` | Code | Fenêtre : temps en ligne du jour, arrêt à 8 h (`MainWindow.OnlineTime.cs:38`, v0.5.0) |
| **Cible sélectionnée** | `target_state.target_entity_id` | `Queries.cs:47`, `PlayerSnapshot.cs:183` | Prouvé (reprise auto v0.4.24) | Fenêtre / reprise |
| **Action en cours, fin d'un coup** | `player_action_state` (`layer` Base/UpperBody, `action_type`, `start_time`, `duration`, `last_action_result`, `target`) | `Queries.cs:44`, `PlayerActivity.cs:114-126` | Prouvé (premier coup confirmé en 7,1 s le 19/12) ; compte des coups Doute (fiche 06 §3) | Moteur (`HarvestWoodLoop.cs:263`, `:413`) |
| **Dernier coup de récolte** | `extract_outcome_state` (`target_entity_id`, `damage`) | `Queries.cs:45`, `PlayerActivity.cs:133-134` | Prouvé | Moteur (`HarvestWoodLoop.cs:347`) |
| XP des métiers | `experience_state.experience_stacks` | `Queries.cs:43`, `PlayerActivity.cs:90-103` | Prouvé | Fenêtre |
| **Arbres et ressources** | `location_state` + `resource_state` (+ `resource_health_state.health`) par morceau de carte | `Queries.cs:158-162` | Prouvé (D-116, requêtes du jeu par morceau) | Moteur (`TreeChooser.cs:20-25` : palier, santé > 0, distance) |
| Sac, ceinture, coffres | `inventory_state` (owner / player_owner) | `Queries.cs:36-37`, `Inventories.cs` | Code ; **« sac plein » forcé à faux** (`MainWindow.Resume.cs:79`) | Moteur partiel (`World.InventoryFullSeen`, `HarvestWoodLoop.cs:190`, `:332`) |
| **Chariot** : objet, contenu, position | `deployable_state_v2`, `inventory_state` (join), `mobile_entity_state` (join) | `Queries.cs:102-106`, `Carts.cs` | Code (pas vu en jeu) | Moteur (`World.Cart`, `CartRule`, rayon dans `TreeChooser.cs:22`) |
| Monté sur un véhicule | `mounting_state.deployable_entity_id` | `Queries.cs:51`, `PlayerSnapshot.cs:184` | Prouvé (contrôle après M, v0.4.46) | Fenêtre |
| Barre d'action, capacités, recharges | `action_bar_state`, `ability_state` | `Queries.cs:66-67`, `ActionBar.cs`, `ServerStamps.cs:17` | Prouvé (capacités au bon moment) | Fenêtre (`MainWindow.Abilities.cs`) |
| Banques de la région | `bank_state` | `Queries.cs:38`, `Inventories.cs` | Code ; bourse comptée en banque (Doute, défaut 14) | Non (pas de dépôt) |
| Messages, déconnexion, mort, téléportation | 4 tables de `PlayerEvents.cs:32-35` | `PlayerEvents.cs` | Code | Fenêtre (raison des arrêts, D-108) |
| Énergie de téléportation | `teleportation_energy_state` | `Queries.cs:54` | Code | Fenêtre |
| Terrain, zones découvertes | `terrain_chunk_state`, `exploration_chunks_state_v2` | `Queries.cs:125-127`, `TerrainMap.cs` | Prouvé (fond de carte v0.4.18) | Fenêtre (carte) ; pas de chemin |
| Sacs au sol | `dropped_inventory_*` | `Queries.cs:137-142` | Code | Fenêtre |
| Colonies, marché, tâches de voyageur | `claim_state`, `claim_local_state`, `sell/buy_order_state`, `traveler_task_state` | `Queries.cs:58-64`, `Market.cs:17-18` | Code | Fenêtre (onglets) |
| Données statiques en ligne | `resource_desc`, `tool_desc` | `GameDataCheck.cs:15-17` | Code ; secours : `BitCraft_GameData` communautaire | Comparaison au journal |
| Heure du serveur | horodatages des tables | `ServerClock.cs` | Code (corrige le défaut 2 de la fiche 12) | Fenêtre (7 appels `Clock.ToServer`) |

## 2. Ce que le bot a tiré du code client (pas du serveur)

| Sujet | Ce qui est repris | Source analyse | Code bot | Fiabilité | Utilisé |
|---|---|---|---|---|---|
| Caméra et projection serveur → pixel | distance 53 (56,5 en conduite), angles, hauteur du sol | fiche 04 | `Aim/GameCamera.cs:10`, `WorldGeometry.cs` | Prouvé (14/12 : 5/5) | Moteur (premier coup) |
| Capsules des troncs | rayon et décalage par espèce (cyprès, saule ajoutés) | fiche 04 §2.7, fiche 12 §3 | `Aim/TrunkAim.cs`, `TreeSight.cs`, `CloseTree.cs` | Prouvé pour pin et chêne ; autres : Code | Moteur |
| Cap du personnage | sens de marche depuis les segments | fiche 04 | `Aim/HeadingTracker.cs`, `FacingTracker.cs` | Code | Moteur |
| Position vraie pendant un segment | `location + t × (destination − location)` | fiche 01 §2.7 | `PlayerSnapshot.MoveOf` (l. 201-210) | Code | Moteur (visée) |
| Petites et grandes cases | 3 petites = 1 case du HUD ; 15 du chariot = 5 du HUD | fiche 12 §1, fiche 10 §2.2 | `HudCoordinates.cs`, `TreeChooser` (`CartRadius`) | Code | Moteur |
| Reprise après pause endurance | 95 % du max **et** 5 coups | fiche 06 §2.4, D-110 | `HarvestResume.cs:45-61` (`ResumeAbove = 0.95`, `MinHits = 5`) | Prouvé | Fenêtre (pas encore dans le moteur) |
| Couleurs et repères du HUD | thème sombre, cadres, voile | fiche 08 | `src/BitcraftBot.Perception/` | Prouvé pour « en jeu » ; voile : Doute (défaut 12) | Moteur (gardes écran) |

## 3. Pistes repérées mais non exploitées

| Piste | Ce qu'elle apporte | Source | Pourquoi pas encore |
|---|---|---|---|
| Formule complète d'endurance (coût par palier, + 0,25 / 5,25 / 7,25 / 9,25 par s, attente 3 s) | prévoir pauses et durée de coupe | fiche 06 §2.4 (`RA:117-144`, `EX:211`) | aucun module de calcul ; tâche 6 du week-end |
| Famine : − 1 vie/s à faim 0, − 1 faim/min | arrêt ou repas avant risque | fiche 06 §2.5 (`starving_agent.rs`) | garde du moteur ne mange pas |
| Statistiques réelles `character_stats_state` (rangs 1, 3, 16, 21, 34, 48, 50…) | vitesses, remontée, max sans rien écrire en dur | fiche 06 §4 | lu, pas exploité pour prévoir |
| Compte exact des coups : `was_consumed` sur la couche Base | fin de coupe fiable, coups restants | fiche 01 §2.6, fiche 12 §2 | `was_consumed` absent du code bot ; **lien possible avec l'étape « Couper » sans fin du 19/12** (À vérifier, tâche 2) |
| Coups restants = `resource_health_state.health` ÷ dégât réel | savoir quand l'arbre tombe | fiche 06 §3-4 | santé lue, seulement filtrée > 0 |
| Fin de mouvement : segment départ = arrivée, durée 0 | « arrivé » net | fiche 01 §2.7 (`MobileEntityBehavior.cs:368, 528`) | utilisé partiellement (position = destination) |
| Ennemis : `enemy_state`, `threat_state`, `enemy_desc` (requêtes du jeu prêtes) | voir le danger avant le premier coup | fiche 09 §2.7, §4 (`SubscriptionQueries.cs:606, 649-688`) | **jamais lu** (défaut 5) |
| `player_settings_state` | où va le butin (sac ou chariot) | fiche 06 §4, fiche 12 §6 | non demandé |
| `regional_bank_state`, `lost_items_state` | contenu des banques | fiche 07, fiche 12 §7A | non demandé |
| Événements `extract_event`, `resource_depleted_event` | coup et arbre abattu en direct | fiche 01 §2.5, fiche 12 §7A | format actuel non vérifié |
| Recherche de chemin du jeu (segments, marches ≤ 6, eau) | trajets longs, retour banque | fiche 05 §2.2-2.6 | ligne droite ≤ 30 cases seulement |
| Séquence de dépôt en banque (Maj + clic, pixels mesurés) | boucle chariot → banque | fiche 07 | dépôt absent |
| Temps en ligne surveillé par le studio | plafond plus bas que 8 h, sessions ≤ 1 h (questions 1-2 de la fiche 12) | fiche 11 | lu et plafonné à 8 h ; plafond plus strict non décidé |
| `extraction_recipe_desc` en ligne | temps, endurance, XP, butin sans valeurs en dur | fiche 06 §4 | seuls `resource_desc`, `tool_desc` comparés |
| Vitesses (stat 4 marche, 83 chariot), pavés + 35 % | durée des trajets | fiche 05 §4 | non lu |

## 4. Trous connus

1. **Sac plein** jamais détecté par la reprise (`MainWindow.Resume.cs:79`) ; sac et chariot non surveillés pendant la coupe (défaut 6).
2. **Ennemis** jamais lus ; vie en baisse prise pour une attaque alors que ce peut être la faim ou le froid (défauts 5 et 8, en partie corrigé par `Guards.cs:75`).
3. **Endurance et repas hors du moteur** : le moteur F3 ne lit ni l'endurance ni ne déclenche de repas (À vérifier : la case « repas automatique » de la fenêtre agit-elle pendant F3 ?).
4. Compte des coups fondé sur `start_time` (fiche 06 §3), pas sur `was_consumed` : fin de coupe incertaine.
5. Arbre annoncé « repousse sur place » (faux : ailleurs dans le morceau, défaut 10).
6. Grande case du terrain fausse pour ~10 % des ressources (défaut 9).
7. Non contrôlé par les analyses : suites des fiches 01 et 02 (cartes table → lecteur, 256 reducers) relues seulement au début ; multiplicateur de critique inexpliqué (1,21 mesuré, 1,71 attendu) ; SDK SpacetimeDB absent du dépôt (fiche 12 §8).
8. À vérifier par simple lecture serveur (fiche 12 §7A) : écart d'horloge, statistiques réelles de Julien, ordre `target_state` puis `threat_state`.

## 5. Vérification

Chaque référence `fichier:ligne` du code du bot a été relue par script contre le fichier (mot-clé attendu présent à la ligne citée) le 19/12. Les références aux fiches renvoient à des sections relues ; les numéros de ligne du code officiel sont ceux des fiches, non recontrôlés ici.

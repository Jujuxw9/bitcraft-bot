# 1. Boucle du client : connexion, caches, tables, entités, affichage

Écrite le 11/12/2026 (tâche de 20:30, en rattrapage de celle de 19:30, coupée au bout d'une minute). Code lu : dépôt `references/BitCraftPublic-complet/`. Carte complète des tables : [01-boucle-et-tables-suite.md](01-boucle-et-tables-suite.md).

Abréviations : `S/` = `Assets/_Project/Scripts/`, `G/` = `BitCraftServer/packages/game/src/`, `VEM` = `S/GameSystems/StateRendering/VisibleEntityManager.cs`, `SQ` = `S/GameSystems/Initialization/SubscriptionQueries.cs`, `GI` = `S/GameSystems/Initialization/GameInitializer.cs`.

## 1. Résumé

1. Le jeu garde une **copie locale des tables** du serveur et ne redemande jamais tout : il ajoute et retire un morceau de carte à la fois.
2. **Le bot, lui, redemande tout à chaque changement de zone** (message « Subscribe » ancien format) : 4,8 à 10,1 Mo à chaque fois, 100 Mo en une heure le 09/12. C'est très probablement la cause des pointes de mémoire depuis la v0.4.59.
3. Sur les positions reçues (`location_state`), 16 à 44 % seulement sont des ressources (médiane 39 %). Le reste sert au jeu, pas au bot.
4. Les objets affichés dépendent de deux limites : 3 × 3 morceaux de carte reçus, puis 30 grandes cases autour du joueur.
5. Le serveur émet **un événement par coup de récolte** (`extract_event` : dégâts, coup critique), un par début de coup (`extract_start_event`) et un quand l'arbre tombe (`resource_depleted_event`). **Le bot n'en lit aucun.**
6. La position du personnage sur le serveur est le **début du segment en cours**, pas la position réelle. Avec l'arrivée, l'heure et la durée, elle se calcule.
7. Un arbre est posé par le jeu sur la case **la plus basse** de son empreinte, avec une rotation connue, ou tirée d'un tableau si `direction_index` vaut −1.
8. Après une coupure réseau, le jeu se reconnecte seul et **reprend la récolte** qu'il faisait.
9. Le jeu lit 290 tables. Les plus utiles que le bot ne lit pas : événements de récolte et de déplacement, ennemis (`enemy_state`, `threat_state`), obstacles (`building_state`, `footprint_tile_state`).

## 2. Ce que fait le jeu

### 2.1 Démarrage, dans l'ordre (`GI:633-831`)

| Étape | Ce qui se passe | Ligne |
|---|---|---|
| 1 | Connexion au module **global**, abonnement à `user_region_state` (son identité) et `region_connection_info` | 644, 286-293 |
| 2 | Pas de ligne `user_region_state` : `player_create` ; sinon adresse de la région | 513-527 |
| 3 | Connexion à la **région**, abonnement à `user_state` et `player_queue_state` | 658, 237-244 |
| 4 | Mise à l'heure : 20 demandes HTTP, écart **médian** gardé | 669, `S/Lib/Generic/ServerTime.cs:97-126` |
| 5 | `player_queue_join`, puis attente de `user_state.can_sign_in` | 673-675, 544-556 |
| 6 | Données du jeu et tables de région, **une requête par abonnement**, puis tables du joueur, puis tables globales | 685, `SQ:54-88` |
| 7 | Chargement des modèles | 709 |
| 8 | Abonnement au monde (morceaux de carte) | 712, `SQ:95-108` |
| 9 | Création du personnage et du terrain, puis apparition des ressources | 715-741 |
| 10 | `sign_in` sur la région **et** sur le global, attente des deux réponses | 754-757 |
| 11 | Origine flottante recalée, attente du terrain (5 s au plus), fin de l'écran de chargement | 800-816 |

Le personnage n'entre dans le monde qu'à l'étape 10. Tout ce qui précède se fait sans lui. L'écran de chargement reste affiché après l'étape 10 : « connecté » sur le serveur ne veut pas encore dire « jeu prêt ».

### 2.2 Coupure et reconnexion

- Les deux liaisons se reconnectent seules, avec un délai de 1 à 5 s (`S/Lib/SpacetimeService.cs:40-44`, `132-136`).
- Dès la coupure : files d'actions interrompues, déplacement annulé, dernière action **mémorisée** (`GI:335-346`, `RequestManager.cs:67-81`).
- Au retour : abonnements rejoués, `player_queue_join`, `sign_in`, puis l'action mémorisée est relancée (`GI:377-418`, `RequestManager.cs:88-101`).
- Avertissement après **10 s**, écran de reconnexion après **180 s** (`GI:86-87`).
- Erreur définitive : fenêtre « Failed to connect » (`GI:297-314`).
- « Stale connection » (une liaison plus récente existe) : déconnexion immédiate et fenêtre « Logged in elsewhere » (`TransactionHandler.cs`, `HandleStaleConnection`).
- `player_signed_out_event` : déconnexion et fenêtre « Signed out » (inactivité) ou « You were signed out » (`MainSceneController.cs:139-160`).
- `admin_broadcast` : message plein écran ; avec `sign_out`, le jeu se déconnecte (`MainSceneController.cs:116-137`).

### 2.3 Les abonnements

| Groupe | Requêtes | Quand |
|---|---|---|
| Données du jeu (`*_desc`, plus `terraform_progress_state` et `claim_tile_cost`) | 94 | une fois (`SQ:304-400`) |
| Toute la région | 28 + chat | une fois (`SQ:402-433`, `461-470`) |
| Global | 22 + 12 du joueur | une fois (`SQ:435-494`) |
| Joueur et événements | 106, en **un seul** abonnement | une fois (`SQ:496-619`) |
| Morceau de carte complet | 59 par morceau | 3 × 3 morceaux (`SQ:621-692`) |
| Morceau de carte réduit | 7 par morceau | couronne jusqu'à 5 × 5 (`SQ:694-711`) |
| Dimension | 2 | au changement de dimension (`SQ:713-720`) |

Constantes : `EntityChunkRadius` = 1, `TerrainChunkRadius` = 2 (`SQ:14-22`). Dans un intérieur : un seul morceau, complet (`SQ:154-159`).

**Changement de morceau** (`SQ:135-301`) :
1. `mobile_entity_state` du joueur change et son morceau n'est plus celui du centre.
2. Un seul changement à la fois : si un autre arrive, il attend la fin du premier.
3. Le jeu calcule les morceaux voulus et garde ceux qu'il a déjà **au même niveau** (complet ou réduit).
4. Il s'abonne aux nouveaux, un abonnement par morceau.
5. Quand **tous** sont arrivés, et seulement là, il se désabonne des anciens.
6. Il relit sa position et recommence si elle a encore changé.

Il n'y a donc jamais de trou dans les données. Au pas d'un morceau vers l'est, 3 morceaux passent en complet, 3 repassent en réduit, 5 entrent et 5 sortent : 11 abonnements, pas 25.

Une requête refusée renvoie le joueur à l'écran titre (`SQ:212-220`).

### 2.4 Ordre d'arrivée des changements

Pour **une** transaction du serveur, le SDK procède en trois temps. Le SDK n'est pas dans le dépôt ; cet ordre est celui que `ClearTables` reproduit (`SpacetimeService.cs:225-280`) et que les commentaires décrivent (`VEM:21`, `ResourceState.cs:20-22`).

1. `OnBeforeDelete` pour chaque ligne qui va disparaître : l'ancienne copie est encore complète.
2. Toutes les tables sont mises à jour d'un coup.
3. `OnInsert`, `OnUpdate`, `OnDelete` : la copie est déjà à jour partout.

Conséquences :
- À l'intérieur d'une transaction, **l'ordre des tables n'est pas garanti**. Une ressource peut être annoncée avant sa position (`ResourceState.cs:17`, `VEM:515-519`). Le jeu traite les deux ordres.
- Entre deux **abonnements**, les lignes arrivent séparément. Un joueur n'est affiché que lorsque son inventaire est arrivé (`VEM:690-695`).
- Une modification n'est pas « suppression puis ajout » pour le jeu : le SDK les rapproche par la clé primaire. Le bot reçoit, lui, les deux listes brutes.

### 2.5 Les événements : deux sortes

| | Vrai événement (`event`) | « Minuterie » (`#[event_table]`) |
|---|---|---|
| Tables | 40 tables suivies par le jeu (liste dans la suite), dont `extract_event`, `player_move_event`, `resource_depleted_event`, `player_death_event`, `player_signed_out_event`, `server_teleport_event` | `player_notification_event`, `player_region_transfer_event`, `player_set_name_outcome_event` |
| Durée de vie | la transaction : jamais gardé dans la copie locale, seul `OnInsert` existe | une ligne réelle, programmée pour « maintenant », supprimée juste après (`G/../bitcraft-macro/src/lib.rs:259-323`) |
| Filtre du jeu | presque toujours **aucun** : le jeu reçoit ceux de toute la région et trie lui-même | `player_entity_id = …` |
| Source | `G/messages/events.rs:22-395` | `events.rs:360-373` |

**Qui les reçoit.** Le jeu apprend le résultat de **ses propres** actions par la réponse du reducer, et celles **des autres** par les événements (`MoveHandler`, `PlayerMoveEvent_OnInsert`). Le bot est une autre liaison : il peut recevoir les événements du personnage de Julien, en filtrant sur `actor_id` ou `actor_entity_id`.

### 2.6 Un coup de récolte, vu des tables

| Moment | Écriture du serveur | Source |
|---|---|---|
| Début du coup | `player_action_state` : `action_type` Extract, `target`, `recipe_id`, `start_time`, `duration` en ms, `was_consumed` = faux ; puis `extract_start_event` | `extract.rs:113-136`, `player_action_state.rs:182-223` |
| Coup réussi | `stamina_state`, `inventory_state` (outil, butin), `experience_state`, `extract_outcome_state`, `extract_event`, `resource_health_state` ; enfin `was_consumed` = vrai et `start_time` avancé de 90 % de la durée | `extract.rs:505-720`, `player_action_state.rs:87-108` |
| Arbre abattu | `resource_depleted_event`, suppression de la ressource, `action_type` None | `extract.rs:636-691` |
| Coup refusé | transaction annulée, puis nettoyage : `last_action_result` = Fail ou TimingFail | `player_action_helpers.rs` (`fail_action`, `fail_timing`, `schedule_clear_player_action_on_err`) |

Durée du coup : `time_requirement / (GatheringSpeed + vitesse du métier − 1)` (`extract.rs:93-109`). Elle est **écrite en clair** dans `player_action_state.duration`.

Pièges :
- `extract_event` part aussi pour un coup à **0 dégât** (niveau de métier trop bas).
- Une capacité peut donner un coup en plus : elle émet un `extract_event` sans toucher à `was_consumed` (`extract.rs:162-179`, `718`). Compter les `extract_event` ne compte donc pas exactement les coups d'outil ; compter les passages de `was_consumed` à vrai, si, **sur la ligne de couche `Base` seulement** : le serveur l'écrit sur les deux lignes du joueur, `Base` et `UpperBody` (`player_action_state.rs:90-108`).
- Le jeu enchaîne le coup suivant seulement après la réponse du précédent, si la ressource a encore des PV et si sa vérification locale passe (`ExtractHandler.cs`, `React`).
- Si `last_action_result` n'est plus « Success » et que `client_cancel` est faux, le jeu vide sa file d'actions (`RequestManager.cs:125-137`).

### 2.7 La position du personnage

`player_move` est appelé **au début** de chaque segment. Le serveur écrit alors dans `mobile_entity_state` (`player_move.rs`, `player_state.rs:158-186`) :
- `location_x/z` : départ du segment ;
- `destination_x/z` : arrivée du segment ;
- `timestamp` : heure donnée par le jeu, en ms, à l'heure du serveur ;
- et dans `player_action_state`, `duration` = durée du segment en ms.

Position réelle estimée :

```
t = limite(0 ; 1 ; (heure_serveur − timestamp) / duration)
position = location + t × (destination − location)
```

Exemple : départ x = 1000, arrivée x = 4000 (3 petites cases, en millièmes), durée 900 ms, 300 ms écoulées. t = 0,333 et x = 2000.

Fin ou arrêt du mouvement : un dernier segment avec départ = arrivée et durée 0 (`MobileEntityBehavior.cs:368`, `528`). C'est le signal net « arrivé ».

Le jeu n'utilise pas la position du serveur pour son propre personnage pendant la marche, ni pendant la seconde qui suit (`MobileEntityBehavior.cs:31-34`). Si le serveur refuse un segment, le personnage est replacé d'un coup (`CancelMove`, `243-263`).

### 2.8 De la table à l'objet affiché

1. Deux index locaux rangent les entités par **grande case** : un pour `location_state` (objets fixes), un pour `mobile_entity_state` (`LocationState.cs:40-100`, `MobileEntityState.cs:8-78`).
2. Le VEM suit la grande case du joueur. À chaque changement, il calcule les cases qui entrent et celles qui sortent (`VEM:1158-1234`).
3. Rayon : réglage « Render Distance », **30** grandes cases par défaut, de 16 à 36 (`S/Config/UserPrefs.cs:111-115`).
4. Type d'un objet fixe, dans cet ordre : ressource, bâtiment, sac au sol, coffre, pavage, chantier, objet posé (`VEM:709-785`). Type d'un mobile : ennemi, PNJ, joueur connecté, déployable (`VEM:631-680`).
5. Les entités de `distant_visible_entity` échappent au rayon (`VEM:619-624`).
6. Les ressources passent par une file et apparaissent progressivement (`VEM:1915-1937`) : un arbre connu du serveur peut ne pas être encore à l'écran.

**Pose d'une ressource** (`VEM:1819-1900`), utile pour la visée calculée :
- position horizontale : centre de sa petite case ;
- hauteur : la **plus basse** des cases de son empreinte, ou celle de sa grande case sans empreinte ;
- modèle : « disponible » si `resource_health_state` > 0, sinon « épuisé » ; variante possible selon le biome ;
- rotation : `direction_index` ; s'il vaut −1, `360 × hachage(position)` autour de la verticale.

**Disparition** : `resource_depleted_event` retire l'arbre avec son animation ; la suppression de la ligne le retire sans animation, une image plus tard (`VEM:380-409`).

**Origine flottante** (`FloatingOriginManager.cs`) : le monde est recentré sur le joueur au chargement, puis quand il s'éloigne de plus de **200** grandes cases ou change de dimension. Tout est décalé ensemble : la position **relative** à la caméra ne change pas. Le bot peut donc calculer en relatif et ignorer ce décalage.

### 2.9 Autres gestionnaires de `StateRendering/`

- Joueurs et familiers en trop : simplifiés ou cachés, revus toutes les 5 s (`VisibleEntityOptimizationSystem.cs`).
- Mode arrière-plan : coupe le rendu, le survol et le déplacement (`BackgroundModeManager.cs`).
- Objets de jour ou de nuit : revus toutes les 60 s (`DayNightBasedActivator.cs`).
- Les réactions (`TransactionHandlers/`) servent surtout aux animations. Une erreur du serveur s'affiche en bandeau, sauf si elle est vide ou commence par `~`.

**Non lu en entier** : environ 7 000 lignes de rendu pur (contours de territoires, maillage du sol, murs, vent, équipement, ascenseurs). Le maillage du sol relève de la fiche 4.

### 2.10 Coût mesuré (44 abonnements, journaux de la v0.4.59)

| Mesure | Minimum | Maximum |
|---|---|---|
| Morceaux demandés à la fois | 9 | 16 |
| Taille d'un envoi complet | 4 848 Ko | 10 134 Ko |
| `location_state` par morceau (moyenne de l'envoi) | 1 792 | 6 577 |
| `resource_state` par morceau (moyenne de l'envoi) | 538 | 1 884 |

- Session du 09/12 : 15 abonnements en 61 min, **100,2 Mo** reçus.
- Pointes de RAM du bot : 1 026 à 1 263 Mo, puis environ 780 Mo en régime.
- Part des positions qui sont des ressources : 16 à 44 %, médiane **39 %**. Exemple du 10/12 : 14 612 ressources pour 36 117 positions.

## 3. Le bot aujourd'hui et ce qu'il devrait faire

| Sujet | Aujourd'hui | Devrait |
|---|---|---|
| Abonnement | Une seule liste, renvoyée en entier ; chaque envoi **remplace** tout (`ServerMessages.cs`, `Subscribe`) et vide la copie locale (`TableCache.Reset`) | Un abonnement par morceau, ajouté puis retiré, comme le jeu. Le bot sait déjà lire `SubscribeMultiApplied`, mais le traite comme un remplacement complet : à changer |
| Changement de zone | Au-delà de 60 petites cases (`ResubscribeDistance`), 9 à 16 morceaux redemandés | Au changement de morceau : seulement les nouveaux |
| Positions | Toutes celles du morceau, texte identique à celui du jeu (P15) | Comparer avec `location_state` joint à `resource_state` : environ 61 % de positions en moins, mais requête que le jeu ne fait pas. Contrôle du 12/12 : **garder les requêtes du jeu**, par prudence (fiche [11](11-regles-du-serveur.md), 2.8) ; le gain vient des abonnements par morceau |
| Données fixes (marché, colonies) | Renvoyées à chaque changement de zone | Abonnements séparés, jamais renvoyés |
| Coup de récolte | `extract_outcome_state` et PV | `extract_event` pour les dégâts, `was_consumed` pour « coup donné », `last_action_result` pour « refusé » |
| Arbre tombé | PV ou disparition de la ligne | `resource_depleted_event` : immédiat, dit aussi **qui** l'a abattu |
| Durée d'un coup | À confronter à la formule | Lire `player_action_state.duration` |
| Position | `location_x/z` telle quelle (`PlayerSnapshot.cs:140`) : en retard d'un segment au plus | Interpoler (2.7) ; « arrivé » = départ égal à l'arrivée |
| Arbres voisins | Liste triée par distance | Même donnée, plus hauteur et rotation pour viser (fiche 4) |
| Coupure réseau | Pas de reconnexion (règle D-039) | Garder la règle. Le jeu se reconnecte seul et devient la liaison la plus récente |

## 4. Données à lire et ce que l'écran confirme

Tables publiques, non lues par le bot, par ordre d'utilité :

| Table | Filtre conseillé | Colonnes | Pour quoi |
|---|---|---|---|
| `extract_event` | `actor_entity_id` | `target_entity_id`, `damage`, `is_crit` | chaque coup |
| `extract_start_event` | `actor_id` | `request` | le coup a bien commencé |
| `resource_depleted_event` | `player_entity_id` | `resource_entity_id`, `location` | arbre abattu |
| `player_move_event` | `actor_id` | `request` : origine, destination, durée, type | trajet réel du jeu |
| `threat_state` | `target_entity_id` | ennemi qui vise le joueur | danger (fiche 9) |
| `enemy_state` avec `mobile_entity_state` | morceau | type, position | danger |
| `footprint_tile_state`, `building_state` | morceau | cases occupées | obstacles (fiche 5) |
| `combat_state` | joueur | dernier combat | danger |
| `player_region_transfer_event` | `player_entity_id` | nouvelle région | arrêt propre |
| `user_state.can_sign_in`, `player_queue_state` | joueur | file d'attente | état avant l'entrée en jeu |
| `admin_broadcast` | aucun | titre, message, `sign_out` | arrêt du serveur annoncé |

L'écran reste nécessaire pour : la fin du chargement, les fenêtres ouvertes, l'objet survolé (contour), et le fait que l'arbre visé soit bien affiché.

## 5. À vérifier, questions, faille

À vérifier :
- que l'hébergeur accepte encore, en « v1.json », l'ajout et le retrait d'abonnements séparés ;
- que les vrais événements arrivent bien au bot dans ce format, avec un filtre sur l'acteur ;
- le gain réel en RAM des abonnements par morceau (cause probable, pas prouvée) ;
- l'écart entre l'horloge du PC et celle du serveur : le bot doit le mesurer pour interpoler ;
- le temps entre l'arrivée d'un arbre dans les données et son affichage.

Questions pour Julien : aucune. Le changement d'abonnement est un choix technique, à placer dans le recadrage (fiche 13).

Faille possible, thème : contrôle du rythme des actions (aucun détail écrit, non utilisée).

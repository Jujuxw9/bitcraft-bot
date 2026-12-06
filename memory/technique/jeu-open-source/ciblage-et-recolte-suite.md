# Ciblage, sélection, récolte : suite (cadence, capacités, déplacement, cible, « Pour le bot »)

Début du document : [ciblage-et-recolte.md](ciblage-et-recolte.md). Mêmes conventions de chemins.
Toutes les valeurs d'assets viennent du dépôt open source ; la version en production peut différer : À vérifier.

## 5. Cadence : ce que le serveur vérifie

Le serveur **ne limite pas par un compteur d'appels** : il vérifie la cohérence du temps et de l'état.
- Horodatage de chaque requête (`move_validation_helpers.rs`, `validate_move_timestamp`) : refus si trop dans le futur (> 1 s) ou trop dans le passé (> 8 s). Erreur : « ~Invalid timestamp ».
- Durée d'une action (`player_action_state.rs`, `validate_action_timing`) : l'appel de fin (`extract`) doit arriver après l'essentiel de la durée annoncée par `extract_start`. Trop tôt : « Tried to Extract too quickly » (résultat `TimingFail`). Un compteur de fautes sur fenêtre de temps (`MoveValidationParamsDesc` : `strike_count_before_move_validation_failure`, `strike_counter_time_window_sec`, valeurs **privées**, `PrivateParametersDesc`) est tenu par joueur ; au-delà, l'action est refusée et la position peut être remise à zéro.
- Cohérence de la chaîne (`PlayerActionState::validate`) : le type d'action, la **cible** et l'état « déjà consommé » doivent correspondre à ceux de `extract_start`. Un deuxième `extract` pour le même départ : « Invalid repeat action ».
- Distance, outil, niveau, endurance : revérifiés à **chaque** coup (§4).
- Déplacement (`player_move.rs`, `move_validation_helpers.rs`) : durée entre 0 et 100 s ; segment de 7 cases au plus ; vitesse apparente au plus 100 ; même dimension ; dans les limites du monde ; pas d'arrivée sur une case « hitbox » (sauf sortie d'un bâtiment construit sur le joueur) ; l'origine annoncée doit correspondre au temps écoulé depuis la dernière position, à la vitesse autorisée (avec une marge) ; écart d'élévation entre blocs limité (6) ; **la vitesse dépend du terrain** (voir §7).
- Mort ou incapacité : `check_incapacitated` bloque les actions.
- Le client impose aussi sa propre file (`RequestManager.cs`) : un seul enchaînement par couche (Base / UpperBody) ; une nouvelle action de type ou de cible différent annule l'ancienne (`PlayerCancel`).

Conséquence pratique : pour le bot, le rythme des coups est fixé par le **jeu** (client réel) ; ne rien chercher à accélérer.

## 6. Capacités personnalisées

**Données** (dépôt : `StaticData/ScriptableObjects/AbilityCustom`, `Buff`, `AbilityUnlock`). Table serveur `ability_custom_desc` (`static_data.rs`).

| Capacité | Métier et niveau d'accès | Endurance | Recharge | Durée du buff | Effet (stat) |
|---|---|---|---|---|---|
| Hewing Strikes | Forestry, niveau 6 | 0 | 60 s | 20 s | ForestrySpeed +10 % |
| Heavy Swings | Mining, niveau 5 | 25 | 120 s | 20 s | MiningPower +8 (fixe) |
| Let It Run | **Fishing**, niveau 7 | 10 | 1 s | 5 s | CraftingSpeed −15 %, GatheringSpeed −15 %, FishingPower +2 |
| Break the Roots | ? | 10 | 1 s | ? | À vérifier |
| Reel In | pêche | 10 | 1 s | ? | À vérifier |
| Sprint | ? | 50 | 120 s | ? | À vérifier |

- Les trois capacités du bot : instantanées (`castTime 0`), sur soi (`range 0`, `friendly`), pas de dégât. Elles **ne créent pas d'action** (`player_action_state` inchangé) : elles n'interrompent pas une coupe en cours.
- **Let It Run est une capacité de pêche** (icône `fishing-letitrun`, niveau de pêche 7) avec malus de vitesse de récolte de 15 % pendant 5 s. À vérifier : le bot la lance-t-il aussi pendant la coupe ? Ce serait plutôt nuisible.
- Les assets de ces 3 capacités n'ont pas `perform_profession_hit` (coup instantané de métier). Le serveur sait le faire pour d'autres capacités (`ability_custom_activate.rs`, `apply_ability_profession_hit`), donc la liste de la production peut contenir d'autres variantes : À vérifier.
- Valeurs d'endurance : **absolues** (pas en pourcentage). Le serveur refuse si `stamina < stamina_cost` (« Not enough stamina to trigger this ability »).
- **Recharge** : `ability_state.cooldown {timestamp (ms), cooldown (s)}`. Disponible quand `maintenant ≥ timestamp + cooldown × 1000` (`ability_state.rs`). Le serveur applique aussi la recharge globale de `combat_state` (0 pour ces capacités). Pas de multiplicateur de recharge appliqué côté serveur.
- **Lancement client** : `AbilityCustom.Execute` -> `RequestManager.ActivateCustomAbility` -> reducer **`ability_custom_activate_start(ability_custom_id, target_entity_id, timestamp)`** (cast 0 : active directement `ability_custom_activate`). Cible = soi-même (`Player.LocalEntityId`).
- Vérifications serveur : déblocage (`AbilityUnlockDesc.evaluate` : niveau de métier, savoirs), buffs requis, recharge, endurance, vie, distance (`range + 3`), cible valide (joueur si `friendly`), objets d'entrée.
- **Barre d'action** : 4 barres (indices 0-3) de 12 emplacements (0-11) (`ability_set.rs`). Table `action_bar_state {player_entity_id, index barre, emplacement, ability_entity_id}`, liée à `ability_state`. Touches : « Action Bar 1…0, −, = » (`BitCraft.inputactions`, carte `Hotkeys`). Ignorées si Maj est enfoncée ou si la carte est ouverte (`HotkeysActions.OnActionBar`). Après appui : bouton grisé si `Evaluate` échoue ; une bannière d'erreur s'affiche (« Ability is under cooldown », « Not enough stamina »).
- Buff actif visible dans `active_buff_state` (le bot peut éviter de relancer pendant les 20 s).

## 7. Déplacement et véhicules

**Où est calculé le chemin** : **client** (`WorldPathFinder.cs`, A*). Pas de chemin serveur. Paramètres : budget de nœuds 30 + 5 par case de distance, plafond 2000 ; zone de recherche limitée autour du segment départ-arrivée (`MAX_NODE_*`, `MAX_DISTANCE_MULTIPLIER_*`) : une destination lointaine ou très détournée peut donner « aucun chemin » (À vérifier).

**Options de franchissement du joueur** (`StaticData/.../Pathfinding/Pathfinding_Player.asset`, table `pathfinding_desc`) : marche normale jusqu'à ±2 d'écart de sol ; « step up » jusqu'à +3 ; « hoist » (hissage) jusqu'à +6 ; descente directe jusqu'à −6. Nage possible, profondeur d'eau 0 à 100 ; **nage dès profondeur ≥ 5** (`PLAYER_MIN_SWIM_DEPTH = 5`, client et serveur). Transitions marche/nage obligatoires (`requires_transitions`).

**Escalade** (`player_climb_start` puis `player_climb`, `AbilityClimb`, touche F « Quick Climb », curseur Climb) : à partir de |écart| ≥ 5 ; coût d'endurance selon l'écart (5-9 : 2 ; 10-19 : 5 ; 20-40 : 10 ; 41-80 : 15 ; 81-120 : 20 ; 121-160 : 25 ; 161-200 : 30 ; 201-300 : 35 ; plus : 45), `ClimbRequirementDesc`. Distance maxi 15. Recouvrement avec le hissage (écarts 5 et 6) : À vérifier lequel le pathfinder choisit. La règle du bot « refuser écart ≥ 5 » est cohérente avec ce seuil.

**Vitesses de base** (`Parameters_Params.asset`, `defaultSpeed`) : sol 18, lac 11, rivière 11, océan 9, biome océan 9, marais 11 (unité À vérifier). Le serveur choisit la vitesse selon le type d'eau de la case de départ (`get_speed_on_water_type`), × `MovementMultiplier` du joueur, ×2 pour les transitions, ajustée par le pavage.

**Envoi** : le client appelle **`player_move({origin, destination, duration, move_type, timestamp, is_rp_walk})`** par segment de tuile, plus un segment « FinishMove » (origine = destination, durée 0) à l'arrêt (`MobileEntityBehavior.cs`). Types : 2 marche, 3 step up, 4 hoist, 5 descente, 6 marche/nage, 7 hissage nage, 8 descente nage. Un joueur monté ne peut pas appeler `player_move` ; il utilise `deployable_move`.

**Carte et « Set destination »** : clic gauche sur la grande carte = action « Move On Map » (`BitCraft.inputactions`), traitée comme **Déplacement** (`PlayerActionController.OnSelectImmediate` : en mode carte, Action et Cible sont ignorés, Action-ou-Déplacement devient Déplacement). **Interact n'a aucun effet sur la carte.** Touche de carte par défaut : M (Hotkeys « Map ») ; F2 : grille d'empire. Si Julien a mis Interact sur M, la touche Carte doit avoir été déplacée : À vérifier.

**Chariot et véhicules** (`Deployable_*.asset`, table `deployable_desc`, état `deployable_state_v2 {entity_id, owner_id, deployable_description_id, hidden…}`) :
- Cart (I) : capacité 1 (conducteur), stockage 4, `allowDriverExtract` oui, vitesse 15 (+ modificateur du joueur), rayon 1, rayon de montée 3, chemin « Vehicle Cart » (eau ≤ 4, ± 5 d'élévation). Wagon (I) : stockage 12, vitesse 10, **pas** de récolte. Ox (I) : 2 places, vitesse 18, pas de récolte.
- Montée : `deployable_mount({deployable_entity_id})` ; serveur : portée `mounting_radius`, pas déjà monté, place libre (propriétaire = conducteur, place 0), terrain compatible (pas immergé pour un véhicule terrestre). Descente : `deployable_dismount`. Touche rapide « Quick Board » (Maj+B par défaut) : monte le véhicule le plus proche à 5 cases (priorité à ceux du joueur) **ou descend** si déjà monté (`Player.QuickBoardDeployable`). Maj+V = « Quick Deploy/Store » : **ne jamais l'utiliser** (règle du projet : chariot toujours sorti).
- Un déployable ne suit pas le joueur seul (suivi auto : option Ox). Sa position est dans `mobile_entity_state`.
- Inventaire du véhicule : rempli par le butin dans un rayon de 15 cases de la ressource (§4).

## 8. `target_state` et sélection

- Table serveur `target_state {entity_id (joueur), target_entity_id}` ; reducer **`target_update({owner_entity_id, target_entity_id, generate_aggro})`** (`target_update.rs`) : autorise uniquement le propriétaire ; refuse une cible dont la vie est à 0 ; peut générer de l'aggro (menace) pour un ennemi.
- Le client envoie `target_update` à **chaque Interact sur une entité** (`PlayerActionController.OnSelectImmediate`, `TargetManager.ServerTargetChange`), donc aussi pour une ressource et pour le chariot. Le ciblage local n'est accepté que si l'entité a une vie > 0 (`health_state` ou `resource_health_state`).
- Raccourcis : **Q** = « Cible » (sélectionne sous le curseur sans agir) ; **Tab** = « Target Cycling » : passe à l'ennemi vivant suivant le plus proche (`TargetManager.CycleTarget`) ; **Échap** : efface d'abord la cible, ouvre le menu ensuite (`ProcessExit`).
- Usage : capacités avec `range > 0`, attaques, rétorsion (`RetaliateWhenAttacked`), cadre d'entité à l'écran, marqueur de cible des ennemis. Pour la récolte, la cible n'a **aucun effet de jeu** : seul le `target_entity_id` de `extract` compte.

## Pour le bot : confirme, contredit, explique

**Confirme**
- Seuil Escalade ≥ 5 : correct (coût d'endurance dès 5). Eau ≥ 5 : correct (nage).
- « Une touche / 2 s » pour les capacités : suffisant ; la vraie contrainte est la **recharge serveur** (60 s, 120 s) et l'endurance absolue, pas le rythme des touches.
- Confirmation par l'action « Extract » dans `player_action_state` (type Extract, `target` = id ressource, `last_action_result` Success) : c'est bien le bon signal, plus fiable que le contour.

**Contredit / corrige**
- « Le contour vert = objet récoltable » : faux. Le vert vaut aussi pour le chariot du joueur, un bâtiment utilisable, un joueur, un placeable. Le contour d'une ressource entraîne **en plus** celui de chaque déployable du joueur à ≤ 15 cases.
- « Le curseur indique l'outil manquant » : faux (§3). Seul le rouge l'indique.
- Interact n'est pas lié à une ressource : il agit sur l'entité survolée ; l'action par défaut du chariot du joueur est **Monter**.
- Reprise : le jeu ne reprend **jamais** seul après manque d'endurance (le bot a raison de relancer lui-même).

**Propositions**
1. **Premier coup, discriminer par la forme des contours.** Survol d'une ressource avec chariot à ≤ 15 cases : arbre **et** chariot verts ensemble. Chariot vert **seul** : le curseur est sur le chariot, ne pas appuyer. Arbre vert seul : chariot trop loin ou pas du joueur. Compter les **composantes connexes** vertes, pas seulement les pixels (le seuil 250 dépend de la résolution : la largeur est de 2 px, valeur À vérifier en capture).
2. **Couleurs de référence** à chercher : vert (0,164,23), orange (197,139,22), rouge (147,16,16), bleu (84,109,125) avec alpha 0,835 sur le fond (le pixel réel est mélangé, prévoir une tolérance : test de teinte plutôt que d'égalité). Rouge ou orange : ne pas appuyer.
3. **Viser le tronc (collider capsule), pas le feuillage** : le feuillage n'a pas de collider ; sous le feuillage le survol retombe sur la tuile du sol derrière l'arbre. Préférer le bas-milieu du tronc, loin du chariot à l'écran (le plus proche de la caméra gagne).
4. **Contrôle après M**, dans les 300 ms : lire `target_state` du joueur. Si la cible n'est pas l'id attendu (chariot, fougère, autre) : abandonner (Échap annule une action en cours ; vérifier que la marche s'arrête : À vérifier). Puis attendre `player_action_state` = Extract avec la bonne cible.
5. **Chariot monté** : si `mounting_state` contient le joueur, descendre (Maj+B, ou menu contextuel) avant toute autre action, et ne plus survoler le chariot. Jamais Maj+V.
6. **Fougères** : elles ont une recette (machete tier 2, niveau 20) et gagnent si elles sont devant l'arbre. Filtrer par type après le clic via `target_state` -> `resource_state.resource_id` -> `ResourceDesc.tag` (« Tree » contre « Fiber Plant »). Question pour Julien : accepter que la machete reste hors ceinture pour rendre les fougères rouges ?
7. **Reprise après endurance vide** : revérifier avant de recliquer que `resource_health_state.health > 0`, que la cible existe encore et que le contour est vert. Reprendre quand `stamina ≥ N × stamina_requirement` (N = quelques coups) plutôt qu'au minimum d'un coup, sinon la chaîne s'arrête à nouveau tout de suite. Le point d'écran reste valable tant que le joueur ne bouge pas.
8. **Appui court sur Interact** : le déclenchement est au **relâchement** ; garder la souris immobile jusqu'au relâchement, attendre ≥ 2 frames après le déplacement de souris avant de capturer et d'appuyer (contour posé à la frame suivante, hover recalculé).
9. **Capacités** : lire `ability_state` (cooldown) et `stamina_state` absolu ; ne pas lancer Let It Run en forêt ou mine (pêche, malus de récolte 15 %) ; Hewing Strikes (0 endurance) et Heavy Swings (25) seulement quand le buff correspondant n'est pas actif (`active_buff_state`).
10. **Déplacement sans chariot** : si un `player_move` échoue avec « Can't walk while in a deployable. », c'est que le joueur est monté.

## Questions encore ouvertes / À vérifier

- Rendu exact du contour (Linework absent du dépôt) : une capture de référence d'un arbre vert, rouge et d'un chariot lèverait le doute.
- Le collider du joueur local est-il survolable (contour vert sur soi) ? À vérifier.
- Touche Carte et touche Interact de Julien (M pour les deux ?) : demander.
- Plage de `stamina_requirement` et de régénération réelles en production (stats `ActiveStaminaRegenRate`, `PassiveStaminaRegenRate`) : À vérifier.
- Le paramètre 30 passé à `ShortestPathToOneOfNeighbors` (récolte) est un `maxCliffHeight` : sens exact À vérifier.

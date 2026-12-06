# Ciblage, sélection, récolte (analyse du dépôt open source, agent 3)

Source : `references/BitCraftPublic-complet/` (client Unity + serveur Rust). Date de l'analyse : 2026-12-06.
Suite du document (cadence, capacités, déplacement, véhicules, cible, « Pour le bot ») : [ciblage-et-recolte-suite.md](ciblage-et-recolte-suite.md).
Chemins du client : `Assets/_Project/...`. Chemins du serveur : `BitCraftServer/packages/game/src/...`.

## Résumé (10 lignes)

1. Le survol se décide par un **raycast physique** (`Physics.RaycastAll`) sur les colliders de 4 couches, pas par la grille : le collider le **plus proche de la caméra** gagne (`MouseHover.cs`, `MainSceneController.cs`).
2. Seulement si aucun collider n'est touché, repli sur la **tuile hexagonale** sous le curseur (ordre : ennemi, objet au sol, déployable, placeable, PNJ, joueur, coffre, ressource, bâtiment).
3. Contour : 4 couleurs fixes (vert 0/164/23, orange 197/139/22, rouge 147/16/16, bleu 84/109/125, alpha 0,835), largeur 2 px (asset `Outline_BitcraftSelection`). Le moteur de contour (Linework) n'est pas dans le dépôt : rendu final À vérifier par capture.
4. **Cause du chariot** : survoler une ressource met aussi en contour **tous les déployables du joueur à 15 cases ou moins** (`depositToDeployablesRange: 15`) avec la même couleur. Et si le chariot est le collider le plus proche de la caméra, c'est lui qui est survolé : Interact fait alors **Monter** (priorité 1000), pas Récolter.
5. Interact n'a **aucune touche par défaut**. L'action se déclenche au **relâchement** de la touche, à la position de la souris, comme un clic gauche d'action.
6. Récolte = `extract_start` puis `extract` (une paire par coup), enchaînés **automatiquement** par le client tant que la ressource a de la vie, l'endurance suffit et rien n'est annulé.
7. Endurance insuffisante : le serveur refuse (« Not enough stamina! »), la chaîne **s'arrête**, rien ne reprend seul. L'inventaire plein ne bloque pas : le surplus tombe au sol.
8. Un clic sur une entité envoie `target_update` : `target_state` du joueur dit donc **quelle entité le jeu a visée** (utile pour détecter le chariot).
9. Chemin calculé **côté client** (A* sur la grille) ; le serveur reçoit des segments `player_move` tuile par tuile et valide vitesse, durée, bornes, hitbox.
10. Capacités personnalisées : `ability_custom_activate`, recharge en secondes côté serveur, 4 barres de 12 emplacements (`ability_set`).

## 1. Survol et contour

**Qui décide de l'objet survolé** : `Scripts/GameSystems/UserInput/MouseHover.cs` (`Update`).
- Mise à jour à chaque frame si la souris bouge, sinon toutes les 0,1 s (`UpdateDelay`).
- Rayon caméra vers la souris. Raycast terrain (`MainSceneController.Raycast`, grille hexagonale) pour borner la distance.
- `RaycastEntitiesForPlayerAction` : `Physics.RaycastAll` sur les couches `BuildingColliders`, `ResourceColliders`, `CharacterCollider`, `EnemyColliders`. Un seul impact par entité (le plus proche), trié par distance puis par id d'entité.
- Distance maximale : celle du sol touché ; sinon `MaxRenderDistance (36) × TerrainOuterRadius × 2`. Rayon d'affichage des entités par défaut : 30 (`UserPrefs.EntityRadius`).
- Pour chaque impact (du plus proche au plus loin), `GetOutlineAndCursorForEntity` teste dans cet ordre : chantier, ennemi, objet au sol, **déployable**, placeable, PNJ, joueur, coffre, **ressource**, compagnon (onboarding), bâtiment. Le premier qui accepte gagne et fixe : id survolé, curseur, couleur.
- La ressource est refusée (donc ignorée, on passe à l'impact suivant) si pas de recette d'extraction ou vie à 0 (`AbilityExtract.IsEnabled`).
- Colliders des ressources : capsules du prefab, sauf celles dont un parent a un nom contenant « rass » (herbe) (`Lib/Generic/Feature.cs`, `SpawnColliders`). Les fougères (`Resource_Ferns`) ne sont **pas** exclues.
- Ctrl maintenu = mode combat : curseur épée, colliders d'ennemis agrandis.

**Types qui reçoivent un contour** (tous via `OutlineManager.SetOutline`) : ressources, bâtiments utilisables (`InteractPermission` différent de None), chantiers, déployables, placeables, PNJ, autres joueurs (et le joueur local si son collider est touché : À vérifier), ennemis, objets au sol, coffres, compagnon. Le terrain n'a pas de contour (sauf indicateurs de falaise, `CliffHighlighter` : À vérifier).

**Couleurs** (`StaticAssets/Prefabs/Systems/GameSystems.prefab`, composant `OutlineManager`, champs `greenColor` etc.). Espace colorimétrique du projet : Linéaire (`ProjectSettings.asset`, `m_ActiveColorSpace: 1`).

| Mode | RGB 0-255 | Hex | Alpha |
|---|---|---|---|
| Vert | 0 / 164 / 23 | #00A417 | 0,835 |
| Orange | 197 / 139 / 22 | #C58B16 | 0,835 |
| Rouge | 147 / 16 / 16 | #931010 | 0,835 |
| Bleu | 84 / 109 / 125 | #546D7D | 0,835 |

Pas de HDR : valeurs de 0 à 1 simples (0 ; 0,643 ; 0,090 pour le vert).

**Épaisseur et shader** : `StaticAssets/ScriptableObjects/Outline_BitcraftSelection.asset` : `width: 2` (pixels, Linework « WideOutline »), 2 couches de rendu (couche 2 : `occlusion: 2`, `closedLoop: 1`, couleur 0,7/0/0 ; couche 4 « sans test de profondeur » : couleur 0/1/0). `OutlineManager.cs` pose la couleur dans le global shader `_BitcraftOutlineColor` ; les shaders du jeu (`VertexColorStylized.shader`, `bitcraft_rock`, `bitcraft_celshader_update`, `Character Cel Shader`) renvoient cette couleur plate quand le mot-clé `_OUTLINE_COLOR` est actif. L'objet est déplacé sur la couche de rendu du contour **à la frame suivante** (`SetHighlightNextFrame`) : le contour apparaît au moins 1 frame après le changement de survol.
- Linework n'est **pas redistribué** (commentaire dans `OutlineManager.cs`, symbole `BITCRAFT_LINEWORK`). Donc le rendu exact (mélange avec le fond, couleur finale quand les valeurs par défaut de l'asset diffèrent des champs globaux) est **À vérifier** par capture réelle.

**Sens des couleurs** (`MouseHover.cs`) :
- Ressource : vert si `AbilityExtract.Evaluate` passe ; **rouge** sinon (outil absent ou trop faible, niveau trop bas, savoir manquant, permission de claim, buff requis, consommable manquant, véhicule interdit). Le curseur reste celui de l'outil.
- Bâtiment : orange si sans claim ; vert si usage permis ou atelier ; rouge si interdit ; portail désactivé : rouge.
- Déployable : **vert** si le joueur en est propriétaire (ou étal) ; orange si on peut monter passager ; rouge sinon.
- Ennemi : vert si l'arme de chasse correspond au niveau (`RecipeUtils.MeetsToolRequirement`), rouge sinon.
- Objet au sol : vert si propriétaire, orange si ouvrable par d'autres, rouge sinon. Chantier : orange (sans propriétaire), rouge (sans droit), vert sinon.
- PNJ et compagnon : bleu. Autre joueur, coffre, placeable : vert.
- Falaise inaccessible avec case bloquée : rouge.

## 2. Priorités, distances, cas du chariot

**Priorité entre objets proches** (arbre / fougère / chariot) :
- Il n'y a **pas de priorité par type entre collisions** : c'est la **distance caméra → collider** qui trie. L'ordre de type ci-dessus ne joue qu'à l'intérieur d'un même impact (une entité = un type) ou pour le repli par tuile.
- Une fougère placée devant un arbre sur la ligne de visée gagne (elle a une recette : machete tier 2, niveau 20, `Extraction_Ferns.asset`). Elle est rouge si le joueur n'a pas la machete.
- Repli par tuile (si aucun collider) : ordre ennemi, objet au sol, **déployable avant ressource**, placeable, PNJ, joueur, coffre, ressource, bâtiment (`GetOutlineAndCursorForCoords`). Un chariot posé sur la tuile survolée passe donc avant l'arbre.

**Pourquoi Interact prend le chariot** :
1. *Contour parasite* : `GetResourceOutlineAndCursor` ajoute `GetNearbyDeployables` : tout déployable du joueur à `DepositToDeployablesRange` = **15** cases du footprint de la ressource reçoit le même contour (`Parameters_Params.asset`). Raison : le butin va dans l'inventaire des déployables proches. Idem pour un atelier de craft survolé.
2. *Survol réel du chariot* : si le chariot est l'impact le plus proche de la caméra, `HoveredEntityId` = le chariot.
3. Action alors choisie (`PlayerActionController.GetActions`, `AddDeployableAbilities`) : **Monter** (`AbilityDeployableMount`, priorité 1000) avant **Ouvrir le stockage** (priorité 900). Le joueur marche à 1 case et appelle `deployable_mount` (portée serveur `mounting_radius` = 3 pour Cart I).
4. Un chariot monté bloque `player_move` (« Can't walk while in a deployable. »). `Cart (I)` autorise la récolte du conducteur (`allowDriverExtract: 1`), pas Wagon, Ox.

**Distances d'interaction** :
- Récolte : `ExtractionRecipeDesc.range` = 1 pour arbres et fougères testés. Le client marche jusqu'à portée (`AbilityExtract.ActivationRange` + rayon du déployable). Serveur : refuse si distance au footprint non périmètre le plus proche > `range + rayon_déployable + 1,0` (`extract.rs`).
- Monter : `ActivationRange 1` côté client, 3 côté serveur. Ouvrir stockage : 15 (`WithdrawFromDeployablesRange`). Capacité à cible : `range + 3` côté serveur (`ability_custom_activate.rs`).

## 3. Curseurs (`DynamicCursor.cs`, `MouseHover.cs`)

Liste dans l'ordre de l'enum : Normal, HoldMove, Hand, Building, Speech, Scythe, Axe, Sword, Pickaxe, Shovel, Knife, Fishing, Climb, Enter, InspectEntity. Images 64x64 (32x32 sous macOS), point chaud en haut à gauche (0,0).

| Situation | Curseur |
|---|---|
| Ressource | celui de l'outil de la **première** exigence de la recette : Axe, Pickaxe, Shovel, Knife, Scythe, « Fishing Rod »→Fishing ; tout autre outil (machete, etc.) ou aucun outil : **Hand** |
| Ennemi, mode combat (Ctrl) | Sword |
| Déployable, placeable, objet au sol | Hand |
| Bâtiment, chantier, coffre, pavage/pilier en mode édition | Building |
| Portail | Enter |
| PNJ si `CanChat()` | Speech |
| Flanc de falaise escaladable | Climb |
| Déplacement par appui long | HoldMove |
| Rien, carte ouverte, UI sous la souris, incapacité | Normal |
| Étiquettes de l'interface (Alt) | InspectEntity |

**Le curseur n'indique PAS l'outil manquant.** Seule la **couleur du contour** (rouge) l'indique. Le curseur d'outil s'affiche même sans l'outil.

## 4. Séquence de récolte (client puis serveur)

1. Interact (relâchement de touche, `Press(behavior=1)`) ou clic droit « Cible + Déplacement + Interaction » : `Interact_OnPerformed` ignoré si le pointeur est sur l'UI ou si le pan caméra vient de finir. Puis `OnClick(Action)`. Refus si position locale trop éloignée de celle du serveur (bannière « out of sync »).
2. `GetActions` : entité = `MouseHover.HoveredEntityId`. Action par défaut = première avec priorité ≥ 0 (Extract : 1000, sauf tutoriel). Si l'entité visée n'est pas 0 : **`target_update`** est envoyé (`TargetManager.ServerTargetChange`).
3. `AbilityBase.TryExecute` : si loin, marche d'abord (`LocalPlayerAction.FollowPathToResource`, A* client, `player_move` par segment). À l'arrivée : `Evaluate` (voir `AbilityExtract.cs`, sans test d'endurance) puis `RequestManager.Extract`.
4. `RequestManager.Extract` : délai = `time_requirement / (vitesse_métier + GatheringSpeed − 1)`. Envoie **`extract_start({recipe_id, target_entity_id, timestamp, clear_from_claim})`**, attend le délai, puis **`extract(...)`** avec `timestamp` = début + délai.
5. Serveur `extract_start` : valide (dry run) tout (`extract.rs`, `reduce_with_options`) puis écrit `player_action_state` (type Extract, cible, `recipe_id`, durée en ms).
6. Serveur `extract` : revalide, **retire l'endurance** (`stamina_requirement`), usure d'outil, calcule les dégâts, insère le butin, met à jour `resource_health_state`, écrit `extract_outcome_state` (cible, dégâts, critique) et l'événement `extract_event`.
7. **Coup suivant automatique** (`ExtractHandler.React`) : si la ressource a encore de la vie et que la validation client (permission, outil, niveau, consommables) passe, `RequestManager.Extract(..., request.Timestamp)` relance sans clic. Sinon fin d'animation et barre cachée.
8. Fin : vie à 0 : ressource supprimée (`despawn_self`), butin de destruction ajouté, remplacement éventuel, `player_action_state` passe à `None`.

**Validations serveur** (`extract.rs`) : pas incapacité ; timestamp ; recette ; **endurance ≥ `stamina_requirement`** (« Not enough stamina! ») ; ressource existante et de la bonne recette (« Deposit already depleted. » si finie) ; contribution (pistes) ; pas de nage profonde sans déployable ; distance (voir §2) ; permission de claim ; **outil** dans la ceinture (`ToolDesc::get_required_tool` : emplacement de ceinture du type d'outil, niveau d'outil ≥ niveau exigé, niveau du joueur ≥ exigence de l'équipement) sauf `allow_use_hands` ; niveau de compétence ; empire ; savoirs ; buffs requis.

**Dégâts et nombre de coups** : dégât = puissance de l'outil + puissance du métier, multipliée par le critique, borné par la vie restante. Vie de la ressource : `ResourceDesc.max_health` (bouleau adulte 2115 ; fougère 2000). Nombre de coups réel : À vérifier (dépend de la puissance de l'outil, 12 à 41 pour les haches testées). Endurance par coup : `stamina_requirement` (arbre et fougère tier 2 : 0,89, groupe `T2_StaminaDrain`). Temps de base : 1,6 s (valeurs des assets du dépôt ; le serveur en production peut différer : À vérifier).

**Barre de progression** : `ExtractHandler.ShowResourceProgress` (`UIState.ShowActionProgress`) : total = `max_health`, progression = `resource_health_state.health`. C'est donc la **vie de l'arbre**, pas le temps du coup.

**Endurance vide** : le serveur refuse `extract_start` (échec de l'action, `last_action_result` = Fail). Le client annule sa file (`RequestManager.PlayerActionState_OnUpdate`), affiche l'erreur. **Aucune reprise automatique** : après régénération (3 s sans dépense puis régénération passive, tick 1 s, `playerRegenTickMillis`), il faut relancer l'action.

**Inventaire plein** : la récolte **réussit** quand même. Ordre de remplissage : poche portefeuille, inventaire du joueur, inventaires des déployables à 15 cases (réglages `fill_player_inventory`, `fill_deployable_inventory_first`). Le surplus d'objets devient un objet au sol (`DroppedInventoryState`) à la position du joueur ; les cargos apparaissent autour de la ressource (`inventory_state.rs`).

Escape pendant la coupe : `HotkeysActions.ProcessExit` annule l'action « interruptible » (pas les déplacements).

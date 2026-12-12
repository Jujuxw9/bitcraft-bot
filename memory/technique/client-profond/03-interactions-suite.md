# 3 (suite). Les 91 classes de capacités

Suite de [03-interactions.md](03-interactions.md). Dossier : `Assets/_Project/Scripts/GameSystems/Abilities/`. 91 fichiers : 1 classe de base (`AbilityBase`), 76 actions ou aides, 14 actions de maître de jeu.

Lecture du tableau :
- **Prio** : ordre de l'action. Négative = seulement dans le menu (Maj + clic droit), jamais par M ni clic droit. « — » = pas d'action dans le monde (inventaire, barre d'action).
- **Portée** : distance à laquelle le personnage s'arrête, en **petites cases** (3 = 1 case du HUD). « 0 » = sur la case.
- **Curseur et contour** : ils ne viennent pas de ces classes mais du type d'objet ; voir la fiche, 2.2 et 2.3.
- **Appel** : méthode du client (`RequestManager`) ; le reducer exact est dans [02-actions-du-joueur-suite.md](02-actions-du-joueur-suite.md).

## A. Actions sur un objet du monde, possibles par M et clic droit

| Classe | Texte | Cible | Prio | Portée | Refus principaux | Appel |
|---|---|---|---|---|---|---|
| `BuildingActivateBuff` | Activate Buff | bâtiment qui vend un bonus | 3000 | 1 | droit d'usage, territoire d'empire, monnaie d'empire | fenêtre de confirmation, puis `ActivateBuildingBuff` |
| `BuildingUse` | selon le type : Open Bank, Craft, Open Storage, Enter, Leave | bâtiment | 2000 | 1 (0 sans partie pleine) | droit d'usage, portail fermé, véhicule interdit au portail, marché ou waystone hors colonie | fenêtre locale, `EnterPortal`, `UseElevator` ou logement |
| `OpenDroppedInventory` | View Dropped Items | objets au sol, les siens ou sans propriétaire | 1010 | 1 | — | fenêtre locale |
| `Extract` | verbe de la recette : Chop, Gather… | ressource avec des PV | 1000 | portée de la recette (1 pour arbres et fougères) | voir la fiche, 2.4 | `Extract` |
| `Climb` | Climb Up / Down | flanc de falaise voisin | 1000 | 0,1 | case d'arrivée occupée, endurance, aptitude à grimper | `Climb` |
| `DeployableMount` | Pull, Steer, Board, Mount | véhicule | 1000 | place du conducteur | déjà sur un véhicule, pas à soi (1 place), complet, échoué, dans l'eau | `MountDeployable` |
| `DeployableDismount` | Dismount, Disembark | véhicule où l'on est | 1000 | sur place | — | `DismountDeployable` |
| `DeployableOpenSiege` | Open Siege | engin de siège | 1000 | 1 | — | fenêtre locale |
| `NpcTalk` | Talk | PNJ | 1000 | 7 (s'approche à 2,8) | — | dialogue local |
| `OpenChest` | Open Chest | coffre à butin | 1000 | 1 | — | fenêtre locale |
| `PlaceableInteract` | verbe de l'objet | objet posé | 1000 | selon l'objet | à la nage, objets manquants (vérifié **avant** de marcher) | `PlaceableInteract` |
| `ProjectSiteOpenUI` | Build | chantier | 1000 | 1 | droit d'usage | fenêtre locale |
| `StageAttack` | Attack … | ennemi vivant, joueur en duel | 1000 | arme | mauvaise arme | combat (fiche 9) |
| `FurnitureEmote` | s'asseoir, etc. | meuble | 1000 | 0 | sur un véhicule, geste inconnu, place prise (vérifié **avant** de marcher) | `Emote` |
| `DeployableOpenStorage` | View … Storage | son véhicule avec coffre, ou étal | 900 | 15 | — | fenêtre locale |
| `BuildingSetHome` | Set Quick Teleport | bâtiment résidentiel | 105 | 1 | droit d'usage | confirmation, puis `SetHome` |
| `Move` | (caché) | sol | 0 | — | passager | trajet (fiche 5) |

Priorités égales (1000) sur un même objet : monter et descendre s'excluent ; un meuble est aussi un bâtiment, et « utiliser » (2000) passe avant.

## B. Actions du menu seulement (Maj + clic droit)

| Classe | Texte | Cible | Prio | Portée | Condition ou refus | Appel |
|---|---|---|---|---|---|---|
| `BuildingReportName` | signaler un nom | bâtiment nommé, colonie, note | −2 | — | nom donné par un joueur | fenêtre de signalement |
| `BuildingCollectCrafts` | Collect N crafts | atelier avec ses fabrications | −150 | 1 | au moins une fabrication à soi | `CollectCraftAll`, `PlayerPassiveCraftCollectAll` |
| `Compendium` | Open in Compendium | ressource, bâtiment, chantier, objet | −200 | — | tutoriel | fenêtre locale |
| `PillarShapingRemove` | Remove Pillar Shaping | pilier décoré | −300 | 2 | véhicule, droit Build, combat | `DestroyPillar` |
| `PillarShapingAdd` | (caché) | case, en mode décor | −300 | 2 | — | `PlacePillarShaping` |
| `PavingRemove` | Collect / Destroy Paving | case pavée | −310 | 1 | véhicule, bâtiment dessus, droit Build, combat | `DestroyPavingTile` |
| `PavingAdd` | (caché) | case, en mode pavage | −310 | 1 | — | `PaveTile` |
| `ProjectSiteDeconstruct` | Deconstruct | chantier | −310 | 1 | droit Build | confirmation, puis `CancelProjectSite` |
| `PlayerReport` | Report … | autre joueur | −400 | — | — | fenêtre de signalement |
| `PlayerMute`, `PlayerUnmute` | Mute, Unmute | autre joueur | −410 | — | — | réglage du chat |
| `PlayerAddFriend` | Add … to Friends | autre joueur | −420 | — | — | `AddFriend` |
| `PlayerDuel` | Duel … | autre joueur | −430 | — | bloqué | `PlayerInitiateDuel` |
| `PlayerOpenTrade` | Trade with … | autre joueur | −440 | — | bloqué | `PlayerInitiateTradeSession` |
| `PlayerWhisper` | Whisper … | autre joueur | −450 | — | — | chat |
| `ClearOnClaim` | Clear Resource | ressource dans **sa** colonie | −500 | portée de la recette | membre, droit Build, à la nage | voir la suite de la fiche 2 |
| `DeployableMoveOffBounds` | Move … Out | son véhicule coincé dans un arbre, un bâtiment, un chantier | −500 | — | véhicule sur une case pleine | `DeployableMoveOffBounds` |
| `DeployableMoveOffClaim` | Move … Off Claim | véhicule sur une colonie | −510 | — | propriétaire ou co-propriétaire de la colonie | confirmation, puis `MoveDeployableOffClaim` |
| `DeployableStore` | Collect … to Vault | son véhicule | −600 | 1 (aucune si monté) | engin de siège | `StoreDeployable` |
| `PlaceCargo` | Place Cargo | sol, avec un cargo porté | −600 | 0 | droit, case occupée, eau, passager | `DropCargo` |
| `DeployableToggleAutoFollow` | Enable / Disable Auto-Follow | son véhicule, si le modèle suit seul | −800 | — | Cart et Wagon I : non | `DeployableToggleAutoFollow` |
| `BuildingDeconstruct` | Deconstruct | bâtiment | −900 | 1 | droit Build, tour de guet, ruine, portail | `Deconstruct` |
| `BuildingRepair` | Repair | bâtiment abîmé | −910 | 1 | membre, déjà réparé | `RepairBuilding` |
| `BuildingOpenMoveUI` | Move Building | bâtiment | −910 | — | droit Build, type fixe | mode construction |
| `BuildingUpgrade` | Upgrade | bâtiment | −920 | 1 | membre. Pas ajoutée à la liste du clic (`PlayerActionController.cs:1212-1224`) | — |
| `WatchtowerMarkForSiege` | Mark For Siege | tour de guet | −1000 | 4 | droit d'empire, siège en cours | `EmpireMarkForSiege` |
| `WatchtowerStartSiege` | Begin Siege | tour de guet | −1010 | 18 | marquée avant, capsule portée | `StartSiege` |

## C. Inventaire, barre d'action, touches

Pas de cible dans le monde. Certaines ont une priorité, utilisée dans le menu d'une case d'inventaire.

| Classe | Rôle | Refus principaux | Appel |
|---|---|---|---|
| `PocketBase` | base des actions d'une case d'inventaire | — | — |
| `Eat` | manger | pas dans son sac, pas un aliment | `Eat` |
| `Custom` | capacités (Hewing Strikes…) | fiche 2, 2.5 et 2.6 | `ActivateCustomAbility` |
| `CombatAction` | coup de combat | pas de cible, arme, endurance ; vérifié avant de marcher ; fait descendre du véhicule | `Attack` (fiche 9) |
| `Emote` | geste | geste inconnu, sur un véhicule | `Emote` |
| `RpWalk` | marcher lentement | — | réglage local |
| `Prospect` | prospecter | à la nage, biome, équipement, objets | `Prospect` |
| `DeployableDeploy`, `DeployableToggle` | sortir, ranger un véhicule ; à plus de 100 cases ou dans une autre dimension : récupération | engin de siège | `DeployDeployable`, `StoreDeployable` |
| `EquipPreset` | changer de tenue | — | `EquipmentPresetActivate` |
| `Equip`, `Unequip` | mettre, enlever un équipement | niveau, pas de place | `PlayerAddEquipment`, `PlayerRemoveEquipment` |
| `AddToToolbelt`, `RemoveFromToolbelt` | outil vers la ceinture, et retour | niveau, pas un outil | `SwapPocketContents` |
| `AddToActionBar` | aliment ou objet à poser dans la barre | autre objet | `AddAbilityToEmptySlot` |
| `PickUp` | prendre un objet au sol | déjà un cargo porté | voir fiche 7 |
| `Drop` | poser au sol | dans un bâtiment, case pleine | `PlayerDropItemsInPocket` |
| `Transfer`, `TransferAll` | vers l'autre inventaire ouvert (banque, coffre, chariot) | pas de place, pas à soi ; **Maj = tout, Ctrl = 1** | `ItemStackMove`, `ItemStackMoveAll` (fiche 7) |
| `SplitStack` | couper une pile | portefeuille | fenêtre locale |
| `WithdrawFromWallet` | sortir de la monnaie | portefeuille seulement | voir fiche 7 |
| `Trade` | ajouter à un échange | pas d'échange en cours | `PlayerAddItemToTrade` |
| `AddMaterial` | donner au chantier | pas demandé | `AddProjectMaterials` |
| `SupplyClaim` | ravitailler la colonie | cargo seulement, déjà pleine | `ResupplyClaim` |
| `Convert` | convertir un objet | à la nage, pas assez | voir fiche 7 |
| `Read` | lire un savoir | déjà connu | fenêtre locale |
| `TeleportFromItem` | objet de téléportation | tutoriel | voir fiche 7 |
| `Vault` | acte de propriété vers le Vault | pas un acte | `ConvertDeedIntoCollectible` |
| `FindTrades` | chercher des offres | — | fenêtre locale |
| `PlaceablePlace` | poser un objet | quantité, niveau, outil | mode de pose |

## D. Débogage et maître de jeu

- `DebugCopyEntityId` (−2), `DebugShowFootprint` (−3) : débogage. Présence en production non vérifiée.
- 14 actions « [GM] » (−20 à −130) : `CheatDeconstructBuilding`, `CheatDespawnEnemy`, `CheatDespawnResource`, `CheatMoveBuilding`, `CheatPave`, `CheatPillarShaping`, `CheatPlaceBuilding`, `CheatPlaceFromCompendium`, `CheatRemovePaving`, `CheatRemovePillarShaping`, `CheatShowBuilder`, `CheatTerraformDown`, `CheatTerraformReset`, `CheatTerraformUp`. Absentes de la version publique (`BITCRAFT_PRODUCTION`, `PlayerActionController.cs:891-927`). Le bot n'a rien à en faire.

## Ce que le bot doit retenir

1. Par M, seules les actions du tableau **A** peuvent partir. Aucune ne détruit ni ne vend ; « Activate Buff » et « Set Quick Teleport » demandent une confirmation.
2. Les actions gênantes (ranger le chariot, démolir, signaler un joueur) sont **toutes** dans le menu. Le bot ne doit pas choisir une ligne du menu par sa position, seulement par son texte lu.
3. Entrer dans un portail et grimper partent **sans confirmation** par M.

Méthode : `AbilityBase`, `Extract`, `BuildingUse`, `Climb`, les véhicules, `OpenChest`, `NpcTalk` et `PlaceCargo` lus en entier. Pour les autres : texte, priorité, portée, refus et appel relevés par un script, sans lecture complète.

# Données statiques : valeurs utiles au bot (agent 5, partie 1, suite)

Source : `Assets/_Project/StaticData/ScriptableObjects/` (instantané du 04/12/2026). Retour : [donnees-statiques.md](donnees-statiques.md).
Les guid ont été résolus par les `.meta`. Valeurs lues dans les `.asset` (non libres : valeurs seules).

## 2a. Arbres T1 à T5 (tag `Tree`, hors souches, hors arbres plantés)
Colonnes : palier, id, nom, `maxHealth`, `scheduledRespawnTime` (s), cases de l'empreinte (`footprint`), modèle.
| T | id | Nom | maxHealth | Respawn (s) | Empreinte | Modèle |
|---|---|---|---|---|---|---|
| 1 | 12 | Young Beech Tree | 3 000 | 600 | 4 cases | TreeBeechYoung |
| 1 | 14 | Young Oak Tree | 3 000 | 600 | 4 cases | TreeOakYoung |
| 1 | 19 | Mature Beech Tree | 12 000 | 600 | 7 cases | TreeBeechAdult |
| 1 | 21 | Mature Oak Tree | 12 000 | 600 | 8 cases | TreeOakAdult |
| 1 | 11 | Dead Tree | 3 000 | 600 | 1 | TreeDead |
| 2 | 13 | Young Birch Tree | 5 500 | 0 | 1 | TreeBirchYoung |
| 2 | 20 | Mature Birch Tree | 22 000 | 0 | 1 | TreeBirchAdult |
| 2 | 18 | Dendro Tree | 6 000 | 1 800 | 1 | TreeDendro |
| 3 | 15 | Young Spruce Tree | 11 000 | 0 | 1 | TreeSpruceYoung |
| 3 | 27 | Mature Spruce Tree | 40 000 | 0 | 1 | TreeSpruceAdult |
| 3 | 28 | Large Fallen Tree | 100 000 | 1 800 | 36 | LargeFallenTree |
| 3 | 1908426535 | Windswept Tree | 80 000 | 1 800 | 15 | WindsweptTree |
| 4 | 16 | Young Pine Tree | 20 000 | 1 800 | 1 | TreePineYoung |
| 4 | 26 | Mature Pine Tree | 80 000 | 10 800 | 1 | TreePineAdult |
| 4 | 32 | Ancient Pine Tree | 400 000 | 0 | 7 | TreePineAncient |
| 4 | 1566846336 | Rosewood Tree | 25 000 | 0 | 3 | RosewoodTree |
| 4 | 74824355 | Tropical Tree | 100 000 | 600 | 1 | TreeTropicalUncharted |
| 5 | 33 | Mature Cypress Tree | 160 000 | 0 | 26 | CypressTreeMature |
| 5 | 34 | Ancient Cypress Tree | 800 000 | 0 | 55 | CypressTreeAncient |
| 5 | 31 | Dead Cypress Tree | 10 000 | 10 800 | 9 | CypressTreeYoung |
| 5 | 30 | Stunted Cypress Tree | 5 000 | 10 800 | 1 | WillowTree |
Notes :
- Il n'existe PAS de « Young Cypress » ni de « Young Spruce » T5 : en T5 le bot ne verra que Mature/Ancient/Dead/Stunted. Les noms « Young » T1 à T4 sont : Beech, Oak (T1), Birch (T2), Spruce (T3), Pine (T4). Les « Mature » : Beech, Oak (T1), Birch (T2), Spruce (T3), Pine (T4), Cypress (T5).
- Maker's Tree : extraction `Extraction_Maker'sTree.asset` et croissance `FruitlessMaker'sTree` existent ; ressource non lue en détail.
- `maxHealth` : le nombre de coups dépend de la puissance de l'outil (hache T1 : power 8) et de `timeRequirement` 1,6 s par coup. Formule exacte des dégâts : **À vérifier** (code serveur `extract`).
- Hexite Infused Trees T1 à T10 (tag `Hexite Infused Tree`, `maxHealth` 500 à 950) : à ne pas confondre avec les arbres ordinaires.
- Plantés par les joueurs : « Planted X Tree » (`maxHealth` 1 705 en T1) et « Fully Grown X Tree » : autres ids (1011009, 1012010…).

### Respawn et croissance (important)
- **Pas de croissance Young vers Mature pour les arbres sauvages.** `ResourceGrowth` ne concerne que les plantations : `Growing Oak Sapling` vers `Young Oak Tree` en 600 s ; `Planted Oak Sapling` vers `Planted Oak Tree` en 3 600 s ; `Planted Oak Tree` vers `Fully Grown Oak Tree` en 10 800 s. (Idem hêtre, bouleau, épicéa, pin, érable, cyprès, saule, dendro.)
- Respawn (serveur, `resource_deposit.rs`) : à l'abattage, si `scheduledRespawnTime > 0`, un minuteur fait revenir la **même ressource dans le même chunk** après ce délai, **presque jamais au même endroit** (corrigé le 12/12 : 20 cases au hasard d'abord, ancienne place en dernier ; [fiche 10](../client-profond/10-monde.md), 2.5) (seulement ressources de « clump » à une seule ressource, overworld). Chêne/hêtre T1 : 600 s = 10 min. Bouleau/épicéa : 0, donc pas de réapparition sur place.
- Pour les ressources à 0 : un agent de régénération (`resources_regen.rs`) en remet au hasard quand le total tombe sous 95 % de la cible monde. Cadence : `resourcesRegenTickMillis` 60 000, boucles 10 (Parameters).
- Placement initial (outil de génération `WorldGeneration4.0`) : Young Oak : Calm Forest 0,0024, Safe Meadows 0,005, Autumn Forest 0,001, Jungle 0,004, Sapwoods 0,01 ; Mature Oak : Calm Forest 0,003, Safe Meadows 0,005, Autumn Forest 0,0014, Jungle 0,008 ; Young Beech : Calm Forest 0,022, Safe Meadows 0,02, Pine Woods 0,003, Sapwoods 0,003 ; Mature Beech : Calm Forest 0,0024, Autumn Forest 0,0016, Safe Meadows 0,01, Sapwoods 0,0016 (chances par case, valeurs de génération ; l'état réel du monde peut différer).

## 2b. Extraction (récolte des arbres)
Champs d'une ligne `Extraction` : `target` (ressource), `extractedStacks[chance, item/cargo]`, `timeRequirement`, `staminaRequirement` (lien vers `_Globals/PointGroup`), `toolDurabilityLost`, `toolRequirements[tool, tier]`, `levelRequirements[skill, level]`, `range`, `verbPhrase`, `experiencePerProgress`, `recipePerformance` (animation), `spawnedPlaceables`.
Tous les arbres lus : `timeRequirement` 1,6 s, `range` 1, `toolDurabilityLost` 0, verbe « Chop ». Ce qui change :
| Palier | Outil (type Axe) | Niveau Forestry | Stamina | Arbres |
|---|---|---|---|---|
| T1 | tier 1 | 1 | 0,75 | Young/Mature Beech, Young/Mature Oak (Dead Tree : sans niveau) |
| T2 | tier 2 | 20 | 0,89 | Young/Mature Birch, Dendro |
| T3 | tier 3 | 30 | 1,03 | Young/Mature Spruce, Windswept |
| T4 | tier 4 | 40 | 1,16 | Young/Mature/Ancient Pine, Tropical (42) |
| T5 | tier 5 | 50 | 1,28 | Mature/Ancient Cypress |
| T6 | tier 6 | 60 | 1,41 | Young/Mature Maple |
Autres : T7 1,52 ; T9 1,75 (Sapwood). Unité de la stamina : **À vérifier** (dépense par coup ou par récolte).
Butin du Mature Oak (ligne `Extraction_MatureOakTree`) : 7 lignes ; deux à chance 1 (dont « Peculiarly Shaped Oak Wood drop », objet « Forestry Ingredient »), puis Tree Sap 0,48 %, T1 Bark Output 1,4 %, Oak Seed 0,48 %, Owl Feather 0,0486 %, un cargo (Rough Wood Trunk) 1,2 %. Un autre objet à chance 1 a pour nom de fichier « Map to Ice Chest Drop » (objet saisonnier) : association à confirmer, **À vérifier**.
À l'abattage (`Resource.onDestroyYieldItems`) : 1 cargo « Rough Wood Trunk » (cargo id 1000, tier 1). C'est le tronc que le joueur porte (voir note « chariot »).
Aussi : `spawnedPlaceables` (cache de nourriture « Basic Tree Food Stash », chance 0,5 %).

## 2c. Outils (`Tool`, `ToolType`)
- 16 types d'outils : Axe (id 1), Bow, Chisel, CombatWeapon, Hammer, HexiteTuner, Hoe, Knife, Machete, Mallet, Pickaxe (id 4), Pot, Quill, Rod, Saw, Scissors.
- `Tool` : `item`, `toolType`, `tier` (stocké côté serveur sous `level`), `power`. 595 fichiers, dont 175 modèles distincts, avec variantes de rareté ([Common], [Uncommon], [Rare], [Epic], [Legendary], [Mythic]).
- Haches (Common) : Flint T1 power 8 ; Ferralith T2 power 12 ; Pyrelite T3 13 ; Emarium T4 14 ; Elenvar T5 16 ; Luminite T6 18 ; Rathium T7 20 ; Aurumite T8 23 ; Celestium T9 26 ; Umbracite T10 29 ; Astralite T11 32 ; Developer Axe T11 power 10 000 (outil de développement).
- Répartition des tiers dans `Tool` (nombre de fichiers) : T1 15, T2 12, T3 24, T4 36, T5 48, T6 60, T7 à T9 72 chacun, T10 72, T11 112.
- Règle serveur (`game/static_data/tool.rs`, `get_required_tool`) : l'outil doit être dans la **ceinture d'outils**, dans l'emplacement du type (par exemple Axe), avec `level >=` exigence, et le joueur doit avoir le niveau de compétence de l'équipement. Sinon message « You must have an Axe tier N or higher on your toolbelt » ou « You need a higher skill to use your … ». Le bot décide d'après la ceinture : conforme.

## 2d. Marche et pathfinding
- `Pathfinding_Player` : marche sur terre et eau peu profonde, nage (`canSwim`), `maxWaterDepth` 100, escalade montante : écart d'altitude 2 (type 2), 3 (type 3), 6 (type 4) ; descente : -2 (type 2), -6 (type 5). Exige des transitions (`requiresTransitions` 1).
- 41 profils : ennemis (dont fuyant la lumière), familiers, une trentaine de véhicules (charrettes, radeaux, skiffs, monture : bœuf, cerf, chèvre, oiseau…).

## 2e. `Parameters` (une ligne) : constantes utiles
- Vitesse par type de surface : Ground 18, Lake 11, River 11, Ocean 9, OceanBiome 9, Swamp 11 ; `swimSprintSpeedMultiplier` 1,5 ; `rpWalkSpeed` 9. Unité : **À vérifier**.
- Cycle : `daytime` 5 700 s, `nighttime` 1 200 s (voir rendu, section jour/nuit).
- `respawnSeconds` 15 ; `autoRespawnAttempts` 20 ; `minSecondsToPassiveRegenHealth/Stamina` 3 ; `playerRegenTickMillis` 1 000 ; `starvingTickMillis` 1 000, `starvingDamage` 1.
- Portées : `discoveryRange` 6, `maxBuildRange` 20, `withdrawFromDeployablesRange` et `depositToDeployablesRange` 15, `quickBoardRange` 5, `duelRange` 30, `floatingOriginDistanceThreshold` 200.
- Inventaire : `defaultNumInventoryPockets` 25, `defaultNumToolbeltPockets` 15 ; `droppedInventoryOwnershipSeconds` 300, `droppedInventoryDespawnSeconds` 3 600 ; `craftingLockDurationSecs` 300.
- Téléportation : `teleportChannelTimeHome` et `…Waystone` 7 s ; coût `teleportationCostPerLargeTile` 0,0025 ; ×15 si inventaire plein.
- Agro : `signInAggroImmunity` 15 s, `respawnAggroImmunity` 30 s, `newUserAggroImmunity` 300 s.
- `resourceGrowthTickRateMilliseconds` 1 000 ; `enemyRegenTickMillis` 10 000.
- **Déconnexion automatique** : pas dans `Parameters`. C'est du code serveur (`agents/auto_logout_agent.rs`) : toutes les 30 s, tout joueur sans activité depuis **30 minutes** est déconnecté (raison « Inactivity »). Ce qui compte comme activité (`player_timestamp_state`) : **À vérifier**. Le bot ne contrôle pas cela (lecture seule) : l'activité vient du jeu réel piloté au clavier.
- `_Globals` : surtout des « PointGroup » (valeurs de stamina/expérience par action, ex. `T1_StaminaDrain` = 0,75) et des « RecipePerformance » (animation, matériau, son par action).

## Pour le bot
- **Confirme** : Young/Mature T1 (chêne, hêtre) = hache tier 1, Forestry 1, 1,6 s/coup, stamina 0,75, portée 1.
- **Corrige une hypothèse possible** : les paliers T2 et plus demandent aussi un niveau de compétence (Birch 20, Spruce 30, Pine 40, Cypress 50). Un joueur avec une hache T2 mais Forestry < 20 ne peut pas récolter le bouleau : le bot doit tester le niveau, pas seulement l'outil.
- **Utile** : un arbre T1 abattu réapparaît 10 min plus tard **ailleurs dans le même chunk** (corrigé le 12/12) ; en T2/T3 (Birch, Spruce) non. Revenir dans le chunk après 600 s, et relire la liste.
- **Utile** : `maxHealth` Young 3 000 contre Mature 12 000 (rapport 1:4) : le Mature prend ~4 fois plus de coups (sauf si la puissance change). Le butin à l'abattage (1 tronc) est identique dans les deux fiches. À vérifier : dégâts par coup.
- **Proposition** : remplacer `BitCraft_GameData` par les tables `*_desc` du serveur, ou par un JSON dérivé des `.asset` ; comparer une fois pour clore Q-004.

# Données statiques du jeu (agent 5, partie 1)

Dépôt analysé : `references/BitCraftPublic-complet/` (instantané du 04/12/2026). Chemins relatifs à `Assets/_Project/`.
Lecture seule. Les valeurs chiffrées ci-dessous viennent des fichiers `.asset` (non libres : on cite des valeurs utiles, pas de copie).
Suite (arbres, extraction, outils, constantes) : [donnees-statiques-suite.md](donnees-statiques-suite.md). Rendu : [rendu-des-ressources.md](rendu-des-ressources.md).

## Résumé (10 lignes)
1. **Q-004 : oui.** Les valeurs sont toutes dans le dépôt : `StaticData/ScriptableObjects/<Table>/*.asset` (≈ 50 300 fichiers, un par ligne de table).
2. Ce sont la source de vérité : le serveur reçoit ces fichiers par l'éditeur Unity (réducteurs `stage_*` puis `import_*`) et les publie dans les tables `*_desc`.
3. Format : YAML Unity texte. Les liens entre tables sont des `guid` (résolus par les `.meta`), pas des ids : un lecteur doit lire les `.meta`.
4. Le client ne lit PAS ces `.asset` en jeu : il reçoit les `*_desc` du serveur (WebSocket) comme le bot. Les `.asset` ne servent qu'à l'éditeur.
5. Correspondance 1 pour 1 avec les tables `*_desc` (Resource 914 = `resource_desc`, Extraction 807 = `extraction_recipe_desc`, Tool 595 = `tool_desc`…).
6. Écart de nommage : `Tool.tier` (fichier) devient `level` côté serveur ; `Extraction` devient `extraction_recipe_desc`.
7. Comptes à comparer avec `BitCraft_GameData` : **À vérifier** (pas d'accès Internet). Le dépôt peut aussi être en avance ou en retard sur le serveur en ligne.
8. Les arbres Young/Mature T1-T5 sont tous là, avec `maxHealth`, respawn, empreinte, outil, niveau. Pas de croissance Young vers Mature (voir suite).
9. Constantes (`Parameters`) : jour 5 700 s, nuit 1 200 s, vitesse de base 18, etc. Déconnexion auto après 30 min sans activité (code serveur).
10. Pour le bot : on peut remplacer la source communautaire par les tables `*_desc` lues sur le serveur (déjà possible) ou par un JSON généré depuis les `.asset`.

## 1. Les données sont-elles toutes là ?
Oui pour les valeurs. Dossiers de `StaticData/ScriptableObjects/` (comptes de fichiers `.asset`) :
- Resource 914, ResourceClump 812, ResourceGrowth 236, ResourcePlacement 8.
- Extraction 807, Tool 595, ToolType 16, Skill 20, Biome 19, Pathfinding 41 (+ `Pathfinding.zip`).
- Item 8 658, Crafting 7 924, Deconstruction 774, ConstructionRecipe 888, Equipment 2 244, Food 414, Weapon 331.
- TravelerTask 321, TravelerTradeOrder 218, QuestChain 142, QuestStage 817, Enemy 60, EnemyAI 141.
- Parameters 1, PrivateParameters 1, `_Globals` 912 (sous-dossiers : PointGroup, RecipePerformance, AnimationSet, AudioMaterial, FunnelUp, QuestChainGroup, ToolMeshType, DeconstructRefund).
- Tables vides ou presque : Elevator 1, EmpireSupplies 1, EmpireTerritory 1, PremiumService 1.
- `Pathfinding.zip` : 62 entrées = anciennes copies de `Pathfinding_*.asset` (ex. `Pathfinding_Nautical`, `Pathfinding_Vehicle` absents du dossier actuel). Non extrait. Rôle exact : À vérifier (sauvegarde probable).
- Le dossier `StaticData/Excel` ne contient que son `.meta` : pas de tableur dans le dépôt.
- `PrivateParameters` existe : contenu non lu (peut contenir des valeurs serveur sensibles : voir rapport, pas de détail ici).

Ce qui manque : rien de visible côté valeurs. Les noms d'affichage sont en anglais ; les traductions sont ailleurs (voir rendu, section 7).

## 2. Format des `.asset`
- En-tête `%YAML 1.1`, un seul objet `MonoBehaviour` (`m_Script` = classe C# de `Scripts/StaticDataSOs/Tables/<Table>/`).
- Champs utiles en clair : `id` (entier), `resourceName`, `tag`, `tier`, `maxHealth`, `scheduledRespawnTime`, `footprint.tiles[x,z,type]`, `modelAssetName`…
- Liens : `{fileID: 11400000, guid: …}`. Pour trouver la cible, chercher le `guid` dans les `.meta` voisins (ex. `ToolType_Axe.asset.meta`).
- Les `id` sont soit petits (ressources historiques : 14 = Young Oak Tree), soit des entiers aléatoires de 31 bits (générés par `GenerateIdIfBad`). Tant qu'on ne recrée pas la ligne, l'id reste stable.
- Nom de fichier = nom d'affichage sans espaces ni apostrophes (`Resource_YoungOakTree.asset`, `Extraction_Maker'sTree.asset`).
- Les arbres ont une extraction par ressource : `Extraction_<NomRessource>.asset` (cible = guid de la ressource).

## 3. Comment le client charge les données
- `Scripts/StaticDataSOs/StaticDataScriptableObject.cs` : classe de base. Chaque table `T` a une méthode `ToSats()` qui fabrique la ligne serveur (ex. `Resource` vers `ResourceDesc`). Seul l'éditeur envoie (`GetUploadReducer`, `GetStageReducer`).
- En jeu : `GameResourceAssetManager.LoadAssets` parcourt `ResourceDesc.Enumerator` (table reçue du serveur) puis charge le modèle de chaque ressource par `ModelAssetName` (Addressables). Le client n'ouvre donc pas les `.asset`.
- `Scripts/StaticDataSOs/Helpers/` : types partagés (`Stack`, `StackAndChance`, `ToolAndTier`, `SkillAndLevel`, `Footprint`, `ExperiencePerProgress`, `MovementSpeed`, `StaticDataCache`).
- `Scripts/StaticDataSOs/Editor/` (44 fichiers) : fenêtres d'édition, validateurs, génération d'ids, actions par lot. Sans intérêt pour le bot.

## 4. Correspondance avec les tables serveur et `BitCraft_GameData`
| Dossier `.asset` | Table serveur | Notes |
|---|---|---|
| Resource | `resource_desc` | `resourceName` = `name`, `modelAssetName` conservé |
| Extraction | `extraction_recipe_desc` | recette « récolter » |
| Tool | `tool_desc` | `tier` devient `level` (`Tool.cs` : `Level = tier`) |
| ToolType | `tool_type_desc` | Axe = id 1, lié au skill Forestry |
| Biome | `biome_desc` | `biomeType` = valeur de l'enum `Biome` |
| ResourceGrowth | `resource_growth_recipe_desc` | plantes semées seulement |
| ResourceClump | `resource_clump_desc` | groupes d'empreintes |
| Parameters | `parameters_desc` | 1 ligne, version 0 |
| Pathfinding | `pathfinding_desc` | profils de marche |
| Crafting | `crafting_recipe_desc` | |
| Skill | `skill_desc` | 20 compétences dont Forestry |
Les noms des tables communautaires cités par le bot (`resource_desc`, `extraction_recipe_desc`, `tool_desc`, `item_desc`, `crafting_recipe_desc`, `ability_custom_desc`, `buff_desc`, `skill_desc`) existent tous ici sous la même forme. Écart de contenu avec `BitCraft_GameData` : **À vérifier** (compter les lignes de `resource_desc` côté communauté et comparer à 914).

## 5. Réponse claire à Q-004
« Les valeurs des données statiques sont-elles dans le dépôt officiel ? » **Oui, depuis la publication du 04/12/2026.** Elles sont complètes (ressources, extraction, outils, recettes, constantes). Réserves :
- Instantané : le serveur en ligne peut avoir été mis à jour depuis (voir `.bitcraft-source-sha` et `references/README.md`).
- Les liens passent par des guid : un petit convertisseur est nécessaire pour obtenir des tables plates.

## Pour le bot
- **Confirme** : l'arbre T1 « Young/Mature » se récolte avec une hache de niveau 1 et le niveau Forestry 1 (voir suite). La règle « outil de niveau N = paliers T1 à TN » est exacte (serveur : `tool.level >= exigence`).
- **Explique** : Young/Mature de même palier ne sont pas deux stades d'un même arbre. Ce sont deux ressources distinctes (ids 14 et 21 pour le chêne).
- **Propose** : (1) garder la lecture serveur des `*_desc` (déjà dans le bot) comme source principale, sans dépôt communautaire ; (2) en secours, générer un fichier JSON de référence à partir des `.asset` (outil unique, hors bot) ; (3) comparer une fois les deux sources pour fermer Q-004 et noter les écarts.
- **À vérifier** : que les tables `*_desc` sont bien publiques en lecture avec le jeton de Julien (le bot lit déjà `terrain_chunk_state`).

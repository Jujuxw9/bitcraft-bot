# 00 — Inventaire du dépôt BitCraftPublic complet (06/12)

Clone : `references/BitCraftPublic-complet/` (commit `2b54b02` du 04/12, hors Git). Comptes **sans les fichiers `.meta`** d'Unity. Colonne « types » : les 5 extensions les plus nombreuses.

Statuts : **lu en entier** / **survolé** / **ignoré** (avec la raison). Bilan du 06/12 : toutes les lignes ont un statut définitif.

Répartition (plan validé par Julien le 06/12 : 6 sous-agents Sonnet, tous terminés le 06/12) :
1. Architecture du client, démarrage, connexion, abonnements, coordonnées → `client-architecture.md`
2. Entrées et caméra → `entrees-et-camera.md`
3. Ciblage, récolte, capacités, déplacement → `ciblage-et-recolte.md`
4. Interface → `interface.md`
5. Rendu des ressources et données statiques → `rendu-des-ressources.md`, `donnees-statiques.md`
6. Serveur (changements depuis le 13/11, vérifications) et services → `serveur-changements.md`, `services.md`
- Claude (session principale) : inventaire, liste du code généré (`code-genere.md`), contrôle, confrontation au bot (`impact-sur-le-bot.md`).

## Tableau

| Dossier | Fichiers | Types | Statut |
|---|---|---|---|
| `.git` | 29 | .sample 14, (sans) 12, .idx 1, .pack 1, .rev 1 | ignoré : historique Git |
| `.git/hooks` | 14 | .sample 14 | ignoré : historique Git |
| `.git/info` | 1 | (sans) 1 | ignoré : historique Git |
| `.git/logs` | 3 | (sans) 3 | ignoré : historique Git |
| `.git/objects` | 3 | .idx 1, .pack 1, .rev 1 | ignoré : historique Git |
| `.git/refs` | 2 | (sans) 2 | ignoré : historique Git |
| `ApiServer` | 47 | .cs 39, .json 3, (sans) 2, .csproj 1, .sln 1| lu en entier pour l'authentification ; achats, Steam et support survolés (agent 6) |
| `ApiServer/Config` | 4 | .cs 2, .json 2| lu (agent 6) |
| `ApiServer/Properties` | 1 | .json 1| survolé (agent 6) |
| `ApiServer/Psql` | 1 | .sql 1| lu (agent 6) |
| `ApiServer/Source` | 35 | .cs 35| lu en partie, cœur en entier (agent 6) |
| `ApiServer.Tests` | 4 | .cs 3, .csproj 1| lu en entier (agent 6) |
| `Assets` | 84737 | .asset 55179, .png 10744, .cs 6566, .mat 4491, .prefab 4199 | voir les sous-dossiers |
| `Assets/AddressableAssetsData` | 17 | .asset 16, .bin 1 | ignoré : chargement des assets |
| `Assets/Packages` | 22 | .p7s 6, .dll 6, .xml 6, .png 2, .txt 2 | ignoré : paquets tiers, polices, shaders d’exemple |
| `Assets/Plugins` | 20 | .dll 6, .pdb 4, .xml 4, .lib 2, .so 2 | ignoré : paquets tiers, polices, shaders d’exemple |
| `Assets/Prefabs` | 75 | .asset 75| survolé : maillages combinés seulement (agent 5) |
| `Assets/ProceduralUIImage` | 17 | .cs 13, .png 2, .pdf 1, .shader 1 | ignoré : paquets tiers, polices, shaders d’exemple |
| `Assets/Resources` | 1 | .json 1| lu en entier (agent 1) |
| `Assets/Samples` | 2 | .dll 2 | ignoré : paquets tiers, polices, shaders d’exemple |
| `Assets/ScriptTemplates` | 1 | .txt 1 | ignoré : paquets tiers, polices, shaders d’exemple |
| `Assets/SpacetimeDB` | 6 | .txt 4, ._ 2| lu en entier (agent 1) |
| `Assets/StreamingAssets` | 2 | .json 2| lu en entier (agent 1) |
| `Assets/TextMesh Pro` | 28 | .shader 11, .txt 4, .asset 4, .cginc 3, .mat 2 | ignoré : paquets tiers, polices, shaders d’exemple |
| `Assets/UI Toolkit` | 1 | .tss 1 | ignoré : paquets tiers, polices, shaders d’exemple |
| `Assets/URP_ShaderGraphCustomLighting-main` | 24 | .shadersubgraph 13, .png 3, .mat 2, .shadergraph 2, .hlsl 1 | ignoré : paquets tiers, polices, shaders d’exemple |
| `Assets/WebGLTemplates` | 2 | .html 1, .png 1 | ignoré : paquets tiers, polices, shaders d’exemple |
| `Assets/_LargeFiles` | 1 | (sans) 1 | ignoré : paquets tiers, polices, shaders d’exemple |
| `Assets/_Project` | 84447 | .asset 55068, .png 10733, .cs 6541, .mat 4461, .prefab 4196 | voir les sous-dossiers |
| `Assets/_Project/BuildScripts` | 1 | .sh 1 | ignoré : fabrication |
| `Assets/_Project/Cinematics` | 10 | .asset 6, .cs 1, .prefab 1, .signal 1, .playable 1| survolé (agent 1) |
| `Assets/_Project/Cinematics/WakeUp` | 10 | .asset 6, .cs 1, .prefab 1, .signal 1, .playable 1| survolé (agent 1) |
| `Assets/_Project/GitHooks` | 2 | .sh 1, (sans) 1 | ignoré : outils Git |
| `Assets/_Project/Json` | 4 | .cs 4| lu en entier (agent 1) |
| `Assets/_Project/Outline` | 1 | .asset 1| lu en entier : collection de contours, pas utilisée par le survol (agent 3) |
| `Assets/_Project/Plugins` | 29 | .swift 22, .jslib 2, .cs 1, .h 1, .mm 1 | ignoré : iOS et WebGL |
| `Assets/_Project/Plugins/iOS` | 27 | .swift 22, .cs 1, .h 1, .mm 1, .storyboard 1 | ignoré : iOS et WebGL |
| `Assets/_Project/Resources` | 9 | .mat 5, .shader 3, .asset 1| survolé : outils de débogage (grilles, lignes) (agent 3) |
| `Assets/_Project/Resources/Tools` | 9 | .mat 5, .shader 3, .asset 1| survolé : outils de débogage (agent 3) |
| `Assets/_Project/Scenes` | 98 | .cs 53, .prefab 28, .unity 6, .mat 6, .asset 3| survolé (agent 1) : une seule scène dans le build (Main.unity) |
| `Assets/_Project/Scenes/Diorama` | 2 | .asset 1, .exr 1| survolé (agent 1) |
| `Assets/_Project/Scenes/FXBench` | 20 | .prefab 16, .mat 3, .unity 1| survolé (agent 1) |
| `Assets/_Project/Scenes/WorldController` | 72 | .cs 53, .prefab 12, .mat 3, .asset 2, .unity 1| survolé (agent 1) |
| `Assets/_Project/Scripts` | 2794 | .cs 2673, .uss 93, .asset 12, .prefab 7, .mat 5| voir les sous-dossiers (agents 1 à 5) |
| `Assets/_Project/Scripts/Config` | 14 | .cs 14| lu en entier (connexion : agent 1 ; réglages et touches : agent 2) |
| `Assets/_Project/Scripts/Config/UserPrefsTypes` | 11 | .cs 11| lu en entier (agent 2) |
| `Assets/_Project/Scripts/Discord` | 4 | .cs 2, .asset 1, .prefab 1| survolé (agent 1) |
| `Assets/_Project/Scripts/Editor` | 64 | .cs 61, .json 1, .xml 1, .asmdef 1| survolé (agent 1) : outils d’éditeur, triches réservées à l’éditeur |
| `Assets/_Project/Scripts/Editor/AssetModificationProcessor` | 1 | .cs 1| survolé (agent 1) |
| `Assets/_Project/Scripts/Editor/AssetPostprocessors` | 2 | .cs 2| survolé (agent 1) |
| `Assets/_Project/Scripts/Editor/Build` | 14 | .cs 12, .json 1, .xml 1| survolé (agent 1) |
| `Assets/_Project/Scripts/Editor/Cheats` | 11 | .cs 11| survolé (agent 1) : éditeur seulement, serveur local |
| `Assets/_Project/Scripts/Editor/CompilationCheck` | 2 | .cs 1, .asmdef 1| survolé (agent 1) |
| `Assets/_Project/Scripts/Editor/Multiplatform` | 14 | .cs 14| survolé (agent 1) |
| `Assets/_Project/Scripts/Editor/SceneLoader` | 1 | .cs 1| survolé (agent 1) |
| `Assets/_Project/Scripts/Editor/ScriptableObject Creator` | 1 | .cs 1| survolé (agent 1) |
| `Assets/_Project/Scripts/Editor/TextureArray` | 1 | .cs 1| survolé (agent 1) |
| `Assets/_Project/Scripts/Editor/VendorPatches` | 1 | .cs 1| survolé (agent 1) |
| `Assets/_Project/Scripts/Entities` | 30 | .cs 30| survolé (agent 1) ; agent 3 pour le ciblage |
| `Assets/_Project/Scripts/GameSystems` | 679 | .cs 675, .controller 1, .mat 1, .asset 1, .prefab 1| voir les sous-dossiers (agent 1 : Initialization, GameState lus en entier ; HexTerrain, AssetManagement, Discovery, ProjectSiteProjects, StaticEntities survolés) |
| `Assets/_Project/Scripts/GameSystems/Abilities` | 91 | .cs 91| lu : récolte, base, capacités, déplacement, monter, ouvrir le stockage ; priorités des 91 fichiers relevées ; reste survolé (agent 3) |
| `Assets/_Project/Scripts/GameSystems/Animations` | 54 | .cs 54| survolé : sans lien avec les entrées ni la caméra (agent 2) |
| `Assets/_Project/Scripts/GameSystems/AssetManagement` | 8 | .cs 8| survolé (agent 1) |
| `Assets/_Project/Scripts/GameSystems/Atmospheric` | 1 | .cs 1| lu en partie par recherche ciblée : jour, nuit, lumière par biome (agent 5) |
| `Assets/_Project/Scripts/GameSystems/Audio` | 97 | .cs 97 | ignoré : sons, sans intérêt pour le bot |
| `Assets/_Project/Scripts/GameSystems/Camera` | 18 | .cs 15, .controller 1, .mat 1, .asset 1| lu en entier (contrôleur, états, gestes) ; Secondary survolé, rendu de la mini-carte laissé à l’agent 4 (agent 2) |
| `Assets/_Project/Scripts/GameSystems/Combat` | 3 | .cs 3| TargetManager lu en entier ; CombatManager survolé (agent 3) |
| `Assets/_Project/Scripts/GameSystems/Customization` | 7 | .cs 7| survolé (noms) : apparence du personnage, sans intérêt (agent 5) |
| `Assets/_Project/Scripts/GameSystems/Discovery` | 1 | .cs 1| survolé (agent 1) |
| `Assets/_Project/Scripts/GameSystems/GameState` | 1 | .cs 1| lu en entier (agent 1) |
| `Assets/_Project/Scripts/GameSystems/HexTerrain` | 9 | .cs 9| survolé (agent 1) |
| `Assets/_Project/Scripts/GameSystems/Initialization` | 8 | .cs 8| lu en entier (agent 1) |
| `Assets/_Project/Scripts/GameSystems/Internationalization` | 8 | .cs 8| lu : chargement des traductions CSV (agent 5) |
| `Assets/_Project/Scripts/GameSystems/Map` | 21 | .cs 21| lu en partie : carte, téléchargement des cartes ; reste du rendu survolé (agent 5) |
| `Assets/_Project/Scripts/GameSystems/ProjectSiteProjects` | 3 | .cs 3| survolé (agent 1) |
| `Assets/_Project/Scripts/GameSystems/Quest` | 1 | .cs 1| survolé par les noms (agent 4) |
| `Assets/_Project/Scripts/GameSystems/QuestChains` | 109 | .cs 109| survolé par les noms : tutoriel et quêtes (agent 4) |
| `Assets/_Project/Scripts/GameSystems/StateRendering` | 77 | .cs 77| survolé ; ExtractHandler et TransactionHandler lus en entier (agent 3) |
| `Assets/_Project/Scripts/GameSystems/StaticEntities` | 1 | .cs 1| survolé (agent 1) |
| `Assets/_Project/Scripts/GameSystems/UserInput` | 53 | .cs 53| lu en entier pour le clavier et la souris ; recherche de chemin et gestes tactiles ignorés (hors sujet) (agent 2) |
| `Assets/_Project/Scripts/GameSystems/Vfx` | 102 | .cs 101, .prefab 1| survolé (noms des dossiers) : effets visuels (agent 3) |
| `Assets/_Project/Scripts/Lib` | 282 | .cs 282| voir les sous-dossiers (agent 1 ; SpacetimeService.cs, ServerTime.cs lus en entier) |
| `Assets/_Project/Scripts/Lib/Game` | 22 | .cs 22| lu : grille hexagonale et dimensions ; reste survolé (agent 1) |
| `Assets/_Project/Scripts/Lib/Generic` | 52 | .cs 52| survolé (agent 1) |
| `Assets/_Project/Scripts/Lib/Multiplatform` | 10 | .cs 10| survolé (agent 1) |
| `Assets/_Project/Scripts/Lib/ProtobufExtensions` | 194 | .cs 194| 5 fichiers lus (positions, terrain, régions) ; ~190 ignorés : petits utilitaires par table (agent 1) |
| `Assets/_Project/Scripts/StaticDataSOs` | 240 | .cs 240| survolé : base, Resource, Tool, liste des tables lus (agent 5) |
| `Assets/_Project/Scripts/StaticDataSOs/Editor` | 44 | .cs 44| ignoré : outils d'édition (agent 5) |
| `Assets/_Project/Scripts/StaticDataSOs/Helpers` | 26 | .cs 26| survolé (agent 5) |
| `Assets/_Project/Scripts/StaticDataSOs/Tables` | 167 | .cs 167| survolé ; Resource et Tool lus (agent 5) |
| `Assets/_Project/Scripts/UI` | 1433 | .cs 1331, .uss 93, .asset 9| voir les sous-dossiers (agent 4) |
| `Assets/_Project/Scripts/UI/3D Previews` | 4 | .cs 4| ignoré : aperçus 3D (agent 4) |
| `Assets/_Project/Scripts/UI/Config` | 2 | .asset 2| lu en entier : échelle de l'interface (agent 4) |
| `Assets/_Project/Scripts/UI/Editor` | 2 | .cs 2| ignoré : éditeur (agent 4) |
| `Assets/_Project/Scripts/UI/Main` | 1223 | .cs 1142, .uss 78, .asset 3| Views survolé (HUD, mini-carte, cible, barre d'action, chat, bannières, marché, fenêtres lus) ; Game et Foundational survolés (agent 4) |
| `Assets/_Project/Scripts/UI/N-Slicing` | 2 | .cs 2| ignoré : outil de découpe d'images (agent 4) |
| `Assets/_Project/Scripts/UI/Playground` | 29 | .cs 28, .uss 1| ignoré : outil de développement (agent 4) |
| `Assets/_Project/Scripts/UI/Styles` | 8 | .uss 7, .asset 1| lu en partie par recherche ciblée (thème, HUD, mini-carte, cible) (agent 4) |
| `Assets/_Project/Scripts/UI/WorldSpace` | 137 | .cs 128, .uss 6, .asset 3| mini-carte et repères lus ; reste survolé (agent 4) |
| `Assets/_Project/Scripts/Utils` | 47 | .cs 37, .prefab 5, .mat 4, .asset 1| survolé (agent 1) |
| `Assets/_Project/Scripts/Utils/BiomePrefabSpawner` | 14 | .prefab 5, .mat 4, .cs 4, .asset 1| survolé (agent 1) |
| `Assets/_Project/Scripts/Utils/DebugTools` | 3 | .cs 3| survolé (agent 1) |
| `Assets/_Project/Scripts/Utils/DeveloperTools` | 12 | .cs 12| survolé (agent 1) |
| `Assets/_Project/Scripts/Utils/NetworkMessageRecorder` | 4 | .cs 4| lu (agent 1) : éditeur seulement |
| `Assets/_Project/Scripts/Utils/ProfanityFilter` | 2 | .cs 2| survolé (agent 1) |
| `Assets/_Project/Settings` | 9 | .asset 9| survolé (noms) : rendu URP (agent 5) |
| `Assets/_Project/StaticAssets` | 26361 | .png 10596, .mat 4385, .prefab 4137, .asset 3956, .fbx 2451| survolé (agent 5) |
| `Assets/_Project/StaticAssets/Animations` | 340 | .fbx 283, .controller 56, .anim 1 | ignoré : animations 3D |
| `Assets/_Project/StaticAssets/Biome Assets` | 1559 | .prefab 643, .mat 428, .png 268, .fbx 181, .asset 15| survolé : prefabs d'arbres, fougères, buissons, LOD (agent 5) |
| `Assets/_Project/StaticAssets/CheatLists` | 1 | .asset 1| survolé (Claude) : liste de triches de l'éditeur, sans intérêt pour le bot |
| `Assets/_Project/StaticAssets/CombinedModels` | 500 | .asset 498, .fbx 2| compté seulement : modèles combinés (agent 5) |
| `Assets/_Project/StaticAssets/FBXs` | 1540 | .fbx 1512, .controller 11, .prefab 6, .mask 4, .anim 4| ignoré : modèles 3D binaires, compté (agent 5) |
| `Assets/_Project/StaticAssets/Fonts` | 6 | .asset 6 | ignoré : polices |
| `Assets/_Project/StaticAssets/Hexite_Currency_crystals` | 48 | .mat 25, .shadersubgraph 6, .png 6, .prefab 4, .fbx 4 | ignoré : cristaux de la monnaie |
| `Assets/_Project/StaticAssets/InProgress` | 3317 | .prefab 1320, .mat 710, .png 660, .fbx 399, .psd 116| compté seulement : travaux en cours (agent 5) |
| `Assets/_Project/StaticAssets/InputActions` | 2 | .inputactions 1, .cs 1| lu en entier : toutes les actions et touches (agent 2) |
| `Assets/_Project/StaticAssets/Materials` | 2966 | .mat 2959, .png 5, .fbx 2| compté seulement : matériaux (agent 5) |
| `Assets/_Project/StaticAssets/PhysicsMaterials` | 1 | .physicmaterial 1 | ignoré |
| `Assets/_Project/StaticAssets/Prefabs` | 494 | .prefab 488, .mat 6| survolé (agent 5) |
| `Assets/_Project/StaticAssets/Resources` | 219 | .asset 107, .ttf 104, .otf 6, .compute 1, .prefab 1| compté seulement : polices et réglages (agent 5) |
| `Assets/_Project/StaticAssets/ScriptableObjects` | 1027 | .asset 1011, .prefab 16| survolé : brouillard et dégradés par biome (agent 5) |
| `Assets/_Project/StaticAssets/Scripts` | 1 | .cs 1| compté seulement (agent 5) |
| `Assets/_Project/StaticAssets/Shaders` | 220 | .shadergraph 78, .shadersubgraph 46, .hlsl 30, .shader 24, .png 23| survolé ; OutlineManager lu en entier (agent 3) |
| `Assets/_Project/StaticAssets/Sprites` | 75 | .png 74, .storyboard 1| survolé ; sprite du cône de la mini-carte analysé (agent 4) |
| `Assets/_Project/StaticAssets/Terrain` | 13 | .psd 9, .mat 2, .fbx 1, .png 1| compté seulement (agent 5) |
| `Assets/_Project/StaticAssets/Textures` | 3334 | .png 3120, .asset 93, .psd 53, .jpg 27, .tga 14| ignoré : textures, sans intérêt pour le bot (agent 5) |
| `Assets/_Project/StaticAssets/VFXs` | 278 | .mat 87, .png 58, .fbx 48, .shadergraph 21, .prefab 19 | ignoré : effets visuels |
| `Assets/_Project/StaticAssets/_AddressedAssets` | 10420 | .png 6381, .asset 2196, .prefab 1639, .mat 142, .fbx 19| survolé : ressources du jeu, traductions (fr présent) (agent 5) |
| `Assets/_Project/StaticData` | 50338 | .asset 50337, .zip 1| survolé par échantillonnage, comptes complets ; arbres, récoltes, outils, biomes, paramètres lus en détail (agent 5). Q-004 : oui |
| `Assets/_Project/StaticData/ScriptableObjects` | 50338 | .asset 50337, .zip 1| idem (agent 5) ; Pathfinding.zip listé, non extrait ; PrivateParameters non ouvert |
| `Assets/_Project/ThirdPartyShims` | 5 | .asmdef 2, .cs 2, .md 1 | ignoré : adaptateurs FMOD, Odin |
| `Assets/_Project/ThirdPartyShims/FMOD` | 2 | .asmdef 1, .cs 1 | ignoré : adaptateurs FMOD, Odin |
| `Assets/_Project/ThirdPartyShims/OdinInspector` | 2 | .asmdef 1, .cs 1 | ignoré : adaptateurs FMOD, Odin |
| `Assets/_Project/Tools` | 830 | .asset 425, .cs 230, .png 120, .prefab 20, .mat 12| survolé (agent 5) |
| `Assets/_Project/Tools/Blueprints` | 4 | .json 4| survolé (agent 5) |
| `Assets/_Project/Tools/BuildTools` | 1 | .asset 1| ignoré : fabrication (agent 5) |
| `Assets/_Project/Tools/GradientFogBaker` | 3 | .cs 2, .prefab 1| survolé (agent 5) |
| `Assets/_Project/Tools/HexGridUtil` | 73 | .cs 47, .prefab 11, .mat 7, .unity 4, .fbx 2| survolé (agent 5) |
| `Assets/_Project/Tools/IconsTool` | 21 | .cs 19, .unity 1, .asset 1| survolé (agent 5) |
| `Assets/_Project/Tools/ModelCombiner` | 20 | .cs 15, .unity 2, .mat 2, .prefab 1| ignoré : outil de modèles (agent 5) |
| `Assets/_Project/Tools/Plugins` | 119 | .png 119| ignoré : images (agent 5) |
| `Assets/_Project/Tools/TerrainEditor` | 11 | .cs 11| survolé (agent 5) |
| `Assets/_Project/Tools/VertexColotGradient` | 2 | .cs 2| ignoré : outil de couleurs (agent 5) |
| `Assets/_Project/Tools/WorldGenDOTS` | 83 | .cs 78, .prefab 2, .unity 2, .mat 1| survolé (agent 5) |
| `Assets/_Project/Tools/WorldGeneration4.0` | 493 | .asset 422, .cs 56, .prefab 5, .shadergraph 4, .mat 2| survolé ; définitions des biomes et des arbres lues (agent 5) |
| `Assets/_Project/TravelerRuins` | 53 | .mat 22, .png 11, .psd 11, .fbx 4, .prefab 2 | ignoré : modèles et matériaux des ruines |
| `Assets/_Project/TravelerRuins/Materials` | 45 | .mat 22, .png 11, .psd 11, .tga 1 | ignoré : modèles et matériaux des ruines |
| `Assets/_Project/TravelerRuins/Models` | 2 | .fbx 2 | ignoré : modèles et matériaux des ruines |
| `Assets/_Project/VendorContent` | 352 | .asset 318, .mat 26, .png 5, .md 1, .fbx 1 | ignoré : contenu tiers (herbe, eau, effets) |
| `Assets/_Project/VendorContent/GPUInstancer` | 318 | .asset 318 | ignoré : contenu tiers (herbe, eau, effets) |
| `Assets/_Project/VendorContent/LazyEti` | 14 | .mat 14 | ignoré : contenu tiers (herbe, eau, effets) |
| `Assets/_Project/VendorContent/OrdossFX` | 13 | .mat 10, .png 2, .fbx 1 | ignoré : contenu tiers (herbe, eau, effets) |
| `Assets/_Project/VendorContent/StaggartGrass` | 1 | .png 1 | ignoré : contenu tiers (herbe, eau, effets) |
| `Assets/_Project/VendorContent/StylizedWater2` | 3 | .mat 1, .png 1, .prefab 1 | ignoré : contenu tiers (herbe, eau, effets) |
| `Assets/_Project/VendorContent/StylizedWaterForURP` | 1 | .png 1 | ignoré : contenu tiers (herbe, eau, effets) |
| `Assets/_Project/VendorContent/VFX_Klaus` | 1 | .mat 1 | ignoré : contenu tiers (herbe, eau, effets) |
| `Assets/_Project/WebGL` | 2 | .html 1, .png 1 | ignoré : version web |
| `Assets/_Project/autogen` | 2113 | .cs 2113 | survolé : liste complète extraite par script, voir code-genere*.md (Claude) |
| `Assets/_Project/autogen/Reducers` | 780 | .cs 780 | survolé : liste complète extraite par script, voir code-genere*.md (Claude) |
| `Assets/_Project/autogen/Tables` | 544 | .cs 544 | survolé : liste complète extraite par script, voir code-genere*.md (Claude) |
| `Assets/_Project/autogen/Types` | 788 | .cs 788 | ignoré : types de données générés, non listés (Claude) |
| `Assets/_Project/autogen-global` | 1436 | .cs 1436 | survolé : liste complète extraite par script, voir code-genere*.md (Claude) |
| `Assets/_Project/autogen-global/Reducers` | 423 | .cs 423 | survolé : liste complète extraite par script, voir code-genere*.md (Claude) |
| `Assets/_Project/autogen-global/Tables` | 468 | .cs 468 | survolé : liste complète extraite par script, voir code-genere*.md (Claude) |
| `Assets/_Project/autogen-global/Types` | 544 | .cs 544 | ignoré : types de données générés, non listés (Claude) |
| `Assets/com.kyub.emojisearch@7a7620d3a7` | 19 | .cs 9, .md 2, .txt 2, .asmdef 2, .png 2 | ignoré : paquets tiers, polices, shaders d’exemple |
| `AudioBanks` | 3 | .bank 3 | ignoré : sons |
| `AudioBanks/FMOD` | 3 | .bank 3 | ignoré : sons |
| `BitCraftServer` | 779 | .rs 746, (sans) 7, .sh 7, .json 6, .toml 5| voir les sous-dossiers (agent 6) ; config : mot de passe de développement non recopié |
| `BitCraftServer/.github` | 5 | .yml 3, .sh 1, .md 1| survolé : publication (agent 6) |
| `BitCraftServer/.github/workflows` | 3 | .yml 3| survolé (agent 6) |
| `BitCraftServer/packages` | 773 | .rs 746, (sans) 6, .sh 6, .json 6, .toml 5| voir les sous-dossiers (agent 6) |
| `BitCraftServer/packages/game` | 604 | .rs 586, .json 6, .sh 4, .py 4, .toml 3| voir les sous-dossiers (agent 6) |
| `BitCraftServer/packages/game/bitcraft-macro` | 2 | .toml 1, .rs 1| ignoré : outil de construction (agent 6) |
| `BitCraftServer/packages/game/config` | 6 | .json 6| survolé (agent 6) |
| `BitCraftServer/packages/game/src` | 583 | .rs 583| lu en entier : 81 fichiers modifiés et vérifications (connexion, déplacement, récolte, agents) ; ~450 autres survolés par recherche ciblée (agent 6) |
| `BitCraftServer/packages/game/utility` | 4 | .py 4| ignoré : scripts d'outillage (agent 6) |
| `BitCraftServer/packages/global_module` | 169 | .rs 160, (sans) 5, .toml 2, .sh 2| surtout des liens vers game/ ; filtres, vues, authentification lus (agent 6) |
| `BitCraftServer/packages/global_module/src` | 161 | .rs 158, (sans) 3| idem (agent 6) |
| `BotClient` | 77 | .cs 69, (sans) 2, .json 2, .csproj 1, .dotsettings 1| lu : connexion, abonnements ; actions en partie ; chemins survolés (agent 6) |
| `BotClient/Config` | 3 | .json 2, .cs 1| lu (agent 6) |
| `BotClient/Source` | 67 | .cs 67| lu en partie (agent 6) |
| `MobMonitorClient` | 72 | .cs 67, (sans) 2, .json 2, .csproj 1| lu : abonnements, éveil ; reste survolé (agent 6) |
| `MobMonitorClient/Config` | 2 | .json 2| lu (agent 6) |
| `MobMonitorClient/MobMonitor` | 66 | .cs 66| lu en partie (agent 6) |
| `OpenSource` | 24 | .py 8, .patch 8, .txt 3, .md 3, .json 2| survolé : outils de publication (agent 6) |
| `OpenSource/VendorPatches` | 10 | .patch 7, .py 1, .json 1, .md 1| survolé (agent 6) |
| `Packages` | 2 | .json 2| lu en entier (agent 1) : SDK SpacetimeDB 2.13.0 |
| `ProjectSettings` | 37 | .asset 26, .json 10, .txt 1| survolé : axes Unity par défaut, non utilisés (agent 2) |
| `ProjectSettings/Packages` | 1 | .json 1| survolé (agent 2) |
| `RelayServer` | 14 | (sans) 5, .cs 5, .csproj 1, .sln 1, .md 1| lu en entier (agent 6) |
| `RelayServer/Config` | 1 | .json 1| lu (agent 6) |
| `RelayServer/autogen` | 2 | (sans) 2| liens symboliques (agent 6) |
| `WorldMapClient` | 140 | .cs 80, .png 47, .json 4, .csproj 3, (sans) 2| lu : carte du terrain et couleurs des biomes ; reste survolé, images ignorées (agent 6) |
| `WorldMapClient/EmpireMapperClient` | 3 | (sans) 1, .csproj 1, .cs 1| lu (agent 6) |
| `WorldMapClient/EnvironmentMapperClient` | 3 | (sans) 1, .csproj 1, .cs 1| lu (agent 6) |
| `WorldMapClient/WorldMapClientCommon` | 133 | .cs 78, .png 47, .json 4, .ttf 2, .md 1| lu en partie (agent 6) |
| `images` | 16 | .svg 16 | ignoré : logos du README |
| `images/dark` | 8 | .svg 8 | ignoré : logos du README |
| `images/light` | 8 | .svg 8 | ignoré : logos du README |

## Détail de trois gros dossiers

- `Scripts/UI/Main` (1 223) : `Views` 857, `Game` 282, `Foundational` 77, `Old` 5. `Scripts/UI/WorldSpace` (137) : `Views` 108, `Foundational` 15.
- `StaticData/ScriptableObjects` (50 337 `.asset`) : un dossier par table de données. Les plus gros : `Item` 8 658, `Crafting` 7 924, `Collectible` 2 712, `ItemList` 2 540, `Equipment` 2 244, `BuildingSpawn` 2 012, `InteriorSpawn` 1 984, `SecondaryKnowledge` 1 941, `KnowledgeStatModifier` 1 507, `SkillLevelKnowledge` 1 428, `Building` 1 151, `Resource` 914, `ConstructionRecipe` 888, `ResourceClump` 812, `Extraction` 807, `Tool` 595, `Biome` 19, `ToolType` 16. **Les valeurs des données statiques sont donc dans le dépôt** (réponse à Q-004 : à confirmer par l'agent 5).
- `BitCraftServer/packages/game/src` : `game` 507, `inter_module` 25, `agents` 22, `messages` 18. `global_module/src` : `game` 106, `inter_module` 26, `messages` 18, `agents` 4.

# Rendu des ressources, biomes, cartes, jour/nuit, langues (agent 5, partie 2)

Dépôt : `references/BitCraftPublic-complet/`. Chemins relatifs à `Assets/_Project/` sauf mention. Lecture seule ; valeurs citées, pas de copie d'assets.
Données (arbres, outils, constantes) : [donnees-statiques.md](donnees-statiques.md) et [donnees-statiques-suite.md](donnees-statiques-suite.md).

## Résumé (10 lignes)
1. Lien ressource vers modèle : champ `modelAssetName` de la ressource (ex. `Resources/TreeOakYoung`) = adresse Addressables d'un petit fichier `ResourceModels` (`StaticAssets/_AddressedAssets/Prefabs/GameResources/<Nom>.asset`) qui pointe vers les prefabs `available` (debout) et `depleted` (récolté).
2. La plupart des arbres récoltés ont `depleted` = `EmptyResource.prefab` : l'arbre disparaît visuellement (pas de souche pour la plupart).
3. Prefabs d'arbres : dossiers `StaticAssets/Biome Assets/<Biome>/Prefabs/Resources/` ; un seul LOD réel (maillage) puis un « Impostor » (sprite) à ≈ 25 % de la hauteur d'écran, puis plus rien.
4. Taille (rayon englobant du groupe LOD) : arbres 50 à 87 ; fougères 6,7 ; buissons à baies 5,7 à 6,3 ; jeunes pousses 9. Rapport arbre/fougère ≈ 8 à 12.
5. Couleur du feuillage : base vert moyen pour le chêne, plus clair pour le hêtre, bleu-vert pour le bouleau ; buisson vert foncé ; fougère vert clair et fin. Valeurs plus bas.
6. Couleurs de la carte : **les couleurs officielles existent** (outil `WorldMapClient`, 19 couleurs par biome). Plus bas.
7. Cycle jour/nuit : 5 700 s de jour + 1 200 s de nuit = 6 900 s (1 h 55). Calculé d'après l'heure du serveur : le bot peut le prédire.
8. Forêts sombres : Pine Woods (lumière directe 0,3, brouillard 0,6), Jungle/Tropical Canopy (terrain très sombre), Volcanic Crag (0,2).
9. Langues : 9 fichiers CSV dont `fr.csv` (25 466 lignes). Les noms d'arbres sont traduits (« Jeune chêne », « Chêne mature », « Fougères »).
10. Pas de pluie ni de météo trouvées dans les scripts (À vérifier dans les effets visuels par biome).

## 3. Rendu des ressources
### 3a. Chaîne ressource vers modèle
1. `Resource.modelAssetName` (ex. `Resources/TreeOakYoung`, `Resources/Ferns`, `Resources/BushPlain`).
2. `GameResourceAssetManager.LoadAssets` charge ce nom comme `ResourceModels` (Addressables) pour chaque ligne de `ResourceDesc` ; ressource sans modèle : modèle par défaut.
3. `ResourceModels` : `available`, `depleted`, `gpuInstance` (1 pour arbres et fougères), `spawnCollidersOnGPUInstances`, `biomeOverrides[biome, available, depleted]`. Seuls 3 fichiers sur 812 utilisent des surcharges par biome (Fireweed, Log_Impostor, TreeBirchYoung) : **le modèle est donc le même dans tous les biomes** pour presque toutes les ressources. Le choix du prefab par biome est déjà fait dans la ressource (ex. Chêne : prefab du dossier `Calm Forest`).
4. Identifiant de rendu (`GetModelId`) : combine ressource, biome et santé > 0 (utile seulement pour le rendu instancié).
Exemples :
- Young Oak (id 14) : `ResourceModels` `TreeOakYoung` vers prefab `resourceCalmforestWoodTreeOakYoungA` (Calm Forest). Variante souche : `…OakYoung_Stump`.
- Mature Oak (id 21) : prefab `resourceSharedWoodMatureOakTreeA` (dossier Shared).
- Mature Beech : `resourceSharedWoodTreeBeechAdultA` ; Young Beech : `resourceCalmforestWoodTreeBeechYoungA`.
- Ferns (id 125, T2, « Fiber Plant ») : `resourceConiferousForestFiberFernsA`.
- Bush (id 2, T1, « Fiber Plant ») : `resourceSharedWoodPlainBushA/B`.

### 3b. Prefab d'un arbre (exemple Young Oak)
- Un groupe LOD (`LODGroup`) : un niveau « arbre combiné » visible jusqu'à 24,9 % de la hauteur d'écran, puis niveau vide. Un objet « Impostor » (maillage plat) pour le lointain.
- Rayon englobant du groupe LOD : 49,99 (unités Unity ; échelle en cases : **À vérifier**).
- Matériaux : tronc « FlatKit Trunk Oak » (couleur de base ≈ 0,50 / 0,40 / 0,32, brun) et « Trunk Rings », feuillage « Foliage OakA » (shader « Stylized foliage », `_Cutoff` 0,2, variation de teinte).
- Colliders : capsules de 0,1 (déclencheurs) ; une capsule « TrunkFallCollider » rayon 1,88 hauteur 25,9 pour la chute.
- Effet d'abattage : prefab `…_FellingVfx` séparé.
- 1 559 fichiers dans `Biome Assets` (14 dossiers : Autumn Forest, BlackWoodForest, Calm Forest, Coniferous Forest, Desert, Grasslands, Jungle, Ocean, Shared, Snowy Peaks, StoneForest, Swamp, Terrain, Tundra).

### 3c. Couleurs indicatives du feuillage (`_BaseColor`, multipliée à la texture : valeur approchée)
| Matériau | RVB (0 à 1) | Teinte |
|---|---|---|
| Foliage_OakA (chêne) | 0,48 / 0,60 / 0,42 | vert moyen, grisé |
| Foliage_BeechA (hêtre) et SpruceA | 0,67 / 0,75 / 0,53 | vert clair |
| Foliage_BirchA (bouleau) | 0,33 / 0,50 / 0,43 | vert-bleu |
| Foliage_BushA / BushB | 0,24 / 0,40 / 0,32 | vert foncé |
| Foliage_BushTundraA | 0,50 / 0,70 / 0,44 | vert vif |
| Foliage_DeadLeaves | 0,90 / 0,69 / 0,48 | orangé |
| Foliage_Juniper | 0,34 / 0,40 / 0,37 | gris-vert |
| Fougère (CurlyFern01) | 0,96 / 1,00 / 0,82 × teinte 0,59 / 0,69 / 0,56 | vert pâle |
L'écran réel dépend aussi de la texture, de l'éclairage, du brouillard et de l'heure : ces valeurs ne remplacent pas une mesure sur capture.

### 3d. Arbre ou fougère ou buisson : critères à l'écran
| Critère | Arbre (Young/Mature) | Fougère | Buisson / baies |
|---|---|---|---|
| Rayon du groupe LOD | 50 (jeune chêne/hêtre), 70 (bouleau, érable), 72 (pin), 78 à 87 (mature) | 6,7 | 5,7 à 6,3 |
| Hauteur relative | ≈ 8 à 12 fois la fougère | petite touffe basse | petit |
| Empreinte serveur | 4 à 8 cases (Young/Mature Oak/Beech), 1 case pour les autres | 1 | 1 |
| `maxHealth` | 3 000 à 12 000 (T1) | 2 000 | 1 100 (Bush) à 4 000 (baies) |
| Tag | Tree | Fiber Plant | Fiber Plant / Berry |
| Outil | hache (Axe) | machette (Machete) tier 2 et niveau 20 (Foraging) (verbe « Gather », `Extraction_Ferns`) | idem |
- Un arbre T1 a un tronc brun net et une couronne large ; une fougère n'a ni tronc ni ombre portée haute. Le critère le plus sûr à l'écran est la **hauteur** (tronc visible) plus la forme de la couronne. L'objet « Impostor » (arbre lointain) est un plan : de loin, un arbre devient une silhouette plate.
- La jeune pousse (Sapling, rayon 9) est un cas intermédiaire : à ne pas confondre avec une fougère ni un Young Tree (tag `Sapling`, `maxHealth` 30, pas de hache requise).
- Le bot peut aussi se fier aux données serveur (ressource à proximité, tag, id) pour trancher, plutôt qu'à l'image seule.

## 4. Biomes
Table `Biome` (19 fichiers) : pas de couleur dans les `.asset` (seulement `biomeType`, nom, description, danger, `disallowPlayerBuild`). Le numéro `biomeType` = valeur de l'enum `Biome` (autogen). Les noms ci-dessous sont ceux des fichiers ; l'enum utilise parfois d'autres mots (Rocky Garden = Canyon, Misty Tundra = Tundra, Desert Wasteland = Desert, Breezy Grasslands = BreezyPlains).
**Couleurs officielles de la grande carte** : `WorldMapClient/WorldMapClientCommon/Config/appsettings.json` (`BiomeColors`, indexées par l'enum) :
| N° | Biome | Couleur | N° | Biome | Couleur |
|---|---|---|---|---|---|
| 0 | Dev | #9C8D54 | 10 | Open Ocean | #2F374D |
| 1 | Calm Forest | #3D462F | 11 | Safe Meadows | #626A4F |
| 2 | Pine Woods | #343A28 | 12 | Cave | #9C8D54 |
| 3 | Snowy Peaks | #8B8B89 | 13 | Jungle | #37482F |
| 4 | Breezy Grasslands | #5D5D42 | 14 | Sapwoods | #423B4A |
| 5 | Autumn Forest | #413A2B | 15 | Deserted Beach | #937834 |
| 6 | Misty Tundra | #4D3D41 | 16 | Tropical Canopy | #2D4C1B |
| 7 | Desert Wasteland | #6F654B | 17 | Volcanic Crag | #402323 |
| 8 | Swamp | #354540 | 18 | Uncharted Ocean | #47457B |
| 9 | Rocky Garden | #383645 | | Eau (hors terre) | #2F374D |
Notes : couleurs mélangées sur un rayon de 4 (`TerrainColorBlendRadius`), puis éclaircies selon l'altitude (altitude -300 à 300), contour des terres #1B2424. Le fichier `appsettings_v1.json` (eau #293435) est une version antérieure. La couleur finale par case est stockée dans le fichier de carte (voir section 5).
Autres teintes de biome (pas la carte) : couleurs de debug de génération (`Tools/WorldGeneration4.0/Definitions/Biomes`), et dégradés `_mapColor` des calques de terrain (`StaticAssets/ScriptableObjects/TerrainTextures/*.asset`, 19 calques) : usage dans le code non trouvé (**À vérifier**).

## 5. Carte (`Scripts/GameSystems/Map`, 3 318 lignes, lu en partie)
- Grande carte : `GlobalWorldMapRenderer` (1 342 lignes) dessine un grand plan scalé à la taille du monde (`2 × TerrainInnerRadius × chunks × largeur de chunk`), avec des textures : couleurs par « méga-case » (`MegaHexesPerChunk`, 10 dans l'outil), type de terre, altitude, zones explorées (`ExplorationChunksStateV2` du joueur), icônes de ressources (visibles sous un seuil de zoom de 100), empires.
- Les données viennent de **fichiers téléchargés** (`GlobalWorldMapDownloader`) : `TerrainMap_v1.gwm`, `ResourceMap_v1.gwm`, `EmpireMap_v1.gwm` à l'adresse `worldMapFilesURL` de `StreamingAssets/Config/production.json` (hôte `maps.game.bitcraftonline.com`). Terrain et ressources : relancés toutes les 10 min ; empire : chaque seconde. Le serveur de cartes les régénère toutes les 3 600 s (`UpdateTimeSeconds`).
- Format terrain (binaire) : octet de type, entier `MegaHexesPerChunk`, entier nombre de cases ; puis par case : couleur ARGB 64 bits, octet `LandType` (1 Land, 2 Ocean, 3 Contested, 4 Lake, 5 River, 6 Swamp), altitude normalisée (flottant 0 à 1). Ressources : 1 `short` biome par case.
- Mini-carte : `Camera/Primary/MinimapRenderer` prend une photo (texture) de la grande carte autour du joueur ; rayon réglable 250 à 1 500, défaut 500, pas de 250 (unité : **À vérifier**) ; rotation dans `MinimapRotation`. Elle montre donc les mêmes couleurs que la grande carte.
- Couches : terrain, zones explorées, ressources (icônes), empires (remplissage + étiquettes `MapOverlayEmpires`, `EmpireLabelUtilities`).

## 6. Jour/nuit, météo, brouillard
- `Lib/Generic/DayNightCycle.cs` : `lengthOfDay = daytime + nighttime` = 5 700 + 1 200 = **6 900 s**. Heure du jour = `(heure serveur en s + décalage) % 6 900` ; jour si < 5 700. Dans les autres dimensions (cavernes, intérieurs) : fixée à mi-journée (`daytime / 2`) : **pas de nuit sous terre**.
- Soleil : hauteur de 35° à 145° le jour ; couleurs et intensité par dégradés (`_sunriseSkyboxGradient`, `_sunsetDirectionalLightGradient`, `…AmbientLightGradient`, courbes d'intensité) enregistrés dans une scène : **valeurs non lues** (À vérifier). Couleur du brouillard = couleur du ciel désaturée de 50 %.
- Brouillard et ambiance par biome : `HexTerrainLayer.FogSettings` (19 calques `TerrainTextures`) :
| Biome | Début du brouillard | Fin (ratio) | Intensité | Lumière directe |
|---|---|---|---|---|
| Calm Forest, Sapwoods | 5 | 0,9 | 0,3 | 0,8 |
| Pine Woods | 4 | 0,8 | **0,6** | **0,3** |
| Autumn Forest | 5 | 1 | 0,3 | 0,8 |
| Breezy Plains, Safe Meadows | 8 | 1 | 0,2 | 1 |
| Snowy Peaks | 3 | 0,8 | 0,6 | 0,8 |
| Jungle, Tropical Canopy | 10 | 0,8 | 0,2 | 1 |
| Tundra | 5 | 0,9 | 0,5 | 0,4 |
| Volcanic Crag | 5 | 1 | 0,2 | 0,2 |
| Cave, Swamp | 0 | 1 | 0,7 / 0,3 | 0,8 |
- Lecture pour le bot : les forêts de pins sont sombres de jour comme de nuit (lumière directe 0,3 + brouillard 0,6) ; la nuit s'ajoute. Les terrains Jungle et Tropical Canopy ont des teintes de sol très sombres (#2A2E24 à #4A5539 ; #2D4C1B).
- `AtmosphericManager.cs` (1 005 lignes) : fusionne les réglages des biomes voisins (transition 1,5 s) et règle le brouillard, le ciel et des effets (poussière, etc.) par biome. Brouillard de hauteur (asset du commerce) **absent** du dépôt open source.
- Météo : aucune pluie ni neige dynamique trouvée dans les scripts lus (**À vérifier** dans `StaticAssets/VFXs`). Le vent (`WindSystem.cs`) existe et est synchronisé serveur/client (graine 1596423) ; il sert aux voiles et aux arbres.

## 7. Traductions
- Dossier : `StaticAssets/_AddressedAssets/I18N/` : `de`, `es`, `fr`, `jp`, `pl`, `pt-BR`, `ru`, `zh-Hans`, `zh-Hant` (.csv) ; l'anglais est la langue source (aucun `en.csv`).
- Format : `index,source,translation,validated`. La clé est le texte **anglais**. `fr.csv` : 25 466 lignes.
- Code : `Scripts/GameSystems/Internationalization/` (`I18N.cs`, `Languages.cs` : 30 langues déclarées dont 10 « complètes » : de, en, es, fr, jp, pl, pt-BR, ru, zh-Hans, zh-Hant ; les autres « chat seulement »). Modèles de texte avec séparateur `|~` et arguments `{0}`.
- Exemples fr : « Young Oak Tree » = « Jeune chêne » ; « Mature Oak Tree » = « Chêne mature » ; « Mature Pine Tree » = « Pin mature » ; « Ferns » = « Fougères » ; « Maker's Tree » = « Arbre du Créateur » ; « Calm Forest » = « Forêt paisible » ; « Autumn Forest » = « Forêt automnale ».
- Les noms des ressources en base serveur sont en anglais : le bot (OCR/capture) doit prévoir le nom français si le jeu de Julien est en français.

## 8. Génération du monde (`Tools`, survol)
- `WorldGeneration4.0` (56 scripts + définitions : 19 biomes, 289 ressources avec chance par biome, 39 bâtiments, 8 régions, rivières) et `WorldGenDOTS` (≈ 13 250 lignes, tâches « jobs » : terrain, altitude, rivières, ressources, bâtiments, bruit OpenSimplex). Utile pour comprendre **où** poussent les arbres (chance par biome, bruit) et l'altitude/eau (`MinElevation/MaxElevation` -300/300, niveau d'eau). Pas utile pour lire l'écran.
- `HexGridUtil`, `TerrainEditor`, `IconsTool` (génération des icônes `GeneratedIcons/...`), `ModelCombiner` (fusion de modèles), `GradientFogBaker`, `VertexColotGradient` : outils d'éditeur.
- `Settings/` : URP (qualités Low, High, Ultra) et profil de post-traitement `PP_Profile_Main` : non lus en détail.
- `Scripts/GameSystems/Customization` (aspect du personnage) : survol sans intérêt pour le bot.
- `Assets/Prefabs/` (racine) : seulement `CombinedMeshes`. Non lu.

## Pour le bot
- **Confirme** : les arbres sont rendus en prefabs avec un LOD « impostor » : de loin ils deviennent des plans ; la détection d'image doit tolérer cela. Le bot confond arbres et fougères : la différence de taille (≈ ×8) et le tronc sont les critères les plus fiables. La **vérification par les données serveur** (type de ressource proche) est plus fiable que l'image.
- **Explique** : les ressources récoltées disparaissent (prefab vide) : un arbre qui s'efface = récolté ; un autre revient 600 s plus tard ailleurs dans le même morceau (Chêne, Hêtre T1 ; corrigé le 12/12).
- **Propose** : (1) pour la carte des biomes, reprendre les couleurs officielles ci-dessus (ou rester sur les couleurs choisies par le bot : décision de Julien) ; (2) lire `TerrainMap_v1.gwm` (fichier public du jeu) en alternative à `terrain_chunk_state` : à soumettre à Julien (c'est un téléchargement hors serveur de jeu) ; (3) calculer l'heure du jeu (heure serveur modulo 6 900 s) pour anticiper la nuit et adapter les seuils de lecture d'écran, sauf sous terre ; (4) en forêt de pins, prévoir des seuils plus sombres même de jour.
- **À vérifier** : dégradés jour/nuit réels (scène), échelle des unités, et si la capture d'écran est faite avec l'interface 3D (pas de mode « jour fixe » trouvé dans les réglages joueur : non cherché).

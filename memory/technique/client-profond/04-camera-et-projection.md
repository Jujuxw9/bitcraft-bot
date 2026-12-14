# Fiche 4 : caméra et projection monde → écran

Nuit du 11 au 12/12/2026, ligne 4 du [plan](../../archive/taches-planifiees/2026-12-11/plan.md). Code lu : `references/BitCraftPublic-complet/` (chemins courts depuis `Assets/_Project/Scripts/`). Complète et corrige [entrees-et-camera-suite.md](../jeu-open-source/entrees-et-camera-suite.md) (survol du 06/12).

## 1. Résumé

1. Après W, la caméra est **connue par calcul** : 53 unités derrière le personnage, inclinée de 32°, champ de 60°. Elle vise un point 6 unités au-dessus des pieds, toujours au centre de l'écran.
2. Avec la position du serveur, la hauteur du sol et le cap du personnage, on obtient **le pixel exact** de n'importe quel arbre.
3. **Contrôlé sur deux vraies captures** (23/11) : les pieds prévus à y = 625 sont vus à 625 ; les arêtes des hexagones au sol, longues de 10 unités dans le code, mesurent 9,5 à 10,3.
4. Un arbre se vise sur sa **capsule** (cylindre invisible autour du tronc). Son centre n'est pas toujours celui de la case : 4,35 unités à côté pour le chêne mûr.
5. **Trois erreurs trouvées dans le bot** : cap calculé sans corriger la forme des hexagones (jusqu'à 4,1° d'erreur) ; demi-case oubliée sur une ligne impaire ; angle vu du **personnage** utilisé comme un angle vu de la **caméra** (jusqu'à 600 pixels d'erreur).
6. Conséquence : le bot survolait souvent à côté, et rejetait des arbres « hors de la vue » qui étaient bien à l'écran. Cela peut expliquer une partie des premiers coups ratés (À vérifier en jeu).
7. Pendant une récolte, le personnage se tourne vers l'arbre, à 5,7° près. Après W, la caméra regarde donc l'arbre frappé.

## 2. Ce que fait le jeu

### 2.1 Unités et repère
- Unity : x vers l'est, y vers le haut, z vers le nord. Angles : 0 = nord, 90 = est.
- Petite case : rayon extérieur 10/3 = 3,3333 ; rayon intérieur 2,88675 (`Lib/Game/Hex/HexMetrics.cs:6-11`). Deux voisines d'une même ligne sont à **5,7735** unités ; deux lignes à **5,0**.
- Grande case (terrain) : 3 fois plus grande, côté 10. Une « case » du HUD ≈ 17,32 unités d'est en ouest et 15 du sud au nord.
- Hauteur : 1 niveau de terrain = **1 unité** (`ElevationStep`, `HexMetrics.cs:21`).

### 2.2 Position serveur → position Unity
- **Personnage** (`mobile_entity_state`, millièmes de petite case, coordonnées « offset ») : `FloatHexTile.ToCenterPosition` (`Lib/Game/Hex/FloatHexTile.cs:51-64`).
  - `X = 5,7735 × location_x / 1000`
  - `Z = 5,0 × location_z / 1000`
- **Ressource, bâtiment** (`location_state`, cases entières) : `HexCoordinates.ToCenterPosition` (`HexCoordinates.cs:410-429`), avec `iX = x − z/2` en division **entière** (`:246`).
  - `X = 5,7735 × (x + 0,5 si z est impair)`
  - `Z = 5,0 × z`
- **Origine flottante** (`GameSystems/StateRendering/FloatingOriginManager.cs:79-87`) : le jeu décale x et z de tout le monde du même montant. Aucun effet sur l'écran : le bot travaille en **différences** (arbre − personnage) et l'ignore. La hauteur n'est jamais décalée.

### 2.3 Hauteur
- Le terrain est fait de **plateaux** : toute la grande case est plate sur 95 % de sa taille (`SolidFactor`, `HexMetrics.cs:16`), puis pente courte vers la voisine (`Lib/Game/Hex/HexTerrainUtil.cs:135-193`).
- **Personnage** : hauteur de sa grande case ; s'il nage (eau − sol ≥ 5, `Player.cs:34`) : niveau de l'eau − 0,5 (`TerrainChunk.cs:744-767`, `HexTerrain.cs:32`). Le changement est animé (`PlayerTraversalAnimator.cs:273-290`).
- **Ressource** : hauteur **la plus basse** des cases de son empreinte (`VisibleEntityManager.cs`, `SpawnResource`, vers 1855-1862) ; sans empreinte, hauteur de sa grande case. L'empreinte tourne autour du centre de `direction_index / 2` pas de 60° (`Lib/ProtobufExtensions/ResourceState.cs:96-101`).
- Donnée : `terrain_chunk_state`, 32 × 32 grandes cases, `index = (z mod 32) × 32 + (x mod 32)` (`TerrainChunk.cs:100-106`), colonnes `elevations` et `water_levels`.

### 2.4 Réglages de la caméra du monde
Valeurs du prefab `StaticAssets/Prefabs/Systems/Main Camera.prefab:672-727` ; elles remplacent celles écrites dans `CameraController.cs:64-73`.

| Réglage | Valeur | Sur le chariot ou une monture (conduite) |
|---|---|---|
| Distance mini / maxi | 6 / 100 | 13 / 100 |
| Zoom après W | 0,5 → distance **53** | 0,5 → **56,5** |
| Inclinaison après W | **32°** | 32° |
| Point visé au-dessus des pieds (`lookAtVerticalOffset`) | **6** | **7,5** |
| Champ de vision vertical | **60°** | 60° |
| Suivi du personnage (`cameraFollowSharpness`) | 5 | 5 |

- `distance = mini + (maxi − mini) × (1 − zoom)` (`Camera/Primary/WorldCameraState.cs:492-493`).
- « Conduite » = `DeployableEntity.Local` non nul, posé à la montée en place 0 (`Entities/DeployableEntity.cs:449`) et retiré à la descente (`:530`). Un chariot **sorti mais pas tiré** ne change rien. En conduite, l'ancre est la position du véhicule (`CameraState.cs:23-26`).
- `verticalOffset` (5) ne sert qu'à l'entrée en jeu, au retour de la carte et au changement de lieu ; la caméra glisse ensuite vers 6 (`WorldCameraState.cs:105, 198, 240, 303`).

### 2.5 Ordre de calcul à chaque image
1. `LateUpdate` (`CameraController.cs:226-246`) : rien si la grande carte est en transition.
2. Ancre lissée : `ancre += (cible − ancre) × (1 − exp(−5 × dt))` (`WorldCameraState.cs:240-241`). Constante de temps 0,2 s : 95 % rattrapés en 0,6 s, 99 % en 0,92 s.
3. En marche à la vitesse de base 18 unités/s (`Parameters`, `defaultSpeed`, sol), l'ancre a **18 / 5 = 3,6 unités** de retard. Vu sur une capture : 3,4.
4. Contrôle des collisions (2.8), puis position de la caméra.
5. La **rotation** n'est recalculée que par un changement d'angle ou de zoom (`SetZoom`, `SetHorizontalAngle`, `SetVerticalAngle`, `:401-451`). Elle ne dépend que des angles, car la caméra regarde toujours l'ancre.

### 2.6 Formule complète, pas à pas
Données : personnage `(Xp, Yp, Zp)`, point visé `(X, Y, Z)`, cap de la caméra `c`, inclinaison `t` = 32°, distance `D` = 53, hauteur visée `h` = 6. Image 1920 × 1080.

1. `dx = X − Xp`, `dy = Y − Yp − h`, `dz = Z − Zp`
2. `devant = dx × sin c + dz × cos c` ; `droite = dx × cos c − dz × sin c`
3. `profondeur = D + devant × cos t − dy × sin t`
4. `haut = devant × sin t + dy × cos t`
5. `F = 540 / tan 30° = 935,31`
6. **`pixel x = 960 + F × droite / profondeur`** ; **`pixel y = 540 − F × haut / profondeur`**
7. Point visible si profondeur > 0,3 et pixel dans l'image.

Autre taille de fenêtre : `F = hauteur / 2 / tan 30°`, centre = milieu de l'image (le champ **vertical** est fixe, `:511-512` ; la caméra occupe toute la fenêtre). Demi-champ horizontal en 16/9 : 45,75°.

Origine : `CalculatePosition` (`:495-501`) place la caméra à `ancre + rotation(H, −t) × avant × D`, avec `H = cap du personnage + 180` ; `CalculateRotation` (`:503-509`) la fait regarder l'ancre.

**Exemple chiffré.** Personnage en (20400 ; 28149), sol 24, tourné au cap 20°. Chêne mûr en (20402 ; 28152), sol 25, `direction_index` = 4 (valeurs inventées).
- `dx = 11,547`, `dz = 15,0`. Cap vrai de l'arbre : 37,6° (le bot calcule 33,7°).
- Décalage du tronc (2.7) : (+3,77 ; +2,17). Axe de la capsule : `dx = 15,31`, `dz = 17,17`.
- Point à 8 unités au-dessus du pied : `dy = 25 + 8 − 24 − 6 = 3` → profondeur 69,5 → **pixel (1075, 353)**.

**Repères après W, sol plat** (distance en unités ; hauteur 0 = sol) :

| Point | Pixel au sol | Pixel à 8 de haut |
|---|---|---|
| Pieds du personnage | (960, 625) | — |
| 11,5 devant (2 petites cases) | (960, 525) | (960, 422) |
| 17,3 devant | (960, 486) | (960, 387) |
| 34,6 devant | (960, 395) | (960, 309) |
| 11,5 à droite | (1152, 625) | — |
| 34,6 à droite | (1537, 625) | — |

Le sol reste visible jusqu'à **26,8 unités derrière** le personnage. Après W, l'horizon est hors de l'image (2° au-dessus du bord haut).

**Sensibilité** (arbre à 10 devant, 6 à droite, visé à 8 de haut) :

| Erreur | Décalage (x, y) en pixels |
|---|---|
| Cap faux de 4° | −11, −3 |
| Cap faux de 5,7° | −17, −4 |
| Sol faux de 1 niveau | +1, −14 |
| Zoom 0,6 au lieu de 0,5 | +17, −20 |
| Ancre en retard de 1 unité | −1, −7 |
| Conduite non prise en compte | −6, +26 |

### 2.7 Arbres : ce que le rayon touche
- Pose : `direction_index` 0 à 11 → modèle tourné de `30 × index + 30` degrés (`Lib/Game/Hex/HexDirection.cs:49-54`). Si l'index vaut −1 : angle tiré d'une grille de hasard (`SpawnResource`). À la repousse, le serveur n'écrit que des valeurs paires, au hasard ou imposées par le bosquet (`agents/resources_regen.rs:613-640`).
- Décalage du tronc : `est = cx × cos a + cz × sin a`, `nord = −cx × sin a + cz × cos a`, avec `a = 30 × index + 30`.
- Le modèle est créé avec ses propres capsules (`Lib/Generic/Feature.cs:259-280`). `SpawnColliders` (`:199-241`), cité par la fiche 3, n'est **appelé nulle part** dans ce fichier.
- La taille aléatoire (`RandomizeResourceScale`) est appliquée après la création du modèle, sur une copie qui ne lui est plus transmise (`Feature.cs:163-175, 274`). D'après le code elle **ne change pas** la capsule (À vérifier en jeu).
- Couche touchée : `ResourceColliders` (12). Le rayon s'arrête au sol (`UserInput/MouseHover.cs:152-173`).

Capsules, en unités, par rapport au centre de la case et au pied de l'arbre :

| Arbre (palier) | Axe cx, cz | Rayon | Bas → haut | Demi-largeur à l'écran, arbre à 12 / 20 / 35 devant |
|---|---|---|---|---|
| Young Oak (T1) | −0,48 ; 0 | 3,00 | −1 → 48 | 45 / 41 / 34 px |
| Mature Oak (T1) | **−4,35** ; 0 | 7,25 | −3 → 55 | 109 / 98 / 83 |
| Young Beech (T1) | −0,5 en bas, −3,0 en haut ; −0,41 (penché) | 1,67 | −2 → 31 | 25 / 23 / 19 |
| Mature Beech (T1) | 0 ; 0 | 1,24 | −1 → 26 | 19 / 17 / 14 |
| Young Birch (T2) | 0 ; 0 | 1,22 | −2 → 36 | 18 / 17 / 14 |
| Mature Birch (T2) | 0 ; 0 | 1,80 | −1 → 48 | 27 / 24 / 21 |
| Young Spruce (T3) | 0 ; 0 | 3,61 | 2 → 26 | 54 / 49 / 41 |
| Mature Spruce (T3) | 0 ; 0, plus une 2e capsule en 0,9 ; −1,8 (rayon 4,24, de 6 à 48) | 1,62 | −4 → 49 | 24 / 22 / 19 (2e : plus large) |
| Young Pine (T4) | 0 ; 0 | 2,56 | −5 → 45 | 39 / 35 / 29 |
| Mature Pine (T4) | 0 ; 0 | 2,00 | −5 → 45 | 30 / 27 / 23 |
| Ancient Pine (T4) | 0 ; 0 | 2,40 | −6 → 54 | — |
| Ancient Oak (T6) | −5,25 ; 0 | 11,0 | −16 → 76 | — |
| Modèle « CypressTreeYoung » (T5) | −1,97 ; −1,49 | 6,10 | −3 → 21 | 92 / 83 / 70 |
| Mature Cypress (T5) | −0,62 ; 1,72 | 8,85 | −2 → 43 | 133 / 120 / 101 |
| Willow, et Stunted Cypress (même modèle) | −0,41 ; −0,68 | 4,00 | −5 → 20 | 60 / 54 / 46 |

- Hauteurs : extrémités de l'axe (« hauteur » Unity × échelle). Unity arrondit les bouts ; sans effet à la hauteur visée.
- Autres : Ferns, boule de rayon 2,13 à 1,94 de haut ; Bush, rayon 3,24, de −1 à 10 ; jeune pousse de chêne, rayon 3,15 autour de 2,75 de haut ; Large Tree Stump, axe à +3,0, rayon 6,29.
- **Cypress (T5)** et **Willow**, mesurés au contrôle du 12/12 : la donnée passe par les fichiers de `GameResources/Old/WillowTree/`, qui pointent vers les modèles de `Biome Assets/Swamp/Prefabs/Resources/`.

**Point à viser.** Sur l'axe de la capsule, à **8 unités** au-dessus du pied : au-dessus des fougères (4 de haut au plus) et des buissons proches, sous le haut de l'écran. Hors de l'image ou sous l'interface : essayer 5, puis 12. Si un autre objet cache ce point, se décaler dans la largeur de la capsule.

### 2.8 Ce qui fausse le calcul

| Cause | Code | Comment le détecter |
|---|---|---|
| **Collision de la caméra** : sous le terrain, ou dans un objet des couches `BuildingColliders` / `CameraCollider` (bâtiments, murs, gros rochers, arbre tombé, grosse souche, baobab). **Les arbres T1 à T4 debout n'en ont pas.** | `WorldCameraState.cs:253-298` : zoom avancé (marge 0,1), puis retour en douceur (1 s) | Calculer la position de la caméra : 34 au-dessus des pieds, 45 derrière. Sol plus haut à cet endroit, ou bâtiment proche sur la ligne → doute |
| **W pendant une collision** : le zoom s'arrête en chemin et y reste | `:271-273` (animation arrêtée, zoom du moment gardé) | Refaire W après un déplacement |
| **Grande carte, intérieur** | bornes d'angle et de zoom de `interior_instance_desc` (`:86-100`) | Dimension du personnage ≠ 1 |
| **Personnage en marche** | ancre en retard (2.5) | Attendre l'arrêt, puis 1 s |
| **Conduite** (chariot tiré, monture) | 2.4 | `mounting_state` |
| **Arbre ou objet devant la cible** | le rayon rend le premier objet touché | Tester le rayon contre toutes les capsules proches |
| **Feuillage** | cache le tronc à l'œil, pas au rayon : le survol marche au travers | — |
| **Lacet, zoom ou inclinaison touchés à la main** | `OnPan`, `OnZoom` (`:308-397`) | Écoute clavier/souris (déjà faite) → refaire W |

### 2.9 Recentrage (W)
- `LerpToReset` (`:117-153`) : zoom → 0,5, inclinaison → 32°, lacet → cap du personnage + 180, en **0,3 s linéaire**. Rotation et zoom manuels ignorés pendant ce temps.
- Le cap est lu **au moment de l'appui**. Si le personnage tourne ensuite, la caméra ne suit pas.
- Refusé si la grande carte est ouverte, ou si le tutoriel n'a pas débloqué la fonction (`InputActions/HotkeysActions.cs`, vers 925-941 ; `PlayerState.cs:159`).
- Tour long possible si l'écart est entre −360 et −180 (le `%` de C# garde le signe, `:131-136`) : même arrivée, même durée.
- L'évènement du cône de la mini-carte n'est pas lancé (`OnRotated` seulement dans `OnPan`, `:396`) : confirmé (`LocalPlayerMiniContent.cs:60-67, 115`). La **pointe de la goutte** suit, elle, le cap du personnage (`:96`).

### 2.10 Cap du personnage
- **En marche** : il tourne vers le bout du segment à `560 × écart en radians` degrés/s (`MoveAnimator.cs:47, 242-249`), soit une constante de temps de **0,10 s** : à moins de 2° après 0,4 s de ligne droite. Cap final = direction du **dernier segment**, pas du trajet entier. Montée, descente, entrée dans l'eau : cap immédiat (`:110-193`).
- **Récolte** : `TurnToFace` vers le **centre de la case** de la ressource, pas vers le tronc (`ExtractAnimator.cs:92, 129`), à `360 × écart` degrés/s ; s'arrête sous **0,1 radian = 5,7°** (`AnimationUtil.cs`). Un demi-tour prend environ 0,55 s.
- Donc après W pendant ou après une récolte : cap = direction personnage → centre de l'arbre, à 5,7° près, soit 17 pixels d'erreur environ sur l'arbre suivant.
- **Récolte avec le chariot** (12/12, D-117) : direction prise **depuis les poignées**, 5,42 unités devant le point du chariot ; jusqu'à 25° d'écart avec la direction vue du chariot. Le chariot ne tourne que si l'arbre est à plus de 1,6 petite case, **en distance hexagonale** (D-121).
- **Conduite** : le personnage suit le véhicule ; à la descente il garde son orientation (`DeployableEntity.cs`, `Disembark`).
- Le cap n'est dans **aucune table** vue pour cette fiche : il se déduit des actions.

### 2.11 Contrôle sur de vraies captures
Captures `images/analyse/20261123_analyse_apres-w_*.png`, 1,5 s après W.

| Mesure | Prévu par le code | Vu |
|---|---|---|
| Pieds, personnage à l'arrêt (23:25:24) | y = 625 | y ≈ 625 |
| 5 arêtes d'hexagones au sol (23:11:58) | 10,0 | 10,26 ; 9,49 ; 10,15 ; 9,87 ; 9,89 |
| 1 arête (23:25:24) | 10,0 | 10,13 |
| Inclinaison ajustée sur ces arêtes | 32° | 32,4° |
| Hauteur de la caméra ajustée | 34,1 | 34,8 |
| Avance du personnage sur l'ancre, en marche (23:11:58) | 3,6 | 3,4 |

Sommets relevés à l'œil, à 1 ou 2 pixels près. **La distance, l'inclinaison et le champ de vision sont donc bons dans le jeu officiel** (version du 23/11). Le cap et les capsules ne sont **pas** contrôlés par ces mesures. Les 47 clics de `camera-clics.json` ne permettent pas de trancher : la direction de la caméra n'y est pas fiable.

## 3. Ce que le bot fait, et ce qu'il devrait faire

| Sujet | Aujourd'hui | À faire |
|---|---|---|
| **Cap d'un arbre** | `HoverOutline.Bearing` avec `x/3` et `z/3` (`PlayerSnapshot.cs:73-75`, `MainWindow.FirstHit.cs:104, 237`) | Utiliser `5,7735 × x` et `5,0 × z`. Erreur actuelle : jusqu'à **4,1°** |
| **Cap du personnage** | Même défaut dans `FacingTracker.cs` ; les deux erreurs peuvent s'ajouter (8° au pire) | Même correction |
| **Ligne impaire** | Demi-case oubliée pour les ressources (`PlayerSnapshot.cs:190`, coordonnées prises telles quelles) | Ajouter 0,5 à `x` si `z` est impair, **pour la géométrie seulement** (les N/E du HUD restent comme en D-111) |
| **Cap pendant une récolte** | Déclaré inconnu (`FacingTracker`), puis lecture du cône, faux après W | Prendre la direction personnage → centre de la ressource frappée (table `extract_outcome`/action en cours), ± 5,7° |
| **Colonne à survoler** | `PredictedFraction` : angle vu du **personnage** étalé sur l'écran (`HoverOutline.cs:39`) | Formule 2.6. Exemple : arbre à 10 unités et 45° → vrai x = **1074**, bot = **1651** |
| **« Hors de la vue »** | Refus au-delà de 55° (`HoverOutline.cs:31`, `OutlinePick.cs:88`) | Garder si le pixel calculé est dans l'image. À 10 unités, **tout** arbre est visible, même derrière |
| **Hauteur du sol** | Pas utilisée pour viser ; `TerrainMap.cs` lit déjà `Elevations` et `WaterLevels` | L'utiliser pour le personnage et l'arbre |
| **Capsules** | Inconnues ; tronc cherché dans le contour vert | Table 2.7 ; contour vert gardé comme **confirmation** |
| **Arbre caché par un autre** | Découvert au survol | Test du rayon avant de bouger la souris |
| **Apprentissage par clics** (`CameraLearner`, `CameraModel`) | Formule à 6 ou 8 nombres apprise | Inutile : la formule est connue. Proposition de retrait à la ligne 13 |
| **Attente après W** | 0,5 s (`CameraResetSettle`) | Suffit pour les angles (0,3 s). Ajouter : personnage arrêté depuis 1 s |

**Séquence proposée** (lecture seule du serveur, gestes par souris et clavier, comme aujourd'hui) :
1. Personnage arrêté depuis 1 s, pas en conduite, en plein air.
2. W, attendre 0,5 s. Cap = dernier segment, ou arbre en cours.
3. Pour chaque arbre accepté à moins de 40 unités : pixel visé, zone d'interface exclue, rayon libre.
4. Prendre l'arbre le plus proche parmi ceux-là ; bouger la souris ; attendre 150 ms (fiche 3).
5. Contour vert au bon endroit → M. Sinon, mesurer l'écart du contour et corriger le cap une fois.
6. Le serveur confirme l'arbre frappé. Sinon arrêt, comme aujourd'hui.

## 4. Données à lire, et ce que l'écran confirme

| Donnée | Table | Colonnes |
|---|---|---|
| Personnage | `mobile_entity_state` | `location_x`, `location_z`, `destination_x`, `destination_z`, `dimension` |
| Arbres | `location_state` + `resource_state` | `x`, `z` ; `resource_id`, `direction_index` |
| Sol | `terrain_chunk_state` | `elevations`, `water_levels` |
| Empreinte | `resource_desc` | `footprint` |
| Conduite | `mounting_state` | `deployable_entity_id` |

L'écran confirme : écran « en jeu », pas de fenêtre ouverte, contour **vert** sous la souris. Contrôle possible sans action : pointe de la goutte = cap du personnage.

## 5. À vérifier, questions

**En jeu (sans action du bot d'abord) :**
1. Dessiner les points calculés sur l'image du jeu après W (« R2 » de l'analyse du 22/11) : sont-ils sur les troncs ?
2. Capsule du chêne mûr décalée de 4,35 : le contour s'allume-t-il à côté du tronc, du côté prévu ?
3. Taille aléatoire des arbres sans effet sur la capsule.
4. Valeurs des versions récentes : refaire la mesure des hexagones sur une capture de décembre.
5. ~~Capsules du cyprès et du saule~~ : mesurées le 12/12 (2.7).
6. Vitesse de rotation au clavier avec lissage : le module d'inertie n'est pas dans le dépôt. Sans importance si le bot n'utilise que W.

**Question pour Julien :** d'accord pour que la prochaine version affiche seulement les points calculés sur les arbres (aucune action), avant de s'en servir pour viser ?

**Faille éventuelle :** aucune trouvée.

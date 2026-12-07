# Architecture — suite (sections 18 et suivantes)

Suite de [architecture.md](architecture.md), découpée le 2026-11-26 (T-01) pour rester sous 300 lignes. Même règle : comportement et organisation, pas de code (D-023).

## 18. v0.4.14 : fenêtre du bot (D-065)

- Barres : une petite aide d'animation (`App/BarAnimation.cs`) fait glisser chaque barre vers sa nouvelle valeur.
- Clavier : `Input/Keyboard/KeyRepeatFilter.cs` ne laisse passer que le premier appui d'une touche tenue ; l'écoute du clavier l'utilise pour tout le bot.
- PERSONNAGE : les banques sont regroupées par objet, les lieux sont dans l'info-bulle de la ligne ; la colonne Objet s'ajuste à la largeur.
- CARTE : filtre par palier en plus des familles (cases recréées quand les paliers présents changent).
- PARAMÈTRES : connexion, caméra, petites cartes (sécurité, affichage, système), compte replié.
- Overlay : ancré au bord bas de la zone du jeu, au centre.

## 19. v0.4.15 : démarrage en séquence, voyageurs, personnage (D-066)

- Démarrage : `App/MainWindow.Startup.cs` enchaîne connexion au serveur → attente du personnage et des inventaires → lecture de l'écran → lancement du jeu par Steam (`steam://rungameid/3454650`). Jeu déjà lancé : rien ne démarre. Les boutons désactivés sont cachés. Options d'essai : `--sans-demarrage-auto`, `--sans-lancer-jeu`.
- Matières premières : `GameData/RawMaterials.cs` descend l'arbre des recettes jusqu'à la récolte, en déduisant le stock à chaque niveau.
- Portraits des voyageurs : `App/TravelerPortraits.cs` (wiki du jeu, gardés dans `donnees-jeu/icones/voyageurs`).
- Personnage : lignes avec image (chargée après coup), logos des trois listes, tris par défaut.
- Serveur : rayon des ressources 60 petites cases (≈ 20 cases du jeu).

## 20. v0.4.16 : archive du chat en local (D-068)

- **Base** : `Server/World/ChatArchive.cs`, base SQLite (paquet `Microsoft.Data.Sqlite`, intégré au .exe) dans `archive-chat\chat.db` **à côté du .exe** (ignorée par Git). Une table `messages` : sorte (chat public ou privé), identifiant du serveur, heure, canal, joueur (nom + entité), langue, texte, région, « écrit par le bot », destinataire (messages privés), heure d'archivage. Un même message (sorte + identifiant) n'est jamais enregistré deux fois.
- **Chat public** : chaque passage de la boucle serveur (500 ms), `MainWindow.ChatArchive.cs` repère les messages pas encore vus (Local, Région, LFG, Trade : ceux que l'abonnement du chatbot reçoit déjà) et les donne à **un fil d'écriture à part** (file d'attente) : la fenêtre n'attend jamais la base. Les messages de Julien attendent 10 s, le temps de savoir si c'est une réponse du bot (`GptChatPicker.WrittenByBot`).
- **Messages privés** : pendant la découverte (liaison courte au module global, jeu fermé, déjà faite au démarrage), un 2e abonnement demande `direct_message_state` (le serveur ne donne que les messages envoyés ou reçus par Julien). Pas de liaison de plus. Refus, silence (5 s) ou module global fermé : découverte gardée, pas de messages privés, une ligne dans le journal (« Messages privés (archive du chat) : … »). **À vérifier** : format réel (jamais reçu, le module global a refusé la liaison pendant l'essai du 26/11).
- **Onglet CHAT** (de nouveau visible) : en haut, recherche par joueur (morceau du nom) et filtre par canal (dont « Privé »), nombre total ; au milieu, tableau Heure / Canal / Joueur / Texte, le plus récent en haut, 500 lignes au plus (texte complet et région au survol) ; en bas, l'état du chatbot et un bouton « Afficher le chatbot @gpt » (statistiques, test d'une phrase, historique, repliés par défaut). Le tableau est relu au plus toutes les 2 s, seulement quand l'onglet est affiché.
- **Journal** : au démarrage « Archive du chat : N messages, fichier … », puis « premiers messages enregistrés ».

## 21. v0.4.17 : capacités automatiques (D-069)

- **Données** : `GameData/AbilityBook.cs` lit `ability_custom_desc`, `buff_desc` et `skill_desc`. Pour chaque capacité : endurance, recharge, bonus et **métier déduit des effets du bonus** (le champ métier du jeu vaut toujours « ANY »). Tableau des capacités : [capacites.md](capacites.md).
- **Décision** (sans fenêtre, testée) : `Server/World/AbilityPlanner.cs`. Entrées : interrupteurs, action en cours (récolte « Extract ») et métier de la ressource visée, première barre d'action (serveur), bonus actifs, endurance. Sortie : la case à lancer maintenant (ou rien) et l'état de chaque case pour l'affichage. Règles : recharge finie, bonus fini, endurance après coût ≥ 30 %, une touche toutes les 2 s, capacités sans métier (Sprint) jamais lancées.
- **Fenêtre** : `App/MainWindow.Abilities.cs`, appelé par la boucle serveur (500 ms) juste après le repas automatique. Appui par le contrôleur d'actions (mêmes sécurités que le repas) ; attente de la confirmation par le serveur (6 s) ; deux échecs de suite = capacité en pause 5 min. Réglages gardés dans `config.local.json` (interrupteur général, choix par capacité).
- **Touches** : `GameKeys.ActionBarKeys` (rangée du haut, position physique) ajoutées aux touches autorisées du contrôleur.
- **Journal** : liste de la barre avec l'état de chaque capacité quand la barre change ; « Capacité : Hewing Strikes (touche 7), coupe de bois » à chaque appui.

## 22. v0.4.18 : onglet CARTE refait (D-070)

- **Lecture** (sans fenêtre, testée) : `Server/World/TerrainMap.cs`. `TerrainChunk` (une ligne de `terrain_chunk_state` : biomes, part des biomes, hauteurs du sol et de l'eau, 32 × 32 cases ; indice `(dimension-1)*1000000 + z*1000 + x + 1`), `ChunksAround` (morceaux à lire autour du personnage : 24 cases de rayon), `ExploredChunks` (bitmap de `exploration_chunks_state_v2`, un bit par morceau du monde), `TerrainColors` (biome, eau, ombre, assombrissement), `TerrainImage` (assemblage des morceaux en une image, nord en haut, signature pour ne la refaire que si les morceaux changent). Grande case x ≈ E du HUD, z ≈ N.
- **Abonnement** : `Queries.Terrain` ajouté à `FollowPlayer` quand la zone des ressources est connue (`withTerrain`) ; relu avec la zone (tous les ~10 cases). `ServerReader` : repli « sans le fond de carte » en premier, `TerrainChunks()` (une ligne n'est convertie qu'une fois), `Explored()`, journal « Fond de carte : N morceaux… Exemple brut » et « Zones découvertes » une fois par connexion, poids de chaque abonnement en Ko.
- **Filtres** (testés) : `Server/World/MapFilter.cs` : `MapCategories` (12 familles → 7 catégories), `MapFilter` (catégories affichées, tiers masqués, ce tier seul, nombres croisés : un bouton de tier compte selon les catégories allumées et inversement).
- **Fenêtre** : `MainWindow.Map.cs` : pastilles `MapPill` (fond coloré allumée, contour éteinte, nombre), couleurs `TierColors` ; filtres gardés dans `config.local.json` (`MapShownCategories`, `MapHiddenTiers`). `ResourceMap.SetTerrain` dessine l'image sous les cercles, les points ont un contour sombre.
- **Essai de Claude** : avec `--sans-lancer-jeu`, le bot enregistre une image de sa fenêtre dans `captures-essai\` à côté du .exe au premier dessin du fond (la capture de l'écran sort blanche quand la session Windows est verrouillée).

## 23. v0.4.19 : requêtes de zone par morceau de carte (D-071)

- **Pourquoi** : depuis le 26/11 au soir, le serveur refuse un abonnement dont l'estimation dépasse 20 millions de lignes ; un carré de coordonnées seul sur `location_state` est estimé trop large.
- **Comment** : chaque requête de zone (ressources, santé, sacs au sol) porte `chunk_index = N` (colonne indexée) en plus du carré ; une requête par morceau de 32 × 32 cases touché par la zone. Les morceaux du fond de carte restent ceux de la v0.4.18.
- **Repli** : en cas de refus, une seule partie est retirée à la fois, des plus lourdes (zone autour du personnage) aux plus légères (sac, banques). Sac, banques, chat, barre d'action et voyageurs ne partent qu'en dernier.

## 24. v0.4.20 : retours sur la v0.4.19 (D-073)

- **Fond de carte** : l'image par case (un point par grande case) sert seulement de source de couleurs. Elle est redessinée une fois par fond reçu en hexagones (12 points d'image par case, pointe en haut, lignes impaires décalées d'une demi-case vers l'est, comme les coordonnées décalées du serveur), puis affichée à l'échelle de la carte.
- **Filtres** : 8 catégories (pierre et minerai séparés), tiers T1 à T10 d'une couleur ; les ressources sans tier ne sont cachées que si un tier est masqué ; les anciens réglages sont convertis au chargement.
- **Chat** : tableau tenu à jour par ajout en bas (pas refait à chaque fois), relu toutes les secondes quand l'onglet est ouvert ; refait seulement si le filtre change.
- **Activité** : dernière action gardée 2,5 s après sa fin.

## 25. v0.4.21 : zone de 25 cases (D-075)

- Ressources lues sur 75 petites cases autour du personnage (9 morceaux de carte au plus), fond de carte sur 29 cases, carte du bot à 26 cases de rayon avec un cercle « 25 ».
- Boutons de tier T1 à T5 ; un tier plus haut masqué dans d'anciens réglages est réaffiché au chargement, sauf en mode « ce tier seul ».

## 26. v0.4.22 : carte gardée, zoom, fabrication, RAM (D-078)

- **Mémoire du terrain** (`TerrainStore`) : morceaux reçus gardés en mémoire et sur le disque (`carte/<numéro>.bin`, format binaire maison « BCT1 »), réécrits seulement s'ils changent. Le fond dessiné = morceaux gardés autour du personnage dans le rayon de la vue ; recalculé quand le personnage change de morceau, quand le zoom change ou quand un morceau change.
- **Mémoire des ressources** (`ResourceMemory`) : 40 000 au plus, en mémoire seulement ; oubliées si absentes de la lecture en direct dans la zone lue.
- **Zoom** : 5 crans (0,5 à 2 fois la zone lue) ; image des hexagones plafonnée à environ 2 400 points de côté.
- **Fabrication** : abonnement à `progressive_action_state` du personnage (index sur le propriétaire) ; nombre de gestes par recette tiré de `crafting_recipe_desc`.
- **RAM** : niveau d'alerte changé après 3 mesures de suite ; ramasse-miettes forcé (avec tassement) après un message de plus de 500 000 caractères, au plus une fois par minute.

## 27. v0.4.23 : carte, ressource recherchée, overlay (D-079)

- **Vue** : 7 crans (10 à 100 cases). Ordonnées multipliées par √3/2 (`ResourceMap.RowFactor`) pour le fond, les points et la limite de la zone lue ; tout est coupé au cadre. `ToCell` donne la case sous un point de la carte (préparation de « Se déplacer ici »).
- **Zones découvertes** : `ServerReader.TerrainMemory` = la mémoire de la carte. À chaque abonnement possible (5 s au moins entre deux), le lecteur cherche les morceaux découverts (bitmap `exploration_chunks_state_v2`) à moins de 130 cases, absents de la mémoire et jamais demandés pendant cette connexion ; il en ajoute 24 au plus aux requêtes du fond de carte. Ils sont rangés dans la mémoire dès l'abonnement accepté, puis ne sont plus redemandés.
- **Mémoire du terrain** : numéro de version (`TerrainStore.Version`) ; la carte se redessine quand il change.
- **Ressource recherchée** (`MainWindow.Sought.cs`) : liste des ressources des données du jeu filtrée sur les mots tapés ; choix gardé dans les réglages (`MapSoughtResource`) ; la plus proche parmi la zone lue et la mémoire.
- **Overlay** : ligne système (`SystemSummary`, dans Core) reprise de la dernière mesure CPU/RAM.

## 28. v0.4.24 : reprise des récoltes (D-080)

- `HarvestResume` (Server/World, sans écran) : machine à états récolte → attente de l'endurance → sélection (Tab) → confirmation. Entrées : action en cours, dernier coup, position, endurance, cible sélectionnée (`target_state`, nouvel abonnement), ressources lues.
- `MainWindow.Resume.cs` : appel toutes les 500 ms ; touches envoyées par le contrôleur d'actions (mêmes sécurités que les capacités). Touches ajoutées à la liste blanche : Tab (0x0F) et Interact = M AZERTY (0x27).
- Journal : catégorie « Reprise » (états, cible sélectionnée dans le jeu, alertes).

## 29. v0.4.25 : reprise à la souris, overlay étroit (D-082)

- `HarvestResume` : plus d'étape Tab. Phases récolte → attente de l'endurance → relance → confirmation. Nouvelles entrées : dernier clic de Julien (`ClickPoint` : point écran, heure, position du personnage, compteur de caméra) et compteur de caméra actuel. `PointProblem` dit si le point est encore sur la ressource. `NotSent()` : geste refusé par le contrôleur, refait sans compter d'échec.
- `MainWindow.Camera.cs` : chaque clic (gauche ou droit) dans la fenêtre du jeu est retenu ; molette, bouton du milieu, Q, D et W augmentent le compteur de caméra.
- `MainWindow.Resume.cs` : `MoveAsync` (souris seule), 150 ms, mesure des pixels verts dans un carré de 48 px autour du point (journal), vérification que la souris n'a pas bougé, puis M.
- `ActionController.MoveAsync` : même chemin humain et même arrêt d'urgence que `ClickAsync`, sans clic.
- `SystemSummary.Overlay` : ligne courte ; `OverlayWindow` : police et marges réduites, `MaxWidth` 300.


## 30. v0.4.26 : onglet Recettes retiré (D-083)

- Page RECETTES retirée de `MainWindow.xaml` ; `RecipeView.cs` supprimé.
- `MainWindow.Recipes.cs` devient `MainWindow.ItemData.cs` : chargement du livre des recettes en tâche de fond (`_recipes`), téléchargement unique des images, `IconImage` / `SetIconAsync` (onglet Voyageurs). Lus aussi par `MainWindow.Inventory.cs` (noms, tiers, images), `MainWindow.Dashboard.cs` (`CraftActions`) et `MainWindow.Travelers.cs` (planificateur, matières premières).
- `GameData` inchangé (`RecipeBook`, `RecipePlanner`, `RawMaterials`, tables téléchargées).

## 31. v0.4.27 : carte, données (D-084)

- `ResourceMemory` (Server/World) : mémoire des ressources vues, avec date « vue le » (horloge injectable pour les tests), 200 000 au plus, `Cleanup()` (72 h), `Save` / `Load` (fichier BCR1 `carte/ressources/ressources.bin`), contrôle `Valid` (position dans le monde), compteurs de rejets et doublons, `SeenText` pour le survol.
- `MainWindow.Map.cs` : chargement en arrière-plan au démarrage puis nettoyage ; minuterie d'une minute (`MaintainResourceMemory`) : nettoyage chaque heure, écriture toutes les 2 min si changé ; écriture aussi à la fermeture (`OnClosing`). La mémoire suit même onglet Carte caché.
- `ResourceMap` : crans de zoom jusqu'à 200 ; survol d'une ressource pâle = nom et « vue il y a N h » ; fond gris-bleu (#18222E), comme `TerrainColors.Unknown`.
- `ServerReader.DiscoveredRadius` = 230 ; `TerrainFreshFor` = 24 h : `Queries.Terrain(..., skip)` ne redemande pas un morceau frais de `TerrainStore` (`IsFresh`, date de réception gardée, relue depuis le fichier), sauf les 3 × 3 autour du personnage.
- Journal : « Abonnement accepté (N Ko reçus ; K abonnements en M min, X par minute, Y Mo en tout) » ; « Mémoire de la carte : … morceau(x) illisible(s) rejeté(s) ».

## 32. v0.4.28 : carte, affichage (D-085)

- `HexRaster` (Server/World, sans WPF) : image des hexagones calculée point par point (centre de case le plus proche = pavage exact), en parallèle ; bords sombres si ≥ 8 points par case ; `PixelsPerCell` limite l'image à ≈ 2 400 points.
- `ResourceMap.SetTerrain` : assemblage (`TerrainImage.Build`) et image en arrière-plan (`Task.Run`), posée par le fil de l'interface ; un calcul dépassé est jeté (numéro de calcul). Taille demandée = points par case à l'écran (2 à 12), comprise dans la signature. Événement `TerrainReady(TerrainBuild)` (morceaux, taille, ms, vue).
- `ResourceMap` se mesure carrée (`MeasureOverride` : min largeur / hauteur) ; plus de `Viewbox`. `DotScale(vue)` réduit les points au dézoom. `CellRightClicked(east, north)` au clic droit (pour T-10). `ZoomTo(cases)`. `LastRenderMs`.
- Disposition (`MainWindow.Layout.cs`) : colonne de la carte en taille automatique, `MapCard.MaxWidth` = 69 % de la largeur (`LayoutRules.MapShare`).
- Tableau : 6 colonnes ; `ResourceRow.Details` au survol de la ligne.
- `MainWindow.Map.cs` : `OnTerrainReady` (journal), `RunMapTest` (option `--essai-carte` avec `--sans-lancer-jeu` : vues 30, 100, 200, 1280 × 800 ; mesures, images `captures-essai/vueNN-*.png`, taille de la fenêtre remise).


## 33. v0.4.29 : « Se déplacer ici » (D-086)

- `Server/World/Travel.cs` (classes pures, testées dans `V0429Tests`) :
  - `MapScale` : lecture de la barre de la grande carte (`ParseBar` : deux nombres entre parenthèses, 1 à 30 000), `Calibrate` (trois lectures : centre, droite, bas → ordre (N, E) ou (E, N), cases par pixel, refus si zoom hors 0,01-0,5, échelles différentes de plus de 15 %, centre à plus de 3 cases du serveur), `ToScreen`, `Correct`, `OnTarget` (≤ 1 case).
  - `PathCheck` : ligne droite + parallèles à ± 1 case, pas de 0,5 case, sur le relief gardé (`FromChunks` lit `TerrainStore`) ; refus : > 30 cases, relief inconnu, écart de sol ≥ 5 (escalade), eau ≥ 5 (nage).
  - `TravelGuard` : état du trajet à chaque instantané (en route, arrivé, bloqué, trop long, danger = vie qui baisse, à terre = vie 0, liaison perdue) ; `FleePoint` (10 cases à l'opposé).
  - `GetUpChooser` : centre de « Get Up » seulement si « Go Home » est lu une fois, ailleurs (> 100 px).
- `Input/Actions/ActionController.cs` : `GameKeys.Forbidden` (0x0C, 0x0D, V 0x2F, B 0x30), vérifiée dans `PressAsync` avant `Allowed` ; ces touches ne sont plus dans `Allowed`. Nouvelles touches permises : `MapKey` 0x34, `MapKeyNumpad` 0x53 ; `Sprint` = 0x05 (case 4). *(Dépassé : touche de la carte 0x32 depuis la v0.4.34, section 38.)*
- `Perception/Ocr/OcrReader.ReadLinesAsync` : lignes lues avec leur rectangle (ramené à l'image par `ToFrame`).
- `App/MainWindow.Travel.cs` : menu du clic droit (`OnMapRightClick`, branché sur `ResourceMap.CellRightClicked`), `TravelToAsync` (contrôle, geste, départ, suivi), `SetDestinationAsync` (ouvrir, mesurer, viser, cliquer, fermer), `GetUpAsync`, captures de la fenêtre du jeu (`images/analyse/` si trouvé en remontant depuis le .exe, sinon `captures-essai/deplacement/`), modes `--essai-deplacement` et `--essai-menu-deplacement`.
- `MainWindow.Actions.cs` : la grande carte ouverte par le bot (`_travelMapAllowedUntil`) ne bloque pas ses propres gestes (D-052 garde toutes les autres fenêtres).
- `LocalSettings` : `TravelEnabled` (vrai), `MapKeyScanCode` (0x34). OPTIONS : interrupteur « Déplacements ». *(Dépassé : `MapKeyScanCode` retiré en v0.4.34, section 38.)*
- Zones de l'écran (mesurées sur `images/analyse/20261116_analyse_carte-monde_001.png`) : barre du bas x 30-69 %, y 91-97,5 % ; souris permise x de 40 px à 80 %, y de 40 px à 88 % (hors « Map Options », boussole, barre).

## 34. v0.4.30 : corrections de « Se déplacer ici » (D-087)

- `Perception/Screen/WorldMapZones.cs` : zone de la barre de la grande carte (`BarZone`, déplacée depuis `MainWindow.Travel.cs`), `SaysSetDestination`, `AfterKey` (carte ouverte / à refermer / rien d'ouvert : ne rien rappuyer).
- `Input/Actions/ActionReadiness.cs` : `WaitAsync` (attend que le contrôleur permette les actions, 20 s au plus pour le trajet ; s'arrête tout de suite si les actions sont bloquées ou le jeu introuvable, ou sur demande d'arrêt) ; `UntilAsync` (vérification répétée, pour la carte qui se referme).
- `App/MainWindow.Travel.cs` : `TravelToAsync` attend le retour sur le jeu avant le premier geste (le clic du menu laisse le bot au premier plan) ; `OpenMapAsync` lit la barre trois fois et ne rappuie que si la carte est vue ; `CloseMapAsync` regarde trois fois avant l'alerte.
- Tests : `V0430Tests` (barre lue par OCR sur `images/reference-ui/fenetres/carte-du-monde_001.png`, attente du premier plan avec un faux clavier, limites de l'attente, fermeture lente).

## 35. v0.4.31 : petits défauts (D-088)

- `Perception/Hud/HudLayout.cs` : `DarkTargetPanelProbes` (4 points et leur couleur : bord gauche, cadre du haut, fond) pour le panneau cible sombre du jeu (depuis le 23/11/2026) ; zones de texte inchangées.
- `Perception/Hud/BarReader.cs` : `GetTargetPanelStyle` (absent, crème, sombre ; écart permis 8 par canal) ; `IsTargetPanelVisible` s'en sert.
- `Perception/Hud/HudReader.cs` : texte foncé sur le panneau crème, clair sur le sombre ; « Tier I » corrigé en « Tier 1 ».
- `Server/World/CraftBarTracker.cs` : part faite de la fabrication suivie (recette retenue après la fin de l'action, la moins avancée si la même recette tourne dans deux ateliers, dernière part gardée si les objets sont ramassés) ; `App/MainWindow.Dashboard.cs` l'utilise et la remet à zéro à la fin de l'affichage ou sur une autre action.
- `Server/World/TaskJournal.cs` : `TaskInput.Abilities` (capacités du serveur), suivi des débuts de recharge pendant la tâche, `SkillAbilities` (capacités du métier sur la barre, fourni par `App/MainWindow.Tasks.cs`), événement « Conseil » après la fin d'une tâche de minage ou de pêche (`AdvisedSkills`, au moins 20 s).
- Tests : `V0431Tests` (captures `images/reference-ui/cible-sombre/`, barre de fabrication, conseil).

## 36. v0.4.32 : aller à une ressource, la récolter jusqu'à épuisement (D-089)

- `Server/World/ResourceApproach.cs` : `ResourceApproach.At` (ressource sous un clic, 1,5 case), `Candidates` / `Choose` (8 cases à 2 cases de la ressource, la plus proche du personnage d'abord, vérifiées par `PathCheck` via `CheckTravel`) ; `HarvestWatch` (attente du premier coup, récolte, finie, abandon ; aucun geste, seulement des lignes de journal).
- `App/MainWindow.Harvest.cs` : entrées de menu (`AddResourceItems`), clic droit sur le tableau, bouton `NearestGoButton` (« Y aller… »), `GoToResourceAsync` (case voisine puis `TravelToAsync`), `RunHarvestWatch` (appelé toutes les 500 ms après `RunResume`), fuite `FleeFromHarvestAsync` si la vie baisse.
- `App/MainWindow.Travel.cs` : `OnMapRightClick` ajoute les entrées de la ressource sous le clic ; `--essai-menu-deplacement` essaie aussi le menu de la ressource la plus proche (à plus de 3 cases).
- Journal : catégorie « Récolte guidée ».
- Tests : `V0432Tests`.

## 37. v0.4.33 : contrôle du dépôt (T-15, aucun changement de comportement)

- Mise en forme : `dotnet format whitespace` sur 13 fichiers (139 remarques d'espaces anciennes) ; `dotnet format --verify-no-changes` passe maintenant sans remarque.
- Textes corrigés : bulle d'aide de « Reprise des récoltes » (`MainWindow.xaml`, parlait encore de Tab), commentaire de `GameKeys.Tab` (plus envoyée depuis v0.4.25, toujours dans la liste permise).
- Tests : `V0433Tests` (mémoire des ressources à 72 h pile, texte « vue il y a », positions refusées, barre de la grande carte illisible ou hors bornes, touches du chariot et du bateau jamais permises).
- Documentation : `README.md` racine (état v0.4.33), `tests/README.md` (nouveau), en-tête de `architecture.md`.
- Rapport complet : `controle-depot-2026-11-27.md`.

## 38. v0.4.34 à v0.4.36 : touche de la carte, zoom à la molette (D-091)

- `Input/Actions/ActionController.cs` : `GameKeys.MapKey = 0x32` (« , » AZERTY, position US de M) ; `ScrollAsync` (molette, 1 à 10 crans, un à la fois, arrêt si la souris bouge).
- `Input/InputSender.cs` : `Wheel(notches)` (MOUSEEVENTF_WHEEL, 120 par cran).
- `Server/World/Travel.cs` (`MapScale`) : seuils de mesure élargis (v0.4.35) ; `WantedScale`, `ScaleFits`, `NotchesFor` (v0.4.36).
- `App/MainWindow.Travel.cs` : `ZoomForAsync` (4 tours au plus, sens de la molette mesuré au premier tour), clic jamais à moins de 40 pixels du personnage, arrivée jugée sur la destination acceptée par le serveur (0,5 à 3 cases du point visé), blocage « carte restée ouverte » levé si l'image montre la carte fermée.
- Tests : `V0434Tests`, `V0435Tests`, `V0436Tests`.

## 39. v0.4.37 : menu de l'overlay F1 à F8, tâches de bois (D-091, D-092)

- `Core/Overlay/OverlayMenu.cs` : modèle du menu, sans fenêtre. Deux pages en ligne (Tâches, Réglages), entrée choisie, palier T1 à T5. `Press(touche)` rend la commande à lancer (`OverlayCommand`). F7 et F8 marchent menu fermé.
- `App/GameHotkeys.cs` : F1 à F8 par `RegisterHotKey` sur la fenêtre du bot, prises seulement quand le jeu est la fenêtre active (appel toutes les 500 ms depuis `UpdateOverlay`), rendues sinon. Rien n'est envoyé au jeu.
- `App/MainWindow.OverlayMenu.cs` : exécute les commandes. `StartTreeTask` (arbre mûr du palier le plus proche, atteignable, puis `GoToResourceAsync`), `NoteHarvestEnd` (message « Terminé » quand `HarvestWatch` finit), `StopCurrentAsync` (F7 / F8 : trajet arrêté, suivi arrêté, carte refermée si vue ouverte, puis `Halt`), ligne d'état `OverlayStatus`.
- `App/OverlayWindow.cs` : panneau du menu au-dessus de la pastille (entrée choisie en doré, rappel des touches) et ligne d'état sous la pastille.
- `App/MainWindow.xaml.cs` : F1 à F8 (scancodes 0x3B à 0x42) ne comptent pas comme une frappe de Julien.
- `Input/Actions/ActionController.cs` : `MoveAsync(..., counted: false)` et `WhyNot(checkRate)` ; les mouvements « pour mesurer » ne comptent plus dans les 20 gestes par minute.
- `Server/World/Travel.cs` : `MinAimCellsPerPixel = 0,05` (zoom le plus fin visé).
- Réglage : `LocalSettings.OverlayTier` (2 par défaut).
- Journal : catégorie « Tâches ».
- Tests : `V0437Tests`.

## 40. v0.4.38 : premier coup donné par le bot (D-093)

- `Perception/Screen/HoverOutline.cs` : `Bearing` (cap d'un point vu du personnage), `Offset` (écart avec la caméra), `InView`, `Points` (24 points au plus, du côté de l'arbre, interface du jeu exclue), `Count` / `IsOutlineGreen` (pixels du contour vert, 1 sur 4), `AppearThreshold = 250`.
- `App/MainWindow.FirstHit.cs` : `FirstHitAsync`.
  - Lit le cône de la mini-carte ; appuie sur W si l'arbre est hors de vue.
  - Survole sans cliquer, et compte les pixels verts après chaque survol.
  - Appuie sur M dès qu'un contour apparaît, puis attend la confirmation du serveur (4 s). Deux M au plus.
  - Le point survolé devient `_lastGameClick`, utilisé par la reprise des récoltes. Autre ressource frappée = `Halt`.
- `App/MainWindow.Harvest.cs` : `GoToResourceAsync` appelle `FirstHitAsync` à l'arrivée ; deuxième trajet (une fois) si le premier s'arrête avant l'arbre.
- `App/MainWindow.OverlayMenu.cs` : distance des arbres en cases de l'écran.
- Journal : catégorie « Premier coup ».
- Tests : `V0438Tests` (captures du 22/11 et du 23/11).

## 41. v0.4.39 : caméra remise par S, Z, W, cône lu en forêt (D-094)

- `Input/Actions/ActionController.cs` : `HoldAsync(label, touche, ms)`, touche tenue de 60 à 600 ms, relâchement garanti, touches interdites refusées.
- `Perception/Screen/MinimapCone.cs` : `Read(frame, out why, minPixels)` ; `OliveOrCone` compte aussi le fond sombre de la forêt (vert foncé, zones noires) comme du fond.
- `App/MainWindow.FirstHit.cs` :
  - `RecenterCameraAsync` : S, Z, W, deux fois.
  - `ReadOffsetAsync` : deux lectures du cône d'accord à 10° près, 60 pixels au moins.
  - Arbre hors de vue : petit pas D, Q ou S puis W (deux fois au plus).
  - `RetryFirstHitAsync` : appelé par `RunResume` quand la reprise est impossible pendant une tâche ; `_firstHitBusy` empêche deux recherches en même temps.
- Tests : `V0439Tests` (cône sur 3 captures de forêt du 28/11, `HoldAsync`).

## 42. v0.4.40 : onglet CHAT retiré (D-091), recherche plus serrée, intérieur des bâtiments

- `MainWindow.xaml` : plus d'onglet CHAT (archive, chatbot replié).
- `MainWindow.ChatArchive.cs` : seulement l'écriture de l'archive (`ArchiveChat`, fil d'écriture, fermeture). Tableau, filtres et rafraîchissement retirés.
- `MainWindow.Chat.cs` : le chatbot @gpt marche comme avant ; son historique et ses statistiques sont toujours enregistrés, sans affichage. Bouton « Tester une phrase » retiré.
- Tests : `V0440Tests.ChatTabRemovedButArchiveKept`.
- `Perception/Screen/HoverOutline.cs` : colonnes tous les 67 px environ, 40 points au plus, premier point = point prévu ; `MainWindow.FirstHit.cs` : écart prévu / trouvé au journal, arbre voisin du même palier accepté (D-095).
- `Server/World/PlayerSnapshot.cs` : `Dimension` et `Indoors` (dimension de `mobile_entity_state`) ; `ServerReader.MaybeFollowPlayer` ne déplace plus la zone des ressources dans un bâtiment.

## 43. v0.4.41 : jeunes et mûrs, arbre proche sans trajet, recherche sur tout l'écran, chariot et chèvre (D-096)

- `Server/World/ResourceNames.cs` : `IsTreeTarget` (jeune ou mûr, jamais le Maker's Tree) et `TreeScore` (un jeune compte 4 cases de plus).
- `MainWindow.OverlayMenu.cs` : arbres triés par `TreeScore` ; arbre à 10 cases ou moins (`DirectHitRange`) : `GoToResourceAsync(direct: true)`, sans trajet. Si Julien coupe déjà un arbre du palier, le bot le suit.
- `MainWindow.FirstHit.cs` :
  - mini-carte illisible ou arbre hors de vue : recherche sur tout l'écran (`HoverOutline.SearchPoints`, 110 points au plus, le côté prévu d'abord) ;
  - chaque geste attend la limite d'actions (60 s au plus) ;
  - après M, l'attente est prolongée tant que le personnage marche (20 s au plus) ;
  - si M lance une autre action qu'une récolte ou un déplacement : arrêt du bot ;
  - si rien n'est trouvé, une capture est gardée dans `images/analyse` (`analyse_premier-coup`).
- `Server/World/ResourceApproach.cs` : `HarvestWatch.AcceptOther`, qui fait suivre l'arbre voisin accepté au lieu d'abandonner ; plus d'abandon « éloigné » avant le premier coup.
- `Server/World/Queries.cs` (`Vehicles`), `Inventories.OfVehicles`, `ServerReader.VehicleInventories` : objets déployables de Julien (`deployable_state_v2`, propriétaire = lui) et leurs stockages. Si le serveur les refuse, ils sont retirés en premier. `MainWindow.Tasks.cs` ajoute le chariot et la monture au bilan des objets.
- Tests : `V0441Tests`.

## 44. Chantier overlay du 01/12 (terminé, v0.4.42)

- Étape 3 : `OverlayMenuWindow` (App) = panneau vertical du menu F1, fenêtre à part de la pastille (`OverlayWindow`). Les lignes viennent de `OverlayMenu.Rows` (icône, texte, valeur, sélection) et les pastilles de `KeyHints`.
- `Core/Overlay/OverlayLayout.cs` : coin du panneau selon `OverlayPosition`, centré en hauteur dans la bande libre (10 % en haut, 14 % en bas).
- `App/OverlayNative.cs` : style commun des fenêtres d'overlay (transparente, clics traversants, hors capture).
- La vue n'est reconstruite que si sa signature (contenu, échelle, opacité) change.

- Étape 4 : `OverlayWindow` (pastille) = 3 voyants + ligne d'activité + barre de progression + pied (arbres coupés, système). `Core/Overlay/OverlayPill.cs` porte la logique (santé restante, textes, niveaux) et `TreeCounter` (un arbre compté une fois, quand sa récolte est finie). `MainWindow.Overlay.cs` alimente la pastille toutes les 500 ms ; chaque élément ne change que si sa valeur change.

- Étape 5 : `Core/Overlay/OverlayInfo.cs` fabrique le texte des pages État (vie, endurance, faim en barres, tâche, arbre surveillé, temps de jeu) et Inventaire (cases pleines du sac et des véhicules, derniers objets gagnés) ; `RecentGains` compare deux relevés du contenu. `MainWindow.Tasks.cs` (`NoteOverlayInventory`) relève sac, chariot et monture ; `MainWindow.OverlayMenu.cs` (`FillOverlayInfoPages`) remplit le menu (vide si le bot n'est pas connecté).


- Étape 6 : `OverlayMenu` gagne « Capacités auto » (page Réglages, 7 lignes) ; `OverlayTheme` fournit les listes de l'onglet OPTIONS (`ScaleNames`, `PositionNames`, `OpacityChoices`, `NearestOpacity`, `OpacityFromText`, `PositionFromText`). `MainWindow.OverlayMenu.cs` : `InitOverlayOptions`, `ShowOverlaySettingsInOptions`, `OverlayOption_Changed` (bloc « Overlay du jeu » de `MainWindow.xaml`).

- Étape 7 : `Core/Overlay/OverlayEvents.cs` (`OverlayJournal` : 6 derniers événements ; `OverlayToasts` : 3 bulles, 4 s) ; `App/OverlayToastWindow.cs` affiche les bulles ; `NotifyOverlay` (`MainWindow.Overlay.cs`) alimente les deux.
- Étape 8 : fondu de 140 ms (`OverlayNative.FadeIn/FadeOut`), ombre du panneau, bulles placées par `OverlayLayout.ToastOrigin` (à droite si le menu est au centre).
- Étape 9 (revue) : les pinceaux d'état de `MainWindow.Overlay.cs` (`OnBrush`, `WaitBrush`, `OffBrush`) viennent maintenant de `OverlayStyle` (charte unique ; avant, le voyant repas avait des teintes légèrement différentes). Quatre fenêtres d'overlay au total : pastille, menu, bulles, toutes via `OverlayNative`.

- Étape 10 : v0.4.42 publiée en local (873 tests). Résumé de l'overlay : 4 fenêtres (pastille, menu, bulles ; toutes via OverlayNative), logique testable dans Core/Overlay (OverlayTheme, OverlayMenu, OverlayLayout, OverlayPill, OverlayInfo, OverlayEvents), réglages taille, position et opacité dans config.local.json (F6 ou onglet OPTIONS). Pas encore essayé en jeu.

## 45. v0.4.43 : premier coup prudent (D-097)

- `Perception/Screen/OutlinePick.cs` : `Box` (boîte des pixels verts), `SameObject` (boîtes qui se recouvrent), `OffsetAt` (inverse de `HoverOutline.PredictedFraction`), `Choose` (contour gardé si l'objet connu le plus proche est un arbre accepté à moins de 18°, refusé à moins de 15° d'un véhicule ; raison écrite pour chaque contour).
- `MainWindow.FirstHit.cs` : caméra remise (S, Z, W deux fois), lecture du cône (`ReadCameraAsync`, sinon pas de M), objets connus à moins de 20 cases (`KnownObjects` : arbres acceptés, autres ressources, véhicules), survol sans appuyer, arrêt anticipé si l'arbre visé est trouvé, sinon choix sur tout l'écran ; retour sur le contour et vérification avant M ; M sans récolte = arrêt du bot et bulle. Petits pas de caméra retirés.
- `Queries.Vehicles` : 3e requête, position des déployables du joueur (`mobile_entity_state` joint à `deployable_state_v2`). `SnapshotBuilder.VehiclePositions` → `PlayerSnapshot.Vehicles` (cachés exclus).
- `tools/essai-curseur.ps1` : écoute du curseur Windows (lecture seule). En jeu : curseur caché, le jeu dessine le sien.
- Tests : `V0443Tests`.

## 46. v0.4.44 : outils, rayon, mémoire, overlay à 4 pages (D-098)

- `GameData/HarvestReach.cs` : meilleur niveau par type d'outil d'après la ceinture (inventaire n° 1 du personnage) et `tool_desc` (nouvelle table téléchargée) ; `CanHarvest(resourceId, Extractions)`, `MaxTier(type)`, `Describe()`.
- `App/MainWindow.Reach.cs` : `UpdateHarvestReach` (à chaque instantané, ligne « [Outils] » au journal quand la ceinture change), `Harvestable(r)` (filtre de la carte et des pastilles), `OverlaySystemLines` (page Système).
- `ServerReader.ResourceRadius` = 120 (40 cases). `ResourceMemory` : 30 jours, 2 millions au plus.
- `OverlayMenu` : 4 pages (Tâches, Réglages, Journal, Système), `MaxAllowedTier` (F6 borné par la hache), palier en valeur « T3 » ; `OverlayRow.Wrap` pour les lignes d'information ; `OverlayTheme.TierRgb`, `TierOf` ; `TierColors.Of` pour la carte. `OverlayInfo` retiré.
- `OutlinePick.TreePoints` : points vers les arbres acceptés devant la caméra seulement, lignes selon la distance, colonnes du côté du chariot exclues ; `Box(frame, baseline)` par différence. `KnownObjects` : arbres acceptés et véhicules seulement.
- Bulles : `OverlayLayout.ToastOrigin` (à droite à 37 % de la hauteur, sous la mini-carte ; en haut à gauche si le menu est à droite), `ToastText.Split` (titre court et détail), `OverlayToastWindow.Bubble` (barre de couleur, deux tailles de texte).
- Tests : `V0444Tests`, `OverlayStep8Tests`.

## 47. v0.4.45 : capacités à part, marché, vignettes (D-099)

- `ActionController` : `IgnoreHalt` (AsyncLocal), `PressIndependentAsync`, `WhyNotIndependent` : capacités hors du blocage, autres sécurités gardées. `MainWindow.Abilities` : `AutoAbilityNames` (Let It Run, Hewing Strikes, Heavy Swings), seules montrées et seules permises.
- `HarvestReach.CanHarvest(id, extractions, tier)` : sans recette ou sans outil, palier ≤ `BestLevel`.
- `OutlinePick.TreePoints` : grille filtrée par direction des arbres (18°) et du chariot (15°), triée du centre vers les bords. `MainWindow.FirstHit.SaveAnalysisAsync` garde l'image du contour choisi.
- `Server/World/Market.cs` (`MarketOrder`, `Market.Read`, `Market.Queries`), `Queries.FollowPlayer(withMarket)`, `ServerReader.MarketOrders/MarketRefused` (retiré en premier si refusé). `App/MainWindow.Market.cs` + onglet `MarketTabItem`.
- `MainWindow.xaml` : style `ItemTiles` (sac, ceinture, banques), `InventoryRow.QuantityText/TierBrush` ; carré « BONUS ACTIFS » dans `DashboardGrid` ; `BuffChip` plus petit. `_gptEnabled` faux au démarrage.
- Tests : `V0445Tests`.

## 48. v0.4.46 : contrôle par le serveur après M (D-102, P2)

- `Server/World/InteractCheck.cs` : règle pure `Judge` (verdicts `Pending`, `Confirmed`, `OtherTarget`, `NoTarget`, `Mounted`, `Unchecked`) et `Explain` (texte du journal). Fenêtre de contrôle : 500 ms (1,5 s depuis la v0.4.47, D-103).
- `Queries.FollowPlayer(withMounting)` : `SELECT * FROM mounting_state WHERE entity_id = …` (avec le sac). `ServerReader` : `_mountingRefused` retiré en tout premier si refusé ; `TargetReadable`, `MountingReadable`. `_vehiclesRefused` remis à zéro à la connexion (oubli d'avant).
- `PlayerSnapshot.MountedOn` (véhicule monté, `deployable_entity_id`).
- `MainWindow.FirstHit.cs` : monté avant la recherche = arrêt (`StopMounted`) ; après M, cible d'avant comparée à celle du serveur (`StopOnTarget`) ; monté pendant l'attente = arrêt. Jamais Maj + B.
- Tests : `V0446Tests`.

## 49. v0.4.47 : vérification de la ligne 1 (D-103)

- `InteractCheck.Window` : 1,5 s (serveur mesuré à 0,35–0,62 s dans les journaux).
- `InteractCheck.InteractHadEffect` : « M n'a rien visé » seulement sans récolte, sans marche et sans action lancée après M ; sinon la confirmation habituelle décide (récolte ou arrêt).
- Tests : `V0447Tests`.

## 50. v0.4.48 : caméra par W seul, inactivité (D-104, P4 + P7)

- `GameKeys.CameraReset` (W seul) et `CameraResetSettle` (0,5 s). `MainWindow.FirstHit.RecenterCameraAsync` ne fait plus S, Z ; `StepAsync` supprimé.
- `Server/Aim/FacingTracker.cs` : direction du personnage d'après le dernier déplacement (≥ 1 case) ; perdue si une action non neutre commence après. `MainWindow.FirstHit.CameraAfterResetAsync` : direction du personnage d'abord, sinon cône (`ReadCameraAsync`).
- `Server/World/IdleWatch.cs` : dernière action de jeu vue sur le serveur ; alerte unique à 25 min (`WarnAfter`), déconnexion du jeu à 30 min (`LogoutAfter`).
- `MainWindow.Idle.cs` : `TrackFacingAndIdle`, appelé dans la boucle du serveur (connecté) ; remise à zéro à chaque nouveau lecteur ou hors du jeu.
- Tests : `V0448Tests`.

## 51. v0.4.49 : vérification de la ligne 3 (D-105)

- `FacingTracker.Update(position, action)` : plus d'heure en paramètre. Une action non neutre est « nouvelle » si son début diffère de celui vu à la lecture d'avant le dernier pas (`_actionAtHeading`). Saut > `MaxStep` (20 cases) entre deux lectures = téléportation : direction inconnue.
- Tests : `V0449Tests`.

## 52. v0.4.50 : premier coup, taches vertes séparées (D-106, P3)

- `Perception/Screen/OutlineScan.cs` : `Analyze(image, image de départ)` = taches vertes apparues (composantes connexes, 1 pixel sur 4, liaison à 2 pas) + pixels apparus rouges, orange, bleus ; `Near` (tache sous la souris, marge 40 px) ; `RefusedColor` (≥ 120 pixels) ; `TrunkPoint` (bas du tronc). Seuils : `MinBlobCount` 200, `FernSafeCount` 500.
- `OutlinePick.Choose` : `KnownKind.Small` (ressources qui ne sont pas des arbres) exclu du choix de direction ; tache trop petite refusée ; petite ressource plus près que l'arbre = tache de taille d'arbre exigée.
- `MainWindow.FirstHit.cs` : `LookUnderMouseAsync` (100 ms, image, analyse, deuxième image 50 ms après) remplace le compte global ; `KnownObjects` ajoute les petites ressources ; M sur le bas du tronc, sinon sur le point survolé.
- Tests : `V0450Tests`.

## 53. v0.4.51 : miette verte ignorée sous la souris (D-107, vérif de la ligne 5)

- `OutlineScan.Near` : taches de moins de `NoiseCount` (30 pixels comptés) ignorées ; la tache dont la boîte contient la souris passe d'abord, puis la plus proche. Tests : `V0451Tests`.

## 54. v0.4.52 : raison de chaque arrêt lue sur le serveur (D-108, P5)

- `Server/World/PlayerEvents.cs` : requêtes des 4 tables d'événements (`player_notification_event`, `player_signed_out_event`, `player_death_event`, `server_teleport_event`), lecture des lignes ajoutées (`FromChange`), traduction des messages (`TranslateMessage`), anti-répétition des bulles (`PlayerEventThrottle`, 10 s).
- `ServerReader` : ces tables ne vont pas dans la copie locale ; leurs insertions vont dans une file bornée (200), vidée par `TakeEvents()`. Refus d'abonnement : `_eventsRefused` retiré en premier.
- `MainWindow.Events.cs` : `RunPlayerEvents` (à chaque passage de la boucle du serveur) : message = journal + bulle ; déconnexion, mort, téléportation = journal, bulle, `_actions.Halt`.
- Tests : `V0452Tests`.

## 55. v0.4.53 : vérification de la raison des arrêts (D-109)

- `MainWindow.Server.cs` : `RunPlayerEvents` est aussi appelé quand le lecteur du serveur est déconnecté (événement reçu juste avant la coupure = arrêt quand même).
- `PlayerEvents.Known` : « permission » et « while swimming » avant « tool ».
- Tests : `V0453Tests`.

## 56. v0.4.54 : niveau de métier, reprise après l'endurance, repousse sur place (D-110, P6 + P10 + P14)

- `GameData/HarvestReach.cs` : `WithPlayer(métiers, bonus)` ; `PlayerAllows` (niveau du métier de la recette, bonus exigés) ; `MaxTier(type, recettes, ressources)` pour le menu des tâches. `MainWindow.Reach.cs` lit `Skills` et `Buffs` du joueur.
- `GameDataStore` : `ResourceInfo.RespawnSeconds` (`scheduled_respawn_time`), `ExtractionInfo.RequiredBuffs` (`required_buffs`, liste vide si absent), `RespawnSeconds(id)`.
- `Server/World/HarvestResume.cs` : `ResumeStamina(max, coût)` = max(95 %, 5 coups plafonnés au maximum) ; `ResumeInput.StaminaPerHit` (fourni par `MainWindow.ResumeStaminaPerHit`).
- `Server/World/ResourceMemory.cs` : `RespawnSeconds`, `Regrowing` (en mémoire seulement), `RegrowGrace` 15 min, `RegrownCases` 2 ; `SeenText` dit « abattue, revient vers HH:MM ». La carte reçoit les repousses avec les ressources gardées ; `NearestSought` ne les voit pas. Page Système de l'overlay : nombre et prochaine heure.
- Tests : `V0454Tests`.

## 57. v0.4.55 : coordonnées exactes, couleurs officielles, barre de la grande carte (D-111, P9 + P17 + P18 + D-100)

- `Server/World/HudCoordinates.cs` : `FromServer(x, z)` = (N, E) du HUD comme le jeu ; case entière → case ÷ 3 ; position flottante → `SmallTile` (arrondi cubique, arrondi au pair) puis ÷ 3 entier. `ServerPosition.RoundedEast/RoundedNorth` et `ScreenText` l'utilisent ; `ScreenEast/ScreenNorth` (continus) inchangés.
- `Perception/Hud/HudLayout.cs` : `CreamPanelColor` `#E9DFC4`, `DarkPanelColor` `#2E2B3B` (premier point du panneau sombre). `BarReader` inchangé.
- `Server/World/Travel.cs` : `MapScale.ParseMouseCoordinates` (ancien `ParseBar`), `ParseMouseRegion` (« Keldan (R18) » → nom, numéro 1 à 25). `MainWindow.Travel` : `ReadMouseCoordinatesAsync` ; la région est notée en détail lors de la mesure de la carte.
- `Server/World/TerrainMap.cs` : `TerrainColors` aux 19 couleurs officielles ; `Water` `#2F374D` (peu profond) vers `#1F2535` (profond). Relief ombré du bot gardé.
- Touche de la carte : `GameKeys.MapKey` = 0x32 (« , » AZERTY), inchangée.
- Tests : `V0455Tests`.

## 58. v0.4.56 : fenêtres par largeur, voile plein écran, lumière du jeu (D-112, P12 + P13)

- `Perception/Screen/ScreenVeil.cs` : `IsVeiled(frame)` = 95 % des points (grille 40 × 24) dans la plage du voile `#1D1B22` à 80 %, carte du monde exclue ; `Words` (knocked out, go home, get up, logged in elsewhere, logout).
- `GameScreenClassifier` : écran `GameScreen.Voile`, testé après les coordonnées et le chargement ; `ClassifyVeil(text, share)` ; `ScreenReading.VeilWord`.
- `Perception/Screen/VeilWatch.cs` : arrêt immédiat si un mot est lu, sinon au 2e voile de suite ; un arrêt par voile. `MainWindow.Screen.WatchVeil` : journal, `_actions.Halt`, bulle (fil de l'interface). `ScreenNotReady` bloque aussi l'écran `Voile`.
- `GameWindows` : `Find` commun (crème et sombre) ; `OpenWindow.Dark`, `SizeMatches` ; `WidthMatches` (314 à 1340 px en 1080p, ± 48 px). Crème hors plage : gardée (bloque), nommée « zone crème de taille inhabituelle ». Sombre (`DarkPanelColor` ± 6, bleu − rouge ≥ 8) : gardée seulement dans la plage.
- `Server/World/GameLight.cs` : `SecondsInCycle` (Unix mod 6 900), `IsNight` (≥ 5 700 s), `BiomeAt(chunks, E, N)`, `DarkBiomes` {2, 6, 13, 16, 17}, `At` → `GameLightState` (`Night`, `DarkBiome`, `Dim`, `French`). `MainWindow.Light` : `RunLight` toutes les 10 s (morceaux du serveur + mémoire de la carte), journal « Lumière » au changement, `LightNote()` ajouté à « Pas de contour vert trouvé ». Aucun seuil changé.
- Tests : `V0456Tests`.

## 59. v0.4.57 : goutte bleue avant le voile (D-113, vérif de la ligne 13)

- `GameScreenClassifier.ClassifyAsync` : ordre coordonnées → chargement → goutte bleue de la mini-carte (`MinimapCone.PlayerVisible`) → voile (`ScreenVeil.IsVeiled`) → texte de tout l'écran. Une nuit sombre a souvent 95 % de ses points dans la plage du voile ; la goutte bleue n'est plus reconnue sous le voile.
- Tests : `V0457Tests`.

## 60. v0.4.58 : données du jeu lues sur le serveur, préparation (D-114, P8)

- `Server/World/GameDataCheck.cs` : `Queries()` (`SELECT * FROM resource_desc`, `SELECT * FROM tool_desc`, même texte que le jeu) ; `ReadResources`, `ReadTools` (lignes du serveur → `DescResource`, `DescTool`) ; `Choose` (serveur si non vide, sinon `BitCraft_GameData`) ; `CompareResources`, `CompareTools` (lignes de journal, 20 écarts au plus).
- Pas encore appelé par `ServerReader` ni par `GameDataLoader` : branchement après un essai réel (abonnement à part, une fois par connexion).
- Tests : `V0458Tests`.

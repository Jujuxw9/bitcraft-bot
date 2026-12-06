# Interface du client BitCraft (agent 4, 06/12)

Source : `references/BitCraftPublic-complet/Assets/_Project/Scripts/UI/` (1 331 `.cs`, 93 `.uss`), plus `Config/UserPrefs.cs`, `GameSystems/UserInput/`, `StaticAssets/InputActions/BitCraft.inputactions`. Le grand tableau des panneaux est dans `interface-panneaux.md`.
Convention : « px réf. » = pixels de la grille de référence 3840×2160 ; **à 1920×1080 on divise par 2** (voir question 1). Tout ce qui n'est pas lu dans le code est marqué « À vérifier ».

## Résumé (10 lignes)

1. L'interface est en **UI Toolkit** (fichiers `.uss`), pas en uGUI. Une couche maison (paquets Clockwork Labs `Rish`, `Roots`, `Sappy`, `Motion`, **absents du dépôt**) donne un style « React » : `Render()` + état.
2. Grille de référence 3840×2160, échelle selon la **hauteur** : à 1080p tout est ×0,5 (si le réglage « Scale » = 1).
3. **Thème clair ou sombre** (`UITheme`, défaut Light) : cela explique le panneau cible crème → sombre (fond `paper #E9DFC4` en clair, `raisin #2E2B3B` en sombre).
4. Coordonnées affichées sous la mini-carte : **`N {Z/3}, E {X/3}`**, avec Z et X = coordonnées « offset » de la petite tuile du joueur, division entière.
5. La **mini-carte tourne avec la caméra** (le nord n'est pas fixe, sauf option « Lock minimap »). Le « cône de vue » est un **sprite blanc fixe** 120×60 px réf. (60×30 px à 1080p), pas un calcul de champ de vision.
6. Grande carte : **pas de barre d'échelle** dans le code. La barre du bas montre `Nom de région (R{n}) | (N, E)` de la tuile sous la souris, plus des **rappels de touches** (« Set destination » = clic gauche). Ce n'est pas un menu.
7. Erreurs : tous les refus du serveur passent par un **bandeau** (3 s, texte brut anglais). Un message qui commence par `~` est silencieux. « Logged in elsewhere » = fenêtre plein écran (« takeover »), déclenchée par l'erreur `Stale connection`.
8. Barre d'action : **4 tiroirs × 12 emplacements**, touches 1-9, 0, -, = (pas seulement 1-9). Elle se masque (touche réglable), sauf en combat.
9. Marché : les prix sont **à l'unité** (`price_threshold`, un prix par ordre) ; tables `buy_order_state` / `sell_order_state`.
10. Échap ferme, dans l'ordre : voyage, menu, carte, fenêtres, action en cours, **puis** la cible. Sans rien d'ouvert, Échap ouvre le menu Options.

## 1. Architecture

- **Moteur** : Unity UI Toolkit. Styles `.uss` par dossier (ex. `Main/Views/HUD/hud.uss`) + `Styles/*.uss` (couleurs, marges, `global-variables.uss` de 2 800 lignes). Aucun uGUI (`Canvas`) trouvé pour l'interface principale. La mini-carte utilise une vraie caméra Unity qui dessine le terrain dans une `RenderTexture` (voir question 4).
- **Panneau racine** : `Main/App.cs` (`App.Root`). En jeu il crée `HUD`, `ControlsOnboarding`, `WorldContextMenu` ; en mode construction il crée `BuildingHUD` à la place du HUD. Les fenêtres sont dans `Modals`.
- **Échelle** (`UI/Config/BitCraft.asset`) : `m_ScaleMode: 2` (suivre la taille de l'écran), référence **3840×2160**, `m_ScreenMatchMode: 0`, `m_Match: 1` (= la hauteur décide). Donc à 1920×1080 : **facteur 0,5**. Le réglage utilisateur « Scale » (`UIScale`, 0,5 à 1, défaut 1) est appliqué par `UIScaler` à `PanelSettings.scale`. À vérifier : ce facteur se combine-t-il avec la référence (le code du chat divise 2160 par `uiScale`, donc oui probablement). À 1 : rien ne change.
- **Vues et données** : chaque vue est une classe `RishElement<Props, State>`. Au montage (`ElementDidMount`) elle s'abonne aux callbacks des tables SpacetimeDB (`SpacetimeService.conn.Db.X.OnInsert / OnUpdate / OnDelete`) et aux événements (`Sappy`). Quand une ligne change, elle appelle `SetXxx(...)` qui redessine. Les données statiques sont lues directement (`ResourceDesc.Get`, `ToolDesc.TryGet`…). Aucune interrogation périodique : tout est piloté par les changements de table. Exception : barres de temps (`DoMotion.Countdown`, `ServerTime.CurrentTime`).
- **Fréquence** : réglage `UIRefreshRate` (défaut 30 FPS).
- **Deux connexions** : `conn` = module de la région (joueur, inventaire, ressources, chat local…) ; `global` = module global (noms de région, social, empire, DM). Voir `client-architecture.md`.
- **Textes** : `I18N.Get(...)`. La **source est l'anglais directement dans le code** ; les fichiers de traduction sont `StaticAssets/_AddressedAssets/I18N/{de,es,fr,jp,pl,pt-BR,ru,zh-Hans,zh-Hant}.csv` (colonnes `index, source, translation, validated`). Les noms d'objets viennent de la base statique (tables `*_desc`, anglais par défaut). Les messages d'erreur du serveur sont aussi dans ces CSV (ex. `Not enough stamina.`), donc traduits si la langue n'est pas l'anglais : le bot doit garder le jeu en anglais.
- **Polices** : Josefin Sans, Lexend, Noto Sans (déclarées dans `global-variables.uss`). Tailles de police : préréglages `font-size-default / large / extra-large` (réglage « Font Size », classe sur la racine).

## 2. Panneaux

Voir `interface-panneaux.md` (HUD, 14 fenêtres à raccourci, ~20 fenêtres liées aux bâtiments, écrans d'accueil). Source de vérité pour « quelle fenêtre pour quel bâtiment » : `Main/Views/Modals/Interior.cs`.

## 3. HUD

**Facteur à 1080p = 0,5.** Valeurs `.uss` en px réf. entre parenthèses.

Ancrages (dans `HUD.cs`, conteneur plein écran avec **marge `m-3` = 32 px réf. = 16 px**) :

| Élément | Ancrage | Taille |
|---|---|---|
| Mini-carte + région (colonne `map-objective`) | haut-droite | largeur 603 px réf. → **301,5 px** |
| Suivi de quêtes (`Tracking`) | sous la mini-carte | ≥ 700 réf. pour la prospection |
| Chat (`#chat-area`) | bas-gauche, **bas = 112 réf. (56 px)** au-dessus du bas | largeur max selon écran (`Chat.cs`) |
| Rangée de boutons gauche | bas-gauche | boutons carrés 80 réf. (40 px), losanges 120 (60 px) |
| Rangée de boutons droite | bas-droite | idem |
| Bloc du bas (`hud-bottom-center`) | bas-centre | largeur 1288 réf. (644 px) : barre d'action 1388 réf. (694 px) |
| Carte cible | haut-centre | hauteur 172 réf. (**86 px**) ; barre de santé 1000 réf. (500 px) |
| Bandeau d'erreur | haut-centre, **y = 450 réf. (225 px)** | 1444×326 réf. (722×163 px) |

Ordre vertical du bloc bas (de bas en haut) : **barre d'action** (12 emplacements, marge 36 réf.), **barres de vie / endurance** (vie à gauche, endurance à droite, chacune 662 réf. = 331 px de large), **satiété** (610 réf.) et **énergie de téléportation**, **effets** (buffs gauche, debuffs droite), puis **barre de progression d'action** (`ActionStatus`, 1000 réf. de large = 500 px, marge basse 15 réf.). Le portrait du joueur est à gauche du bloc (161×182 réf.). Quand la barre d'action est masquée, le bloc glisse de 171 réf. vers le bas.

Couleurs (palette `global-variables.uss`) :
- **Vie** : vert `#12B64A` (`ProgressBar.Color.Green`), texte `valeur/max` (arrondi au supérieur). **Endurance** : jaune `#CCAA00`. **Satiété / téléportation** : couleur par défaut, **rouge `#CC2951` quand ≤ 20 %**. Barre « grise » `#CCCCCC` pour l'immunité de combat ou la pause.
- **Texte du HUD** : blanc avec ombre (`text-white text-drop-shadow`).
- **Carte cible** (`AbstractTarget.cs`) : image `UI/target-card-container` teintée `tint-paper`, texte `text-azure`. **Thème clair** : fond crème `#E9DFC4`, texte `#15567E`. **Thème sombre** (`.dark-mode .themed`) : fond **`raisin #2E2B3B`**, texte **`paper #E9DFC4`**. L'opacité suit le réglage « Windows Opacity » (`UIOpacity`, défaut 1). Un voile `tint-white--5` et un liseré `tint-sand--5` s'ajoutent. **Conclusion** : le passage crème → sombre du 23/11 est le thème du joueur (ou un changement du défaut côté build), pas un changement de code visible ici ; le thème par défaut du code est Light. À vérifier : quel thème Julien a vraiment.
- Champs de la carte cible (une classe par type, toutes sur `AbstractTarget`) : **nom** (+ icône), **info principale** à droite du nom, **barre** (santé ou progression), **info secondaire 1 et 2** (lignes avec coche ✓ / croix ✗), pastille, effets. Exemples :
  - **Ressource** : nom ; info principale `Tier N - {tag}` (ex. `Tier 3 - Tree`) ; barre de santé `x/max` (masquée si la ressource ignore les dégâts) ; secondaire 1 = `{outil} Tier N` (✓ si l'outil de la ceinture suffit, ✗ sinon) ; secondaire 2 = `Lv. N {métier}` (✓/✗ selon le niveau). Source : `ResourceState`, `ResourceHealthState`, `ResourceDesc`, `ExtractionRecipeDesc`, `InventoryState` (index 1 = ceinture), `ExperienceState`.
  - **Ennemi** : nom ; `Tier N - {tag}` ; barre de santé (grise pendant l'immunité) ; secondaire = outil requis ou « Weapon ».
  - **Joueur** : nom d'utilisateur ; titre ; barre de santé ; « {titre} of {empire} ».
  - **Bâtiment** : nom ; info principale ; santé ; pour une fabrique : nombre de crafts inactifs.
  - **Voyageur (PNJ)** : nom ; métier ; `Tasks Refresh in mm:ss`.
  - **Sac au sol** : `nom(quantité)` ; barre de temps ; `Soon to be despawned` ou `Soon to be disowned` ; `Owned by {joueur}`.
  - **Déployable** : nom ; `Owned by {joueur}` ; `{n}/{max} Passengers`.
- **Format de la position N/E** (`MinimapArea.cs` + `Minimap/Buttons.cs`) : texte `H5` exactement **`N {n}, E {e}`**, avec `n = Z / 3` et `e = X / 3`, division entière C# (troncature) de `OffsetCoordinates` de **`Player.Local.SmallHexTileCoordinates`**. Ce texte est posé en **bas-centre de la mini-carte** (entre la flèche de vent à gauche et l'indicateur jour/nuit à droite).
  - Conversion depuis le serveur : `mobile_entity_state.location_x / location_z` sont des coordonnées « offset » **×1000** (précision flottante `FLOAT_COORD_PRECISION = 3`). Le client en tire la petite tuile (`FloatHexTile → SmallHexTile`, arrondi à la tuile hexagonale par position monde, pas une simple troncature). Ensuite `N = Z/3`, `E = X/3`. Ce sont des coordonnées de **grande tuile** (1 grande tuile = 3 petites). Rayons monde : petite tuile 10/3, grande tuile 10 (`HexMetrics`).
  - Autres affichages du même format : menu des marqueurs (`Tracker/Menu.cs`) = **`{Z}N {X}E`** (ex. `120N 305E`, déjà divisé par 3) ; liens copiables via `Hyperlinks.CopyCoordHyperlink`.
- **Horloge** : `hh:mm` (+ `AM`/`PM` hors option « 24 Hour Clock », défaut 12 h).
- **Région** sous la mini-carte : `{nom} (R{indice})`, sinon `Region {indice}` ; le biome est au-dessus. Source : `WorldRegionNameState.player_facing_name` (global).

## 4. Mini-carte

- **Rendu** : `MinimapRenderer` (caméra orthographique du client, vue du dessus, taille 4×1500 unités monde) dessine le **terrain** dans une `RenderTexture` rafraîchie quand le joueur s'éloigne de 1000 unités. L'interface affiche cette texture dans un **disque** (`rounded-circle`, masque rond). Marqueurs par-dessus (claims, bâtiments, déployables, PNJ voyageurs, ennemis, autres joueurs, quêtes, destination, compendium, tours…) via `Trackers`. Pas de ressources individuelles (arbres, filons) sur la mini-carte, sauf suivi de compendium ou de quête. À vérifier : les ressources suivies.
- **Taille** : colonne de 603 px réf. (301,5 px à 1080p) ; cadre carré `minimap` 603×603 ; le **disque de terrain a 475 px réf. de diamètre** (cadre moins 2×64) = **237,5 px, rayon 118,75 px à 1080p**. Placement : marge 32 réf. (16 px) du haut et de la droite. **Centre du disque à 1080p : environ (1753, 167)** ; carré de (1602,5 ; 16) à (1904 ; 317,5). À vérifier par capture.
- **Rayon de vue (unités monde)** : `MinimapRadius` 250 à 1500 par pas de 250, **défaut 500**. Molette ou boutons +/− (le **+ zoome**). Un clic sur le disque envoie un déplacement (option « Click to move on minimap », défaut activée). À 1080p, à rayon 500 : 1000 unités monde sur 237,5 px = 0,2375 px/unité ≈ **4,1 px par grande tuile** (17,3 unités de large) ; à 250 : ≈ 8,2 px ; à 1500 : ≈ 1,4 px.
- **Rotation** (`MinimapRotation.cs`) : la rotation vaut **l'angle Y de la caméra** (`MainCamera.eulerAngles.y`), ou **0 si « Lock minimap »** (défaut : non verrouillé). Le cadre entier tourne de `-rotation` : le **nord n'est pas fixe** ; la rose (« compass », sprite `map-minimap-compass`) et le terrain tournent ; les marqueurs sont contre-tournés pour rester droits. Résultat : **la direction « devant la caméra » est toujours le haut de l'écran** ; la lettre N de la rose indique où est le nord.
- **Cône de vue** (`LocalPlayerMiniContent.cs`) : image `UI/map-marker-mini-player-fov`, **120×60 px réf. (60×30 px à 1080p)**, point d'ancrage au centre bas (pointe sur le joueur), posée juste au-dessus du marqueur du joueur. **Ce n'est pas calculé à partir du champ de vision** : angle fixe. Lu dans le PNG : **blanc pur, transparence dégradée** (opacité ≈ 33 % près du joueur, tendant vers 0 en s'éloignant), bords un peu plus marqués, **ouverture ≈ 90°** (demi-angle 45-56° mesuré). Aucune teinte appliquée, aucune animation.
  - **Rotation du cône** : `rotate = 0` si la mini-carte tourne (cas normal : le cône pointe toujours vers le haut) ; `rotate = angleCaméra − 180` si la mini-carte est verrouillée (nord en haut). Cas limite : la condition teste `rotation == 0` (entier arrondi) : au moment où l'angle caméra vaut exactement 0° en mode non verrouillé, le code applique aussi `cameraRotation − 180`. À vérifier : effet visible.
  - **Marqueur du joueur** (`local-player-mini`, 40×53 px réf.) : forme en goutte, contour `tint-indigo #04314E`, intérieur `tint-white`, remplissage `tint-azure #15567E`, tournée selon **le cap du personnage** (`−rotationCarte − rotationJoueur`), pas la caméra.
- **Autres éléments** du bloc : boutons haut-gauche (téléport rapide, bordures de claims, étiquettes), haut-droite (ouvrir la carte, +, −), horloge en haut-centre, flèche de vent en bas-gauche, indicateur jour/nuit en bas-droite. Masqué (remplacé par une boussole) en **intérieur** (`Dimensions.ShouldHideMap`) et quand la grande carte est ouverte.

## 5. Grande carte

- **Ouverture** : touche **M** (`Map`), ou bouton « Open Map » de la mini-carte. Échap ou le bouton de fermeture (haut-droite) la referme. En carte : clic gauche = **se déplacer** (`ActionType.Move`), pas d'attaque ni de ciblage ; molette = zoom ; **WASD = déplacer la vue** ; F2 = grille d'empire ; Ctrl+T = téléport (outils du développeur, `#if !BITCRAFT_PRODUCTION`).
- **Échelle** : **pas de barre d'échelle ni d'échelle chiffrée dans le code**. Le zoom est continu (valeur 0 à 1 avec inertie, `MapCameraState`). Les niveaux `MapZoom` (Z0…Z10, `VeryFar` à `VeryClose`) servent seulement à afficher ou non les marqueurs.
- **Barre du bas** (`MapKeys.cs`, bas-centre, marge basse 32 réf.) : une ligne `H6` **`{nom de région} (R{indice}) | ({N}, {E})`**, où `(N, E)` = coordonnées **de la grande tuile sous le curseur** (`Vector2Int` : texte Unity `(12, 345)`, **ordre N puis E**, déjà à l'échelle ×1 de grande tuile, donc équivalent aux N/E de la mini-carte). Valeurs `Region 0 (R0) | (0, 0)` quand la souris n'est pas sur la carte. Ce ne sont **pas** deux nombres d'échelle : le bot qui lit « deux nombres entre parenthèses » lit en fait la **position du curseur**. À vérifier : le format exact en capture.
- Suite de la même barre : trois rappels de touches (« **Set destination** » avec l'icône du clic gauche, « Zoom » avec la molette, « Pan » avec WASD) et « Toggle Empire Grid » (F2). **« Set destination » est un simple rappel, pas un menu.** Un clic gauche sur la carte lance le déplacement ; le marqueur de destination (`DestinationTracker`) s'affiche.
- **Menu contextuel du monde** : `WorldContextMenu` (clic droit en jeu, entrées fournies par les capacités du jeu : `ContextualEntry`) ; en carte, un clic sur un marqueur ouvre son menu (`Tracker/Menu.cs`) : coordonnées `{Z}N {X}E` + bouton « lien », titre, boutons **« Track » / « Stop Tracking »**, actions spécifiques. Aucune entrée « Set destination » dans ces menus.
- **Panneau « Map Options »** (haut-droite, y = 725 réf.) : interrupteurs de marqueurs (bâtiments/donjons, claims, déployables, territoire d'empire, placeables, voyageurs, tours de guet, vent), réglages auto-enregistrés.

## 6. Textes d'erreur et notifications utiles

**Mécanisme.** Un reducer qui échoue renvoie un texte ; le client l'affiche dans un **bandeau** (`UIState.ShowBannerNotification(texte, gravité)`, `GeneralTransactionHandler`). Gravités : `Info`, `ActionDenied`, `ReducerError` (même aspect, sons différents). Les guillemets autour sont retirés. **Un texte qui commence par `~` n'est pas affiché** (erreur silencieuse). Le bandeau reste **3 s** (`Holder`), centré, fond `UI/notification-small-banner-background`, texte `text-paper`, le nouveau en haut de la pile. Une erreur annule aussi l'action locale en cours.

Textes **serveur** (reducers, `BitCraftServer/packages/game/src/game/…`, anglais exact, avec ou sans point final) :

| Situation | Texte | Source |
|---|---|---|
| Endurance insuffisante | `Not enough stamina!` (récolte, terraformage, objets interactifs) ; `Not enough stamina.` (combat, craft, construction, conversion) ; `Not enough stamina` (escalade) ; `Not enough stamina to trigger this ability` | `extract.rs`, `attack.rs`, `craft.rs`, `player_climb.rs`… |
| Outil manquant (récolte) | `You must have a {outil} on your toolbelt` / `You must have a {outil} tier N or higher on your toolbelt` ; `You need a higher skill to use your {outil}` | `static_data/tool.rs` |
| Niveau insuffisant | `Your skill level is too low`, `You don't meet the level requirements to place this`, `You don't have the required level of climb proficiency` | `placeable_*.rs`, `player_climb.rs` |
| Cible trop loin | `Too far` (46 emplacements) ; `You are too far.` ; `You are too far away.` ; `Too far away` ; `Too far from target inventory` | `extract.rs:338`… |
| Ingrédients manquants | `Requires {n} {objet}` (récolte/interaction) ; `You don't have the required items.` | `extract.rs` |
| Inventaire plein | `Not enough room in your inventory`, `Not enough room in inventory`, `Not enough room in storage`, `No room in inventory to pick-up an item`, `Not enough room in your inventory and nearby deployables` ; **silencieux** : `~Target inventory is full` | divers |
| Récolte | `Deposit already depleted.`, `You've already gathered all you can from this`, `You must have helped find this resource to be able to gather from it`, `Action disallowed while swimming`, `You don't have the knowledge required to perform this action` | `extract.rs` |
| Droits | `You don't have the permission(s) to …` (nombreuses variantes), `You don't have permission to forage on this claim.` | divers |
| Chat | `Can't send empty chat message`, `Failed to send chat messages`, `You can only send {n} messages per {s} seconds in Region chat`, `You need to set your username to post in Region chat.`, `Region chat is unlocked after {h} hours for new accounts.`, `Your chat privileges have been suspended` | `chat_post_message.rs` |
| Position désynchronisée | `Invalid timestamp` (côté client : resynchro de l'heure) | `TransactionHandler.cs` |

Textes **client** (bandeaux locaux, `UIState.ShowBannerNotification`, dans `GameSystems/` et `UI/`) : `Too far` (capacité hors portée) ; `Not enough stamina` (capacité custom) ; `Not enough health` ; `You don't have the required tool to do that` ; `You don't carry this item` ; `Can't move` ; `Can't reach that location` ; `You cannot perform this action while swimming` ; `You can't do that` (générique, très fréquent) ; `No target` ; `Requires a {type} weapon equipped to engage this creature` ; `Requires a Tier {n} weapon to attack` ; `Action bar is locked` ; `No empty action slots` ; `Unknown command` ; `Player not found` ; `{nom} is not online` ; `Chat messages can't contain '\'` ; `Your position is out of sync. The server could be under heavy load or you might be disconnected` ; `Some items couldn't fit in your inventory and were dropped on the ground` (Info) ; `Did not find anything` (prospection) ; `You uncovered new land! ({n}% explored)` ; `{joueur} signed out.` ; `Claim Border Visual: ON/OFF`.

**Fenêtres plein écran (« takeover »)**, classe `TakeoverAlert` : voile `bg-wine--80` (`#1D1B22` à 80 %) sur tout l'écran, panneau central avec titre (H5), ligne décorative, message, boutons (`SmallButton`).
| Titre | Message | Boutons | Déclencheur |
|---|---|---|---|
| **Knocked Out** | `You were knocked out.` | **Go Home** (renaît à la maison) / **Get Up** (se relève sur place) | mort, après le délai de réapparition (`Player.WaitForRespawn`) |
| **Logged in elsewhere** | `Your account signed in from another location, so this session was closed.` | **Logout** seul | erreur serveur contenant `Stale connection` (le client se déconnecte tout de suite) |
| Failed to connect | `Failed to establish connection to the game server. The server may be down for maintenance. Please try again later.` | Ok | erreur de connexion |
| App Update | `A new version of BitCraft is available. Update your app to continue playing!` | Quit | version trop ancienne |
| Housing Transfer, Leave {claim}… | selon le cas | Ok / Leave | divers |

**Pastilles** (côté gauche) : `LootNotifications` (objet ramassé : icône, nom, quantité totale, `+delta`) ; `QueuedNotifications` (nouvelles recettes, mises à jour d'ordres de marché) ; `HeroNotifications` ; `XPNotifications` (barre d'XP, à droite de la mini-carte hors carte) ; `TradeRequests`. Positions : loot `top: 1010` réf. À vérifier : côté exact et couleurs.

## 7. Barre d'action

- **Structure** (`ActionBar.cs`) : `DrawersCount = 4` tiroirs, `SlotsCount = 12` emplacements. Étiquettes de touches affichées **sous** la barre : `1 2 3 4 5 6 7 8 9 0 - =`. À gauche : cadenas (`LockButton`, 69×128 réf.), à droite : deux flèches de page (haut/bas, 69×64 réf.). Raccourcis par défaut (`BitCraft.inputactions`) : **1-9, 0, -, =** = les 12 emplacements du tiroir courant ; **Ctrl+1 à Ctrl+4** (actions `Action Bar Drawer 1-4`) = aller au tiroir 1-4 ; **PageUp / PageDown** (`Action Bar Up/Down`) = tiroir précédent / suivant.
- **Données** : table `ActionBarState` (index de tiroir, index d'emplacement local, capacité) + `AbilityState` (par capacité : **recharge**). Le bouton se grise si `cooldown > 0` ou si la capacité n'est pas utilisable (`ability.Evaluate`). Types : capacité de combat, auto-attaque, manger, équiper, ajout à la ceinture, déployable, emote, prospection, personnalisée.
- **Visibilité** : action « Toggle Action Bar » (pas de touche par défaut) ; visible en combat (`ThreatState`) même si masquée ; la barre n'existe qu'après l'étape de tutoriel « ActionBar ». Réglages : « Lock action bar », index du tiroir mémorisé (`ActionBarIndex`).

## 8. Chat

- **Canaux** (`ChatChannel`, serveur) : `Local`, `Region` (affiché « General »/« Region »), `LookingForGroup`, `Trade`, plus `System` ; `Global`, `Claim`, `Empire*` « non utilisés ». Menu déroulant : Local `/s`, Region `/y`, Looking For Group `/lfg`, Trade `/t`, canaux privés `/c1`… et chuchotement `/w {nom}`.
- **Commandes** (`ChatTab.OnTextChange`) : `/l /local /s /say` → Local ; `/1 /y /region /general` → Region ; `/3 /lfg` → LFG ; `/2 /t /trade` → Trade ; `/r /reply` → réponse ; `/w /dm /whisper {nom} texte` → chuchotement. Commandes à part (`ChatCommands.cs`) : `/mute {nom}`, `/unmute {nom}`, `/time` (affiche `Time (Day): 120s/…`), puis **les emotes** (`/commande` définie dans `EmoteDesc.CommandLine`). Sinon : « Unknown command ».
- **Touches** : **Entrée** ouvre le chat ; **Maj+Entrée** chat agrandi ; Échap annule la saisie.
- **Limites** : serveur : **250 octets maximum** par message (`is_user_text_input_valid(…, 250)`, erreur `Failed to send chat messages`) ; client : pas de longueur maximale trouvée sur le champ de chat (À vérifier) ; interdit `\` ; message vide refusé. **Anti-spam** : seulement sur **Region** pour les joueurs **sans titre** : **3 messages par 15 s** par défaut (`RegionModerationConfigState`, modifiable côté serveur), nom de joueur personnalisé obligatoire (pas `player…`), délai de jeu minimal pour les nouveaux comptes (défaut 0 h). Local, LFG et Trade : aucune limite de débit trouvée. Autres limites : 5 canaux privés par joueur (`MAX_CHAT_CHANNELS_PER_PLAYER`).
- **Affichage** : onglets par défaut `General` (Local), `Trade` (LFG), `System` ; tailles de texte 24 à 40 px réf. (28 = défaut) ; fond du chat opaque à 90 % ou 30 % hors focus ; bulle au-dessus de la tête 3 s (« Show In-World Bubble »). Couleurs de canal (`global-variables.uss`) : Local `#15567E` / HUD `#FFFFFF`, Region `#1978B2` / `#80CFFF`, LFG `#C77400` / `#FFC980`, Trade `#C2478B` / `#EBADD0`, Whisper `#905EC9` / `#C999FF`, System `#B59700` / `#FFE566`.

## 9. Marché

- **Fenêtre** : `MarketplaceModal` (taille XXXL = 2248 px réf. de large, soit **1124 px à 1080p** ; contenu 1808 réf. de haut), ouverte en interagissant avec un bâtiment `TownMarket`. Onglets (`TabsHeader`) : **Buy**, **Sell**, **Orders**. Aussi la touche **J** (Market Search) et la fenêtre `TradeFinderModal` (recherche d'ordres dans tout le monde).
- **Buy** : filtre de catégories à gauche (680 réf.), liste d'objets à droite ; l'inspection montre les ordres de vente. **Sell** : objets de l'inventaire à vendre. **Orders** : ordres ouverts (modifier, annuler) et fermés (`Collect`, texte `{n} claimable`, `{n} left`).
- **Ligne de liste** (`ListingContent`, hauteur 76 réf. = 38 px) : à droite → gauche : bouton, **quantité** (300 réf.), **prix unitaire** (320 réf., `HexcoinLabel`), puis icône, pastille de tier, nom (couleur de rareté). **Les prix affichés sont à l'unité** (`unitPrice`) ; `OrderItem` additionne les quantités d'un même prix. Un prix `-` = pas d'ordre.
- **Données** : tables serveur **`sell_order_state`** et **`buy_order_state`** (même structure `AuctionListingState` : `entity_id, owner_entity_id, claim_entity_id, item_id, item_type, price_threshold, quantity, timestamp, stored_coins`) ; `ClosedListingState` ; reducers `OrderPostBuyOrder`, `OrderPostSellOrder`, `OrderEdit*`, `OrderCancel`, `OrderCollect`. `price_threshold` = **prix unitaire en hexcoins** (À vérifier : le nom suggère un seuil ; le client l'affiche comme prix à l'unité). Un ordre appartient à une colonie (`claim_entity_id`) : le marché est **par colonie/marché de ville**, pas global.
- **Limites** : prix maximum `int.MaxValue − 1` ; certains objets ne peuvent pas être listés (`CannotListOnMarketplace`) ; l'hexcoin (id 1) n'est pas listable.

## 10. Détecter qu'une fenêtre est ouverte

- **Fenêtre classique** (`Modal`) : rectangle arrondi `Square` teinté `paper` (**`#E9DFC4`** thème clair, **`#2E2B3B`** thème sombre), opacité = « Windows Opacity » (défaut 1, jusqu'à 0,01), **en-tête** avec titre (H5/H6), bouton de fermeture, liseré décoratif ; texte `azure #15567E` (clair) ou `paper` (sombre). **Largeur fixe par taille** (px réf. → px à 1080p) : XS 628 → 314 ; SM 736 → 368 ; MD 952 → 476 ; LG 1168 → 584 ; XL 1384 → 692 ; XXL 1816 → 908 ; XXXL 2248 → 1124 ; XXXXL 2680 → 1340. Inventaire = XS ; marché = XXXL.
- **Position non fixe** : les fenêtres se **déplacent** et la position est mémorisée dans `PlayerPrefs` (clé `positioningKey`, décalage par défaut `defaultOffset`). On ne peut donc pas compter sur un emplacement ; on peut compter sur le **titre** (OCR de l'en-tête : « Inventory », « Marketplace »…) et sur la **largeur**.
- **Plusieurs fenêtres** à la fois (sac + banque + marché…). Une fenêtre au focus a un liseré jaune (`tint-yellow--8`) pour l'inventaire. Les fenêtres « Interior » (bâtiments) se **ferment toutes seules** si le joueur s'éloigne (`LocationState`/`MobileEntityState` supprimés).
- **Modales fortes** : `TakeoverAlert` (mort, déconnexion, erreur) = **voile sombre plein écran** `#1D1B22` à 80 % + panneau central ; tout le reste est bloqué (`pointer-detection`). Écran de **chargement** / **titre** : `TitleScreen`. Mode **capture** (`ScreenshotMode`) : interface cachée. `UIState.OnModeChanged` masque la vue de jeu.
- **Échap** (`HotkeysActions.ProcessExit`), dans l'ordre : annuler un voyage de région ; fermer le menu du monde ; grande carte ; fenêtres plein écran ; `ArbitraryEmpireModal` ; **toutes les fenêtres** (ou l'intérieur en premier) ; capacité en préparation ; pavage ; **annuler l'action en cours** (`PlayerCancel`) ; **enfin seulement enlever la cible**. **S'il n'y a rien de tout cela, Échap ouvre le menu Options.** Conséquence pour le bot : un Échap « de sécurité » peut ouvrir Options ou annuler une récolte.
- **Touches par défaut** (`BitCraft.inputactions`, schéma Hotkeys) : C Compendium · I Inventaire · B Build · H Personnage · V Vault · Entrée Chat (Maj+Entrée agrandi) · **M Carte** · **X cacher les arbres proches** · L Claim · Y Succès · P Empire · U infobulles du monde (bascule) · **Alt** infobulles (maintenu) / inspecter · N Capacités · J Recherche marché · K Hexite · T Tâches voyageurs · O Social · G Quêtes · Maj+E manger · Maj+V déployer/ranger · Maj+B embarquer · **Tab** cible suivante · F9 menace · **Z** recentrer la caméra · **F** escalade rapide · **\** marche RP · verr. num auto-course · clic gauche « Move To Cursor » · clic droit cible+déplacer+interagir · Maj+clic droit cible+menu. Deux schémas existent (`WASD` et `BasicControls`) : Q = tourner à gauche dans l'un, cibler dans l'autre. À vérifier : lequel est actif (réglage « control scheme » de l'intégration).

## Pour le bot

**Confirme**
- Position N/E du HUD : `N {z/3}, E {x/3}`, entiers ; le bot peut la recalculer depuis `mobile_entity_state` (offset ×1000, puis tuile hexagonale, puis /3).
- Le cône sur la mini-carte est faible par nature : sprite **blanc à 33 % d'opacité au plus**, dégradé, sans teinte. En forêt sombre il perd en contraste. Le bot a raison de le trouver fragile.
- Marché : prix **à l'unité**, par ordre ; le bot peut lire les deux tables sans passer par l'écran.
- Barres : vie verte, endurance jaune, satiété rouge ≤ 20 %.

**Contredit**
- « Barre en bas de la grande carte = échelle » : non, c'est `Région (Rn) | (N, E)` de la tuile **sous la souris**. Pas d'échelle dans le code.
- « Menu *Set destination* au clic » : c'est un **rappel de touche** (clic gauche) dans la barre du bas, pas un menu. Un clic gauche sur la carte déplace directement.
- Barre d'action « 1-9 » : elle a **12 emplacements** (1-9, 0, -, =) et **4 tiroirs**.

**Explique**
- Panneau cible crème / sombre : thème utilisateur (`UITheme` Light / Dark). Les deux palettes sont connues (crème `#E9DFC4` + texte `#15567E` ; sombre `#2E2B3B` + texte `#E9DFC4`). Le bot peut accepter les deux.
- Mini-carte : le **haut de l'écran est toujours « devant la caméra »** (la carte tourne). Pour la direction de la caméra le bot peut **lire la rotation de la rose / du cadre** (sprite de la rose, lettre N) plutôt que le cône : plus large, plus contrasté. Autre piste sans pixel : **la rotation de caméra n'est pas dans une table serveur** (état client). À vérifier avec l'agent 2 (entrées et caméra) : `CameraController.WorldCameraAngle`.
- Échap : cascade ci-dessus. Pour fermer **proprement** une fenêtre sans risque, utiliser la touche de la fenêtre (ex. I) ou Échap seulement si une fenêtre est ouverte.
- « Logged in elsewhere » : le jeu lui-même affiche cette fenêtre quand un autre client prend la connexion (`Stale connection`). Cohérent avec la règle du bot (se connecter **avant** le jeu). Ce n'est pas une éjection brutale : le client se déconnecte et propose « Logout ».

**Propositions** (à valider par Julien)
1. Détecter les fenêtres par **OCR du titre** + largeur connue (tableau question 10), pas par position.
2. Détecter le **voile du takeover** (`#1D1B22` à 80 % sur tout l'écran) = un test plus fiable que le texte pour « mort / déconnexion ».
3. Lire les **bandeaux d'erreur** : zone haut-centre, y ≈ 225 px à 1080p, 722×163 px, 3 s ; textes de la question 6 (anglais exact). Les erreurs commençant par `~` n'apparaissent jamais : le bot ne doit pas les attendre.
4. Remplacer, quand c'est possible, la lecture d'écran par la lecture serveur : santé, endurance, satiété, recharges, marché, position (déjà couvert par `HealthState`, `StaminaState`, `SatiationState`, `AbilityState`, `*_order_state`, `mobile_entity_state`).
5. Gérer le chat avec prudence : 3 messages / 15 s sur Region sans titre ; 250 octets ; pas de `\`.
6. Sur la mini-carte, calibrer le rayon du disque (~118,75 px à 1080p) et la position du centre (~(1753, 167)) par capture avant de s'y fier. Le rayon de vue (250 à 1500 unités) change l'échelle : fixer le zoom (défaut 500).


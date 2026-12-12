# Résumé technique autonome : le jeu BitCraft d'après son code open source (06/12)

Document à donner tel quel à un autre agent ou à un autre bot. Il se lit sans le reste de la mémoire. Source : dépôt `github.com/clockworklabs/BitCraftPublic`, commit `2b54b02` du 04/12/2026 (client Unity, serveur SpacetimeDB en Rust, services). Détail et fichiers cités : les autres fichiers de ce dossier (index dans `README.md`). « À vérifier » = lu dans le code, pas encore observé en jeu.

Règles du dépôt : le code est sous Apache 2.0 ; les assets (modèles, données, textes) sont sous BitCraft Community License, ne pas les redistribuer. Le README interdit d'utiliser un client modifié, un mod ou un logiciel tiers avec le jeu ou les serveurs officiels, et de divulguer une faille (à signaler à Clockwork Labs, `SECURITY.md`).

## 1. Architecture générale

- **Serveur** : modules SpacetimeDB en Rust. Un module **global** (`idc-global`) et un module par **région** (`idc-N`, ex. `idc-18`), même schéma de tables (le global réutilise le code du module de région par liens symboliques). Hôte vu en 1.0 : `bitcraft-release.spacetimedb.com` (donné par la table `region_connection_info`).
- **Client** : Unity, une seule scène de jeu (`Main.unity`), `GameInitializer` pilote le démarrage. SDK SpacetimeDB C# 2.13.0.
- **Code généré** : région 544 tables, 780 reducers ; global 468 tables, 423 reducers (listes complètes : `code-genere*.md`). 239 tables `*_desc` = données statiques.
- **Services** : `ApiServer` (authentification), `RelayServer` (messages entre modules), `WorldMapClient` (images de la carte du monde), `MobMonitorClient` (IA des ennemis, rôle admin), `BotClient` (robots de test internes).
- **Données statiques** : toutes les valeurs sont dans le dépôt (`Assets/_Project/StaticData/ScriptableObjects/<Table>/`, ≈ 50 300 `.asset` YAML Unity, liens par `guid` à résoudre avec les `.meta`). L'éditeur les pousse au serveur (`stage_*`, `import_*`), le serveur les publie dans les tables `*_desc`. Le client en jeu les reçoit par abonnement, pas depuis les fichiers.

## 2. Connexion et authentification

1. Le joueur choisit seulement le monde (URL de l'ApiServer). Authentification : code reçu par e-mail (ou billet Steam), puis l'ApiServer appelle le reducer `authenticate`.
2. Le « jeton » est un jeton d'identité SpacetimeDB (JWT) créé une seule fois et renvoyé tel quel ; le client le garde dans PlayerPrefs (registre `HKCU\Software\ClockworkLabs\BitCraft`). **Ne jamais énumérer cette clé** : le nom d'une valeur contient l'e-mail du joueur, la valeur contient le jeton.
3. Validité exigée à l'ouverture d'une connexion : authentification de moins de **1 h** pour le global, **24 h** pour une région.
4. Le client ouvre **deux connexions** avec le même jeton : global, puis région (donnée par `user_region_state` → `region_connection_info`). Reconnexion automatique 1 à 5 s.
5. **La connexion la plus récente gagne** (`active_connection_state`) : une connexion plus ancienne reçoit « Stale connection » à son prochain appel de reducer, et le client affiche « Logged in elsewhere » puis se déconnecte. Si la connexion **active** se ferme, le personnage est déconnecté du monde (`sign_out`). Conséquence pour un lecteur externe : se connecter **avant** le jeu, jamais après.
6. **Déconnexion automatique** : `auto_logout_agent`, vérification toutes les 30 s, coupure après **30 min** sans action de jeu (le commentaire « 5 min » du code est faux). Toute action de jeu (récolte, cible, déplacement…) remet le compteur à zéro ; la lecture seule non.

## 3. Abonnements (ce que le client lit)

- Une requête SQL **par table et par chunk**, filtrée sur `chunk_index` (colonne indexée), avec jointure sur `location_state` (`SubscriptionQueries.GetRegionSubscriptionForChunk`). 59 requêtes par chunk.
- Fenêtre : **3 × 3 chunks** pour les entités, **5 × 5** pour le terrain, anneau de 2 pour `distant_visible_entity`. En intérieur : un seul chunk. Au changement de chunk : ajout des nouveaux, puis retrait des anciens.
- Autres : ≈ 95 tables `*_desc` en entier, ≈ 25 tables de région en entier, ≈ 22 globales, ≈ 110 requêtes « du joueur ».
- L'hébergeur déduplique les requêtes **identiques**, pas les plages de coordonnées : copier les chaînes du jeu est le plus sûr. Une limite d'environ 20 millions de lignes estimées par abonnement a été observée ; elle n'est pas dans le dépôt (hébergeur).
- Visibilité : 323 tables publiques et 105 privées côté région ; seulement 3 filtres par joueur (messages privés, chats du global) et 5 vues filtrées. Aucune règle « loin du joueur » côté serveur.
- Entités affichées dans un rayon de 30 grandes cases (réglable 16 à 36, `VisibleEntityManager`).

## 4. Coordonnées

- Petite case (offset hexagonal) = `location_state.x/z` (entiers). `mobile_entity_state.location_x/z` = petite case × 1000 (flottant), plus `destination_x/z`, `is_walking`, `timestamp`.
- Grande case (terrain) = 3 petites cases. **Chunk = 32 × 32 grandes cases = 96 × 96 petites**. `chunk_index = (dimension − 1) × 1 000 000 + chunkZ × 1000 + chunkX + 1`. Dimension 1 = monde, autres = intérieurs.
- Monde : 25 régions (5 × 5) de 80 × 80 chunks.
- Unity : `X = 5,7735 × (x / 1000)`, `Z = 5,0 × (z / 1000)` (plus une origine flottante).
- HUD : `N = Oz / 3`, `E = Ox / 3` (division entière) après arrondi à la case hexagonale : `ax = x/1000 − z/2000`, arrondi cubique, `Oz = iz`, `Ox = ix + iz/2` (`MinimapArea.cs`). Écart ±1 avec une division directe.

## 5. Entrées (touches par défaut, positions physiques US)

- Source : `StaticAssets/InputActions/BitCraft.inputactions` (Unity Input System). Remappages : registre, valeur `EarlyAccess:BindingOverrides_<GUID de l'action>` (JSON).
- 3 modes de contrôle : clic gauche pour bouger (défaut), clic gauche pour interagir, WASD.
- Mode par défaut : le personnage ne marche pas au clavier ; A/D/W/S (US) et les flèches tournent et inclinent la caméra. En mode WASD, ZQSD déplace (relatif à la caméra) et seules les flèches tournent la vue.
- Touches utiles : M (US) = carte ; Z (US) = recentrer la caméra ; Maj + E = manger le premier aliment ; Tab = cible suivante (20 cases au plus) ; V = coffre ; Maj + V = sortir ou ranger le déployable par défaut ; B = construction ; Maj + B = monter ou descendre du véhicule ; Entrée = chat ; X = cacher les arbres ; Échap en cascade (sans rien d'ouvert : Options).
- **Interact n'a aucune touche par défaut.** Il se déclenche **au relâchement**, à la position de la souris, ignore le curseur sur l'interface, marche jusqu'à la cible puis agit.
- Les raccourcis exigent le nombre **exact** de modificateurs : une touche Maj, Ctrl ou Alt restée enfoncée bloque tout.
- Barre d'action : **12 cases** (1-9, 0, -, =) et 4 tiroirs (Ctrl + 1 à 4, Page haut / bas).
- Aucune détection de macro ou d'entrée injectée dans le client ; signalement par les joueurs (« Macroing/Use of Bots ») et, côté studio, seuils de temps en ligne pour repérer les robots (corrigé le 12/12, `client-profond/11-regles-du-serveur.md`).

## 6. Caméra et mini-carte

- Caméra maison (`CameraController`, `WorldCameraState`), pas Cinemachine. Distance 6 à 100, zoom initial 0,5 ; inclinaison 0 à 89°, initiale 32° ; FOV 60 ; suivi lissé ; collision avec le décor.
- **Recentrage** (Z US) : zoom 0,5, inclinaison 32°, caméra derrière le personnage (orientation + 180°), en **0,3 s** linéaire ; caméra verrouillée pendant ce temps (à vérifier en jeu). Le clic de molette n'est pas un recentrage.
- Zoom à la molette avec inertie (pas de crans). Après un glisser de caméra, le curseur revient à sa position de départ.
- Mini-carte : disque de terrain, rayon de vue 250 à 1500 unités (défaut 500). Sans verrou, elle tourne avec la caméra (haut = devant la caméra). Avec « Lock minimap » (nord en haut), un **cône** montre la direction de la **caméra** : sprite blanc fixe, ≤ 33 % d'opacité, ≈ 90° d'ouverture. Il n'est mis à jour qu'après une rotation manuelle (`OnRotated`), **jamais après le recentrage**.
- Interface à l'échelle d'une référence 3840 × 2160 (× 0,5 en 1080p). Mini-carte en 1080p : centre ≈ (1753, 167), rayon ≈ 119 px (à vérifier sur capture).

## 7. Survol, contour, curseur

- Survol : `Physics.RaycastAll` sur 4 couches de colliders ; **le plus proche de la caméra gagne**, sans priorité par type ; repli sur la case du sol. Recalcul toutes les 0,1 s ou au mouvement de souris. Les arbres n'ont qu'un collider de **tronc** (capsule) : le feuillage renvoie à la case derrière.
- Contour (`OutlineManager`) : vert (0,164,23) = utilisable ; rouge (147,16,16) = refusé (outil ou niveau manquant) ; orange (197,139,22) = sans colonie ou place passager ; bleu (84,109,125) = PNJ. Alpha 0,835, largeur 2 px. Le moteur de rendu (Linework) n'est pas dans le dépôt : rendu final à vérifier.
- Survoler une ressource met **aussi** en contour vert tous les déployables du joueur à ≤ 15 cases (`depositToDeployablesRange`).
- Choix de l'action : première capacité de priorité ≥ 0 ; utiliser un bâtiment 2000 ; extraire, attaquer, parler, ouvrir, grimper, **monter** 1000 ; ouvrir un stockage 900. Sur le chariot du joueur, Interact = **Monter**.
- 15 curseurs dessinés par le jeu (main, hache, pioche, parole, épée, escalade…) ; le curseur d'outil suit la recette même sans l'outil.

## 8. Récolte

- Séquence : `target_update` (cible), puis pour **chaque coup** `extract_start` puis `extract`. Le client enchaîne seul tant que la ressource a des PV et que sa validation passe.
- Serveur : portée = `range` + 1 case ; un coup doit avoir duré au moins **95 %** de son temps (80-95 % : faute comptée ; < 80 % : refus) ; compteur de fautes dans une table privée. Pas de limite d'appels en soi.
- Endurance : valeur absolue, déduite à chaque coup réel (même si le niveau est trop bas, alors 0 dégât). Endurance insuffisante : « Not enough stamina! », la chaîne s'arrête, **aucune reprise automatique**.
- Inventaire plein : la récolte réussit, le surplus tombe au sol.
- Outil : dans la ceinture, `level ≥ exigence` ; **plus** le niveau de métier : Foresterie 20 (T2), 30 (T3), 40 (T4), 50 (T5). Nouveau le 04/12 : `ExtractionRecipeDesc.required_buffs` (bonus exigé).
- Vitesse : `1 / (GatheringSpeed + vitesse du métier − 1)` (`extract.rs`).
- Signaux serveur : `player_action_state` (type Extract, cible, résultat), `progressive_action_state`, `target_state`, `extract_outcome_state`, `resource_health_state`, `player_notification_event` (raisons de refus).

## 9. Arbres (données)

| Arbre | Id | PV | Repousse | Outil / métier | Coup |
|---|---|---|---|---|---|
| Young Oak / Young Beech (T1) | 14 / 12 | 3 000 | 600 s, même chunk | hache T1, Foresterie 1 | 1,6 s, 0,75 endurance, portée 1 |
| Mature Oak / Mature Beech (T1) | 21 / 19 | 12 000 | 600 s, même chunk | idem | idem |
| Birch (T2), Spruce (T3), Pine (T4), Cypress (T5) | — | voir `donnees-statiques-suite.md` | Birch, Spruce, Cypress : 0, au hasard dans la région ; Pine : 30 min (jeune), 3 h (mûr) | Foresterie 20 / 30 / 40 / 50 | ≈ 0,89 endurance en T2 |

- Jeune et mûr sont deux ressources distinctes : **pas de croissance** dans la nature (`ResourceGrowth` = plantations seulement).
- Repousse : si `scheduled_respawn_time > 0`, après ce délai, 20 essais sur des cases au hasard du chunk, puis l'ancienne place ; sinon rien dans le chunk (corrigé le 12/12, [fiche 10](../client-profond/10-monde.md), 2.5). Régénération globale toutes les 60 s, seulement sous 95 % de la cible.
- Fougère : autre ressource (machette T2, Foraging 20, verbe « Gather »), ≈ 8 fois plus petite qu'un arbre ; sans machette, contour rouge.
- Rendu : `Resource.modelAssetName` → modèle `available` / `depleted` (souvent vide : l'arbre disparaît) ; même modèle dans tous les biomes ; au loin, image plate (impostor).

## 10. Capacités

- Hewing Strikes : Foresterie 6, 0 endurance, recharge 60 s, +10 % ForestrySpeed pendant 20 s.
- Heavy Swings : minage (niveau 5), 25 endurance, recharge 120 s, +8 MiningPower pendant 20 s.
- Let It Run : **pêche** (niveau 7), 10 endurance, +2 FishingPower mais −15 % de vitesse de récolte et de fabrication pendant 5 s.
- Lancement : reducer `ability_custom_activate_start` ; état : `ability_state` (recharges), `active_buff_state` (bonus).

## 11. Déplacement et véhicules

- Le client calcule le chemin (A*), l'anime en local et envoie un `player_move` par segment (origine, destination, durée, horodatage).
- Serveur : horodatage −8 s / +1 s, segment de 7 cases au plus, vitesse ≤ 0,9 × temps de trajet, pas d'arrivée sur une case occupée, même dimension ; compteur de fautes (`move_validation_strike_counter_state`). Blocage client si désynchronisation > 25 cases.
- Escalade dès un écart de sol ≥ 5 (coût d'endurance 2 à 45) ; nage dès 5 d'eau.
- Chariot (Cart) : 1 place, stockage 4, récolte permise en conduisant, vitesse 15, eau ≤ 4, ± 5 d'élévation. Wagon : stockage 12, vitesse 10, pas de récolte. Ox : 2 places, vitesse 18. État monté : `mounting_state`.
- Grande carte : clic gauche = aller ici. La barre du bas affiche `Région (Rn) | (N, E)` de la case **sous la souris** (pas d'échelle).
- Intérieurs = autres dimensions ; téléportation (`player_teleport_event`, `server_teleport_event`) ; changement de région (`player_region_transfer_event`, nouvelle connexion de région).

## 12. Interface

- UI Toolkit (`.uss`), vues mises à jour par les rappels des tables (pas de sondage).
- Thème clair : fond `#E9DFC4`, texte `#15567E` ; thème sombre : fond `#2E2B3B`, texte `#E9DFC4`.
- Erreurs : bandeau en haut au centre (y ≈ 225 px en 1080p), 3 s. Textes exacts : « Not enough stamina! », « Too far », « You must have a {outil} on your toolbelt », « Not enough room in … ». Un texte commençant par `~` n'est jamais affiché.
- Fenêtres : position libre et mémorisée, largeur fixe par taille (314 à 1340 px en 1080p) : les reconnaître par le titre. Voile plein écran `#1D1B22` à 80 % = mort (« Knocked Out », « Go Home » / « Get Up ») ou déconnexion (« Logged in elsewhere », bouton « Logout »).
- Chat : 250 octets au plus ; Région sans titre : 3 messages / 15 s ; commandes /s /y /lfg /t /w /r.
- Marché : prix **à l'unité** (`buy_order_state`, `sell_order_state`).

## 13. Monde, carte, lumière

- Jour 5 700 s + nuit 1 200 s = cycle de 6 900 s ; heure = (heure du serveur en s) mod 6 900 ; sous terre : toujours midi.
- Forêts sombres : Pine Woods (lumière 0,3, brouillard 0,6), Volcanic Crag (0,2), Tundra (0,4), Jungle et Tropical Canopy.
- Couleurs officielles de la carte (19 biomes) : Dev `#9C8D54`, CalmForest `#3D462F`, PineWoods `#343A28`, SnowyPeaks `#8B8B89`, BreezyPlains `#5D5D42`, AutumnForest `#413A2B`, Tundra `#4D3D41`, Desert `#6F654B`, Swamp `#354540`, Canyon `#383645`, Ocean `#2F374D`, SafeMeadows `#626A4F`, Cave `#9C8D54`, Jungle `#37482F`, Sapwoods `#423B4A`, DesertedBeach `#937834`, TropicalCanopy `#2D4C1B`, VolcanicCrag `#402323`, UnchartedOcean `#47457B`. Eau (lac, rivière, océan, marais) `#2F374D` ; contour des terres `#1B2424`.
- Images de la carte du jeu : `TerrainMap_v1.gwm`, `ResourceMap_v1.gwm`, `EmpireMap_v1.gwm`, sur un CDN du jeu, régénérées toutes les heures ; la mini-carte en est une vue.
- Traductions : 9 langues en CSV (dont `fr.csv`, 25 466 lignes), clé = texte anglais.

## 14. Tables utiles pour un lecteur en lecture seule

Joueur : `mobile_entity_state`, `player_state`, `signed_in_player_state`, `health_state`, `stamina_state`, `satiation_state`, `experience_state`, `equipment_state`, `inventory_state`, `ability_state`, `action_bar_state`, `active_buff_state`, `player_action_state`, `progressive_action_state`, `target_state`, `mounting_state`. Monde : `location_state`, `resource_state`, `resource_health_state`, `terrain_chunk_state`, `exploration_chunks_state_v2`, `deployable_state_v2`, `enemy_state`, `distant_visible_entity`, `claim_state`. Événements : `player_notification_event`, `player_signed_out_event`, `player_death_event`, `server_teleport_event`, `player_region_transfer_event`, `extract_event`, `resource_depleted_event`. Marché : `buy_order_state`, `sell_order_state`. Données : toutes les `*_desc` (dont `resource_desc`, `extraction_recipe_desc`, `tool_desc`, `parameters_desc`).

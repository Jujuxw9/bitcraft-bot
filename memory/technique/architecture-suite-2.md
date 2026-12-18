# Architecture — suite 2 (sections 48 et suivantes, v0.4.46 et après)

Avant : [architecture-suite.md](architecture-suite.md) (sections 18 à 47). **Nouvelles versions ici.**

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

## 61. v0.4.59 : P8 branché, P15, réponses de Julien (D-115)

- `ServerReader` : `ServerDesc` (ressources, outils) pris au premier abonnement accepté (`TakeServerDesc`), requêtes `GameDataCheck.Queries()` ajoutées à `FollowQueries` tant qu'elles ne sont pas reçues ; `_descRefused` retiré en premier dans `OnSubscriptionRefused`.
- `App/MainWindow.ServerDesc.cs` : `RunServerDesc` compare une fois par connexion avec `GameDataStore` (journal « Données du jeu »). Les décisions gardent les données communautaires.
- `Queries.Resources` : par morceau entier, texte du jeu (`location_state`, `resource_state`, `resource_health_state` sur `location_state.chunk_index`). `AreaFilters` sert encore aux sacs au sol.
- `MainWindow.Events.BotWorking` : téléportation sans alerte quand le bot ne fait rien. `MainWindow.FirstHit` : « Pas l'arbre prévu ».
- Tests : `V0459Tests`.

## 62. v0.5.0 : socle sûr et points sur les arbres (D-116)

**Lecture du serveur**
- `ServerReader.MaybeFollowPlayer` : une vérification par seconde (`FollowCheckInterval`), sur la position seule (`SnapshotBuilder.Whereabouts`), un abonnement à la fois. Avant : un instantané complet à chaque message.
- `Queries.Resources` : `location_state` jointe à `resource_state` (positions des ressources seulement).
- `Server/World/ServerClock.cs` et `ServerStamps.cs` : écart PC − serveur (plus petite différence vue) et retard de lecture, d'après les heures écrites par le serveur (`stamina_state`, `ability_state`). `ToServer(heure du PC)` sert aux recharges, bonus, repas, tableau de bord.
- `PlayerSnapshot.Walking` = position ≠ destination ; `SlowWalk` = `is_walking`. `CurrentAction` ignore une action au résultat « Cancel ».

**Barre d'action** : `ActionBars.Changes`, `IsVehicle`, `Find` ; `MainWindow.Around.TrackActionBar` (journal de chaque changement) ; page lue par `HudMarks.ActionBarPage` ; `AbilitySituation.Page`, marge `CooldownMargin` de 1,5 s. `ActionContext.KeyRefused` refuse une case de véhicule.

**Écran**
- `Perception/Screen/HudMarks.cs` (données `HudMarksData.cs`) : repères blancs du HUD. Présent, caché en partie, assombri (voile) ou absent.
- `WindowFrames.cs` : fenêtres par leur cadre de 4 px (position, largeur officielle, inventaire actif en jaune).
- `GameScreenClassifier` : états `Carte`, `Confirmation`, `Construction`, `InterfaceCachee`, `Couvert`, `Appris` en plus. Autre taille que 1920 × 1080 : anciennes règles.
- `ScreenGate.WhyNot` : règle unique « puis-je agir ? ».
- `ScreenCatalog.cs` : empreintes 48 × 27, reconnaissance par image presque identique ou, dès 3 exemples, par parties stables. `App/MainWindow.ScreenLearn.cs` : file `ecrans/a-classer`, carte « ÉCRANS À CLASSER », fichier `ecrans/appris.json` (à côté du .exe, hors Git).

**Temps** : `Core/Safety/OnlineTime.cs` (journée à 6 h, sessions jouées sans le bot retrouvées par le total du serveur), `SafetyOptions.Limit` (2 h), `ActionContext.Blocked` (session arrêtée, retard, 8 h). Fichier `temps-en-ligne.json` à côté du .exe.

**Visée calculée (essai)** : `Server/Aim/WorldGeometry.cs` (positions, grandes cases, sol), `GameCamera.cs` (projection après W), `TreeSight.cs` (troncs, arbre caché), `HeadingTracker.cs` (cap exact). `App/MainWindow.TreePoints.cs` et `TreePointsWindow.cs` : dessin 6 s après W, image gardée avec les croix. Le premier coup n'utilise pas encore ces classes.

**Trajets** : le but n'est plus remplacé par la fin du segment ; arrêt du jeu à 3 cases ou moins = arrivée. Sprint de fuite à sa case actuelle.

**v0.5.1 (D-117)** : `ServerReader` garde le dernier pas (`SnapshotBuilder.MoveOf`, `PlayerSnapshot.LastMove`) ; `HeadingTracker` suit à part le chariot et le personnage (aux poignées) ; direction lue à l'appui sur W.

**v0.5.2 (D-119)** : `Perception/Screen/StartupScreens.cs` (règle pure `StartupPlan`, bouton crème / doré / gris), `App/MainWindow.StartupClicks.cs` ; `GateInput.Startup` ouvre l'écran de démarrage à ce seul geste ; `ClickAsync(mustBeIn)`. Chat : `Server/World/ChatMessages.cs` (lecture pour l'archive) remplace `GptChat`, `ChatGuard`, `ChatPhrases`, `ChatStyle` ; plus aucune frappe de texte.

Tests : `V0500Tests`, `V0500SightTests`, `V0501Tests`, `V0502Tests`.

**v0.5.3 (D-121)** : `HeadingTracker.HexDistance` (limite de 1,6 case du jeu) ; `HideTreePointsIfMoved`. `StartupScreens.EnterReadyAsync` (mot lu sur un bouton clair) et `ScreenOf` (accueil classé par Julien), utilisé aussi par `ScreenGate`. Réglages du jeu : `GameSettingsCatalog` et `GameKeybindCatalog` (listes blanches), `GameSettingsInventory` (lecture, comparaison), `GameSettingsNeeds` (ce que le bot attend), `App/MainWindow.GameSettings.cs` (relevé au lancement puis chaque minute, `reglages-jeu.json`). Tests : `V0503Tests`, `V0503SettingsTests`.

**v0.5.4 (D-123)** : `Perception/Screen/MinimapDrop.cs` (cap lu sur la goutte), utilisé quand `HeadingTracker.FromWalk` est vrai ; `StartupPlan` : 1 s après un changement d'écran ; `ActionController` : trajets de souris sur la vraie horloge. Tests : `V0504Tests`.

**v0.5.5 (D-124)** : `Server/Aim/TrunkAim.cs` (zones interdites, choix de l'arbre, points du tronc) ; `MainWindow.FirstHit.cs` réécrit autour de lui ; `ReadHeadingAsync` et `BuildSight` (`MainWindow.TreePoints.cs`) partagés avec les points dessinés ; `InteractCheck.Judge` compare le chariot avant et après M ; `OutlineScan.WhyNotTree`. Tests : `V0505Tests`.

## 63. v0.5.6 : ménage et socle qui ne meurt pas (D-130, D-133)

**Retiré** (4 400 lignes) : chat (archive SQLite, lecture des messages), barre de fabrication, vieux lecteurs de chiffres, caméra apprise par clics (`CameraModel`, `CameraLearner`), modes d'essai en ligne de commande. L'écoute souris / clavier du jeu est dans `App/MainWindow.GameInput.cs`. Recettes : seul ce qui sert aux voyageurs est gardé.

**Lecteur du serveur**
- `Protocol/MessageDispatch.cs` : une erreur dans le traitement d'un message est journalisée et comptée ; 5 de suite = lecteur arrêté, avec une raison.
- Chien de garde : 45 s sans message = serveur muet. `ServerClock` : un flux muet n'est jamais « à jour ».
- `ServerReader.Trouble` : seule source de vérité de la santé (vide = sain). `MainWindow.Actions.WhyBlocked` refuse toute action sinon.
- `TableCache` : remise à zéro par échange d'un état complet. `ServerReader.Degraded` : parties perdues après un refus ; la demande complète est retentée une fois après 1 min.

**Application et gestes**
- `App.xaml.cs` : filet global (interface, tâches, domaine). Erreur = journal + arrêt de sécurité + touches relâchées. Hors session : `journaux/erreurs-hors-session.log`.
- `MainWindow.Safety.cs` : lancement protégé des tâches de fond (plus d'erreur perdue). Fils « Capture » et « Ce que voit le bot » : attrapent tout, `Core/Logging/ErrorThrottle.cs` limite à une ligne par sorte d'erreur et par minute. Chaque étape du passage du serveur (500 ms) a son propre filet.
- `ActionController` : deux sortes d'arrêt. **Blocage** (premier coup, trajet, pause F7) : les capacités continuent. **Sécurité** (mort, déconnexion, voile, souris bougée, F8, erreur) : tout s'arrête. Les interrupteurs repas / reprise / capacités ne lèvent plus aucun arrêt. Le relâchement essaie toutes les touches.
- `App/SystemAwake.cs` : veille et écran tenus allumés pendant une session. `Perception/Capture/ImageFolderCap.cs` : 300 images au plus par sorte et par dossier. `ScreenCapturer` : plus de fuite quand une capture échoue.

**Pas encore fait** : moteur de tâches, limites 2 h / 8 h, relance du jeu, tests de l'application. Tests : fichiers nommés par composant (`ServerReaderHealthTests`, `TableCacheTests`, `ActionControllerReleaseTests`…).

## 64. v0.5.7 : moteur de tâches et overlay simple (chantier 3, D-133)

Spécification : [moteur.md](moteur.md).

**Projet `BitcraftBot.Engine`** (sans écran, sans souris, tout testable avec des faux)
- `TaskRunner` : une tâche à la fois ; `Start`, `Pause`, `Resume`, `Stop` ; revient toujours à « libre » avec `Status.LastStop` (fin, échec, arrêt demandé, sécurité, attaque, erreur). Publie `EngineStatus` (immuable, numéroté).
- `Guards` : regardées avant chaque étape et toutes les 250 ms pendant une attente. Ordre : arrêt de sécurité, F8, lecteur en panne (attente 2 min puis arrêt), vie qui baisse, pause.
- `IWorldView` (instantané, santé du lecteur, horloge, chariot, « inventory is full »), `ISkills` (marcher près, premier coup, attendre), `IActionGate` : les trois portes vers l'application.
- `HarvestWoodLoop(palier)` : contrôles, choix (`TreeChooser`), approche, premier coup, coupe, compte. Preuves lues sur le serveur. Liste noire de 10 min, arrêt à 3 échecs de suite.
- `TreeChooser` : arbres à 5 cases au plus du chariot ; d'abord ceux à 4 cases du personnage ; mûrs avant jeunes ; le plus proche.
- Approche : à 10 cases au plus, premier coup direct (le jeu fait marcher le personnage) ; s'il rate et que l'arbre est à plus de 4 cases, une seule marche par la carte. Au-delà de 10 cases, marche d'abord.
- `CartRule` : place = une case de cargaison vide, ou une case d'une cargaison apprise pendant la tâche sous son maximum (volume du serveur, sinon 250). Arbre tombé sans bois entré au chariot = arrêt. Filet : message « inventory is full ».
- `OverlayPanel` : texte des six lignes, fonction pure.

**Serveur** : `World/Carts.cs` (`CartInfo`, `Carts.Read`), `ServerReader.Cart`.

**Application**
- `MainWindow.Engine.cs` : adaptateurs (`AppWorldView`, `AppSkills`, `AppActionGate`), touches F3 / F6 / F7 / F8 / F1, état relayé au fil de l'interface. Un arrêt du moteur coupe le trajet (`StopTravel`) ou pose un blocage temporaire pendant un premier coup.
- La reprise des récoltes est retenue pendant un trajet, un premier coup, une pause du moteur, et après un arrêt « chariot » jusqu'au prochain F3.
- Retirés : menu à pages, pastille, page Journal, `StartTreeTask`, `RunTreeTaskAsync`, `_taskStatus`. Le clic droit sur la carte est refusé pendant une tâche du moteur.

**Connu, pas réglé** : un simple blocage du contrôleur (souris bougée) n'arrête la tâche qu'au geste suivant ; la visée ne porte qu'à 4 cases, donc un premier coup direct entre 4 et 10 cases prend un voisin ou refuse sans M. Tests : `tests/BitcraftBot.Tests/Engine/`.

## 65. v0.5.8 : récolte en chaîne fiable (fiche E-001, D-134)

Essai du 18/12 (v0.5.7, T1) : 3 arbres sur 2 F3, puis arrêt « plus d'arbre » ; arbre collé refusé, arbre hors de vue ignoré, liste noire immédiate.

**Moteur**
- `HarvestWoodLoop` : premier coup raté (et pas de récolte en cours) → étape « Se placer face à » (`ISkills.RepositionAsync`), puis second premier coup. Liste noire seulement après ce second échec. Compteur « replacements ».
- `TrialReport` + `ITrialReportSink` : le `TaskRunner` note chaque étape (début, fin réussie ou ratée, preuve ou raison, durée), les messages du moteur, les compteurs et la fin ; rendu Markdown à la fin de la tâche. Une erreur d'écriture est seulement notée au journal.

**Serveur (fonctions pures)**
- `Aim/StepPlanner` : places à 2,5 cases de l'arbre (puis 2,2 et 1,8), rangées de la plus proche du personnage, 6 cases au plus du départ, 4,5 cases au plus du chariot lâché ; point « juste devant, vers l'arbre » pour se tourner.
- `Aim/CloseTree` : contour court d'un arbre collé (≤ 1,5 case) accepté seulement sans autre ressource à 1 case ni véhicule à 1,5 case.

**Application**
- `MainWindow.Reposition.cs` : chez Julien Z Q S D tournent la caméra (réglages du 18/12) ; le personnage se déplace par **clic gauche au sol** (Move To Cursor). W, caméra calculée (`BuildSight`), place projetée à l'écran (`GameCamera.Project`), clic seulement sur du sol libre (pas l'interface, pas les zones interdites du personnage et des véhicules, à 55 px au moins de toute ressource, pas l'eau profonde). Position relue après chaque marche, 3 clics au plus ; puis direction relue (goutte), W, clic juste devant vers l'arbre. Gardes : chariot pris ou lâché = arrêt de sécurité ; action autre qu'une marche = arrêt ; trajet, chariot lâché trop loin, immobile = abandon propre. Un arrêt du moteur pose un blocage temporaire qui annule le geste.
- `MainWindow.FirstHit.cs` : contour court accepté pour un arbre collé (`CloseTree`).
- `TrialReportFile` : `rapport_HH-mm-ss.md` à côté du journal de la session.

**À vérifier en jeu** : le clic gauche au sol fait bien marcher (chariot tiré compris) ; la place cliquée tombe juste (projection de la caméra) ; le clic devant suffit à tourner le personnage. Tests : `V0508Tests` (replay du 18/12, places, projection, arbre collé, rapport).

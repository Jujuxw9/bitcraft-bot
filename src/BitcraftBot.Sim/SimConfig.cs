using BitcraftBot.Server.World;
namespace BitcraftBot.Sim;

// Réglages d'une nuit simulée. Les valeurs « À vérifier » viennent de suppositions (pas lues dans le jeu) : elles se
// recalent quand l'essai en jeu donne le vrai chiffre. Distances en cases de l'écran (N, E du HUD).
public sealed record SimConfig
{
    public int Seed { get; init; } = 1;

    // Palier du bois (T2 par défaut, D-093).
    public int Tier { get; init; } = 2;

    // Début de la nuit, heure de Julien (UTC+1), et durée simulée.
    public DateTimeOffset Start { get; init; } = new(2026, 12, 21, 22, 0, 0, TimeSpan.FromHours(1));
    public TimeSpan Duration { get; init; } = TimeSpan.FromHours(12);

    // Temps déjà joué par Julien dans la journée (compte dans la limite de 8 h par jour, journée dès 6 h).
    public TimeSpan JulienPlayedToday { get; init; } = TimeSpan.FromHours(2);

    // Forêts (groupes d'arbres) autour de la forêt de départ. À vérifier : densité réelle.
    public int Forests { get; init; } = 5;
    public int TreesPerForest { get; init; } = 45;
    public double ForestRadius { get; init; } = 9;
    public double ForestSpacing { get; init; } = 28;
    // Part des arbres d'un autre palier (pas coupés) et des jeunes.
    public double OtherTierShare { get; init; } = 0.3;
    public double YoungShare { get; init; } = 0.3;
    // Repousse d'un arbre abattu (au même endroit). Données du jeu (BitJita, Pine T4) : mûr 3 h, jeune 30 min.
    public TimeSpan Regrow { get; init; } = TimeSpan.FromHours(3);
    public TimeSpan? YoungRegrow { get; init; }

    // Butin tiré comme le serveur (probabilistic_item_stack.rs : un tirage par point de dégât), avec les probabilités du jeu
    // (BitJita /api/resources/26 et /16, Mature et Young Pine Tree T4). Faux : ancien modèle (chances par coup).
    public bool GameYields { get; init; }
    // Cases d'objets du chariot (Cart (I) : 4, capture de Julien).
    public int CartItemSlots { get; init; }
    // Cases de cargaison du Settlement Stash (0 = sans limite) ; ses cases d'objets = StashSlots.
    public int StashCargoSlots { get; init; }
    // Volume d'une case d'objets du stash (0 = comme le sac) ; troncs par case de cargo du stash ; cases déjà prises.
    public int StashSlotVolume { get; init; }
    public int StashCargoSlotCapacity { get; init; } = 250;
    public int StashPrefilled { get; init; }
    // Arbres plantés ou fertiles autour du stash (jamais à couper).
    public int PlantedNearStash { get; init; }

    // Distance de la forêt de départ au lieu de dépôt de Riverwood (Q-041, à vérifier).
    public double DepositDistance { get; init; } = 120;

    // Chariot : cases de cargaison et maximum d'une case (250 troncs, dit par Julien, 14/12).
    public int CartSlots { get; init; } = 4;
    public int SlotCapacity { get; init; } = 250;

    // Sac : cases (outils et nourriture compris) et maximum d'une pile. À vérifier.
    public int BagSlots { get; init; } = 24;
    public int StackMax { get; init; } = 20;
    // Sortes d'objets du butin (qualités d'écorce et de sève), une pile chacune. À vérifier.
    public int ItemKinds { get; init; } = 4;
    public int FoodAtStart { get; init; } = 40;

    // Chèvre de bât : cases d'objets (pas de cargaison ici, à vérifier : Q-043).
    // Jeu (22/12, fil « visée et coupe ») : chèvre I à IV = 2 cases de cargo, 0 case d'objets (des troncs, pas d'écorce).
    public int GoatSlots { get; init; }

    public int GoatCargoSlots { get; init; } = 2;
    // Troncs par case de cargo de la chèvre (0 = comme le chariot). Jeu (gestes-vehicules.md) : Goat (I) 2 × 100, Goat (II à IV) 2 × 250.
    public int GoatSlotCapacity { get; init; }
    public bool GoatOwned { get; init; } = true;

    // Jeu (22/12, données du jeu) : la chèvre a une capacité de 1, donc Maj+B la monte quand elle est le véhicule à soi le plus proche.
    // « Suivre » est éteint par défaut dans le jeu : chèvre qui reste où elle a été sortie (false). Ancien banc : elle suit (true).
    public bool GoatFollows { get; init; } = true;

    // Maj+B (jeu) : le véhicule à soi le plus proche, capacité > 0, à 5 petites cases au plus en distance hexagonale (mounting_radius).
    public double MountRadius { get; init; } = 5;

    // Départ de l'essai du 22/12 : au stash de Riverwood (arbres plantés et bâtiments autour), chariot déjà sorti à côté,
    // chèvre rangée (le bot la sort), sortie de la chèvre à une demi-case du personnage (plus près que le chariot).
    public bool StartAtBase { get; init; }

    // Départs variés (24/12) : où Julien appuie sur F3, troncs déjà dans le chariot, relief lu en ReliefDelayMax au plus.
    public StartPlace Place { get; init; } = StartPlace.LisiereDeForet;
    public int CartLogsAtStart { get; init; }
    public TimeSpan ReliefDelayMax { get; init; } = TimeSpan.FromMinutes(3);

    // Où la touche 0 pose la chèvre, en cases d'écran depuis le personnage.
    public double GoatDropE { get; init; }
    // Jeu (Player.cs, DeployDeployable) : sur la case même du personnage.
    public double GoatDropN { get; init; }

    // Réglage « Sortir la chèvre » du bot (allumé par défaut, comme dans la fenêtre).
    public bool UseGoat { get; init; } = true;

    // Settlement Stash : cases ; Cargo Stockpile : cargaisons au plus.
    public int StashSlots { get; init; } = 200;
    public int StockpileCapacity { get; init; } = 100_000;

    // Vitesses (cases du HUD par seconde). Jeu (Parameters_Params.asset defaultSpeed, Player.cs, DeployableEntity.cs ; fiche
    // client-profond/05-deplacement.md 2.4) : 18 unités/s à pied, 15 avec un Cart, une case du HUD = 17,32 unités d'est en ouest (15 du sud
    // au nord). Avant le 25/12 : 2 cases/s à pied, presque deux fois trop vite. Routes (+ 35 %) et détours du chemin : pas joués.
    public double WalkSpeed { get; init; } = 18 / 17.32;
    public double CartSpeed { get; init; } = 15 / 17.32;
    // Sprint (AbilityCustom_Sprint, Buff_Sprint) : + 40 % (15 s, 50 d'endurance, recharge 120 s : durée et coût pas joués).
    public double SprintFactor { get; init; } = 1.4;

    // Coupe : un coup toutes les HitEvery, dégâts HitDamage (≈ 1000 points par minute, HungerRule.DefaultCutPointsPerMinute).
    public TimeSpan HitEvery { get; init; } = TimeSpan.FromSeconds(2.4);
    public int HitDamage { get; init; } = 40;
    public int MatureHealth { get; init; } = 3000;
    public int YoungHealth { get; init; } = 1400;
    // Endurance perdue par coup, en % de la barre (≈ 6 min de coupe puis ≈ 35 s de repos, essai du 19/12).
    public double StaminaPerHit { get; init; } = 0.67;
    // Temps pour remplir la barre vide, compté après les 3 s sans dépense que le jeu attend avant de la remonter (player_regen_agent.rs,
    // minSecondsToPassiveRegenStamina = 3).
    public TimeSpan RestTime { get; init; } = TimeSpan.FromSeconds(35);
    // Jeu (extract.rs, fiche jeu-open-source/ciblage-et-recolte.md) : endurance insuffisante = « Not enough stamina! », la chaîne de coups
    // S'ARRÊTE et rien ne reprend seul ; le bot doit refrapper. Vrai = ancien simulateur (reprise toute seule après le repos, inventée).
    public bool ResumeAfterRest { get; init; }
    // « Reprise des récoltes » de la fenêtre (allumée d'office) : refrappe le même arbre à 95 % d'endurance. Chance qu'elle rate (point ou
    // caméra bougés, contour pas vert) : INVENTÉE (essai du 24/12 à la main : 3 reprises perdues, nombre total pas compté).
    public bool AppAutoResume { get; init; } = true;
    public double AppResumeLostChance { get; init; }
    // Butin par coup : tronc (cargaison) et objets (écorce, sève).
    public double LogChance { get; init; } = 0.15;
    public double BarkChance { get; init; } = 0.12;
    public double SapChance { get; init; } = 0.05;
    // Faim perdue par minute (HungerRule.DefaultDropPerMinute) et gain d'un repas.
    public double HungerPerMinute { get; init; } = 1;
    public double MealGain { get; init; } = 30;

    // 25/12 : repas automatique de la fenêtre (MainWindow.Meals.cs, MealPlanner : Maj+E sous 30 % de faim, un aliment toutes les
    // 8 à 14 s, 8 au plus en 10 min), qui tourne à côté du moteur. Pas imité avant : faim vidée d'un coup pendant un trajet ou un
    // dépôt = mort de faim dans le simulateur, alors que la fenêtre aurait mangé (dangers dur 74016, toutes réaliste 73005).
    public bool AppAutoEat { get; init; } = true;
    // Famine (faim à 0) : jeu = 1 point de vie par seconde (starving_agent.rs, starvingDamage 1, starvingTickMillis 1000), vie 100 sans
    // armure. Avant le 25/12 : 0,05 par seconde (20 fois trop lent).
    public double StarvingDamagePerSecond { get; init; } = 1;
    // Repousse (respawn_resource_in_chunk.rs, fiche client-profond/10-monde.md 2.5) : un arbre sauvage abattu revient AILLEURS dans son
    // morceau de 96 × 96 petites cases (32 × 32 cases du HUD) : 20 cases tirées au hasard, puis l'ancienne place, la première valable gagne,
    // sinon il est perdu pour la nuit. Faux = ancien simulateur (toujours sur place, faux pour un arbre à minuteur comme le pin T4).
    public bool RegrowInChunk { get; init; } = true;
    // Pannes (par heure de jeu du bot, tirées au hasard).
    public double StuckPerHour { get; init; } = 0.4;
    public double HangPerHour { get; init; } = 0.1;
    public double EnemyPerHour { get; init; } = 0.15;
    // Faux = le bot d'avant le 23/12 : une mort pose un arrêt de sécurité même pendant le cycle (pour montrer le défaut).
    public bool CycleHandlesDeath { get; init; } = true;
    // Déconnexion par le menu du jeu après une fuite ratée : pas faite dans l'application au 23/12.
    public bool MenuSignOut { get; init; }
    // Famille « dangers » (24/12) : clic sur « Get Up » sans effet. Chance INVENTÉE (0 = jamais).
    public double GetUpLostChance { get; init; }
    public double OutagePerHour { get; init; } = 0.25;
    public double DisconnectPerHour { get; init; } = 0.1;
    public double UnknownWindowPerHour { get; init; } = 0.2;
    // Premier coup raté (contour pas vert, arbre derrière l'interface).
    public double HitMissChance { get; init; } = 0.1;

    // Situations dures (scénario « dur », 0 = jamais) : autre joueur qui coupe, zone vidée par d'autres, serveur lent (données
    // en retard sans panne), chariot bloqué pendant un trajet, chariot laissé loin, ennemi qui tue, pannes en rafale, sac et
    // chariot presque pleins au départ.
    public double RivalPerHour { get; init; }
    public double ZoneWipePerHour { get; init; }
    public double LagPerHour { get; init; }
    public double CartStuckPerHour { get; init; }
    public double CartFarPerHour { get; init; }
    public double KillerShare { get; init; }
    public double BurstPerHour { get; init; }
    // Vraie maintenance (24/12, option --maintenance) : 10 à 90 min, la liaison du bot est fermée pour de bon et le jeu perd la sienne.
    // Une fois sur deux, le jeu revient en jeu tout seul (SpacetimeService.cs, WithAutomaticReconnect), bot aveugle. Fréquence inventée.
    public double MaintenancePerHour { get; init; }
    // Famille « plantage » (24/12, D-144) : jeu planté au hasard, par heure de tâche. Fréquence inventée. 0 = jamais.
    public double GameCrashPerHour { get; init; }
    public bool PrefillBag { get; init; }

    // ---------- gestes que le jeu peut refuser (23/12) ----------
    // Avant, ces gestes réussissaient d'office. Fréquences ESTIMÉES, aucune mesurée (0 = jamais).
    // Touche (Maj+B, Maj+V, 0) envoyée mais sans effet : autre action en cours, fenêtre devant, jeu pas au premier plan.
    public double KeyLostChance { get; init; }
    // Effet d'une touche vu avec du retard (animation, serveur), en secondes : de 0,3 à cette valeur. 0 = tout de suite.
    public double KeyDelayMax { get; init; }
    // Lâcher refusé par le serveur (deployable_dismount.rs : place encombrée ou dénivelé).
    public double DropRefusedChance { get; init; }
    // Fenêtre du stash qui ne s'ouvre pas, et pile qui ne part pas (« dépôt partiel »), réessayables : ce qui reste après les essais
    // que DepositProcedure fait déjà elle-même.
    public double StashMissChance { get; init; }
    public double PileMissChance { get; init; }
    // Part des arbres jamais frappables (contour jamais vert : derrière un rocher ou un autre arbre).
    public double HiddenTreeShare { get; init; }
    // Arrivée à côté du point visé (grande carte, clic au sol), en cases d'écran.
    public double WalkError { get; init; }
    // Échap sans effet ; retour en jeu qui rate (serveur, file d'attente).
    public double EscapeLostChance { get; init; }
    public double SignInLostChance { get; init; }
    // Temps perdu avant chaque premier coup (choix de l'arbre). Vu en jeu le 23/12 au soir : environ 11 s.
    public double ChooseSeconds { get; init; }

    // Jeu 1.1 (extract.rs, spawned_placeables) : frapper un arbre mûr fait apparaître autour de lui un petit objet (Tree Food Stash, Fertile Tree
    // Seed, 30 s), dans la même table que les objets posés. Chance par point de dégât : 0,5 % dans nos données (chêne) ; environ 14 % par coup
    // annoncés pour Mature Pine T4, soit 0,45 % par point. Distance à l'arbre : SUPPOSÉE (1,5 case au plus).
    public double SpawnPerDamage { get; init; }
    public TimeSpan SpawnLife { get; init; } = TimeSpan.FromSeconds(30);
    // Identifiants de ces objets (défaut : Fine Tree Food Stash, Fine Fertile Tree Seed, T4). Le bot les écarte par sa vraie liste (HarvestDrops).
    public IReadOnlyList<int> SpawnIds { get; init; } = [955892384, 27770333];

    // ---------- pannes d'écran (24/12, SimScreen) ----------
    // Toutes INVENTÉES, aucune mesurée. Faux = écran toujours bien lu, carte ouverte et refermée du premier coup (bancs d'avant le 24/12).
    public bool ScreenFaults { get; init; }
    // Écran pris pour un autre (« jeu sans ses barres », inconnu, couvert, chargement) : épisodes par heure, de 1 s à ce maximum.
    public double ScreenMisreadPerHour { get; init; }
    public double ScreenMisreadMaxSeconds { get; init; } = 12;
    // Essai du 24/12 : la carte zoomée n'est plus reconnue (chance par tronçon par la carte), de 2 s à 3 fois le maximum ci-dessus.
    public double ZoomMisreadChance { get; init; }
    // Image lue en retard : jusqu'à ce nombre de secondes.
    public double ScreenReadLagMax { get; init; }
    // Texte de la carte (barre du bas, coordonnées de la souris) illisible, par lecture.
    public double BarUnreadableChance { get; init; }
    // Destination posée sur la carte, le personnage ne part pas.
    public double ClickIgnoredChance { get; init; }
    // Premier coup : caméra bouchée ou mal tournée après W, contour vert pas vu.
    public double CameraBlockedChance { get; init; }
    // Jeu ralenti (2 à 10 min, gestes et marche 1,5 à 3 fois plus lents), par heure.
    public double SlowGamePerHour { get; init; }
    // Grande carte ouverte sans le bot, par heure : seule l'Échap de l'attente d'une relance la ferme.
    public double SurpriseMapPerHour { get; init; }

    // ---------- dépôt fenêtre par fenêtre (24/12, famille « depot », Sim/Depot/) ----------
    // Vrai : le dépôt est joué par la VRAIE procédure du bot (DepositProcedure, DepositPlanner, StashFacingSteps, BagPick, règles de
    // StashScreen) sur des fenêtres simulées (titres, cadres jaunes, superposition, croix, TRANSFER, Maj + clic). Faux : l'ancien dépôt
    // résumé (SimSkills.DepositCoreAsync), gardé pour comparer avec les nuits d'avant. Toutes les chances ci-dessous : INVENTÉES.
    public bool DepositWindows { get; init; }
    // 25/12 (fenêtre contre simulateur) : cases de coupe choisies comme l'onglet Nuit les propose (CutArea.Propose depuis le stash),
    // passées au cycle comme le fait la fenêtre (ZoneSettings.Cells). Faux : choix automatique autour de la base (aucune case).
    public bool CutCells { get; init; }
    // 25/12 (fenêtre contre simulateur) : arrêts que la fenêtre fait et que le simulateur ne jouait pas. ÉTEINTS D'OFFICE : aucune
    // fréquence prouvée (journal du 23/12 : 2 M, 2 récoltes confirmées, aucun arrêt ; une seule ligne « page de la barre d'action pas
    // lue », au démarrage). À régler seulement pour mesurer (--premier-coup-bloquant, --touche-0-refusee).
    // Premier coup « bloquant » (MainWindow.FirstHit : M sans récolte, M qui lance autre chose) : chance par M envoyé. La fenêtre bloque
    // ses gestes (Halt, HaltKind.Blocage) ; CycleRestart.Classify juge cet arrêt DÉFINITIF (BlockHalt).
    public double FirstHitBlockChance { get; init; }
    // Touche 0 de la chèvre refusée par la fenêtre (GoatSlotRefusal : page de la barre d'action pas lue, case 0 sans la chèvre) : chance
    // par touche 0. Refus durable, comme la fenêtre (SkillTranslation, durable: true).
    public double GoatKeyRefusedChance { get; init; }
    // Fenêtre du chariot ou de la chèvre absente à l'ouverture du stash (réglage « Open nearby deploy storage » décoché, véhicule à plus de 15).
    public double VehicleWindowMissingChance { get; init; }
    // Fenêtres ouvertes l'une sur l'autre (le jeu les replace mal) : chance par ouverture du stash.
    public double WindowOverlapChance { get; init; }
    // Fenêtres du dépôt fermées toutes seules (le stash se ferme, les autres avec lui) : chance par geste.
    public double StashSelfCloseChance { get; init; }
    // Geste qui reste pendu (jeu figé pendant le transfert) : le moteur le coupe à son délai. Chance par geste.
    public double DepositHangChance { get; init; }
    // Inventaires lus en retard sur le serveur pendant le dépôt (0 à ce nombre de secondes).
    public double StashReadLagMax { get; init; }
    // Stash presque plein (objets et cargo) : chance par nuit. Il reste alors 3 cases d'objets et une case de cargo (SimDepot.Prepare).
    public double StashNearlyFullChance { get; init; }
    // Chariot garé un peu plus loin que voulu au stash (11 à 19 petites cases) : chance par dépôt.
    public double CartParkedFarChance { get; init; }
    // Maj + clic tombé sur la case voisine du sac (fenêtre bougée entre l'image et le clic) : chance par clic dans le sac.
    public double NeighborClickChance { get; init; }

    public SimConfig WithoutScreenFaults() => this with { ScreenFaults = false };

    // Banc d'avant le 23/12 : tous les gestes réussissent (comparaison).
    public SimConfig PerfectGestures() => this with
    {
        KeyLostChance = 0, KeyDelayMax = 0, DropRefusedChance = 0, StashMissChance = 0, PileMissChance = 0, HiddenTreeShare = 0, WalkError = 0,
        EscapeLostChance = 0, SignInLostChance = 0, MenuSignOut = true, ChooseSeconds = 0, HitMissChance = 0.1, GoatSlotCapacity = 0, SpawnPerDamage = 0,
        ScreenFaults = false,
    };

    // Récolte (E-011, E-012) : bois par défaut ; pierre ou cueillette pour les profils du même nom.
    public HarvestKind Kind { get; init; } = HarvestKind.Bois;

    // Relief en collines douces avec falaises par endroits, et relief lu en retard au départ ; faux = sol plat.
    public bool Relief { get; init; }

    // Cases d'eau profonde sur la route (le trajet doit les contourner, jamais nager).
    public bool WaterOnRoute { get; init; } = true;

    // Plafond de session : null = celui de l'application (6 h, actif même « Durée max » décochée, SafetyMonitor).
    public TimeSpan? SessionLimit { get; init; }

    // Scénarios prêts à l'emploi.
    public static SimConfig Scenario(string name, int seed) => name switch
    {
        // Petit chariot, petit sac, sans chèvre : beaucoup d'allers-retours, le sac déborde.
        "rapide" => new SimConfig { Seed = seed, CartSlots = 2, SlotCapacity = 30, BagSlots = 10, GoatSlots = 3, Duration = TimeSpan.FromHours(6) },
        // Pannes dix fois plus fréquentes.
        "pannes" => new SimConfig
        {
            Seed = seed, CartSlots = 2, SlotCapacity = 40, Duration = TimeSpan.FromHours(8),
            StuckPerHour = 3, HangPerHour = 1, EnemyPerHour = 1.5, OutagePerHour = 2, DisconnectPerHour = 1, UnknownWindowPerHour = 2, HitMissChance = 0.3,
        },
        // Sans chèvre.
        "sans-chevre" => new SimConfig { Seed = seed, GoatOwned = false, CartSlots = 2, SlotCapacity = 40, BagSlots = 12, Duration = TimeSpan.FromHours(6) },
        // Objectif de Julien (21/12) : 8 h d'affilée, arbres T4, forêts autour du stash de Riverwood. Mûr T4 ≈ 75 min de coupe
        // (essai du 19/12). Butin T4 par coup : à vérifier.
        // Points de vie et butin : données du jeu (BitJita : Mature Pine 80 000, Young Pine 20 000, 1,6 s par coup). Rythme : 1 150 points
        // par minute (essai T4 du 19/12) = 31 par coup. Chariot Cart (I) : 2 cases de cargo × 250 + 4 cases d'objets (captures de Julien).
        // Stash : 64 cases d'objets, 16 de cargo, 60 000 000 de volume chacune. Cases du sac : 6 000 de volume (player_create.rs) ;
        // taille de la chèvre : à vérifier.
        "objectif" => new SimConfig
        {
            Seed = seed, Tier = 4, Duration = TimeSpan.FromHours(8), Relief = true, JulienPlayedToday = TimeSpan.Zero, DepositDistance = 40, Forests = 8,
            // Endurance (fiche client-profond/06-recolte-et-formules.md 2.4) : 1,16 par coup en T4, barre de 275 pour Julien = 0,422 % ;
            // repos avec le bonus du repas (7,25 par seconde) : 275 ÷ 7,25 ≈ 38 s après les 3 s d'attente.
            MatureHealth = 80_000, YoungHealth = 20_000, HitEvery = TimeSpan.FromSeconds(1.6), HitDamage = 31, StaminaPerHit = 100 * 1.16 / 275,
            RestTime = TimeSpan.FromSeconds(38),
            GameYields = true, Regrow = TimeSpan.FromHours(3), YoungRegrow = TimeSpan.FromMinutes(30),
            CartSlots = 2, SlotCapacity = 250, CartItemSlots = 4, StashSlots = 64, StashCargoSlots = 16, PlantedNearStash = 15,
            // Settlement Stash (BitJita /api/buildings 985246037) : cases de 60 000 000 de volume = 10 000 troncs, 500 000 écorces.
            StashSlotVolume = 60_000_000, StashCargoSlotCapacity = 10_000, StashPrefilled = 35,
            // Sac : 25 cases (capture du 21/12) + 3 pour les outils (rangés à part dans le jeu, dans le sac ici).
            BagSlots = 28,
            GoatSlotCapacity = 100,
        },
        // Nuit réaliste : l'objectif avec les situations dures à des fréquences plausibles (toutes ESTIMÉES, aucune mesurée :
        // Riverwood compte 9 membres (BitJita), forêts peu fréquentées ; serveur lent 1 à 3 s quelques fois par nuit ; chariot
        // coincé rare ; ennemi qui tue 1 fois sur 10 ; pannes en rafale ≈ 1 nuit sur 6 ; sac rangé au départ).
        "realiste" => Scenario("objectif", seed) with
        {
            RivalPerHour = 0.05, ZoneWipePerHour = 0.02, LagPerHour = 0.2, CartStuckPerHour = 0.03, CartFarPerHour = 0.02,
            KillerShare = 0.1, BurstPerHour = 0.02, PrefillBag = false, DepositWindows = true,
            KeyLostChance = 0.03, KeyDelayMax = 1.5, DropRefusedChance = 0.02, StashMissChance = 0.02, PileMissChance = 0.002,
            HiddenTreeShare = 0.05, WalkError = 0.5, EscapeLostChance = 0.05, SignInLostChance = 0.05,
            // Vu en jeu le 23/12 (petit nombre) : premier coup raté 4 fois sur 6 en forêt sombre. Ici la moitié : il fait jour une partie du temps.
            HitMissChance = 0.5, ChooseSeconds = 11, SpawnPerDamage = 0.0045, AppResumeLostChance = 0.05,
            ScreenFaults = true, ScreenMisreadPerHour = 4, ScreenMisreadMaxSeconds = 12, ZoomMisreadChance = 0.05, ScreenReadLagMax = 1,
            BarUnreadableChance = 0.05, ClickIgnoredChance = 0.03, CameraBlockedChance = 0.05, SlowGamePerHour = 0.5, SurpriseMapPerHour = 0.05,
        },
        // Pierre et cueillette : la nuit réaliste, palier 2 (roches Shale/Sandstone Boulder, plantes Ferns/Pine Weed/Dandelions/
        // Peppermint/Honeyberry/Chanterelles). Points de vie, butin, repousse et objets apparus : données du jeu (SimHarvest, 23/12) ;
        // endurance par coup : celle du T4 ramenée au T2 (0,89 au lieu de 1,16). Restent SUPPOSÉS : la densité et les dégâts par coup (ceux de
        // la hache T4 ; le niveau de Mining et de Foraging n'est pas connu). Les baies et champignons ne comptent pas comme nourriture ici.
        // 24/12 : les mêmes sur la nuit dure (« pierre-dur », « cueillette-dur ») pour chercher les défauts.
        "pierre" or "pierre-dur" => Scenario(name == "pierre" ? "realiste" : "dur", seed) with
        {
            Kind = HarvestKind.Pierre, Tier = 2, YoungShare = 0, StaminaPerHit = 100 * 0.89 / 275,
            Regrow = TimeSpan.FromMinutes(30), YoungRegrow = TimeSpan.FromMinutes(30),
        },
        "cueillette" or "cueillette-dur" => Scenario(name == "cueillette" ? "realiste" : "dur", seed) with
        {
            Kind = HarvestKind.Cueillette, Tier = 2, YoungShare = 0, TreesPerForest = 40, StaminaPerHit = 100 * 0.89 / 275,
            Regrow = TimeSpan.FromMinutes(30), YoungRegrow = TimeSpan.FromMinutes(30),
        },
        // Essai en jeu du 22/12 (v0.5.20, 27 s) : T3, départ au stash, chariot sorti à 3 petites cases, chèvre sortie par le bot
        // plus près ; « suivre » éteint (réglage du jeu par défaut). Premier arbre T3 à une vingtaine de cases.
        "essai" => Scenario("realiste", seed) with
        {
            Tier = 3, StartAtBase = true, GoatFollows = false, GoatDropE = 0, GoatDropN = -0.5, DepositDistance = 25,
        },
        // Essai en jeu du 24/12 (v0.5.23) et départs voisins, la graine choisit : graines 0, 6, 12… = le vrai départ (arbres plantés tout
        // autour, chariot 1/2, aucun arbre permis à portée, première zone à une vingtaine de cases, eau et pentes) ; les autres = près du
        // stash, en forêt, en pente, au bord de l'eau, loin du chariot. Chariot chargé 2 fois sur 3.
        "depart" => Scenario("realiste", seed) with
        {
            Place = (StartPlace)(1 + seed % 6), CartLogsAtStart = seed % 6 == 0 || seed / 6 % 3 != 0 ? 120 : 0, StartAtBase = seed % 6 == 1,
            Duration = TimeSpan.FromHours(2), ReliefDelayMax = TimeSpan.FromSeconds(20),
        },
        // Nuit dure : situations dures bien plus fréquentes qu'en vrai (chercher les défauts, pas prédire une nuit).
        "dur" => Scenario("objectif", seed) with
        {
            RivalPerHour = 0.3, ZoneWipePerHour = 0.1, LagPerHour = 0.3, CartStuckPerHour = 0.15, CartFarPerHour = 0.1,
            KillerShare = 0.4, EnemyPerHour = 0.3, BurstPerHour = 0.1, PrefillBag = true, DepositWindows = true,
            KeyLostChance = 0.1, KeyDelayMax = 2.5, DropRefusedChance = 0.08, StashMissChance = 0.05, PileMissChance = 0.01,
            HiddenTreeShare = 0.15, WalkError = 1, EscapeLostChance = 0.15, SignInLostChance = 0.15,
            HitMissChance = 0.67, ChooseSeconds = 11, SpawnPerDamage = 0.0045, AppResumeLostChance = 0.15,
            ScreenFaults = true, ScreenMisreadPerHour = 12, ScreenMisreadMaxSeconds = 40, ZoomMisreadChance = 0.2, ScreenReadLagMax = 2.5,
            BarUnreadableChance = 0.15, ClickIgnoredChance = 0.1, CameraBlockedChance = 0.15, SlowGamePerHour = 2, SurpriseMapPerHour = 0.3,
        },
        _ => throw new ArgumentException($"scénario inconnu : {name} (objectif, dur, realiste, pierre, cueillette, pierre-dur, cueillette-dur, depart, rapide, pannes, sans-chevre)"),
    };

    public static readonly string[] Scenarios = ["realiste", "dur", "pierre", "cueillette", "pierre-dur", "cueillette-dur", "essai", "depart", "objectif", "rapide", "pannes", "sans-chevre"];
}

// Où le personnage se trouve au F3 (scénario « depart »).
public enum StartPlace
{
    // Les nuits d'avant : bord de la première forêt.
    LisiereDeForet,
    // Essai du 24/12 : au milieu des arbres plantés de Julien.
    ArbresPlantes,
    PresDuStash,
    EnForet,
    EnPente,
    BordDeLeau,
    LoinDuChariot,
}

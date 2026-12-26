using BitcraftBot.Core.Logging;
using BitcraftBot.Engine;
using BitcraftBot.Engine.Deposit;
using BitcraftBot.Input.Actions;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server;
using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// v0.5.11 (cycle complet) : branchement des modules du cycle dans la fenêtre.
// - Chariot et chèvre (VehicleKeeper) : lecture serveur des déployables ; gestes Maj+V, Maj+B, touche 0 (chèvre), marche.
// - Trajets longs (LongTrip) : un seul objet pour la session ; chaque tronçon = le trajet existant (grande carte).
// - Dépôt (DepositProcedure) : aller au Settlement Stash (long trajet) ; ouvrir, ranger, fermer : MainWindow.Stash.cs.
// - Danger (IDangerSkills sur AppSkills) : fuite par clics au sol (comme le replacement E-001), Get Up ; déconnexion par le
//   menu À CALIBRER (Échap n'est jamais envoyée).
// Tous les gestes passent par le fil de l'interface (AppSkills.RunOnUiAsync) ; les modules tournent sur le fil de la tâche.
public partial class MainWindow
{
    private const string CycleLog = "Cycle";

    private CycleModules? _cycle;

    // Créés une fois (au premier besoin) : LongTrip garde les cases bloquées apprises entre l'aller et le retour.
    private CycleModules Cycle => _cycle ??= new CycleModules(this);

    // --- Gestes à l'écran (fil de l'interface). ---

    // Trajet existant (grande carte, « Set destination ») jusqu'au point (E, N). Un jeton annulé arrête toujours le trajet
    // (_travelStop), même s'il n'a pas encore commencé (le rappel passe par le fil de l'interface, après le départ).
    private async Task<SkillResult> EngineTravelPointAsync(double east, double north, string what, CancellationToken token)
    {
        _walkSent = false;
        if (await CloseLeftoverDepositAsync(what, busy: false, token) is { } left)
        {
            return left with { NotSent = true };
        }
        var result = await TravelPointAsync(east, north, what, token);
        return result with { NotSent = result.Outcome == SkillOutcome.Failed && !_walkSent };
    }

    // Un ordre de marche (clic au sol ou « Set destination ») est parti, ou a pu partir, pendant ce tronçon.
    private bool _walkSent;

    private async Task<SkillResult> TravelPointAsync(double east, double north, string what, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        // Relecture du 22/12 : but à 3 cases au plus : la grande carte le refuse (trop près de l'icône du joueur) → clic au sol.
        if (_serverReader?.Snapshot().Position is { } from)
        {
            var goal = new ServerPosition(east * 3, north * 3);
            switch (WalkRule.For(from.ScreenDistanceTo(goal)))
            {
                case WalkMeans.SurPlace:
                    return SkillTranslation.FromGesture(true, HaltNow(), "", durable: false);
                case WalkMeans.ClicAuSol:
                    if (!_settings.TravelEnabled)
                    {
                        return SkillTranslation.FromGesture(false, HaltNow(), $"{what} : déplacements coupés", durable: true);
                    }
                    // Mêmes interdits que par la carte : ni nage, ni escalade, ni relief inconnu.
                    if (CheckTravel(east, north, shortLeg: true) is not { Allowed: true } check)
                    {
                        return SkillTranslation.FromGesture(false, HaltNow(), $"{what} : refusé ({CheckTravel(east, north, shortLeg: true)?.Detail})", durable: false);
                    }
                    _log.Detail(CycleLog, $"{what} : à {from.ScreenDistanceTo(goal):0.0} cases, clic au sol ({check.Detail}).");
                    return await EngineGroundWalkAsync(goal, WalkRule.GroundSteps(from.ScreenDistanceTo(goal)), what, null, token);
            }
            if (WalkRule.GroundLegFirst(from.ScreenDistanceTo(goal)) && _settings.TravelEnabled && CheckTravel(east, north, shortLeg: false) is { Allowed: true })
            {
                _log.Detail(CycleLog, $"{what} : à {from.ScreenDistanceTo(goal):0.0} cases, clic au sol d'abord.");
                var walked = await EngineGroundWalkAsync(goal, WalkRule.GroundSteps(from.ScreenDistanceTo(goal)), what, null, token);
                // Marche partie (réussie ou butée) ou arrêt : c'est la réponse. Aucun clic possible : la grande carte, comme avant.
                if (walked.Outcome != SkillOutcome.Failed || _walkSent)
                {
                    return walked;
                }
                _log.Detail(CycleLog, $"{what} : pas de clic au sol possible, par la grande carte.");
            }
        }
        _harvestWatch = null;
        var live = true;
        using var stop = token.Register(() => OnUi(() =>
        {
            if (live)
            {
                _travelStop = true;
                StopTravel("arrêt du moteur");
            }
        }));
        bool arrived;
        try
        {
            arrived = await TravelToAsync(east, north, flee: false);
        }
        finally
        {
            live = false;
        }
        token.ThrowIfCancellationRequested();
        return SkillTranslation.FromGesture(arrived, HaltNow(), $"{what} : pas arrivé (voir le journal, catégorie « Déplacement »)",
            durable: !_settings.TravelEnabled);
    }

    // Maj+V, Maj+B ou touche 0 (chèvre) : les seules touches de véhicule permises (D-137).
    private async Task<SkillResult> EngineVehicleKeyAsync(VehicleChord chord, string label, CancellationToken token, Func<string?>? whyNot = null)
    {
        token.ThrowIfCancellationRequested();
        if (CurrentGame() is null)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), "jeu introuvable", durable: true);
        }
        // Le geste d'avant, annulé par le moteur (fuite), doit avoir rendu la main.
        await GestureTurn.WaitAsync(() => _firstHitBusy || _travelBusy
            || (_actions.IsHalted && !_actions.IsSafetyHalt && _actions.HaltReason == EngineInterruptReason), Task.Delay, token);
        if (_firstHitBusy || _travelBusy)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), $"{label} : un autre geste est en cours", durable: false);
        }
        if (await CloseLeftoverDepositAsync(label, busy: false, token) is { } left)
        {
            return left;
        }
        if (chord == VehicleChord.GoatSlotZero && GoatSlotRefusal() is { } why)
        {
            _log.Info(CycleLog, $"{label} : pas envoyé, {why}.");
            return SkillTranslation.FromGesture(false, HaltNow(), $"{label} : {why}", durable: true);
        }
        if (chord == VehicleChord.DeployCart && _serverReader is { } vehicles
            && vehicles.Deployables(vehicles.Snapshot().MountedOn) is var mine
            && VehicleRule.WhyNoDeploy(vehicles.DefaultVehicle(),
                VehicleRule.Cart(mine) is { } cart ? vehicles.CollectibleOf(cart.EntityId) : null,
                VehicleRule.Goat(mine) is { } goat ? vehicles.CollectibleOf(goat.EntityId) : null) is { } wrong)
        {
            _log.Alerte(CycleLog, $"{label} : pas envoyé, {wrong}.");
            return SkillTranslation.FromGesture(false, HaltNow(), $"{label} : {wrong}", durable: true);
        }
        if (await WaitGestureAsync() is { } notReady)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), $"{label} : pas envoyé ({notReady})", durable: false);
        }
        token.ThrowIfCancellationRequested();
        var r = await ActAsync(() => _actions.PressVehicleChordAsync(label, chord, whyNot));
        _log.Info(CycleLog, $"{label} : {r.Detail}.");
        // Interrompue ou en erreur : la touche est peut-être partie. Seul un refus veut dire « pas envoyée » ; sinon, la preuve du
        // serveur décide, jamais une deuxième touche à l'aveugle.
        return SkillTranslation.FromGesture(r.Outcome != ActionOutcome.Refuse, HaltNow(), $"{label} : {r.Detail}", durable: false);
    }

    // La touche 0 n'est envoyée que si la case 10 de la page affichée contient la capacité « sortir / ranger » DE LA CHÈVRE
    // (valeur = son numéro de collection, deployable_collectible_state). Sinon la raison.
    private string? GoatSlotRefusal()
    {
        if (_barPage is not { } page)
        {
            return "page de la barre d'action pas lue à l'écran";
        }
        if (_serverReader is not { } reader)
        {
            return "serveur pas lu";
        }
        var snap = reader.Snapshot();
        if (snap.ActionBar is not { } bar)
        {
            return "barre d'action pas lue sur le serveur";
        }
        if (VehicleRule.Goat(reader.Deployables(snap.MountedOn)) is not { } goat)
        {
            return "aucune chèvre lue sur le serveur";
        }
        if (reader.CollectibleOf(goat.EntityId) is not { } collectible)
        {
            return "numéro de collection de la chèvre pas lu sur le serveur";
        }
        var slot = ActionBars.At(bar, page, 9);
        return slot is { Kind: AbilityKind.Deployable or AbilityKind.Deployer } a && a.Value == collectible
            ? null
            : $"la case 0 de la barre (page {page + 1}) ne contient pas la chèvre (contenu : {slot?.Kind.ToString() ?? "vide"} {slot?.Value})";
    }

    private void GoatCheck_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        _settings.GoatOut = GoatCheck.IsChecked == true;
        _settings.Save(LocalSettings.DefaultPath);
        _log.Info(CycleLog, _settings.GoatOut
            ? "Chèvre : toujours sortie, si « Auto-Follow » est allumé sur elle ; le chariot reste tiré pendant la coupe."
            : "Chèvre : laissée rangée.");
    }

    // Fuite : sprint si demandé, puis un clic au sol à quelques cases dans la direction du point (même geste que le
    // replacement E-001 : caméra W, sol libre, survol contrôlé, rien sous la souris). Ok = ordre de marche donné et suivi.
    private async Task<SkillResult> EngineFleeTowardAsync(ServerPosition point, bool sprint, CancellationToken token)
    {
        using var rate = _actions.AllowFleeRate();
        return await EngineGroundWalkAsync(point, WalkRule.FleeSteps, "fuite", sprint ? () => SprintToFleeAsync("Danger") : null, token, fleeing: true);
    }

    // Même clic sans danger (coupe à arrêter, pas pendant une attente) : limite normale de gestes par minute.
    private Task<SkillResult> EngineStepTowardAsync(ServerPosition point, CancellationToken token) =>
        EngineGroundWalkAsync(point, WalkRule.FleeSteps, "pas de côté", null, token, fleeing: true);

    // Marche courte par un clic au sol vers « point » : distances essayées dans l'ordre (la première place libre est cliquée).
    private async Task<SkillResult> EngineGroundWalkAsync(ServerPosition point, IReadOnlyList<double> distances, string what,
        Func<Task>? first, CancellationToken token, bool fleeing = false)
    {
        token.ThrowIfCancellationRequested();
        // Le geste d'avant, annulé par le moteur, doit avoir rendu la main (GestureTurn) ; sinon refus plus bas.
        await GestureTurn.WaitAsync(() => _firstHitBusy || _travelBusy
            || (_actions.IsHalted && !_actions.IsSafetyHalt && _actions.HaltReason == EngineInterruptReason), Task.Delay, token);
        if (CurrentGame() is null)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), "jeu introuvable", durable: true);
        }
        if (_serverReader is not { } reader || reader.Snapshot().Position is not { } me)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), "position du personnage inconnue", durable: false);
        }
        if (_firstHitBusy || _travelBusy)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), "un autre geste est en cours", durable: false);
        }
        _firstHitBusy = true;
        _harvestWatch = null;
        var live = true;
        using var stop = token.Register(() => OnUi(() =>
        {
            if (live && !_actions.IsHalted)
            {
                _actions.Halt(EngineInterruptReason);
            }
        }));
        try
        {
            // Danger ou délai pendant un dépôt : ses fenêtres sont permises pendant 3 min, un clic au sol tomberait dessus (TRANSFER du sac).
            if (await CloseLeftoverDepositAsync(what, busy: true, token) is { } left)
            {
                return left;
            }
            if (first is not null)
            {
                await first();
                me = reader.Snapshot().Position ?? me;
            }
            var steps = WalkRule.GroundTargets(me, point, distances);
            var why = await ClickGroundAsync(reader, steps, $"{what} : clic au sol", reader.Snapshot().MountedOn, null, me, token, fleeing: fleeing);
            token.ThrowIfCancellationRequested();
            if (why is not null)
            {
                _log.Info(CycleLog, $"{what}, vers {point.ScreenText} : {why}.");
            }
            return SkillTranslation.FromGesture(why is null, HaltNow(), why ?? "", durable: false);
        }
        finally
        {
            live = false;
            _firstHitBusy = false;
            if (_actions.IsHalted && !_actions.IsSafetyHalt && _actions.HaltReason == EngineInterruptReason)
            {
                _actions.Resume($"{what} : interrompu par le moteur, geste fini");
            }
        }
    }

    private async Task<SkillResult> EngineGetUpAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var up = await GetUpAsync();
        token.ThrowIfCancellationRequested();
        return SkillTranslation.FromGesture(up, HaltNow(), "« Get Up » pas reconnu avec certitude ou pas de preuve sur le serveur", durable: false);
    }

    // Pause F7 entre deux tronçons d'un long trajet ; F8 annule le jeton (exception).
    private async Task BetweenLegsAsync(CancellationToken token)
    {
        while (_runner?.PauseRequested == true)
        {
            await Task.Delay(500, token).ConfigureAwait(false);
        }
        token.ThrowIfCancellationRequested();
    }

    // Les modules du cycle, créés une fois. Appelés depuis le fil de la tâche ; leurs gestes passent au fil de l'interface.
    private sealed class CycleModules
    {
        private readonly MainWindow _w;

        public CycleModules(MainWindow window)
        {
            _w = window;
            View = new AppVehicleView(() => window._serverReader, () => window._engineWorld?.Snapshot);
            var engineLog = new SessionEngineLog(window._log);
            Keeper = new VehicleKeeper(View, new AppVehicleSkills(window), () => window._engineWorld?.Snapshot?.Position,
                (d, t) => Task.Delay(d, t), () => DateTimeOffset.Now, (lvl, msg) => engineLog.Write(lvl, msg))
            {
                UseGoat = () => window._settings.GoatOut,
            };
            Trip = new LongTrip(window._engineWorld!, new AppTripServices(window, Keeper, View), (d, t) => Task.Delay(d, t),
                (lvl, msg) => engineLog.Write(lvl, msg))
            {
                BetweenLegs = window.BetweenLegsAsync,
            };
        }

        public AppVehicleView View { get; }

        public VehicleKeeper Keeper { get; }

        public LongTrip Trip { get; }

        private readonly GoatDepositState _goatDeposit = new();

        // Dernier dépôt (rapport d'essai, journal).
        public DepositProcedure? LastDeposit { get; private set; }

        public Task<SkillResult> DepositAsync(CancellationToken token)
        {
            if (_w._serverReader is not { } reader)
            {
                return Task.FromResult(SkillResult.Failed("serveur pas lu : dépôt impossible", canRetry: true));
            }
            var data = _w._gameData.Current;
            var foods = data?.FoodItemIds;
            // v0.5.12 (relecture) : sans liste des aliments ou des outils, rien ne garantit de garder la nourriture et les outils.
            if (foods is not { Count: > 0 } || data?.Tools is not { Count: > 0 })
            {
                return Task.FromResult(SkillResult.Failed("données du jeu (aliments ou outils) pas chargées : dépôt refusé pour ne pas ranger la nourriture ni les outils", canRetry: false));
            }
            var planner = new DepositPlanner(id => foods?.Contains(id) == true, id => data?.Tools.ContainsKey(id) == true,
                // E-012 : baies et champignons crus : seulement ce que le bot a cueilli en plus du sac de départ ; inconnu = tout garder.
                keepOf: _w._taskKind == HarvestKind.Cueillette
                    ? id => WildPlants.IsRawFood(id) ? _w._cycleTask?.RawFoodToKeep(id) ?? int.MaxValue : null
                    : null);
            var engineLog = new SessionEngineLog(_w._log);
            var proc = new DepositProcedure(new ServerDepositWorld(reader, reader.Snapshot), new AppDepositSkills(_w, this), planner,
                (d, t) => Task.Delay(d, t), () => DateTimeOffset.Now, (lvl, msg) => engineLog.Write(lvl, msg), ItemNameSafe,
                n => _w._night?.TrunksStored(n), countItems: _w._taskKind == HarvestKind.Cueillette,
                foods: _w._settings.StashMealsEnabled ? _w._foods?.Foods : null, meals: _w._mealRestock, goat: _goatDeposit);
            LastDeposit = proc;
            return proc.RunAsync(token);
        }

        // Nom d'objet lu depuis le fil de la tâche : données du jeu seulement (rien de l'interface).
        private string ItemNameSafe(int id, bool cargo)
        {
            try
            {
                return _w.ItemName(id, cargo);
            }
            catch (InvalidOperationException)
            {
                return $"objet n° {id}";
            }
        }
    }

    // Ce que le module chariot et chèvre voit : lecture seule du cache du lecteur (verrouillé, sûr entre fils).
    internal sealed class AppVehicleView(Func<ServerReader?> reader, Func<PlayerSnapshot?> snapshot) : IVehicleView
    {
        public IReadOnlyList<VehicleInfo> Vehicles => reader() is { } r ? r.Deployables(snapshot()?.MountedOn) : [];

        public bool? FillVehicleFirst => reader()?.FillVehicleFirst();

        public bool PositionsReadable => reader() is { VehiclesRefused: false };

        public bool MountingReadable => reader()?.MountingReadable == true;
    }

    private sealed class AppVehicleSkills(MainWindow window) : IVehicleSkills
    {
        public Task<SkillResult> DeployCartAsync(Func<string?> whyNot, CancellationToken token) =>
            AppSkills.OnUiAsync(window, () => window.EngineVehicleKeyAsync(VehicleChord.DeployCart, "Chariot : sortir (Maj+V)", token, whyNot), "Moteur : sortir le chariot", token);

        public Task<SkillResult> DeployGoatAsync(CancellationToken token) =>
            AppSkills.OnUiAsync(window, () => window.EngineVehicleKeyAsync(VehicleChord.GoatSlotZero, "Chèvre : sortir (touche 0)", token), "Moteur : sortir la chèvre", token);

        // Même touche que pour la sortir (client, AbilityDeployableToggle) : à 100 cases au plus, le jeu y marche et la range.
        public Task<SkillResult> StoreGoatAsync(Func<string?> whyNot, CancellationToken token) =>
            AppSkills.OnUiAsync(window, () => window.EngineVehicleKeyAsync(VehicleChord.GoatSlotZero, "Chèvre vide : ranger (touche 0)", token, whyNot), "Moteur : ranger la chèvre", token);

        // Même touche que pour le sortir : à 10 petites cases au plus, le jeu y marche et le range.
        public Task<SkillResult> StoreCartAsync(Func<string?> whyNot, CancellationToken token) =>
            AppSkills.OnUiAsync(window, () => window.EngineVehicleKeyAsync(VehicleChord.DeployCart, "Chariot vide : ranger (Maj+V)", token, whyNot), "Moteur : ranger le chariot", token);

        public Task<SkillResult> ToggleCartAsync(Func<string?> whyNot, CancellationToken token) =>
            AppSkills.OnUiAsync(window, () => window.EngineVehicleKeyAsync(VehicleChord.ToggleCart, "Chariot : prendre / lâcher (Maj+B)", token, whyNot), "Moteur : prendre / lâcher le chariot", token);

        // Relecture du 22/12 : au-delà de 3 cases, le long trajet (tronçons vérifiés, détours) ; un seul trajet tout droit
        // échouait à plus de 30 cases ou avec un relief en travers.
        public Task<SkillResult> WalkToAsync(ServerPosition target, CancellationToken token) =>
            window._engineWorld?.Snapshot?.Position is { } me && WalkRule.For(me.ScreenDistanceTo(target)) == WalkMeans.LongTrajet
                ? window.Cycle.Trip.RunAsync(new LongTripRequest(target.ScreenEast, target.ScreenNorth, $"marche jusqu'à {target.ScreenText}",
                    WithCart: window._engineWorld?.Cart is { Held: true }), token)
                : AppSkills.OnUiAsync(window, () => window.EngineTravelPointAsync(target.ScreenEast, target.ScreenNorth, $"marche jusqu'à {target.ScreenText}", token),
                "Moteur : marche courte", token);
    }

    private sealed class AppTripServices(MainWindow window, VehicleKeeper keeper, IVehicleView view) : ITripServices
    {
        public Func<int, int, (short Elevation, short Water)?> Terrain(double east, double north, double radius) =>
            window._terrainStore is { } store ? PathCheck.FromChunks(store.Around(east, north, radius)) : (_, _) => null;

        public Task<SkillResult> WalkLegAsync(double east, double north, CancellationToken token) =>
            AppSkills.OnUiAsync(window, () => window.EngineTravelPointAsync(east, north, $"tronçon vers N {north:0}, E {east:0}", token), "Moteur : tronçon", token);

        public IReadOnlyList<ClaimInfo> Claims => window._serverReader?.Claims() ?? [];

        // 24/12 : écran qui refuse les gestes (LongTrip : ni marche figée, ni blocage pendant ce temps).
        public string? GesturesRefused() => window.ScreenRefusalNow();

        // v0.5.27 : processus du jeu absent (planté). Recherche des processus au plus toutes les 2 s (le trajet relit toutes les 250 ms).
        public bool GameGone()
        {
            if (DateTime.Now - _gameCheckedAt >= TimeSpan.FromSeconds(2))
            {
                _gameCheckedAt = DateTime.Now;
                _gameGone = !IsGameRunning();
            }
            return _gameGone;
        }

        private DateTime _gameCheckedAt = DateTime.MinValue;
        private bool _gameGone;

        public ServerPosition? Goat => VehicleRule.Follower(view.Vehicles)?.Position;

        public ServerPosition? Stash => window._serverReader is { } reader ? new ServerDepositWorld(reader, reader.Snapshot).Stash?.Position : null;

        public Task<SkillResult> TakeCartAsync(CancellationToken token) => keeper.TakeCartAsync(token);

        public Task<SkillResult> DropCartAsync(CancellationToken token) => keeper.DropCartAsync(token);
    }

    private sealed class AppDepositSkills(MainWindow window, CycleModules cycle) : IDepositSkills
    {
        // Dernier trajet en ville : le long trajet (chariot pris et lâché), vers le centre du bâtiment. La procédure juge
        // l'arrivée elle-même sur le serveur (marge pour l'empreinte).
        public Task<SkillResult> GoToAsync(ServerPosition target, double within, CancellationToken token) =>
            cycle.Trip.TravelToAsync(new TravelTarget("Settlement Stash", target) { ParkAtStash = true }, token);

        // Chariot garé à portée du stash, personnage trop loin : c'est lui qui revient, à pied (LongTrip.JoinCartAsync).
        public Task<SkillResult> BringCartAsync(CancellationToken token) =>
            window._serverReader is { } reader && new ServerDepositWorld(reader, reader.Snapshot).Stash is { } stash && LongTrip.ParkedAt(window._engineWorld?.Cart, stash.Position)
                ? GoToAsync(stash.Position, DepositProcedure.ReachTiles, token)
                : cycle.Keeper.EnsureCartNearAsync(token);

        public Task<SkillResult> OpenStashAsync(StashSite site, CancellationToken token) =>
            AppSkills.OnUiAsync(window, () => window.EngineOpenStashAsync(site, token), "Moteur : ouvrir le stash", token);

        public Task<SkillResult> StoreAsync(DepositMove move, CancellationToken token) =>
            AppSkills.OnUiAsync(window, () => window.EngineStoreAsync(move, token), "Moteur : ranger au stash", token);

        public Task<SkillResult> TakeMealAsync(MealTake take, CancellationToken token) =>
            AppSkills.OnUiAsync(window, () => window.EngineTakeMealAsync(take, token), "Moteur : reprendre un repas au stash", token);

        public Task<SkillResult> CloseAsync(CancellationToken token) =>
            AppSkills.OnUiAsync(window, () => window.EngineCloseDepositAsync(token), "Moteur : fermer le stash", token);
    }

    // Savoir-faire du cycle et gestes du danger, sur l'adaptateur ISkills.
    private sealed partial class AppSkills : IDangerSkills
    {
        public Task<SkillResult> EnsureVehiclesOutAsync(CancellationToken token) => window.Cycle.Keeper.EnsureVehiclesOutAsync(token);

        public Task<SkillResult> TravelToAsync(TravelTarget target, CancellationToken token) => window.Cycle.Trip.TravelToAsync(target, token);

        public void AvoidWhenPossible(Func<IReadOnlyList<AvoidSpot>> spots) => window.Cycle.Trip.AvoidWhenPossible = spots;

        public Task<SkillResult> DepositAsync(CancellationToken token) => window.Cycle.DepositAsync(token);

        public Task<SkillResult> FleeTowardAsync(ServerPosition point, bool sprint, CancellationToken token) =>
            RunOnUiAsync(() => window.EngineFleeTowardAsync(point, sprint, token), "Moteur : fuite", token);

        public Task<SkillResult> StepTowardAsync(ServerPosition point, CancellationToken token) =>
            RunOnUiAsync(() => window.EngineStepTowardAsync(point, token), "Moteur : pas de côté", token);

        public async Task LetGoCartAsync(CancellationToken token)
        {
            using var rate = window._actions.AllowFleeRate();
            await window.Cycle.Keeper.LetGoToFleeAsync(token);
        }

        public Task RegrabCartAsync(CancellationToken token) => window.Cycle.Keeper.RegrabAfterDeathAsync(token);

        public Task<SkillResult> GetUpAsync(CancellationToken token) =>
            RunOnUiAsync(() => window.EngineGetUpAsync(token), "Moteur : Get Up", token);

        // Échap n'est jamais envoyée (GameKeys) et le bouton de déconnexion n'est pas repéré : à calibrer avec Julien.
        public Task<SkillResult> SignOutViaMenuAsync(CancellationToken token)
        {
            window.OnUi(() => window._log.Alerte(CycleLog, "Danger : déconnexion par le menu pas encore calibrée (Échap jamais envoyée) : rien fait."));
            return Task.FromResult(SkillResult.Failed("déconnexion par le menu : à calibrer avec Julien (Échap jamais envoyée, bouton pas repéré)", canRetry: false));
        }

        public static Task<SkillResult> OnUiAsync(MainWindow window, Func<Task<SkillResult>> gesture, string name, CancellationToken token) =>
            new AppSkills(window).RunOnUiAsync(gesture, name, token);
    }
}

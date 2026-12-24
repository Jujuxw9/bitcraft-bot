using BitcraftBot.Core.Logging;
using BitcraftBot.Engine;
using BitcraftBot.Engine.Deposit;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.World;

namespace BitcraftBot.Sim.Depot;

// Dépôt fenêtre par fenêtre (24/12, famille « depot ») : la VRAIE procédure du bot (DepositProcedure, DepositPlanner) avec ses vraies
// règles d'écran (StashFacingSteps, StashScreen, BagPick), sur les fenêtres simulées de SimDepotFenetres. Le simulateur joue le jeu
// (où va un transfert, ce qui est refusé, ce qui se ferme) et le serveur (inventaires, en retard s'il le faut).
// Les gestes à l'écran de la fenêtre (MainWindow.Stash.cs, MainWindow.StashBag.cs : FaceStashAsync, CloseInTheWayAsync, Maj + clic, TRANSFER,
// fermeture par les croix) sont RECOPIÉS ici dans leur ordre, avec les mêmes règles pures : un changement de la fenêtre doit être reporté ici.
// Ce qui n'est pas imité : la lecture de l'image (titres toujours lus, cases pleines toujours bien vues), la preuve « devant » faite
// avec les bords (ici : l'ordre des fenêtres), le repas au stash (éteint d'office).
public sealed class SimDepot
{
    public const ulong StashBuildingId = 800, StashInvId = 8001, BagInvId = 10, CartInvId = 9001, GoatInvId = 9002;
    public const int FillerItem = 9900, FillerCargo = 9901;

    // Stash presque plein : cases d'objets laissées libres.
    public static int FreeItemPockets { get; set; } = 3;

    private readonly SimWorld _world;
    private readonly SimConfig _cfg;
    private readonly SimSkills _skills;
    private readonly Random _rng;
    private readonly GoatDepositState _goat = new();
    private readonly HashSet<int> _bagRefused = [];
    private string? _bagBroken;
    private bool _prepared;
    // Inventaires vus en retard : état d'AVANT un changement, jusqu'à l'heure où le serveur le montre.
    private readonly List<(DateTimeOffset VisibleAt, State Before)> _late = [];

    public SimDepot(SimWorld world, SimConfig cfg, SimSkills skills)
    {
        _world = world;
        _cfg = cfg;
        _skills = skills;
        _rng = new Random(cfg.Seed * 7_919 + 41);
        View = new DepositView(this);
        Gestures = new DepositGestures(this);
    }

    public SimDepotFenetres Fenetres { get; } = new();

    public DepositView View { get; }

    public DepositGestures Gestures { get; }

    public Action<LogLevel, string>? Log { get; set; }

    // Dernière procédure (rapport, tests).
    public DepositProcedure? Last { get; private set; }

    public Task<SkillResult> RunAsync(CancellationToken token)
    {
        Prepare();
        if (_cfg.CartParkedFarChance > 0 && _world.Cart is { Out: true, Held: false } c && c.Total > 0 && _rng.NextDouble() < _cfg.CartParkedFarChance)
        {
            // Chariot garé un peu trop loin (relief, place encombrée) : 11 à 19 petites cases du stash, côté forêt.
            var away = _world.StashAt + new P(4 + _rng.NextDouble() * 2.5, -1 - _rng.NextDouble());
            c.Pos = away;
            Event("dépôt : chariot garé loin", $"chariot à {SimVehicles.Hex(away, _world.StashAt):0.0} petites cases du stash");
        }
        var planner = new DepositPlanner(SimWorld.IsFood, SimWorld.IsTool);
        var proc = new DepositProcedure(View, Gestures, planner, _skills.WaitAsync, () => _world.Now, (l, m) => Log?.Invoke(l, m),
            (id, cargo) => cargo ? $"tronc n° {id}" : $"objet n° {id}", goat: _goat);
        Last = proc;
        return proc.RunAsync(token);
    }

    // Une fois par nuit : stash presque plein (objets et cargo).
    private void Prepare()
    {
        if (_prepared)
        {
            return;
        }
        _prepared = true;
        if (_cfg.StashNearlyFullChance <= 0 || _rng.NextDouble() >= _cfg.StashNearlyFullChance)
        {
            return;
        }
        // 3 cases d'objets libres : le bot rapporte 4 sortes d'objets (écorce, sève, graines, résine), l'une sera refusée. Cargo : une case
        // libre, assez pour la nuit. Un stash VRAIMENT plein finit la nuit (arrêt normal) : vu par un test à part, pas ici, pour ne pas
        // fausser les nuits « toutes » des autres familles.
        for (var i = 0; _world.Stash.Count < _cfg.StashSlots - FreeItemPockets; i++)
        {
            _world.Stash.Add(new Stack(FillerItem + 2 * i, 1));
        }
        if (_cfg.StashCargoSlots > 0)
        {
            _world.Stockpile[FillerCargo] = (_cfg.StashCargoSlots - 1) * _cfg.StashCargoSlotCapacity;
        }
        Event("dépôt : stash presque plein", $"{_world.Stash.Count}/{_cfg.StashSlots} cases d'objets prises, une case de cargo libre");
    }

    private void Event(string kind, string text) => _world.Tally.Events.Add((_world.Now, kind, text));

    // ---------- le serveur ----------

    private sealed record State(InventoryInfo Bag, InventoryInfo? Cart, InventoryInfo? Goat, InventoryInfo Stash, BagLayout BagPockets, BagLayout StashPockets);

    private State Now() => new(BagInv(), CartInv(), GoatInv(), StashInv(), BagLayoutNow(), StashLayoutNow());

    private State Seen()
    {
        _late.RemoveAll(x => x.VisibleAt <= _world.Now);
        return _late.Count > 0 ? _late[0].Before : Now();
    }

    // À appeler juste AVANT un changement fait par le jeu : le serveur le montrera avec un peu de retard.
    private void Changing()
    {
        if (_cfg.StashReadLagMax > 0)
        {
            _late.Add((_world.Now + TimeSpan.FromSeconds(_rng.NextDouble() * _cfg.StashReadLagMax), Now()));
        }
    }

    private InventoryInfo BagInv() => new(BagInvId, SimWorld.PlayerId, 0, 0, _cfg.BagSlots,
        _world.Bag.Where(s => s.Qty > 0).Select(s => new ItemStackInfo(s.Item, s.Qty, false)).ToList(), _cfg.BagSlots + 1);

    private InventoryInfo? CartInv() => !_world.Cart.Out ? null : new(CartInvId, SimWorld.CartId, 0, 0, _world.Cart.Items.Count,
        _world.Cart.Items.Where(s => s.Qty > 0).Select(s => new ItemStackInfo(s.Item, s.Qty, false))
            .Concat(_world.Cart.Slots.Where(b => b.Qty > 0).Select(b => new ItemStackInfo(b.Item, b.Qty, true))).ToList());

    private InventoryInfo? GoatInv() => _world.Goat is not { Out: true } g ? null : new(GoatInvId, SimWorld.GoatId, 0, 0, g.SlotCount,
        g.Items.Where(s => s.Qty > 0).Select(s => new ItemStackInfo(s.Item, s.Qty, false))
            .Concat(g.Cargo.Where(b => b.Qty > 0).Select(b => new ItemStackInfo(b.Item, b.Qty, true))).ToList());

    private IEnumerable<ItemStackInfo> StashCargo() => _world.Stockpile.Where(x => x.Value > 0).SelectMany(x =>
    {
        var cap = Math.Max(1, _cfg.StashCargoSlotCapacity);
        return Enumerable.Range(0, (x.Value + cap - 1) / cap).Select(i => new ItemStackInfo(x.Key, Math.Min(cap, x.Value - i * cap), true));
    });

    private InventoryInfo StashInv() => new(StashInvId, StashBuildingId, SimWorld.PlayerId, 0, _cfg.StashSlots,
        _world.Stash.Where(s => s.Qty > 0).Select(s => new ItemStackInfo(s.Item, s.Qty, false)).Concat(StashCargo()).ToList(),
        _cfg.StashSlots + _cfg.StashCargoSlots);

    // Poches du sac : dans le jeu, une pile garde sa case (le sac simulé est une liste : une pile retirée décalerait les suivantes).
    // Chaque pile reçoit la première case libre la première fois qu'elle est vue, et la garde jusqu'à son départ.
    private readonly Dictionary<Stack, int> _pocket = new(ReferenceEqualityComparer.Instance);

    private Stack?[] Pockets()
    {
        foreach (var gone in _pocket.Keys.Where(s => !_world.Bag.Contains(s)).ToList())
        {
            _pocket.Remove(gone);
        }
        var cells = new Stack?[_cfg.BagSlots];
        foreach (var (s, i) in _pocket)
        {
            cells[i] = s;
        }
        foreach (var s in _world.Bag.Where(s => !_pocket.ContainsKey(s)))
        {
            var free = Array.IndexOf(cells, null);
            if (free < 0)
            {
                break;
            }
            cells[free] = s;
            _pocket[s] = free;
        }
        return cells;
    }

    private BagLayout BagLayoutNow() => new(
        Pockets().Select(s => new PocketInfo(6000, s is { Qty: > 0 } ? new ItemStackInfo(s.Item, s.Qty, false) : null))
            .Append(new PocketInfo(6000, null)).ToList(), _cfg.BagSlots);

    private BagLayout StashLayoutNow()
    {
        var volume = _cfg.StashSlotVolume > 0 ? _cfg.StashSlotVolume : 6000;
        var cargo = StashCargo().ToList();
        var pockets = Enumerable.Range(0, _cfg.StashSlots).Select(i => new PocketInfo(volume, i < _world.Stash.Count ? new ItemStackInfo(_world.Stash[i].Item, _world.Stash[i].Qty, false) : null))
            .Concat(Enumerable.Range(0, Math.Max(_cfg.StashCargoSlots, cargo.Count)).Select(i => new PocketInfo(_cfg.StashCargoSlotCapacity * 6000, i < cargo.Count ? cargo[i] : null)))
            .ToList();
        return new BagLayout(pockets, _cfg.StashSlots);
    }

    // Ce que le bot lit : position du personnage et du chariot sur le serveur (instantané du monde, comme ServerDepositWorld).
    private ServerPosition? MeSeen => _world.Snapshot?.Position;

    private ServerPosition? CartSeen => _world.Cart.Out ? ((IWorldView)_world).Cart?.Position ?? _world.Cart.Pos.Server : null;

    private ServerPosition? GoatSeen => _world.Goat is { Out: true, Mounted: false } g ? g.Pos.Server : null;

    private bool InReach(ServerPosition? at) => at is { } a && MeSeen is { } me && SettlementStash.GameDistance(a, me) <= SettlementStash.VehicleReach;

    private bool CartInReach => InReach(CartSeen);

    private bool GoatInReach => InReach(GoatSeen);

    private static bool Loaded(InventoryInfo? i) => i?.Stacks.Any(s => s.Quantity > 0) == true;

    // SettlementStash.LoadedCartOutOfReach : hors de portée (petites cases) mais à côté (cases de l'écran), et chargé.
    private bool OutOfReach(ServerPosition? at, InventoryInfo? inv) => at is { } a && MeSeen is { } me
        && SettlementStash.GameDistance(a, me) > SettlementStash.VehicleReach && a.ScreenDistanceTo(me) <= SettlementStash.CartFetchCases && Loaded(inv);

    public sealed class DepositView(SimDepot d) : IDepositWorld
    {
        public PlayerSnapshot? Snapshot => d._world.Snapshot;

        public StashSite? Stash => new(StashBuildingId, d._world.StashAt.Server);

        public InventoryInfo? StashInventory => d.Seen().Stash;

        public IReadOnlyList<DepositSource> Sources
        {
            get
            {
                var s = d.Seen();
                var list = new List<DepositSource> { new(SourceKind.Sac, s.Bag) };
                if (d.CartInReach && s.Cart is { } c)
                {
                    list.Add(new DepositSource(SourceKind.Chariot, c));
                }
                if (d.GoatInReach && s.Goat is { } g)
                {
                    list.Add(new DepositSource(SourceKind.Chevre, g));
                }
                return list;
            }
        }

        public BagLayout? BagPockets => d.Seen().BagPockets;

        public BagLayout? StashPockets => d.Seen().StashPockets;

        public bool LoadedCartOutOfReach => d._world.Cart is { Out: true, Held: false } && d.OutOfReach(d.CartSeen, d.Seen().Cart);

        public ServerPosition? LoadedCart => Loaded(d.Seen().Cart) ? d.CartSeen : null;

        public bool LoadedGoatOutOfReach => d.OutOfReach(d.GoatSeen, d.Seen().Goat);
    }

    // ---------- le jeu : ce que fait un clic ----------

    // Transfert de tout un véhicule (TRANSFER) vers « target ». Ce qui ne tient pas reste dans le véhicule.
    private void TransferVehicle(string source, string? target)
    {
        if (target != SimDepotFenetres.Stash)
        {
            if (target == SimDepotFenetres.Bag)
            {
                // Jamais voulu : le contenu du véhicule irait dans le sac (le sac se remplit, rien ne tombe).
                _world.Tally.Anomaly(_world.Now, "dépôt : transfert vers le sac", $"TRANSFER du {source} avec le sac en jaune");
            }
            return;
        }
        Changing();
        var (items, cargo) = source == SimDepotFenetres.Cart ? (_world.Cart.Items, _world.Cart.Slots) : (_world.Goat!.Items, _world.Goat.Cargo);
        foreach (var box in cargo.Where(b => b.Qty > 0))
        {
            // Une case de cargo ne contient qu'une sorte de tronc : place = cases libres + reste de la dernière case de cette sorte.
            var cap = Math.Max(1, _cfg.StashCargoSlotCapacity);
            var others = _world.Stockpile.Where(x => x.Key != box.Item && x.Value > 0).Sum(x => (x.Value + cap - 1) / cap);
            var room = _cfg.StashCargoSlots > 0 ? (_cfg.StashCargoSlots - others) * cap - _world.Stockpile.GetValueOrDefault(box.Item) : int.MaxValue;
            var put = Math.Min(box.Qty, Math.Max(0, room));
            if (put <= 0)
            {
                continue;
            }
            _world.Stockpile[box.Item] = _world.Stockpile.GetValueOrDefault(box.Item) + put;
            if (box.Item is not FillerCargo)
            {
                _world.Tally.LogsDeposited += put;
            }
            box.Qty -= put;
        }
        foreach (var s in items.ToList())
        {
            if (ToStash(s))
            {
                items.Remove(s);
            }
        }
        _world.Touch();
    }

    private bool ToStash(Stack s)
    {
        if (!(_cfg.StashSlotVolume > 0 ? _world.AddToStash(s.Item, s.Qty) : _world.AddTo(_world.Stash, _world.StashSlots, s.Item, s.Qty)))
        {
            return false;
        }
        if (SimWorld.IsFood(s.Item) || SimWorld.IsTool(s.Item))
        {
            _world.Tally.FoodOrToolsDeposited += s.Qty;
        }
        _world.Tally.ItemsDeposited += s.Qty;
        return true;
    }

    // Maj + clic (all) ou clic simple sur la case « pocket » du sac : vers l'autre inventaire jaune.
    private void ClickBag(int pocket, bool all)
    {
        var cells = Pockets();
        if (pocket < 0 || pocket >= cells.Length || cells[pocket] is not { } clicked)
        {
            return;
        }
        var target = Fenetres.Target(SimDepotFenetres.Bag);
        var item = clicked.Item;
        // Jeu (item_stack_move_all.rs) : Maj + clic emporte toutes les piles du même numéro.
        var moving = all ? _world.Bag.Where(s => s.Item == item).ToList() : [clicked];
        if (target == SimDepotFenetres.Stash)
        {
            Changing();
            foreach (var s in moving.Where(ToStash))
            {
                _world.Bag.Remove(s);
            }
        }
        else if (target is SimDepotFenetres.Cart or SimDepotFenetres.Goat)
        {
            _world.Tally.Anomaly(_world.Now, "dépôt : clic du sac vers un véhicule", $"case n° {pocket + 1} du sac avec « {target} » en jaune");
            Changing();
            var to = target == SimDepotFenetres.Cart ? _world.Cart.Items : _world.Goat!.Items;
            foreach (var s in moving)
            {
                _world.Bag.Remove(s);
                to.Add(s);
            }
        }
        _world.Touch();
    }

    // Fenêtres fermées toutes seules (chance par geste).
    private void MaybeSelfClose()
    {
        if (Fenetres.Any && _cfg.StashSelfCloseChance > 0 && _rng.NextDouble() < _cfg.StashSelfCloseChance)
        {
            Fenetres.Clear();
            Event("dépôt : fenêtres fermées", "le stash s'est fermé tout seul");
            Note("le stash s'est fermé tout seul (panne simulée)");
        }
    }

    // ---------- les gestes à l'écran (recopie de la fenêtre) ----------

    // Geste pendu (jeu figé) : rien ne revient avant que le moteur coupe (délai du geste).
    private async Task<bool> HangAsync(CancellationToken token)
    {
        if (_cfg.DepositHangChance <= 0 || _rng.NextDouble() >= _cfg.DepositHangChance)
        {
            return false;
        }
        Event("dépôt : geste pendu", "le jeu ne répond plus pendant le geste");
        await _skills.WaitAsync(TimeSpan.FromMinutes(2), token);
        return true;
    }

    private Task Pause(double seconds, CancellationToken token) => _skills.WaitAsync(TimeSpan.FromSeconds(seconds), token);

    private string Describe() => Fenetres.Any ? string.Join(", ", Fenetres.Windows().Select(w => w.French + (w.Active ? " (jaune)" : ""))) : "aucune fenêtre";

    private void Note(string text) => Log?.Invoke(LogLevel.Info, "Dépôt (écran simulé) : " + text);

    // MainWindow.EngineOpenStashAsync, HoverAndOpenStashAsync.
    private async Task<SkillResult> OpenAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        _bagRefused.Clear();
        _bagBroken = null;
        if (Fenetres.IsOpen(SimDepotFenetres.Stash))
        {
            Note("stash déjà ouvert");
            return SkillResult.Ok();
        }
        if (await CloseLeftoverAsync("ouvrir le stash", token) is { } left)
        {
            return left;
        }
        if (await HangAsync(token))
        {
            return SkillResult.Failed("geste pendu", canRetry: true);
        }
        // Survol, étiquette, M, marche jusqu'à la porte, fenêtres : 3 à 8 s.
        await Pause(3 + _rng.NextDouble() * 5, token);
        if (_world.Misses(_cfg.StashMissChance, "le Settlement Stash ne s'ouvre pas"))
        {
            return SkillResult.Failed("stash pas visible à l'écran", canRetry: true);
        }
        // Personnage au stash (M y fait marcher).
        _world.Me = _world.StashAt + (_world.Me - _world.StashAt) * (0.7 / Math.Max(0.7, _world.Me.DistanceTo(_world.StashAt)));
        if (_world.Cart.Held)
        {
            _world.Cart.Pos = _world.Me;
        }
        bool Near(P at) => SimVehicles.Hex(at, _world.Me) <= 15 && (_cfg.VehicleWindowMissingChance <= 0 || _rng.NextDouble() >= _cfg.VehicleWindowMissingChance);
        var cart = _world.Cart.Out && Near(_world.Cart.Pos);
        var goat = _world.Goat is { Out: true, Mounted: false } g && Near(g.Pos);
        Fenetres.Open(cart, goat, _rng, _cfg.WindowOverlapChance > 0 && _rng.NextDouble() < _cfg.WindowOverlapChance);
        if (_cfg.WindowOverlapChance > 0 && Fenetres.Windows().Any(w => StashScreen.Overlapping(w, Fenetres.Windows()) is not null))
        {
            Event("dépôt : fenêtres superposées", Describe());
        }
        _world.Touch();
        Note($"stash ouvert ({Describe()})");
        return SkillResult.Ok();
    }

    // MainWindow.CloseLeftoverDepositAsync : fenêtres d'un dépôt coupé, fermées avant tout autre geste. null = rien d'ouvert.
    public async Task<SkillResult?> CloseLeftoverAsync(string what, CancellationToken token)
    {
        if (!Fenetres.Any)
        {
            return null;
        }
        Event("dépôt : fenêtres restées ouvertes", $"{what} : {Describe()}");
        Note($"fenêtres restées ouvertes, fermées avant « {what} » ({Describe()})");
        var r = await CloseAsync(token);
        return r.IsOk ? null : SkillResult.Failed(r.Reason ?? "fenêtre du dépôt encore ouverte", canRetry: true) with { NotSent = true };
    }

    // MainWindow.EngineCloseDepositAsync : croix de chaque fenêtre du dépôt (StashScreen.NextToClose), jamais Échap.
    private async Task<SkillResult> CloseAsync(CancellationToken token)
    {
        for (var i = 0; i < 8; i++)
        {
            token.ThrowIfCancellationRequested();
            var windows = Fenetres.Windows();
            if (windows.Count == 0)
            {
                return SkillResult.Ok();
            }
            if (StashScreen.NextToClose(windows) is not { } next)
            {
                return SkillResult.Failed($"croix des fenêtres du dépôt toutes sous une autre fenêtre ({Describe()}) : aucun clic envoyé", canRetry: false);
            }
            Click(next.Cross);
            await Pause(0.4, token);
        }
        return SkillResult.Failed("fenêtres du dépôt encore ouvertes après 8 clics sur leur croix", canRetry: false);
    }

    // Un clic à l'écran : il tombe dans la fenêtre la plus en avant à cet endroit (jamais « dans le monde » ici : tout est dans les fenêtres).
    private void Click(ScreenRect r)
    {
        var (x, y) = (r.X + r.Width / 2, r.Y + r.Height / 2);
        if (Fenetres.At(x, y) is not { } w)
        {
            return;
        }
        var win = Fenetres.Window(w)!;
        var (cx, cy) = WindowFrames.CloseButton(win);
        if (Math.Abs(cx - x) <= 6 && Math.Abs(cy - y) <= 6)
        {
            Note($"croix de « {w} » cliquée");
            Fenetres.Close(w);
            return;
        }
        Fenetres.Touch(w);
    }

    // MainWindow.FaceStashAsync : le stash et la source deviennent les deux inventaires jaunes (StashFacingSteps).
    private async Task<(SkillResult Result, IReadOnlyList<OpenWindow> Windows)> FaceAsync(Func<string?, bool> source, string what, CancellationToken token)
    {
        var steps = new StashFacingSteps(source);
        var closed = 0;
        async Task<bool> Clear(IReadOnlyList<OpenWindow> windows, OpenWindow? blocked)
        {
            if (closed >= 2 || !await CloseInTheWayAsync(windows, source, blocked, token))
            {
                return false;
            }
            closed++;
            steps = new StashFacingSteps(source);
            return true;
        }
        while (true)
        {
            token.ThrowIfCancellationRequested();
            var windows = Fenetres.Windows();
            if (StashScreen.Single(windows, StashScreen.IsStash) is not { } stash)
            {
                return (SkillResult.Failed($"fenêtre du stash pas vue ({Describe()}) ; aucun transfert envoyé", canRetry: true), windows);
            }
            if (StashScreen.Single(windows, source) is not { } other)
            {
                if (await Clear(windows, null))
                {
                    continue;
                }
                return (SkillResult.Failed($"fenêtre « {what} » pas vue, ou cachée par une autre ({Describe()}) ; aucun transfert envoyé", canRetry: false), windows);
            }
            var step = steps.Next(windows);
            if (step == FacingStep.Ready)
            {
                return (SkillResult.Ok(), windows);
            }
            if (step == FacingStep.GiveUp)
            {
                return (SkillResult.Failed($"le stash et « {what} » ne sont pas les deux seules fenêtres visées (cadre jaune ; {Describe()}) : aucun transfert envoyé", canRetry: false), windows);
            }
            var w = step == FacingStep.ClickStash ? stash : other;
            // Titre caché par une fenêtre posée devant : la lecture de texte ne le lit pas.
            var title = SimDepotFenetres.TitleBox(w);
            if (Fenetres.HiddenAt(w.Title, title with { Width = 40 }))
            {
                return (SkillResult.Failed($"titre « {w.Title} » pas lu : aucun clic envoyé", canRetry: true), windows);
            }
            if (StashScreen.TitleClick(title, w, windows) is not { } spot)
            {
                if (await Clear(windows, w))
                {
                    continue;
                }
                return (SkillResult.Failed($"titre « {w.Title} » sous une autre fenêtre ({Describe()}) : aucun clic envoyé", canRetry: false), windows);
            }
            Click(spot);
            await Pause(0.4, token);
        }
    }

    // MainWindow.CloseInTheWayAsync.
    private async Task<bool> CloseInTheWayAsync(IReadOnlyList<OpenWindow> windows, Func<string?, bool> source, OpenWindow? blocked, CancellationToken token)
    {
        if (StashScreen.VehicleToClose(windows, source, blocked) is not { } way)
        {
            return false;
        }
        Note($"fermer {way.Window.French}, qui gêne");
        Click(way.Cross);
        await Pause(0.4, token);
        return true;
    }

    // StashScreen.Covering avec la preuve de l'image : ici, une fenêtre qui touche la cible gêne seulement si elle est DEVANT « owner ».
    private OpenWindow? Covering(ScreenRect target, OpenWindow owner, IReadOnlyList<OpenWindow> windows) =>
        StashScreen.Covering(target, owner, windows) is null ? null
        : windows.FirstOrDefault(o => o.Area != owner.Area && StashScreen.Covering(target, owner, [o]) is not null && Fenetres.InFront(o.Title, owner.Title));

    // MainWindow.EngineStoreAsync (véhicule) et EngineStoreBagAsync (sac).
    private async Task<SkillResult> StoreAsync(DepositMove move, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        MaybeSelfClose();
        if (await HangAsync(token))
        {
            return SkillResult.Failed("geste pendu", canRetry: true);
        }
        if (move.Source.Kind == SourceKind.Sac)
        {
            return await StoreBagAsync(move, token);
        }
        Func<string?, bool> rule = move.Source.Kind == SourceKind.Chariot ? StashScreen.IsCart : StashScreen.IsGoat;
        var title = move.Source.Kind == SourceKind.Chariot ? SimDepotFenetres.Cart : SimDepotFenetres.Goat;
        var what = move.Source.Label;
        var (faced, windows) = await FaceAsync(rule, what, token);
        if (!faced.IsOk)
        {
            return faced;
        }
        var again = StashScreen.Single(windows, rule)!;
        var button = SimDepotFenetres.TransferButton(again);
        if (Fenetres.HiddenAt(again.Title, button))
        {
            return SkillResult.Failed($"bouton TRANSFER du {what} pas lu : aucun clic envoyé", canRetry: false);
        }
        if (Covering(button, again, windows) is { } over)
        {
            if (await CloseInTheWayAsync(windows, rule, again, token))
            {
                return await StoreAsync(move, token);
            }
            return SkillResult.Failed($"bouton TRANSFER du {what} touché par {over.French} : aucun Transfer envoyé", canRetry: false);
        }
        await Pause(0.6, token);
        Click(button);
        if (!_world.Misses(_cfg.PileMissChance, $"TRANSFER du {what} sans effet"))
        {
            TransferVehicle(title, Fenetres.Target(title));
        }
        return SkillResult.Ok();
    }

    private async Task<SkillResult> StoreBagAsync(DepositMove move, CancellationToken token)
    {
        if (_bagBroken is { } broken)
        {
            return SkillResult.Failed($"sac : {broken} ; plus aucun clic dans le sac pendant ce dépôt", canRetry: false);
        }
        if (View.BagPockets is not { } bag)
        {
            return SkillResult.Failed("sac pas lu sur le serveur : aucun clic envoyé", canRetry: true);
        }
        if (BagPick.Pocket(bag, move.ItemId, move.IsCargo, _bagRefused, move.Keep) is not { } pocket)
        {
            return SkillResult.Failed(_bagRefused.Count > 0
                ? "sac : toutes les piles de cet objet ont déjà été refusées pendant ce dépôt ; aucun clic envoyé"
                : "sac : plus de pile de cet objet sur le serveur ; aucun clic envoyé", canRetry: false);
        }
        if (move.IsCargo && bag.CargoPockets != 1)
        {
            return SkillResult.Failed($"sac : {bag.CargoPockets} cases de cargo sur le serveur ; aucun clic envoyé", canRetry: false);
        }
        var (faced, windows) = await FaceAsync(StashScreen.IsInventory, "INVENTORY", token);
        if (!faced.IsOk)
        {
            return faced;
        }
        // Souris sur un coin vide du sac, image neuve.
        await Pause(0.3, token);
        windows = Fenetres.Windows();
        if (StashScreen.Single(windows, StashScreen.IsStash) is null)
        {
            return SkillResult.Failed($"fenêtre du stash pas vue ({Describe()}) ; aucun clic envoyé", canRetry: true);
        }
        if (!StashScreen.StashFacing(windows, StashScreen.IsInventory))
        {
            return SkillResult.Failed($"le stash et le sac ne sont plus les deux seules fenêtres visées (cadre jaune ; {Describe()}) : aucun clic envoyé", canRetry: true);
        }
        var inventory = StashScreen.Single(windows, StashScreen.IsInventory)!;
        if (View.BagPockets is not { } now)
        {
            return SkillResult.Failed("sac pas lu sur le serveur : aucun clic envoyé", canRetry: true);
        }
        bag = now;
        // Cases pleines à l'écran (le jeu, sans retard) = poches pleines lues sur le serveur (peut-être en retard).
        var screen = BagLayoutNow();
        var mismatches = Enumerable.Range(0, bag.ItemPockets).Where(i => (screen.Pockets[i].Contents is not null) != (bag.Pockets[i].Contents is not null)).ToList();
        if (mismatches.Count > 0)
        {
            return SkillResult.Failed($"cases du sac à l'écran ≠ serveur (case(s) n° {string.Join(", ", mismatches.Select(i => i + 1))}) : aucun clic envoyé", canRetry: true);
        }
        if (BagPick.Pocket(bag, move.ItemId, move.IsCargo, _bagRefused, move.Keep) is not { } target)
        {
            return SkillResult.Failed("sac : plus de pile de cet objet sur le serveur ; aucun clic envoyé", canRetry: false);
        }
        pocket = target;
        var cell = SimDepotFenetres.BagCell(inventory, pocket, bag.ItemPockets, move.IsCargo);
        if (Covering(cell, inventory, windows) is { } over)
        {
            if (await CloseInTheWayAsync(windows, StashScreen.IsInventory, inventory, token))
            {
                return await StoreBagAsync(move, token);
            }
            return SkillResult.Failed($"case n° {pocket + 1} du sac touchée par {over.French} : aucun clic envoyé", canRetry: false);
        }
        var single = BagPick.OnlyThisPile(bag, move.ItemId, move.IsCargo, move.Keep);
        await Pause(0.5, token);
        var before = View.BagPockets!;
        // Le clic : fenêtre bougée entre l'image et le clic (rare) : il tombe sur la case voisine.
        var hit = pocket;
        if (_cfg.NeighborClickChance > 0 && _rng.NextDouble() < _cfg.NeighborClickChance)
        {
            hit = pocket + (pocket % SimDepotFenetres.BagColumns == SimDepotFenetres.BagColumns - 1 || pocket > 0 && _rng.Next(2) == 0 ? -1 : 1);
            Event("dépôt : clic sur la case voisine", $"case n° {hit + 1} au lieu de {pocket + 1}");
        }
        if (Fenetres.IsOpen(SimDepotFenetres.Bag))
        {
            Click(SimDepotFenetres.BagCell(inventory, Math.Max(0, hit), bag.ItemPockets, move.IsCargo));
            if (!_world.Misses(_cfg.PileMissChance, "une pile ne part pas dans le stash"))
            {
                ClickBag(hit, !single);
            }
        }
        // Preuve sur le serveur (3 s au plus).
        var outcome = BagClickOutcome.Unchanged;
        for (var t = 0; t < 12; t++)
        {
            await Pause(0.25, token);
            if (View.BagPockets is { } after && (outcome = BagPick.Compare(before, after, pocket)) != BagClickOutcome.Unchanged)
            {
                break;
            }
        }
        switch (outcome)
        {
            case BagClickOutcome.Moved:
                return SkillResult.Ok();
            case BagClickOutcome.OtherChanged:
                _bagBroken = $"Maj + clic sur la case n° {pocket + 1}, mais c'est une autre poche qui s'est vidée (ordre des cases à revoir)";
                return SkillResult.Failed(_bagBroken, canRetry: false);
            default:
                _bagRefused.Add(pocket);
                return SkillResult.Failed($"pile de la case n° {pocket + 1} pas partie du sac", canRetry: true);
        }
    }

    public sealed class DepositGestures(SimDepot d) : IDepositSkills
    {
        // Dernier trajet en ville (AppDepositSkills.GoToAsync) : le vrai long trajet, chariot garé au stash.
        public Task<SkillResult> GoToAsync(ServerPosition target, double within, CancellationToken token) =>
            d._skills.Trip.TravelToAsync(new TravelTarget("Settlement Stash", target) { ParkAtStash = true }, token);

        // AppDepositSkills.BringCartAsync.
        public Task<SkillResult> BringCartAsync(CancellationToken token) =>
            LongTrip.ParkedAt(((IWorldView)d._world).Cart, d._world.StashAt.Server)
                ? GoToAsync(d._world.StashAt.Server, DepositProcedure.ReachTiles, token)
                : d._skills.Keeper.EnsureCartNearAsync(token);

        public Task<SkillResult> OpenStashAsync(StashSite site, CancellationToken token) => d.OpenAsync(token);

        public Task<SkillResult> StoreAsync(DepositMove move, CancellationToken token) => d.StoreAsync(move, token);

        public Task<SkillResult> CloseAsync(CancellationToken token) => d.CloseAsync(token);
    }
}

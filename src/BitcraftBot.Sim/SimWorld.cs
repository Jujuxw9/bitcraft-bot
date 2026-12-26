using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Sim;

// Le monde inventé : arbres, personnage, chariot, chèvre, sac, Riverwood, ennemis et pannes. Le temps n'avance que par
// Advance (appelé par l'attente injectée du moteur, ou par le lanceur entre deux tâches). Un seul fil à la fois.
// Positions en cases de l'écran (E, N) ; le serveur les donne ×3 (ServerPosition).
public sealed class SimWorld : IWorldView, IActionGate
{
    public const ulong PlayerId = 1;
    public const ulong CartId = 900;
    public const ulong GoatId = 901;
    public const int LogItem = 1102;      // tronc T2 (cargaison)
    public const int OtherLogItem = 1103; // tronc d'un autre palier
    public const int BarkItem = 3001;
    public const int SapItem = 3002;
    public const int SeedItem = 3003;
    public const int ResinItem = 3004;

    // Maximum d'une pile dans une case de 6 000 (volume des objets, BitJita) : écorce 120, sève 60, graine 600, résine 12.
    // Volume d'un objet (BitJita /api/items) : écorce 120, sève 60, graine 600, résine 12 ; nourriture et autres : à vérifier.
    public int VolumeOf(int item) => item switch
    {
        BarkItem => 120,
        SapItem => 60,
        SeedItem => 600,
        ResinItem => 12,
        _ when SimHarvest.IsPicked(item) => 120,
        _ => 6000 / Math.Max(1, item == FoodItem ? 20 : _cfg.StackMax),
    };

    // Settlement Stash : cases d'objets et de cargo de 60 000 000 de volume (BitJita /api/buildings, 985246037).
    public bool AddToStash(int item, int qty)
    {
        var max = _cfg.StashSlotVolume / VolumeOf(item);
        foreach (var st in Stash.Where(x => x.Item == item && x.Qty < max))
        {
            var put = Math.Min(qty, max - st.Qty);
            st.Qty += put;
            qty -= put;
        }
        while (qty > 0 && Stash.Count < _cfg.StashSlots)
        {
            var put = Math.Min(qty, max);
            Stash.Add(new Stack(item, put));
            qty -= put;
        }
        return qty == 0;
    }

    public int StackOf(int item) => item == FoodItem ? 20 : !_cfg.GameYields ? _cfg.StackMax : item switch
    {
        BarkItem => 50,
        SapItem => 100,
        SeedItem => 10,
        ResinItem => 500,
        _ when SimHarvest.IsPicked(item) => 50,
        _ => _cfg.StackMax,
    };
    public const int FoodItem = 4001;
    public const int AxeItem = 5001;
    public const int SawItem = 5002;
    public const int KnifeItem = 5003;
    public static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(250);

    public static bool IsFood(int id) => id == FoodItem;
    public static bool IsTool(int id) => id is AxeItem or SawItem or KnifeItem;

    private readonly SimConfig _cfg;

    public SimConfig Config => _cfg;
    private readonly Random _rng;
    // Tirage à part pour les gestes ratés : le reste de la nuit garde le même hasard.
    private readonly Random _gestureRng;
    private PlayerSnapshot? _snapshot;
    private bool _dirty = true;
    private CartInfo? _goatInfo;
    private CartInfo? _cartInfo;
    private long _extractStamp;

    public SimWorld(SimConfig cfg)
    {
        _cfg = cfg;
        _rng = new Random(cfg.Seed);
        _gestureRng = new Random(cfg.Seed * 104_729 + 5);
        _regrowRng = new Random(cfg.Seed * 7_919 + 11);
        Now = cfg.Start;
        // Relief : son propre tirage, pour ne pas changer les nuits sans relief.
        var relief = new Random(cfg.Seed * 7919 + 17);
        _reliefPhase = relief.NextDouble() * Math.PI * 2;
        _reliefShift = relief.NextDouble();
        var a = relief.NextDouble() * Math.PI * 2;
        _reliefDir = new P(Math.Cos(a), Math.Sin(a));
        ReliefReadAt = cfg.Relief ? cfg.Start + TimeSpan.FromSeconds(relief.NextDouble() * cfg.ReliefDelayMax.TotalSeconds) : cfg.Start;
        BuildMap();
        if (cfg.Relief)
        {
            var tier = Trees.Where(t => t.Tier == cfg.Tier && !t.Planted).ToList();
            var flat = tier.Count(t => RiseAround(t.Pos) < 5);
            if (Environment.GetEnvironmentVariable("SIM_RELIEF") is not null)
            {
                Console.Error.WriteLine($"relief graine {cfg.Seed} : {flat}/{tier.Count} plats, relief lu à {ReliefReadAt:HH:mm:ss}");
            }
            Tally.Events.Add((Now, "relief", $"{flat} arbres T{cfg.Tier} sur du plat sur {tier.Count} ({100.0 * flat / Math.Max(1, tier.Count):0} %), relief lu à {ReliefReadAt:HH:mm:ss}"));
        }
        Me = cfg.StartAtBase ? StashAt + new P(1.5, 1) : Forests[0] + new P(2, -ForestOffset());
        Me = PlaceAtStart(Me);
        Cart = new SimCart(cfg.Place == StartPlace.LoinDuChariot ? FarFrom(Me) : Me + new P(1, 0), cfg.CartSlots, cfg.SlotCapacity);
        for (var i = 0; i < cfg.CartLogsAtStart; i++)
        {
            Cart.Add(LogItem);
        }
        if (cfg.GoatOwned)
        {
            Goat = new SimGoat(Me + new P(-1, 0), cfg.GoatSlots, cfg.GoatCargoSlots, cfg.GoatSlotCapacity > 0 ? cfg.GoatSlotCapacity : cfg.SlotCapacity) { Out = false };
        }
        Bag.Add(new Stack(AxeItem, 1));
        Bag.Add(new Stack(SawItem, 1));
        Bag.Add(new Stack(KnifeItem, 1));
        for (var left = cfg.FoodAtStart; left > 0; left -= 20)
        {
            Bag.Add(new Stack(FoodItem, Math.Min(20, left)));
        }
        if (cfg.PrefillBag)
        {
            // Sac presque plein au départ (3 cases libres) et chariot à moitié plein.
            for (var i = 0; Bag.Count < cfg.BagSlots - 3; i++)
            {
                Bag.Add(new Stack(BarkItem + 10 * (i % 4) + 1000 * (i / 4 + 1), 1));
            }
            for (var i = 0; i < cfg.SlotCapacity * cfg.CartSlots / 2 + 50; i++)
            {
                Cart.Add(LogItem);
            }
        }
        SignInAt = Now;
        // Sans cela, 30 min « sans action » étaient déjà passées au lancement : chaque nuit commençait par une fausse déconnexion.
        LastActivity = Now;
        // Cases déjà prises dans le stash (35 sur 64 sur la capture de Julien du 21/12).
        for (var i = 0; i < cfg.StashPrefilled; i++)
        {
            Stash.Add(new Stack(9000 + i, 1));
        }
    }

    private double ForestOffset() => _cfg.ForestRadius + 2;

    // ---------- état ----------
    public DateTimeOffset Now { get; private set; }
    public P Me { get; set; }
    public P? Dest { get; private set; }
    public double Speed { get; private set; }
    public double Stamina { get; private set; } = 100;
    public double Satiation { get; private set; } = 80;
    public double HealthPts { get; private set; } = 100;
    public bool Down { get; private set; }

    // Mort comme dans la fenêtre du bot (MainWindow.Events.cs, même règle DeathRule) : hors du cycle, arrêt de sécurité qui reste posé.
    private DateTimeOffset _downAt;
    private DateTimeOffset? _protectedAt;
    public string? DeathHalt { get; private set; }

    // 25/12 : blocage des gestes posé par la fenêtre (ActionController.Halt, HaltKind.Blocage), pas un arrêt de sécurité : premier coup bloquant.
    public string? BlockHalt { get; set; }

    // Attente d'une relance du cycle (MainWindow.Restart.cs, _restartPending) : une mort y appartient au cycle, le jeu déconnecte l'inactif.
    public bool WaitingRestart { get; set; }

    // Lecteur du bot fermé pour de bon : instantané figé jusqu'à une nouvelle connexion (NightRunner).
    public bool LinkClosed { get; set; }
    public DateTimeOffset? ServerDownUntil { get; set; }
    public bool ServerDown => ServerDownUntil is { } u && Now < u;

    // Voile « Signed out » du jeu, à quitter par son bouton avant l'écran de connexion.
    public bool SignedOutVeil { get; set; }

    // Le jeu est revenu en jeu tout seul (NightRunner tient les heures en ligne).
    public Action? GameCameBack { get; set; }

    private void OnDeath()
    {
        _downAt = Now;
        // Jeu (player_death.rs) : la mort fait descendre du chariot ou de la chèvre.
        Cart.Held = false;
        if (Goat is { } mount)
        {
            mount.Mounted = false;
        }
        Dest = null;
        _onArrive = null;
        var ev = new PlayerEvent(PlayerEventKind.Death, "", "Personnage mort", StopsBot: true);
        if (DeathRule.StopsBot(ev, (FaultsOn || WaitingRestart) && _cfg.CycleHandlesDeath))
        {
            DeathHalt = "serveur : personnage mort";
        }
    }
    public List<SimTree> Trees { get; } = [];
    public List<P> Forests { get; } = [];
    public List<Rect> Water { get; } = [];
    public P Riverwood { get; private set; }
    public P StockpileAt => Riverwood + new P(2, 0);
    public P StashAt => Riverwood + new P(-2, 0);
    public SimCart Cart { get; }
    public SimGoat? Goat { get; }

    // Maj+B pressées, et fois où la chèvre a été montée au lieu du chariot.
    public int BoardKeys { get; set; }

    public int GoatMounts { get; set; }
    public List<Stack> Bag { get; } = [];
    public int BagSlots => _cfg.BagSlots;
    public List<GroundBag> GroundBags { get; } = [];
    public Dictionary<int, int> Stockpile { get; } = [];
    public List<Stack> Stash { get; } = [];
    public int StashSlots => _cfg.StashSlots;

    // Coupe en cours (action « Extract » du serveur).
    public SimTree? Cutting { get; private set; }
    private DateTimeOffset _nextHit;
    private DateTimeOffset? _restUntil;
    // Dernière baisse d'endurance : le jeu ne la remonte que 3 s entières après (player_regen_agent.rs).
    private DateTimeOffset _staminaDroppedAt = DateTimeOffset.MinValue;
    private static readonly TimeSpan StaminaRegenDelay = TimeSpan.FromSeconds(3);
    // « Reprise des récoltes » de la fenêtre (HarvestResume, allumée d'office, demandée par Preflight) : arbre à reprendre, heure du M.
    private SimTree? _appResumeTree;
    private DateTimeOffset? _appResumeAt;
    private DateTimeOffset? _staminaStopAt;
    private readonly Random _regrowRng;
    private ExtractInfo? _lastExtract;

    // Pannes.
    public DateTimeOffset? TroubleUntil { get; set; }
    public string? TroubleText { get; set; }
    public string? UnknownWindow { get; set; }

    // Annonce du serveur (AdminBroadcast) : voile plein écran avec un seul bouton « Okay ».
    public const string Announcement = "message du serveur";
    public bool CartStuckNextTrip { get; set; }
    private (ulong Id, DateTimeOffset Until)? _ghost;
    // Dernière action du personnage (marche, coup, repas) : le jeu déconnecte après AfkLimit sans rien (hypothèse : 30 min).
    public DateTimeOffset LastActivity { get; set; }
    public static readonly TimeSpan AfkLimit = TimeSpan.FromMinutes(30);
    private SimRival? _rival;
    private DateTimeOffset? _lagUntil;
    private double _lagSec;
    private DateTimeOffset _snapshotAt;
    public DateTimeOffset? UnknownWindowUntil { get; set; }
    public bool SignedIn { get; set; } = true;
    public DateTimeOffset? DisconnectedAt { get; set; }
    public DateTimeOffset SignInAt { get; set; }
    public SimEnemy? Enemy { get; set; }
    public bool StuckNextWalk { get; set; }
    public bool HangNextWalk { get; set; }

    // Gestes en cours (complétés par Advance).
    private Action? _onArrive;
    private (DateTimeOffset At, Action Act)? _timer;
    // Événements du monde (rafales), à part du minuteur des gestes.
    private readonly List<(DateTimeOffset At, Action Act)> _events = [];

    // Compteurs du bilan (vérité du monde, pas ce que dit le bot).
    public SimTally Tally { get; } = new();

    // ---------- IWorldView / IActionGate ----------
    public PlayerSnapshot? Snapshot
    {
        get
        {
            // Jeu planté (QuietSignOut) : le lecteur du bot vit, il voit le personnage sorti et sa coupe annulée.
            if (!SignedIn && !QuietSignOut || LinkClosed)
            {
                return _snapshot; // instantané figé : le serveur ne nous parle plus
            }
            if (_lagUntil is { } lu && Now < lu && _snapshot is not null && Now - _snapshotAt < TimeSpan.FromSeconds(_lagSec))
            {
                return _snapshot; // serveur lent : données en retard, sans panne signalée
            }
            if (_dirty || _snapshot is null || _lagUntil is { } l2 && Now < l2)
            {
                _snapshotAt = Now;
                _snapshot = Build();
                _cartInfo = BuildCart();
                _goatInfo = BuildGoat();
                _dirty = false;
            }
            return _snapshot;
        }
    }

    public string? Trouble => LinkClosed ? "lecteur arrêté : liaison terminée" : !SignedIn && !QuietSignOut ? "déconnecté du serveur" : TroubleUntil is { } u && Now < u ? TroubleText ?? "lecture du serveur en retard" : null;

    // Comme la fenêtre (VehicleRule.WorldGoat), même lecture que le chariot.
    CartInfo? IWorldView.Goat
    {
        get
        {
            _ = Snapshot;
            return _goatInfo;
        }
    }

    CartInfo? IWorldView.Cart
    {
        get
        {
            _ = Snapshot;
            return _cartInfo;
        }
    }

    // Carte gardée (ResourceMemory) : arbres vivants vus à 120 cases au plus, hors de la zone lue.
    public IReadOnlyList<NearbyResource> Remembered => Trees.Where(t => t.Alive && t.Pos.DistanceTo(Me) is > 40 and <= 120)
        .Select(t => Resource(t)).ToList();

    // Arbres abattus qui repoussent, avec l'heure de retour.
    // Comme ResourceMemory : l'heure ANNONCÉE (données du jeu), oubliée 15 min après (RegrowGrace) si l'arbre n'est pas revenu.
    public IReadOnlyList<(NearbyResource Resource, DateTime ReturnsAt)> Regrowing => Trees.Where(t => !t.Alive && t.AnnouncedAt is { } at && Now <= at + ResourceMemory.RegrowGrace)
        .Select(t => (Resource(t), t.AnnouncedAt!.Value.UtcDateTime)).ToList();

    // Petits objets apparus autour des arbres frappés (jeu 1.1), avec leur heure de disparition.
    private readonly List<(P Pos, int Id, DateTimeOffset Until)> _spawned = [];

    // Objets posés tels que le bot les lit : ceux de Julien, plus les objets apparus que la règle du bot (HarvestDrops) n'écarte pas.
    private IEnumerable<ServerPosition> PlacedAround(SimTree t, bool seenByBot) => Trees.Where(o => o.Planted && o != t).Select(o => o.Pos.Server)
        .Concat(seenByBot ? _spawned.Where(s => s.Until > Now && !BitcraftBot.Server.World.HarvestDrops.IsDrop(s.Id)).Select(s => s.Pos.Server) : []);

    private NearbyResource Resource(SimTree t) => Resource(t, true);

    // 25/12 : arbres vivants connus autour d'un point (onglet Nuit : lus en direct et gardés en mémoire, MainWindow.ReadNightTrees).
    public IReadOnlyList<NearbyResource> TreesAround(P center, double radius) =>
        Trees.Where(t => t.Alive && t.Pos.DistanceTo(center) <= radius).Select(t => Resource(t)).ToList();

    // seenByBot faux : la vérité du monde (objets de Julien seulement).
    private NearbyResource Resource(SimTree t, bool seenByBot) =>
        new(t.Id, t.ResourceId, t.Name, t.Tier, t.Tag, t.Pos.Server, t.Pos.Server.DistanceTo(Me.Server))
        {
            Health = t.Health,
            MaxHealth = t.MaxHealth,
            ScreenDistance = t.Pos.DistanceTo(Me),
            Planting = BitcraftBot.Server.World.WildTrees.PlantingAround(t.Pos.Server, PlacedAround(t, seenByBot)),
        };

    // Roches : petits objets apparus en frappant (extract.rs, spawned_placeables), données du jeu (SimHarvest). Le bois garde ses
    // réglages (SpawnPerDamage) : rien ne change pour lui.
    private readonly List<(int Placeable, P Pos, DateTimeOffset Until)> _drops = [];

    private void SpawnRockDrops(SimTree tree, int dmg)
    {
        if (tree.Kind != HarvestKind.Pierre)
        {
            return;
        }
        foreach (var (placeable, chance, life) in SimHarvest.Drops(tree))
        {
            if (_rng.NextDouble() < Math.Min(1, chance * dmg))
            {
                var a = _rng.NextDouble() * Math.PI * 2;
                var r = (1 + _rng.NextDouble() * 2) / 3;
                _drops.Add((placeable, tree.Pos + new P(Math.Cos(a) * r, Math.Sin(a) * r), Now + life));
                Tally.Spawned++;
            }
        }
    }

    public bool InventoryFullSeen(DateTimeOffset since) => InventoryFullAt is { } at && at >= since;

    public DateTimeOffset? InventoryFullAt { get; private set; }

    public string? SafetyHalt => DeathHalt ?? (UnknownWindow is { } w ? $"fenêtre inconnue à l'écran ({w})" : null);

    // ---------- carte ----------
    private void BuildMap()
    {
        ulong id = 10_000;
        var start = new P(0, 0);
        for (var f = 0; f < _cfg.Forests; f++)
        {
            var angle = f == 0 ? 0 : (f - 1) * Math.PI * 2 / Math.Max(1, _cfg.Forests - 1) + _rng.NextDouble() * 0.5;
            var c = f == 0 ? start : start + new P(Math.Cos(angle) * _cfg.ForestSpacing, Math.Sin(angle) * _cfg.ForestSpacing);
            Forests.Add(c);
            for (var t = 0; t < _cfg.TreesPerForest; t++)
            {
                var r = Math.Sqrt(_rng.NextDouble()) * _cfg.ForestRadius;
                var a = _rng.NextDouble() * Math.PI * 2;
                var pos = c + new P(Math.Cos(a) * r, Math.Sin(a) * r);
                var tier = _rng.NextDouble() < _cfg.OtherTierShare ? (_cfg.Tier == 1 ? 2 : _cfg.Tier - 1) : _cfg.Tier;
                var young = _rng.NextDouble() < _cfg.YoungShare;
                young &= _cfg.Kind == HarvestKind.Bois;
                var tree = new SimTree(id, tier, young, pos, young ? _cfg.YoungHealth : _cfg.MatureHealth, null, _cfg.Kind);
                Trees.Add(SimHarvest.Of(tree) is { } facts ? new SimTree(id, tier, young, pos, facts.Health, null, _cfg.Kind) : tree);
                id++;
            }
        }
        // Riverwood au sud-est, route droite ; une mare d'eau profonde au milieu de la route.
        Riverwood = start + new P(_cfg.DepositDistance * 0.8, -_cfg.DepositDistance * 0.6);
        for (var i = 0; i < _cfg.PlantedNearStash; i++)
        {
            var a = _rng.NextDouble() * Math.PI * 2;
            var r = 3 + _rng.NextDouble() * 6;
            string[] kinds = ["Fertile Pine Tree Sapling", "Fertile Pine Tree", "Fertile Mature Pine Tree", "Planted Pine Tree", "Fully Grown Pine Tree"];
            var kind = kinds[i % kinds.Length];
            Trees.Add(new SimTree(id++, _cfg.Tier, false, Riverwood + new P(Math.Cos(a) * r, Math.Sin(a) * r), kind.Contains("Mature") ? 80_000 : 3090, kind));
        }
        if (_cfg.WaterOnRoute)
        {
            var mid = (start + Riverwood) * 0.5;
            Water.Add(new Rect(mid.E - 6, mid.N - 6, mid.E + 6, mid.N + 6));
            // Pas d'arbre dans la mare ni sur sa rive (2 cases) : un arbre n'y pousse pas, et le bot n'y irait pas à pied.
            Trees.RemoveAll(t => Water.Any(w => t.Pos.E > w.E1 - 2 && t.Pos.E < w.E2 + 2 && t.Pos.N > w.N1 - 2 && t.Pos.N < w.N2 + 2));
        }
    }

    // Départs variés (24/12). Tirage à part : le reste de la nuit garde le même hasard.
    private P PlaceAtStart(P usual)
    {
        var rng = new Random(_cfg.Seed * 6151 + 3);
        bool Free(P p) => !InDeepWater(p) && Walkable(p, usual);
        P Best(Func<P, double> score, double radius)
        {
            var spots = Enumerable.Range(0, 60).Select(_ => usual + new P((rng.NextDouble() * 2 - 1) * radius, (rng.NextDouble() * 2 - 1) * radius)).Where(Free).ToList();
            return spots.Count == 0 ? usual : spots.MinBy(score);
        }
        switch (_cfg.Place)
        {
            case StartPlace.EnForet:
                return Free(Forests[0]) ? Forests[0] : usual;
            case StartPlace.EnPente:
                return Best(p => -RiseAround(p), 20);
            case StartPlace.BordDeLeau when Water.Count > 0:
                var w = Water[0];
                return Best(p => new P(Math.Clamp(p.E, w.E1, w.E2), Math.Clamp(p.N, w.N1, w.N2)).DistanceTo(p), 40);
            case StartPlace.ArbresPlantes:
                // La première forêt devient le verger de Julien : arbres plantés à 2 à 6 cases, quelques sauvages au milieu (trop près d'eux
                // pour être coupés), une mare profonde à côté.
                var at = Forests[0];
                Trees.RemoveAll(t => !t.Planted && t.Pos.DistanceTo(at) < _cfg.ForestRadius + 4);
                ulong id = 90_000;
                string[] kinds = ["Fertile Pine Tree", "Fully Grown Pine Tree", "Planted Pine Tree"];
                for (var i = 0; i < 9; i++)
                {
                    var a = i * Math.PI * 2 / 9;
                    var planted = at + new P(Math.Cos(a), Math.Sin(a)) * (2 + rng.NextDouble() * 4);
                    Trees.Add(new SimTree(id++, _cfg.Tier, false, planted, 3090, kinds[i % kinds.Length]));
                    if (i % 3 != 2)
                    {
                        Trees.Add(new SimTree(id++, _cfg.Tier, i % 2 == 0, planted + new P(Math.Cos(a), Math.Sin(a)) * 1.5, i % 2 == 0 ? _cfg.YoungHealth : _cfg.MatureHealth));
                    }
                }
                Water.Add(new Rect(at.E - 14, at.N - 4, at.E - 9, at.N + 4));
                return at;
            default:
                return usual;
        }
    }

    // Chariot laissé à 25 à 45 cases, sur un sol joignable à pied.
    private P FarFrom(P me)
    {
        var rng = new Random(_cfg.Seed * 6151 + 4);
        for (var i = 0; i < 100; i++)
        {
            var a = rng.NextDouble() * Math.PI * 2;
            var p = me + new P(Math.Cos(a), Math.Sin(a)) * (25 + rng.NextDouble() * 20);
            if (!InDeepWater(p) && Walkable(me, p))
            {
                return p;
            }
        }
        return me + new P(1, 0);
    }

    // Même eau que le relief lu par le bot (cases entières), pour que la vérité du monde et la carte du bot concordent.
    public bool InDeepWater(P p) => TerrainCell(CellOf(p).E, CellOf(p).N) is { } c && c.Water > c.Elevation;

    // Case où se trouve un point : l'arrondi du jeu, comme le bot.
    private static (int E, int N) CellOf(P p) => BitcraftBot.Server.World.PathCheck.CellOf(p.E, p.N);

    private int HeightAt(P p) => Height(CellOf(p).E, CellOf(p).N);

    // Jeu (22/12) : la chèvre qui suit repart quand elle est à plus de 3 petites cases et s'arrête à 2 petites cases du joueur.
    public void FollowGoat(SimGoat g)
    {
        if (SimVehicles.Hex(g.Pos, Me) <= 3 || GoatHeld?.Invoke() == true)
        {
            return;
        }
        var away = g.Pos - Me;
        g.Pos = Me + (away.Length < 0.01 ? new P(0, -1) : away * (1 / away.Length)) * (2.0 / 3);
    }

    // Relief d'une grande case (E, N) pour PathCheck / HexPathfinder : sol plat, eau profonde si la case touche une mare
    // (prudent : une case à moitié dans l'eau compte comme de l'eau).
    public (short Elevation, short Water)? TerrainCell(int e, int n)
    {
        var h = Height(e, n);
        var (ce, cn) = BitcraftBot.Server.World.PathCheck.CenterOf(e, n);
        return Water.Any(w => ce + 0.5 > w.E1 && ce - 0.5 < w.E2 && cn + 0.5 > w.N1 && cn - 0.5 < w.N2)
            ? (h, (short)(h + BitcraftBot.Server.World.PathCheck.SwimDepth + 2)) : (h, h);
    }

    // Relief lu par le bot : rien avant ReliefReadAt (lecture du relief en retard au départ, SUPPOSÉ 0 à 3 min après la connexion).
    public (short Elevation, short Water)? BotTerrainCell(int e, int n) => Now >= ReliefReadAt ? TerrainCell(e, n) : null;

    public DateTimeOffset ReliefReadAt { get; set; }

    // Comme la fenêtre (MainWindow.Engine.cs, TerrainAround) : le lecteur existe, mais ses cases restent inconnues tant que le
    // relief n'est pas lu.
    public Func<int, int, (short Elevation, short Water)?>? TerrainAround(double east, double north, double radius) => BotTerrainCell;

    // ---------- relief (22/12, profils sur « objectif ») ----------
    // Mesure de Julien (carte du PC, T4 sauvages à moins de 150 cases du stash) : 13 % gardés (écart < 5 dans ± 2 cases), 77 % écartés
    // pour la pente, 7 % pour l'eau ; écarts avec des pics à 0, 7-9 et 16. Modèle : collines en pente douce (on y marche), plus des
    // falaises de 16 par endroits (on n'y grimpe pas). Formes et tailles INVENTÉES, réglées pour retrouver ces proportions ; base de
    // Riverwood aplanie (rayon 10, raccord jusqu'à 40).
    // Point joignable à pied depuis from, sans nage ni escalade, sur le vrai relief (mêmes règles que HexPathfinder), à 60 cases au plus.
    private bool Walkable(P from, P to)
    {
        var start = ((int)Math.Floor(from.E), (int)Math.Floor(from.N));
        var goal = ((int)Math.Floor(to.E), (int)Math.Floor(to.N));
        var seen = new HashSet<(int, int)> { start };
        var queue = new Queue<(int E, int N)>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            if (BitcraftBot.Engine.HexPathfinder.Distance(c, goal) <= 1)
            {
                return true;
            }
            foreach (var nb in BitcraftBot.Engine.HexPathfinder.Neighbors(c.E, c.N))
            {
                if (Math.Abs(nb.E - start.Item1) > 60 || Math.Abs(nb.N - start.Item2) > 60 || !seen.Add(nb)
                    || BitcraftBot.Engine.HexPathfinder.StepRefusal(TerrainCell(c.E, c.N), TerrainCell(nb.E, nb.N), false) is not null)
                {
                    continue;
                }
                queue.Enqueue(nb);
            }
        }
        return false;
    }

    private short Height(int e, int n)
    {
        if (!_cfg.Relief)
        {
            return 0;
        }
        var key = (e, n);
        if (_heights.TryGetValue(key, out var cached))
        {
            return cached;
        }
        // Base aplanie : plat jusqu'à 10 cases du centre de Riverwood, puis hauteur mêlée à celle du relief jusqu'à 40 cases
        // (sans marche artificielle au bord de la base).
        var (he, hn) = BitcraftBot.Server.World.PathCheck.CenterOf(e, n);
        var here = new P(he, hn);
        var k = Math.Clamp((Riverwood.DistanceTo(here) - 10) / 30, 0, 1);
        var height = k >= 1 ? Smooth(here.E, here.N) + Cliff(here.E, here.N) : Smooth(Riverwood.E, Riverwood.N) * (1 - k) + Smooth(here.E, here.N) * k;
        var v = (short)Math.Round(height);
        _heights[key] = v;
        return v;
    }

    // Relief adouci (moyenne sur 3 × 3 cases).
    private double Smooth(double x, double y)
    {
        var sum = 0.0;
        for (var a = -1; a <= 1; a++)
        {
            for (var b = -1; b <= 1; b++)
            {
                sum += RawHeight(x + a, y + b);
            }
        }
        return sum / 9;
    }

    // Falaises : bandes où le relief saute de 16 d'un coup, seulement par endroits.
    private double Cliff(double x, double y)
    {
        var g = Math.Sin(x / 41.0 - _reliefPhase) + Math.Cos(y / 37.0 + _reliefPhase);
        return Math.Sin(x / 13.0 + y / 11.0 + _reliefPhase) > 0.3 && g > 0.8 ? 16 : 0;
    }

    private double RawHeight(double x, double y)
    {
        // Réglé hors ligne (échelle 1,6) : ≈ 15 % d'arbres sur du plat (9 à 24 % selon la graine), pic d'écart à 8-9, ≈ 1 % de marches ≥ 5.
        var f = _reliefShift + 1.6 * (0.1 * x * _reliefDir.E + 0.1 * y * _reliefDir.N + 1.6 * Math.Sin(x / 23.0 + _reliefPhase) * Math.Cos(y / 29.0 - _reliefPhase)
            + 0.9 * Math.Sin((x + y) / 17.0 + 2 * _reliefPhase));
        // Pentes continues (≈ 2 par case, 3,5 au plus) : c'est ce que dit la mesure (écarts surtout de 7 à 9 sur ± 2 cases, 77 %
        // écartés). Des terrasses à rampes raides faisaient des murs de 5 par case que la vraie carte n'a pas (essai du 22/12).
        return 8 * f;
    }

    private readonly Dictionary<(int, int), short> _heights = [];
    private double _reliefPhase;
    private double _reliefShift;
    private P _reliefDir = new(1, 0);

    // Écart de hauteur dans ± 2 cases autour d'un arbre (même mesure que ZoneCircuit.Measure, vérité du monde).
    public int RiseAround(P p)
    {
        var (e0, n0) = BitcraftBot.Server.Aim.WorldGeometry.CellOfFixed(p.Server);
        int min = int.MaxValue, max = int.MinValue;
        for (var de = -2; de <= 2; de++)
        {
            for (var dn = -2; dn <= 2; dn++)
            {
                var h = Height(e0 + de, n0 + dn);
                min = Math.Min(min, h);
                max = Math.Max(max, h);
            }
        }
        return max - min;
    }

    // ---------- temps ----------
    public void Advance(TimeSpan by)
    {
        var end = Now + by;
        while (Now < end)
        {
            var step = end - Now < Tick ? end - Now : Tick;
            Now += step;
            Step(step);
        }
    }

    // Pannes tirées au hasard (par heure), seulement quand le bot tourne (FaultsOn).
    public bool FaultsOn { get; set; }

    // Geste du bot en cours (pour les anomalies), lu sur la tâche du geste elle-même (pas de course entre fils).
    public Func<string?>? GestureProbe { get; set; }
    public string? GestureName => GestureProbe?.Invoke();

    private bool Roll(double perHour, double sec) => perHour > 0 && _rng.NextDouble() < perHour * sec / 3600;

    // Tests corsés (Corses/) : pannes ajoutées par une famille sans toucher à ce fichier, appelées au même rythme (sec = pas de temps).
    public List<Action<double>> FaultHooks { get; } = [];

    // Tests corsés, famille « serveur » (24/12) : crochets appelés AUSSI pendant l'attente d'une relance (pannes pendant la relance),
    // connecté ou non. Les FaultHooks, eux, ne tournent que pendant une tâche, personnage connecté.
    public List<Action<double>> WaitHooks { get; } = [];

    // Voile « Logged in elsewhere » : le compte a été pris par un autre client. Le bot ne doit plus jamais rentrer dans le jeu.
    public bool ElsewhereVeil { get; set; }

    // Famille « trajets » (Corses/Familles/Trajets.cs) : obstacles absents du relief, clic au sol perdu ; chèvre retenue (ne suit plus).
    public Corses.PannesTrajets? Trajets { get; set; }
    public Func<bool>? GoatHeld { get; set; }

    // Tests corsés, famille « coupe » (24/12) : crochets du monde pour des pannes que le monde ne savait pas faire. Null / faux = comme avant.
    // Premier coup : l'arbre vraiment touché (M touche la première forme sous la souris), à partir de celui que le bot vise.
    public Func<SimTree, SimTree>? AimRedirect { get; set; }
    // Outil de coupe cassé : le jeu refuse la récolte (aucun coup ne porte).
    public bool ToolBroken { get; set; }
    public void DrainStamina()
    {
        Stamina = 0;
        _staminaDroppedAt = Now;
        if (Cutting is not null && _restUntil is null)
        {
            StaminaOut();
        }
        _dirty = true;
    }
    private ulong _addedId = 95_000;

    // Jeu (respawn_resource_in_chunk.rs:29-136, fiche client-profond/10-monde.md 2.5) : 20 cases au hasard dans le morceau de l'arbre
    // (96 × 96 petites cases = 32 × 32 cases du HUD), puis l'ancienne place ; la première valable gagne. Ailleurs = NOUVELLE entité (autre
    // identifiant) ; l'ancienne reste abattue, toujours annoncée par la mémoire du bot (ResourceMemory) jusqu'à son délai de grâce.
    // Aucune place : perdu pour la nuit (le jeu le remplace bien plus tard ailleurs dans la région).
    private void RegrowInChunk(SimTree t, int health)
    {
        const double chunk = 32;
        var e0 = Math.Floor(t.Pos.E / chunk) * chunk;
        var n0 = Math.Floor(t.Pos.N / chunk) * chunk;
        for (var i = 0; i < 20; i++)
        {
            var p = new P(e0 + _regrowRng.NextDouble() * chunk, n0 + _regrowRng.NextDouble() * chunk);
            if (RegrowSpotValid(p, t))
            {
                t.Gone();
                Trees.Add(new SimTree(_addedId++, t.Tier, t.Young, p, health, null, t.Kind));
                Tally.RegrownElsewhere++;
                return;
            }
        }
        if (RegrowSpotValid(t.Pos, t))
        {
            t.Regrow(health);
            return;
        }
        t.Gone();
        Tally.RegrowLost++;
    }

    // Case valable (RR:658-992) : sol sec, pas sur une colonie, pas sur une autre ressource, biome des arbres. SUPPOSÉS ici (pas lus) :
    // colonie = 12 cases autour de Riverwood, empreinte = 1 case, biome = une forêt du monde simulé (1,5 fois son rayon), hauteur égale
    // des cases touchées pas vérifiée (empreinte d'une case).
    private bool RegrowSpotValid(P p, SimTree self) =>
        !InDeepWater(p)
        && p.DistanceTo(Riverwood) > 12
        && !Trees.Any(o => o != self && o.Alive && o.Pos.DistanceTo(p) < 1)
        && Forests.Any(f => f.DistanceTo(p) <= _cfg.ForestRadius * 1.5);
    public SimTree AddTree(int tier, P pos, int health, string? planted)
    {
        var t = new SimTree(_addedId++, tier, false, pos, health, planted, _cfg.Kind);
        Trees.Add(t);
        _dirty = true;
        return t;
    }
    public void MarkDirty() => _dirty = true;

    private void InjectFaults(double sec)
    {
        if (!FaultsOn || !SignedIn)
        {
            return;
        }
        foreach (var hook in FaultHooks)
        {
            hook(sec);
        }
        if (Roll(_cfg.StuckPerHour, sec))
        {
            StuckNextWalk = true;
        }
        if (Roll(_cfg.HangPerHour, sec))
        {
            HangNextWalk = true;
        }
        if (Enemy is null && Roll(_cfg.EnemyPerHour, sec))
        {
            var a = _rng.NextDouble() * Math.PI * 2;
            // Relecture PR 105 : jamais à moins de 8,3 cases la nuit (fiche 9, 2.4), au hasard jusqu'à 14 (avant : toujours 14, hors détection).
            var far = 8.3 + _rng.NextDouble() * (14 - 8.3);
            Enemy = new SimEnemy(Me + new P(Math.Cos(a) * far, Math.Sin(a) * far), Now + TimeSpan.FromMinutes(8)) { Bite = _rng.NextDouble() < _cfg.KillerShare ? SimEnemy.AlphaBite : SimEnemy.JakylBite };
            Tally.Events.Add((Now, "ennemi", $"un ennemi apparaît à {far:0.0} cases ({Enemy.Pos})"));
            _dirty = true;
        }
        if (TroubleUntil is not { } tu || Now >= tu)
        {
            if (Roll(_cfg.OutagePerHour, sec))
            {
                var len = TimeSpan.FromSeconds(20 + _rng.NextDouble() * 340);
                TroubleUntil = Now + len;
                TroubleText = "lecture du serveur en retard";
                Tally.Events.Add((Now, "serveur en retard", $"pendant {len.TotalSeconds:0} s"));
            }
        }
        if (Roll(_cfg.DisconnectPerHour, sec))
        {
            Disconnect();
        }
        if (SignedIn && Roll(_cfg.MaintenancePerHour, sec))
        {
            StartMaintenance(TimeSpan.FromMinutes(10 + _rng.NextDouble() * 80), comesBack: _rng.NextDouble() < 0.5);
            return;
        }
        if (_rival is null && Roll(_cfg.RivalPerHour, sec))
        {
            // Autre joueur : coupe l'arbre du bot une fois sur deux, sinon un arbre mûr du palier tout près.
            var near = Trees.Where(t => t.Alive && t.Tier == _cfg.Tier && !t.Planted && t.Pos.DistanceTo(Me) <= 25).ToList();
            var target = Cutting is { } c && _rng.NextDouble() < 0.5 ? c : near.Count > 0 ? near[_rng.Next(near.Count)] : null;
            if (target is not null)
            {
                _rival = new SimRival(target, Now + TimeSpan.FromMinutes(5 + _rng.NextDouble() * 25));
                Tally.Events.Add((Now, "autre joueur", $"un autre joueur coupe « {target.Name} » {(target == Cutting ? "(celui du bot)" : "")}"));
            }
        }
        if (Roll(_cfg.ZoneWipePerHour, sec))
        {
            // D'autres joueurs ont vidé la zone : tous les arbres du palier à 20 cases abattus (sauf celui du bot).
            var n = 0;
            foreach (var t in Trees.Where(t => t.Alive && t.Tier == _cfg.Tier && !t.Planted && t != Cutting && t.Pos.DistanceTo(Me) <= 20))
            {
                t.Fell(Now + _cfg.Regrow);
                n++;
            }
            _dirty = true;
            Tally.Events.Add((Now, "zone vidée", $"{n} arbre(s) abattus par d'autres joueurs autour du bot"));
        }
        if (_lagUntil is not { } lg || Now >= lg)
        {
            if (Roll(_cfg.LagPerHour, sec))
            {
                _lagSec = 1 + _rng.NextDouble() * 2; // sous le seuil de 3 s qui déclenche « serveur en retard » (hypothèse)
                var len = TimeSpan.FromMinutes(5 + _rng.NextDouble() * 15);
                _lagUntil = Now + len;
                Tally.Events.Add((Now, "serveur lent", $"données en retard de {_lagSec:0} s pendant {len.TotalMinutes:0} min (aucune panne signalée)"));
            }
        }
        if (Roll(_cfg.CartStuckPerHour, sec))
        {
            CartStuckNextTrip = true;
        }
        // Tests corsés « trajets » (graine dure 74003) : le chariot « laissé loin » sautait à 20-45 cases PENDANT la coupe, à côté du
        // personnage : troncs tombés au sol. Dans le jeu, personne ne déplace un chariot posé (À vérifier) : seulement hors coupe.
        // Tirage fait avant le test de la coupe : les nuits des autres familles changent le moins possible.
        // Jamais pendant une coupe, ni pendant la visée du premier coup (personnage à 3 cases ou moins d'un arbre) : 25/12, graine 74016
        // (« toutes », dur), le chariot sautait de 22 cases 1 s avant le premier coup et le tronc tombait au sol sans faute du bot.
        if (Cart.Out && !Cart.Held && Dest is null && Roll(_cfg.CartFarPerHour, sec) && Cutting is null
            && !Trees.Any(t => t.Alive && t.Pos.DistanceTo(Me) <= 3))
        {
            var a = _rng.NextDouble() * Math.PI * 2;
            var d = 20 + _rng.NextDouble() * 25;
            var far = Me + new P(Math.Cos(a) * d, Math.Sin(a) * d);
            if (Water.Any(w => far.E > w.E1 - 2 && far.E < w.E2 + 2 && far.N > w.N1 - 2 && far.N < w.N2 + 2))
            {
                return; // jamais dans l'eau
            }
            // Jamais sur un plateau fermé (falaises) : un chariot poussé ou laissé reste joignable à pied (graines 2317, 3013).
            if (_cfg.Relief && !Walkable(Me, far))
            {
                return;
            }
            Cart.Pos = far;
            _dirty = true;
            Tally.Events.Add((Now, "chariot loin", $"chariot à {d:0} cases du personnage (hypothèse dure : poussé ou laissé)"));
        }
        if (Roll(_cfg.BurstPerHour, sec))
        {
            // Pannes en rafale : serveur, puis fenêtre, puis coupure, en 10 min.
            TroubleUntil = Now + TimeSpan.FromSeconds(60 + _rng.NextDouble() * 180);
            TroubleText = "lecture du serveur en retard";
            _events.Add((Now + TimeSpan.FromMinutes(4), () => { if (SignedIn && UnknownWindow is null) { UnknownWindow = Announcement; _dirty = true; } }));
            _events.Add((Now + TimeSpan.FromMinutes(9), () => { if (SignedIn) { Disconnect(); } }));
            Tally.Events.Add((Now, "rafale", "serveur en retard, fenêtre à +4 min, coupure à +9 min"));
        }
        if (UnknownWindow is null && Roll(_cfg.UnknownWindowPerHour, sec))
        {
            string[] kinds = ["demande d'échange", Announcement, "fenêtre de quête", "invitation de groupe"];
            UnknownWindow = kinds[_rng.Next(kinds.Length)];
            // Demandes d'échange et invitations de groupe expirent seules ; quête et message du serveur restent ouverts.
            UnknownWindowUntil = UnknownWindow is "demande d'échange" or "invitation de groupe" ? Now + TimeSpan.FromSeconds(30 + _rng.NextDouble() * 60) : null;
            Tally.Events.Add((Now, "fenêtre inconnue", UnknownWindow));
        }
        Screen?.Tick(sec);
    }

    // 24/12 : écran du jeu et ses pannes (SimScreen), null = écran parfait.
    public SimScreen? Screen { get; set; }

    public void StartMaintenance(TimeSpan length, bool comesBack)
    {
        Tally.Events.Add((Now, "maintenance", $"serveur fermé {length.TotalMinutes:0} min ; ensuite le jeu {(comesBack ? "revient seul en jeu" : "attend à l'écran de connexion")}"));
        Disconnect();
        LinkClosed = true;
        ServerDownUntil = Now + length;
        if (comesBack)
        {
            // Pas encore de voile : le jeu essaie de se relier tout seul.
            SignedOutVeil = false;
            GameReconnecting = true;
            _events.Add((Now + length, () =>
            {
                // Jeu planté entre-temps : rien ne revient seul.
                if (GameReconnecting)
                {
                    GameReconnecting = false;
                    GameCameBack?.Invoke();
                }
            }));
        }
    }

    // Le jeu se relie tout seul : ni voile, ni écran de connexion.
    public bool GameReconnecting { get; private set; }

    // Famille « plantage » (24/12) : le processus du jeu a disparu (planté). Serveur (lib.rs identity_disconnected → sign_out) :
    // personnage sorti SANS ligne « signed out » (aucune raison, aucun voile), action en cours annulée, monture gardée ; le lecteur
    // du bot reste sain (QuietSignOut : pas de panne du serveur). Relancé par Steam (LaunchGame) : chargement, puis écran d'accueil.
    public bool GameClosed { get; private set; }
    public bool QuietSignOut { get; set; }
    public DateTimeOffset? CrashedAt { get; private set; }
    public DateTimeOffset? GameLoadingUntil { get; private set; }
    public bool GameLoading => GameLoadingUntil is { } gl && Now < gl;
    public int SteamLaunches { get; private set; }
    // Délai entre le lancement par Steam et l'écran d'accueil ; null = rien ne s'ouvre. Pas de crochet : 90 s.
    public Func<TimeSpan?>? SteamLaunch { get; set; }

    public void CrashGame(string where)
    {
        Tally.Events.Add((Now, "jeu planté", $"{where} : processus du jeu fermé{(SignedIn ? ", personnage sorti par le serveur sans voile" : "")}"));
        if (SignedIn)
        {
            UnknownWindow = null;
            UnknownWindowUntil = null;
            Screen?.GameReset();
            SignedIn = false;
            DisconnectedAt = Now;
            Cutting = null;
            StopWalking();
            // Sortie sans raison seulement si ce plantage a sorti le personnage (pas pendant une déconnexion « bruyante » déjà là).
            QuietSignOut = true;
        }
        SignedOutVeil = false;
        GameReconnecting = false;
        GameClosed = true;
        GameLoadingUntil = null;
        CrashedAt = Now;
        _dirty = true;
    }

    public void LaunchGame()
    {
        SteamLaunches++;
        if (!GameClosed)
        {
            Tally.Anomaly(Now, "deux jeux", "jeu lancé par Steam alors qu'il tournait encore");
        }
        var delay = SteamLaunch is { } hook ? hook() : TimeSpan.FromSeconds(90);
        if (delay is not { } d)
        {
            Tally.Events.Add((Now, "jeu planté : lancement sans effet", "Steam n'ouvre pas le jeu"));
            return;
        }
        GameClosed = false;
        GameLoadingUntil = Now + d;
        Tally.Events.Add((Now, "jeu planté : jeu relancé", $"écran d'accueil dans {d.TotalSeconds:0} s"));
    }

    public void Disconnect()
    {
        SignedOutVeil = true;
        QuietSignOut = false;
        // Renvoyé à l'écran d'accueil : les fenêtres du jeu ouvertes disparaissent.
        UnknownWindow = null;
        UnknownWindowUntil = null;
        Screen?.GameReset();
        SignedIn = false;
        DisconnectedAt = Now;
        Cutting = null;
        StopWalking();
        Tally.Events.Add((Now, "coupure", "déconnecté du serveur (le jeu est éjecté)"));
    }

    private void RivalStep()
    {
        if (_rival is not { } r)
        {
            return;
        }
        if (Now >= r.Until || !r.Tree.Alive)
        {
            _rival = null;
            return;
        }
        while (Now >= r.NextHit && r.Tree.Alive)
        {
            r.NextHit += _cfg.HitEvery;
            r.Tree.Health = Math.Max(0, r.Tree.Health - _cfg.HitDamage);
            _dirty = true;
            if (r.Tree.Health <= 0)
            {
                r.Tree.Fell(Now + _cfg.Regrow);
                if (Cutting == r.Tree)
                {
                    Cutting = null;
                }
                Tally.Events.Add((Now, "autre joueur", $"« {r.Tree.Name} » abattu par l'autre joueur"));
                _rival = null;
            }
        }
    }

    private void Step(TimeSpan dt)
    {
        var sec = dt.TotalSeconds;
        RivalStep();
        if (SignedIn && (FaultsOn || WaitingRestart) && Cutting is null && Dest is null && Now - LastActivity > AfkLimit)
        {
            Tally.Events.Add((Now, "inactivité", $"{AfkLimit.TotalMinutes:0} min sans action : le jeu déconnecte le personnage"));
            Disconnect();
        }
        if (UnknownWindowUntil is { } wu && Now >= wu)
        {
            UnknownWindow = null;
            UnknownWindowUntil = null;
            _dirty = true;
        }
        if (WaitingRestart)
        {
            foreach (var hook in WaitHooks)
            {
                hook(sec);
            }
        }
        InjectFaults(sec);
        if (SignedIn)
        {
            Satiation = Math.Max(0, Satiation - _cfg.HungerPerMinute * sec / 60);
        }
        AppAutoEat();
        if (Satiation <= 0 && SignedIn)
        {
            HealthPts = Math.Max(0, HealthPts - _cfg.StarvingDamagePerSecond * sec);
            _dirty = true;
            // Serveur (agents/starving_agent.rs → update_health_and_check_death) : la faim qui vide la vie met à terre,
            // comme un ennemi. Avant : vie à 0 sans être à terre, et « Get Up » refusé (« pas à terre ») = faux défaut.
            if (HealthPts <= 0 && !Down)
            {
                Down = true;
                Cutting = null;
                Tally.Deaths++;
                Tally.Anomaly(Now, "mort", "le personnage est à terre (faim)");
                OnDeath();
            }
        }
        // Vie qui remonte hors combat (0,25 par seconde, fiche « danger et mort »), jamais le ventre vide.
        if (!Down && HealthPts < 100 && Satiation > 0 && !AllEnemies.Any(near => near.Pos.DistanceTo(Me) <= 10))
        {
            HealthPts = Math.Min(100, HealthPts + 0.25 * sec);
            _dirty = true;
        }
        // Marche.
        if (Dest is { } d)
        {
            var to = d - Me;
            var len = to.Length;
            var move = Speed * sec;
            P next = len <= move ? d : Me + to * (move / len);
            if (_cfg.Relief && GestureName is not null && Math.Abs(HeightAt(next) - HeightAt(Me)) >= BitcraftBot.Server.World.PathCheck.ClimbStep)
            {
                Tally.Anomaly(Now, "escalade", $"le personnage passe une marche de {Math.Abs(HeightAt(next) - HeightAt(Me))} à {next} (escalade interdite), geste : {GestureName}");
            }
            if (InDeepWater(next) && GestureName is not null)
            {
                Tally.DeepWater++;
                Tally.Anomaly(Now, "eau profonde", $"le personnage entre dans l'eau profonde à {next} (nage interdite), geste : {GestureName}");
            }
            Me = next;
            // Jeu (demande 51) : la position du joueur suit le chariot tiré (même point).
            if (Cart.Held)
            {
                Cart.Pos = Me;
            }
            if (Goat is { Out: true, Mounted: true } m)
            {
                m.Pos = Me;
            }
            else if (_cfg.GoatFollows && Goat is { Out: true } g)
            {
                FollowGoat(g);
            }
            _dirty = true;
            if (len <= move)
            {
                Dest = null;
                var a = _onArrive;
                _onArrive = null;
                a?.Invoke();
            }
        }
        // Endurance qui remonte hors récolte, 3 s après la dernière baisse (plein en RestTime ensuite).
        if (Cutting is null && _restUntil is null && Stamina < 100 && Now - _staminaDroppedAt >= StaminaRegenDelay)
        {
            Stamina = Math.Min(100, Stamina + 100 * sec / _cfg.RestTime.TotalSeconds);
            _dirty = true;
        }
        AppResume();
        // Coupe et repos.
        if (_restUntil is { } r && Now >= r)
        {
            _restUntil = null;
            Stamina = 100;
            _dirty = true;
            // Reprise automatique de la coupe par le jeu (si l'arbre est encore là et tout près).
            if (Cutting is { Alive: true } t && t.Pos.DistanceTo(Me) <= 3)
            {
                _nextHit = Now + _cfg.HitEvery;
            }
            else
            {
                Cutting = null;
            }
        }
        if (Cutting is not null && ToolBroken)
        {
            Cutting = null; // outil cassé : le jeu arrête la récolte
            _dirty = true;
        }
        if (Cutting is { } tree && _restUntil is null && SignedIn && !Down && Now >= _nextHit)
        {
            HitTree(tree);
        }
        // Ennemi (et meute ajoutée par la famille « dangers », même règle pour chacun).
        if (Enemy is { } e && EnemyStep(e, sec))
        {
            Enemy = null;
        }
        foreach (var x in Pack.ToList())
        {
            if (EnemyStep(x, sec))
            {
                Pack.Remove(x);
            }
        }
        // Repousse.
        for (int i = 0, count = Trees.Count; i < count; i++)
        {
            var t = Trees[i];
            if (!t.Alive && t.RegrowAt is { } g && Now >= g)
            {
                var health = SimHarvest.Of(t)?.Health ?? (t.Young ? _cfg.YoungHealth : _cfg.MatureHealth);
                if (_cfg.RegrowInChunk && t.Kind == HarvestKind.Bois && !t.Planted)
                {
                    RegrowInChunk(t, health);
                }
                else
                {
                    t.Regrow(health);
                }
                _dirty = true;
            }
        }
        if (_drops.RemoveAll(d => Now >= d.Until) > 0)
        {
            _dirty = true;
        }
        // Tas au sol : public au bout de 300 s, disparu au bout d'une heure.
        GroundBags.RemoveAll(b => b.DespawnAt is { } x && Now >= x);
        // Minuterie d'un geste.
        foreach (var ev in _events.Where(x => Now >= x.At).ToList())
        {
            _events.Remove(ev);
            ev.Act();
        }
        if (_timer is { } tm && Now >= tm.At)
        {
            _timer = null;
            tm.Act();
        }
    }

    private void HitTree(SimTree tree)
    {
        _nextHit = Now + _cfg.HitEvery;
        // Jeu (extract.rs:211) : coup refusé sans l'endurance d'un coup entier, la chaîne s'arrête.
        if (!_cfg.ResumeAfterRest && Stamina < _cfg.StaminaPerHit && tree.Alive)
        {
            StaminaOut();
            _dirty = true;
            return;
        }
        if (!tree.Alive || tree.Pos.DistanceTo(Me) > 3)
        {
            Cutting = null;
            _dirty = true;
            return;
        }
        var dmg = Math.Min(tree.Health, _cfg.HitDamage);
        tree.Health -= dmg;
        _extractStamp += 1;
        _lastExtract = new ExtractInfo(tree.Id, dmg, _extractStamp);
        Stamina = Math.Max(0, Stamina - _cfg.StaminaPerHit);
        _staminaDroppedAt = Now;
        if (_staminaStopAt is { } stop)
        {
            Tally.StaminaStopTime += Now - stop;
            _staminaStopAt = null;
        }
        Tally.Hits++;
        // Chaque coup est une action envoyée au serveur (extract) : pas d'inactivité pendant une longue coupe (avant : un arbre de plus de
        // 30 min, puis la chute, déconnectait le personnage d'un coup ; tests corsés « coupe », dur 74003).
        LastActivity = Now;
        _spawned.RemoveAll(s => s.Until <= Now);
        if (tree.Kind == HarvestKind.Bois && !tree.Young && _cfg.SpawnPerDamage > 0 && _gestureRng.NextDouble() < _cfg.SpawnPerDamage * dmg)
        {
            var a = _gestureRng.NextDouble() * Math.PI * 2;
            var r = 0.5 + _gestureRng.NextDouble();
            _spawned.Add((tree.Pos + new P(Math.Cos(a) * r, Math.Sin(a) * r), _cfg.SpawnIds[_gestureRng.Next(_cfg.SpawnIds.Count)], Now + _cfg.SpawnLife));
            Tally.Spawned++;
        }
        SpawnRockDrops(tree, dmg);
        // Butin.
        if (SimHarvest.Of(tree) is { } yields)
        {
            for (var i = 0; i < dmg; i++)
            {
                if (_rng.NextDouble() >= yields.PerPoint)
                {
                    continue;
                }
                if (yields.IsCargo)
                {
                    GiveCargo(yields.Item, tree.Pos);
                }
                else
                {
                    GiveItem(yields.Item, tree.Pos);
                }
            }
        }
        else if (_cfg.GameYields)
        {
            // Un tirage par point de dégât (probabilistic_item_stack.rs), probabilités par point du jeu.
            var mature = !tree.Young;
            int Rolls(double p)
            {
                var n = 0;
                for (var i = 0; i < dmg; i++)
                {
                    if (_rng.NextDouble() < p)
                    {
                        n++;
                    }
                }
                return n;
            }
            for (var k = Rolls(0.00777); k > 0; k--)
            {
                GiveCargo(tree.Tier == _cfg.Tier ? LogItem : OtherLogItem, tree.Pos);
            }
            for (var k = Rolls(0.00856); k > 0; k--)
            {
                GiveItem(BarkItem, tree.Pos);
            }
            for (var k = Rolls(mature ? 0.00311 : 0.00777); k > 0; k--)
            {
                GiveItem(SapItem, tree.Pos);
            }
            if (mature)
            {
                for (var k = Rolls(0.00311); k > 0; k--)
                {
                    GiveItem(SeedItem, tree.Pos);
                }
            }
            for (var k = Rolls(0.0005); k > 0; k--)
            {
                GiveItem(ResinItem, tree.Pos);
            }
        }
        else if (_rng.NextDouble() < _cfg.LogChance)
        {
            GiveCargo(tree.Tier == _cfg.Tier ? LogItem : OtherLogItem, tree.Pos);
        }
        if (!_cfg.GameYields && tree.Kind == HarvestKind.Bois && _rng.NextDouble() < _cfg.BarkChance)
        {
            // Écorce de plusieurs qualités (une pile par qualité) : le sac se remplit vraiment.
            GiveItem(BarkItem + 10 * _rng.Next(_cfg.ItemKinds), tree.Pos);
        }
        if (!_cfg.GameYields && tree.Kind == HarvestKind.Bois && _rng.NextDouble() < _cfg.SapChance)
        {
            GiveItem(SapItem + 10 * _rng.Next(_cfg.ItemKinds), tree.Pos);
        }
        if (tree.Health <= 0)
        {
            tree.Fell(Now + (SimHarvest.Of(tree)?.Regrow ?? (tree.Young ? _cfg.YoungRegrow ?? _cfg.Regrow : _cfg.Regrow)));
            Cutting = null;
            // Hypothèse : la récolte reste affichée un court moment sur l'arbre tombé (déjà absent de la liste), 0 à 2 s.
            _ghost = (tree.Id, Now + TimeSpan.FromSeconds(_rng.NextDouble() * 2));
            Tally.TreesFelled++;
            if (tree.Young)
            {
                Tally.YoungFelled++;
            }
            if (tree.Kind != HarvestKind.Bois ? !HarvestTargets.IsTarget(tree.Kind, Resource(tree)) : tree.Planted || !WildTreesCopy.IsWild(Resource(tree, false)))
            {
                Tally.Anomaly(Now, "arbre interdit coupé", $"« {tree.Name} » abattu : refusé par WildTrees.IsWild (planté ou fertile, jamais à couper)");
            }
            if (_cfg.Relief && tree.Kind == HarvestKind.Bois && RiseAround(tree.Pos) >= 5)
            {
                Tally.Anomaly(Now, "coupe en pente", $"« {tree.Name} » abattu sur un écart de {RiseAround(tree.Pos)} dans ± 2 cases (limite du bot : 5)");
            }
            if (tree.Tier != _cfg.Tier)
            {
                Tally.Anomaly(Now, "mauvais palier", $"arbre T{tree.Tier} abattu (palier demandé T{_cfg.Tier})");
            }
        }
        else if (Stamina <= 0)
        {
            StaminaOut();
        }
        _dirty = true;
    }

    // Code officiel (extract.rs) : le butin va d'abord aux déployables à 5 cases de l'arbre (« Fill deployables first »),
    // puis au sac ; ce qui ne rentre pas tombe au sol, sans message.
    // Jeu (22/12, LootRange.Reaches) : un véhicule reçoit le butin à 15 petites cases au plus de l'ARBRE (distance hexagonale),
    // du plus proche au plus loin de l'arbre. Monté sur la chèvre : elle ne reçoit rien (supposé).
    public const double LootReach = 15;

    private IEnumerable<(string Kind, double D)> VehiclesNear(P at)
    {
        var list = new List<(string, double)>();
        if (Cart.Out && LootRange.Steps(at.Server, Cart.Pos.Server) is var dc && dc <= LootReach)
        {
            list.Add(("chariot", dc));
        }
        if (Goat is { Out: true, Mounted: false } g && LootRange.Steps(at.Server, g.Pos.Server) is var dg && dg <= LootReach)
        {
            list.Add(("chèvre", dg));
        }
        return list.OrderBy(v => v.Item2);
    }

    // Chèvre dans le message d'un tronc tombé : ses cases et sa distance à l'arbre (portée du jeu : LootReach).
    private string GoatText(P at) => Goat is not { Out: true } g ? "" : $" ; chèvre {string.Join(" + ", g.Cargo.Select(b => $"{b.Qty}/{b.Cap}"))}{(g.Mounted ? ", montée" : "")}, à {LootRange.Steps(at.Server, g.Pos.Server):0.0} pas (portée {LootReach})";

    private void GiveCargo(int item, P at)
    {
        Tally.LogsCut++;
        foreach (var (kind, _) in VehiclesNear(at))
        {
            if (kind == "chariot" ? Cart.Add(item) : Goat!.AddCargo(item))
            {
                return;
            }
        }
        Drop(item, cargo: true);
        Tally.LogsLost++;
        Tally.Anomaly(Now, "troncs au sol", Cart.Out ? $"tronc tombé au sol (chariot {string.Join(" + ", Cart.Slots.Select(b => $"{b.Qty}/{b.Cap}"))}, à {SimVehicles.Hex(Cart.Pos, at):0.0} petites cases de l'arbre{GoatText(at)})" : "tronc tombé au sol : chariot rangé");
    }

    // Jeu : le personnage est servi d'abord ; avec « remplir d'abord le véhicule » (allumé ici, FillVehicleFirst), il passe en dernier.
    private void GiveItem(int item, P at)
    {
        Tally.ItemsGot++;
        foreach (var (kind, _) in VehiclesNear(at))
        {
            if (kind == "chariot" ? AddTo(Cart.Items, _cfg.CartItemSlots, item, 1) : AddTo(Goat!.Items, Goat.SlotCount, item, 1))
            {
                return;
            }
        }
        if (AddTo(Bag, _cfg.BagSlots, item, 1))
        {
            return;
        }
        InventoryFullAt = Now;
        Drop(item, cargo: false);
        Tally.ItemsLost++;
        Tally.Anomaly(Now, "objets au sol", "sac, chèvre et cases d'objets du chariot pleins : objet tombé au sol");
    }

    public bool AddTo(List<Stack> into, int slots, int item, int qty)
    {
        var left = qty;
        var max = StackOf(item);
        foreach (var s in into.Where(s => s.Item == item && s.Qty < max))
        {
            var put = Math.Min(left, max - s.Qty);
            s.Qty += put;
            left -= put;
            if (left == 0)
            {
                return true;
            }
        }
        while (left > 0 && into.Count < slots)
        {
            var put = Math.Min(left, max);
            into.Add(new Stack(item, put));
            left -= put;
        }
        return left == 0;
    }

    private void Drop(int item, bool cargo)
    {
        var bag = GroundBags.FirstOrDefault(b => b.Position.ScreenDistanceTo(Me.Server) < 1 && b.PublicAt > Now);
        var stacks = bag?.Stacks.ToList() ?? [];
        var i = stacks.FindIndex(s => s.ItemId == item);
        if (i >= 0)
        {
            stacks[i] = stacks[i] with { Quantity = stacks[i].Quantity + 1 };
        }
        else
        {
            stacks.Add(new ItemStackInfo(item, 1, cargo));
        }
        if (bag is not null)
        {
            GroundBags.Remove(bag);
        }
        GroundBags.Add(new GroundBag(bag?.EntityId ?? (ulong)(50_000 + GroundBags.Count + (int)Tally.Hits), Me.Server, 0, "", PlayerId, BagOwner.AMoi,
            Now + OverflowWatch.Ownership, Now + TimeSpan.FromHours(1), stacks));
        _dirty = true;
    }

    // ---------- gestes (utilisés par SimSkills) ----------
    public void WalkTo(P to, double speed, Action onArrive)
    {
        // Bouger arrête la récolte en cours (comme dans le jeu).
        if (Cutting is not null && to.DistanceTo(Me) > 0.5)
        {
            Cutting = null;
            _restUntil = null;
        }
        Dest = to;
        LastActivity = Now;
        Speed = speed;
        _onArrive = onArrive;
        _dirty = true;
    }

    public void StopWalking()
    {
        Dest = null;
        _onArrive = null;
        _dirty = true;
    }

    public void After(TimeSpan delay, Action act) => _timer = (Now + delay, act);

    public void CancelTimer() => _timer = null;

    public void StartCut(SimTree tree)
    {
        if (Tally.FirstCutAt is null)
        {
            (Tally.FirstCutAt, Tally.FirstCutWithGoat) = (Now, Goat is { Out: true });
        }
        if (tree.Kind == HarvestKind.Bois && tree.Planted)
        {
            // Règle de Julien : jamais un coup sur un arbre planté ou fertile (avant, seul l'arbre abattu était vu).
            Tally.Anomaly(Now, "coup sur un arbre planté", $"« {tree.Name} » frappé");
        }
        if (tree.Kind == HarvestKind.Bois && Trees.FirstOrDefault(t => t.Planted && t.Alive && t != tree && t.Pos.DistanceTo(tree.Pos) <= 2.5) is { } kept)
        {
            Tally.Anomaly(Now, "coupe près d'un arbre planté", $"« {tree.Name} » frappé à {kept.Pos.DistanceTo(tree.Pos):0.0} cases de « {kept.Name} »");
        }
        Cutting = tree;
        LastActivity = Now;
        _restUntil = null;
        _nextHit = Now + TimeSpan.FromSeconds(0.3);
        _dirty = true;
    }

    // Tests corsés, famille « dangers » (24/12) : ennemis en plus de Enemy (meute), vie et faim touchées par une panne.
    public List<SimEnemy> Pack { get; } = [];

    // Vie perdue par le froid ou la chaleur (cumul), lue par le bot comme PlayerSnapshot.ClimateDamage.
    public double ClimateDamage { get; private set; }

    public IEnumerable<SimEnemy> AllEnemies => Enemy is { } one ? Pack.Prepend(one) : Pack;

    // Ennemis, règles du jeu (memory/technique/client-profond/09-danger-et-mort.md, 2.3 à 2.6), portées en cases, valeurs de NUIT
    // (le bot coupe la nuit) : détection 13,3 ; agression 6,7 ; abandon à 16,7 cases du point de repos ou cible hors de détection,
    // puis retour au repos sans réagir ; morsure lancée au contact (portée 1 pc), coup 0,7 s plus tard s'il est encore à 5 pc
    // (≈ 1,7 case), l'ennemi arrêté pendant ce temps, une morsure toutes les 3 s. Vitesses : rapport au joueur à pied (18) du jeu.
    // Seule invention : l'ennemi « en éveil » (détection, pas agression) s'approche au quart de sa vitesse (le jeu : errance lente
    // qui refuse de s'éloigner de la proie). Avant le 24/12 : morsure à 6 cases, poursuite dès 25 cases, vitesse 0,8 × le joueur.
    public const double EnemyDetect = 13.3, EnemyAggro = 6.7, EnemyLeash = 16.7, EnemyBiteStart = 0.7, EnemyBiteReach = 2.0;
    // Relecture PR 105 : portée du coup 5 pc ENTRE LES BORDS + les rayons ≈ 2 cases entre les centres. Délai de la morsure (0,7 s du jeu)
    // ramené à l'échelle du simulateur, qui marche à WalkSpeed cases/s quand le jeu fait 18 u/s ≈ 1,04 case/s : même distance gagnée.
    private TimeSpan BiteLeadIn => TimeSpan.FromSeconds(0.7 * (18.0 / 17.34) / _cfg.WalkSpeed);

    // 26/12 : comme dans le jeu, un ennemi sans chemin à pied jusqu'au personnage ne le remarque pas et ne l'attaque pas (AIState.cs).
    // Une poursuite déjà lancée reste en ligne droite, falaises comprises (plus dur que le jeu).
    private bool CanCome(SimEnemy e) => e.Engaged
        || EnemyReach.MayReachNow(new EnemyInfo(0, "Wolf", e.Pos.Server) { MaxStep = SimEnemy.MaxStep }, Me.Server, TerrainCell);

    // Un pas d'un ennemi ; vrai = il est parti.
    private bool EnemyStep(SimEnemy e, double sec)
    {
        // Passé l'heure, l'ennemi s'en va, sauf s'il se bat (StateMachine.cs:44-57).
        if (Now >= e.Leaves && !e.Engaged)
        {
            _dirty = true;
            return true;
        }
        var d = e.Pos.DistanceTo(Me);
        // Déconnecté : le personnage n'est plus dans le monde, personne ne l'attaque. Protégé (Inner Light) : intérêt nul.
        var target = SignedIn && !Down && !Protected;
        var speed = _cfg.WalkSpeed * e.SpeedVsWalk;
        if (e.Returning)
        {
            e.Pos = MoveToward(e.Pos, e.Home, speed * sec);
            e.Returning = e.Pos.DistanceTo(e.Home) > 0.5;
            return false;
        }
        if (e.Engaged && (!target || d > EnemyDetect || e.Pos.DistanceTo(e.Home) > EnemyLeash))
        {
            e.Engaged = false;
            e.Returning = true;
            e.BiteAt = null;
            e.HasBitten = false;
            _dirty = true;
            return false;
        }
        target = target && (d > EnemyDetect || CanCome(e));
        if (!e.Engaged && target && d <= EnemyAggro)
        {
            e.Engaged = true;
            _dirty = true;
        }
        if (e.BiteAt is { } at)
        {
            if (Now >= at)
            {
                e.BiteAt = null;
                e.NextBite = Now + TimeSpan.FromSeconds(3);
                // Menace posée par la morsure, touchée ou non (fiche 9, 2.7, étape 4).
                e.HasBitten = true;
                if (target && d <= EnemyBiteReach)
                {
                    Tally.Bites++;
                    Hurt(e.Bite, "ennemi");
                    if (Down)
                    {
                        // Hypothèse : l'ennemi lâche sa cible une fois le personnage à terre (il retourne à son point d'apparition).
                        foreach (var x in AllEnemies)
                        {
                            x.Engaged = false;
                            x.Returning = true;
                            x.BiteAt = null;
                            x.NextBite = Now + TimeSpan.FromMinutes(2);
                        }
                    }
                }
            }
            return false;
        }
        if (e.Engaged)
        {
            if (d <= EnemyBiteStart)
            {
                if (Now >= e.NextBite)
                {
                    e.BiteAt = Now + BiteLeadIn;
                }
                return false;
            }
            e.Pos = MoveToward(e.Pos, Me, Math.Min(speed * sec, d - EnemyBiteStart * 0.5));
        }
        else if (target && d <= EnemyDetect)
        {
            var next = MoveToward(e.Pos, Me, Math.Min(speed / 4 * sec, d - EnemyAggro * 0.5));
            if (next.DistanceTo(e.Home) <= EnemyLeash)
            {
                e.Pos = next;
            }
        }
        return false;
    }

    private static P MoveToward(P from, P to, double step)
    {
        var v = to - from;
        return step <= 0 || v.Length < 1e-9 ? from : from + v * Math.Min(1, step / v.Length);
    }

    // Vie perdue (ennemi, froid…) : à 0, le personnage est à terre, comme dans le jeu.
    public void Hurt(double pts, string cause, bool climate = false)
    {
        if (!SignedIn || Down || pts <= 0)
        {
            return;
        }
        HealthPts = Math.Max(0, HealthPts - pts);
        ClimateDamage += climate ? pts : 0;
        _dirty = true;
        if (HealthPts <= 0)
        {
            Down = true;
            Cutting = null;
            Tally.Deaths++;
            Tally.Anomaly(Now, "mort", $"le personnage est à terre ({cause})");
            OnDeath();
        }
    }

    // Faim ou endurance vidées d'un coup (panne de la famille « dangers »).
    public void Drain(double? satiation = null, double? stamina = null)
    {
        Satiation = satiation is { } f ? Math.Min(Satiation, f) : Satiation;
        Stamina = stamina is { } st ? Math.Min(Stamina, st) : Stamina;
        _dirty = true;
    }

    // Plus d'endurance pendant la coupe. Jeu : la chaîne s'arrête, le bot doit refrapper après le repos. Ancien simulateur
    // (ResumeAfterRest) : repos puis reprise toute seule.
    private void StaminaOut()
    {
        if (_cfg.ResumeAfterRest)
        {
            _restUntil = Now + _cfg.RestTime + StaminaRegenDelay; // repos d'endurance : aucune action serveur
            return;
        }
        _staminaStopAt = Now;
        _appResumeTree = _cfg.AppAutoResume ? Cutting : null;
        _appResumeAt = null;
        Cutting = null;
        Tally.StaminaStops++;
    }

    // Fenêtre (HarvestResume.ResumeStamina : 95 % de la barre ; MainWindow.Resume.cs : souris posée sur le point, 150 ms, M, environ 1 s
    // en tout) : la chaîne repart sur le même arbre. Raté (point ou caméra bougés, contour pas vert) : AppResumeLostChance, puis le moteur
    // (CutStallWatch, 45 s endurance pleine) relance lui-même.
    private void AppResume()
    {
        if (_appResumeTree is not { } t)
        {
            return;
        }
        if (Cutting is not null || Dest is not null || Down || !SignedIn || !t.Alive || t.Pos.DistanceTo(Me) > 3)
        {
            _appResumeTree = null;
            _appResumeAt = null;
            return;
        }
        // 25/12 : la fenêtre décide sur la dernière lecture du serveur (MainWindow.Resume.cs, toutes les 500 ms) : serveur muet ou en
        // retard = endurance vue d'avant, pas de reprise. Avant, le simulateur reprenait quand même pendant une panne du serveur et le sac
        // débordait pendant l'attente (serveur dur 74008).
        if (Trouble is not null)
        {
            _appResumeAt = null;
            return;
        }
        if (_appResumeAt is null)
        {
            if (Stamina >= 95)
            {
                _appResumeAt = Now + TimeSpan.FromSeconds(1);
            }
            return;
        }
        if (Now < _appResumeAt)
        {
            return;
        }
        _appResumeTree = null;
        _appResumeAt = null;
        if (_gestureRng.NextDouble() < _cfg.AppResumeLostChance)
        {
            Tally.AppResumesLost++;
            return;
        }
        Cutting = t;
        _nextHit = Now + _cfg.HitEvery;
        LastActivity = Now;
        _dirty = true;
    }

    public void StopCut()
    {
        Cutting = null;
        _restUntil = null;
        _dirty = true;
    }

    // Repas automatique de la fenêtre (MainWindow.Meals.cs + MealPlanner), à côté du moteur : faim sous 30 % = Maj+E, puis un aliment
    // de plus tant qu'il rentre sans gaspiller ; 8 à 14 s entre deux (ici 11 s, sans tirage pour ne rien décaler), 8 au plus en
    // 10 min ; seulement personnage en jeu, lecteur sain, jeu ouvert, pas à terre, aucune fenêtre devant. Pas pendant une coupe :
    // le moteur y garde la main (famine pendant la coupe = repas demandé), et l'effet d'un Maj+E sur la coupe n'est pas imité.
    private DateTimeOffset _autoEatNext = DateTimeOffset.MinValue;
    private bool _autoEatSeries;
    private readonly Queue<DateTimeOffset> _autoEatTimes = new();

    private void AppAutoEat()
    {
        if (!_cfg.AppAutoEat || Now < _autoEatNext)
        {
            return;
        }
        if (!SignedIn || Trouble is not null || GameClosed || Down || Cutting is not null || UnknownWindow is not null
            || !Bag.Any(s => s.Item == FoodItem && s.Qty > 0))
        {
            _autoEatSeries = false;
            return;
        }
        var hungry = Satiation < 100 * MealPlanner.HungerThreshold;
        if (!(hungry || _autoEatSeries) || 100 - Satiation < _cfg.MealGain)
        {
            _autoEatSeries = false;
            return;
        }
        while (_autoEatTimes.Count > 0 && Now - _autoEatTimes.Peek() > TimeSpan.FromMinutes(10))
        {
            _autoEatTimes.Dequeue();
        }
        if (_autoEatTimes.Count >= 8)
        {
            return;
        }
        Eat();
        _autoEatTimes.Enqueue(Now);
        _autoEatSeries = true;
        _autoEatNext = Now + TimeSpan.FromSeconds(11);
        Tally.AutoMeals++;
    }

    public void Eat()
    {
        // Un autre geste sur place annule la reprise de la fenêtre (HarvestResume.cs).
        _appResumeTree = null;
        _appResumeAt = null;
        var food = Bag.FirstOrDefault(s => s.Item == FoodItem && s.Qty > 0);
        if (food is null)
        {
            return;
        }
        food.Qty--;
        if (food.Qty == 0)
        {
            Bag.Remove(food);
        }
        Satiation = Math.Min(100, Satiation + _cfg.MealGain);
        LastActivity = Now;
        Tally.Meals++;
        _dirty = true;
    }

    // Jeu (player_respawn.rs) : « Get Up » refusé pendant les 15 premières secondes à terre.
    public bool CanGetUp => Down && Now - _downAt >= TimeSpan.FromSeconds(15);

    // Jeu (player_respawn.rs, sans « Go Home ») : relevé sur place, 10 de vie, ventre plein, protégé des ennemis 30 s (Inner Light).
    public void GetUp()
    {
        Down = false;
        HealthPts = 10;
        Stamina = 1;
        Satiation = 100;
        _protectedAt = Now;
        DeathHalt = null;
        _dirty = true;
    }

    private const int InnerLightSeconds = 30;

    private bool Protected => _protectedAt is { } p && Now - p < TimeSpan.FromSeconds(InnerLightSeconds);

    public void Touch() => _dirty = true;

    // Geste que le jeu refuse ou ignore (tirage à part) ; compté dans le bilan.
    public bool Misses(double chance, string what)
    {
        if (chance <= 0 || _gestureRng.NextDouble() >= chance)
        {
            return false;
        }
        Tally.Events.Add((Now, "geste sans effet", what));
        return true;
    }

    // Effet d'une touche, plus tard : le geste rend la main dès la touche envoyée, comme dans la fenêtre.
    public void KeyEffect(Action act)
    {
        if (_cfg.KeyDelayMax <= 0)
        {
            act();
            _dirty = true;
            return;
        }
        var deaths = Tally.Deaths;
        var delay = 0.3 + _gestureRng.NextDouble() * Math.Max(0, _cfg.KeyDelayMax - 0.3);
        _events.Add((Now + TimeSpan.FromSeconds(delay), () =>
        {
            // Serveur (check_incapacitated) : à terre, tout est refusé ; hors connexion, la touche n'existe plus.
            // Mort entre la touche et son effet : la touche est perdue, même relevé depuis.
            if (SignedIn && !Down && Tally.Deaths == deaths)
            {
                act();
                _dirty = true;
            }
        }));
    }

    // Arbre jamais frappable : toujours le même pour une graine donnée.
    public bool Hidden(SimTree t) => _cfg.HiddenTreeShare > 0 && new Random(unchecked(_cfg.Seed * 31 + (int)t.Id)).NextDouble() < _cfg.HiddenTreeShare;

    // Point où la marche finit vraiment : à côté du point visé, jamais dans l'eau ni de l'autre côté d'une marche.
    public P Landing(P to)
    {
        if (_cfg.WalkError <= 0)
        {
            return to;
        }
        var a = _gestureRng.NextDouble() * Math.PI * 2;
        var r = _gestureRng.NextDouble() * _cfg.WalkError;
        var at = to + new P(Math.Cos(a) * r, Math.Sin(a) * r);
        // Tests corsés « trajets » (graine extrême 75106) : le point d'arrivée était sec, mais la ligne jusqu'à lui coupait le coin
        // d'une mare que le chemin vérifié par le bot évitait (nage). Le jeu ne fait pas nager pour un écart d'arrivée : ligne sèche exigée.
        var steps = (int)Math.Ceiling(Me.DistanceTo(at) / 0.25);
        for (var i = 1; i <= steps; i++)
        {
            if (InDeepWater(Me + (at - Me) * (i / (double)steps)))
            {
                return to;
            }
        }
        return InDeepWater(at) || Math.Abs(HeightAt(at) - HeightAt(to)) >= BitcraftBot.Server.World.PathCheck.ClimbStep ? to : at;
    }

    public double Random() => _rng.NextDouble();

    // ---------- instantané ----------
    private PlayerSnapshot Build()
    {
        var me = Me.Server;
        var res = Trees.Where(t => t.Alive && t.Pos.DistanceTo(Me) <= 40)
            .Select(Resource)
            .OrderBy(r => r.Distance)
            .ToList();
        ActionInfo? action = Cutting is { } c && _restUntil is null && !Down
            ? new ActionInfo("Extract", Now.ToUnixTimeMilliseconds(), 2400, c.Id, null)
            : _ghost is { } gh && Now < gh.Until && !Down ? new ActionInfo("Extract", Now.ToUnixTimeMilliseconds(), 2400, gh.Id, null)
            : null;
        var vehicles = new List<ServerPosition>();
        if (Cart.Out)
        {
            vehicles.Add(Cart.Pos.Server);
        }
        if (Goat is { Out: true } g)
        {
            vehicles.Add(g.Pos.Server);
        }
        return new PlayerSnapshot
        {
            EntityId = PlayerId,
            SignedIn = SignedIn,
            Position = me,
            Destination = Dest?.Server ?? me,
            Health = Down ? 0 : HealthPts,
            MaxHealth = 100,
            Stamina = Stamina,
            MaxStamina = 100,
            Satiation = Satiation,
            MaxSatiation = 100,
            Action = action,
            LastExtract = _lastExtract,
            Resources = res,
            GroundBags = GroundBags.Select(b => b with { ScreenDistance = b.Position.ScreenDistanceTo(me) }).ToList(),
            Vehicles = vehicles,
            Dropped = _drops.Select(d => d.Pos.Server).ToList(),
            BagSlots = _cfg.BagSlots,
            BagFreeSlots = Math.Max(0, _cfg.BagSlots - Bag.Count),
            RegionName = "Keldan",
            RegionIndex = 18,
            MountedOn = Cart.Held ? CartId : Goat is { Mounted: true } ? GoatId : null,
            Buffs = Protected ? [new ActiveBuffInfo(DangerRules.InnerLightBuff, _protectedAt!.Value.ToUnixTimeSeconds(), InnerLightSeconds)] : [],
            NearbyEnemies = AllEnemies.Select((en, i) => (en, i)).Where(x => x.en.Pos.DistanceTo(Me) <= 40)
                .Select(x => new EnemyInfo(777 + (ulong)x.i, "Wolf", x.en.Pos.Server) { MaxStep = SimEnemy.MaxStep, NoticedMe = !x.en.Returning && (x.en.Engaged || x.en.Pos.DistanceTo(Me) <= EnemyDetect && CanCome(x.en)), ChasingMe = x.en.Engaged, Threat = x.en.HasBitten && x.en.Engaged ? 5 : 0 })
                .ToList(),
            ClimateDamage = ClimateDamage,
        };
    }

    private CartInfo? BuildGoat() => Goat is not { Out: true, Mounted: false } g || !_cfg.GoatFollows || SimVehicles.Hex(g.Pos, Me) > VehicleRule.LootReach ? null
        : new CartInfo(GoatId, g.Pos.Server, false, g.Cargo.Count(b => b.Qty > 0), g.Cargo.Length, g.Cargo.Count(b => b.Qty < b.Cap))
        {
            Slots = g.Cargo.Select(b => new CargoSlot(b.Qty > 0 ? b.Item : null, b.Qty, b.Cap)).ToList(),
            ProvenEmpty = g.Cargo.Length > 0 && g.Cargo.All(b => b.Qty <= 0),
        };

    private CartInfo? BuildCart() => !Cart.Out ? null
        : new CartInfo(CartId, Cart.Pos.Server, Cart.Held, Cart.Used, Cart.Slots.Length, Cart.Slots.Count(s => s.Qty < s.Cap))
        {
            Slots = Cart.Slots.Select(s => new CargoSlot(s.Qty > 0 ? s.Item : null, s.Qty, s.Cap)).ToList(),
            ProvenEmpty = Cart.Slots.Length > 0 && Cart.Slots.All(s => s.Qty <= 0),
        };
}

// Point en cases de l'écran.
public readonly record struct P(double E, double N)
{
    public static P operator +(P a, P b) => new(a.E + b.E, a.N + b.N);
    public static P operator -(P a, P b) => new(a.E - b.E, a.N - b.N);
    public static P operator *(P a, double k) => new(a.E * k, a.N * k);
    public double Length => Math.Sqrt(E * E + N * N);
    public double DistanceTo(P o) => (this - o).Length;
    public ServerPosition Server => new(E * 3, N * 3);
    public static P From(ServerPosition s) => new(s.X / 3, s.Z / 3);
    public override string ToString() => $"N {N:0}, E {E:0}";
}

public readonly record struct Rect(double E1, double N1, double E2, double N2)
{
    public bool Contains(P p) => p.E >= E1 && p.E <= E2 && p.N >= N1 && p.N <= N2;
    public bool Crosses(P a, P b)
    {
        var n = Math.Max(40, (int)(a.DistanceTo(b) * 4));
        for (var i = 0; i <= n; i++)
        {
            if (Contains(a + (b - a) * (i / (double)n)))
            {
                return true;
            }
        }
        return false;
    }
}

public sealed class Stack(int item, int qty)
{
    public int Item { get; } = item;
    public int Qty { get; set; } = qty;
}

public sealed class SimTree(ulong id, int tier, bool young, P pos, int health, string? planted = null, HarvestKind kind = HarvestKind.Bois)
{
    // Bois, pierre ou cueillette (E-011, E-012) : la même « ressource » du simulateur, avec le nom, l'identifiant et l'étiquette du jeu.
    public HarvestKind Kind { get; } = kind;
    // « Planted » ou « Fully Grown » : planté par un joueur (null : sauvage).
    public string? PlantedKind { get; } = planted;
    public bool Planted => PlantedKind is not null;
    public ulong Id { get; } = id;
    public int Tier { get; } = tier;
    public bool Young { get; private set; } = young;
    public P Pos { get; } = pos;
    public int Health { get; set; } = health;
    public int MaxHealth { get; private set; } = health;
    public bool Alive { get; private set; } = true;
    public DateTimeOffset? RegrowAt { get; private set; }
    // Heure de repousse annoncée par les données du jeu (ce que le bot calcule) ; RegrowAt peut venir plus tard (Delay).
    public DateTimeOffset? AnnouncedAt { get; private set; }
    public string Name => Kind switch
    {
        HarvestKind.Pierre => Other.Name,
        HarvestKind.Cueillette => Other.Name,
        _ => PlantedKind ?? $"{(Young ? "Young" : "Mature")} {(Tier switch { 1 => "Birch", 2 => "Spruce", 3 => "Oak", _ => "Pine" })} Tree",
    };

    public string Tag => Kind == HarvestKind.Bois ? "Tree" : Other.Tag;

    // Roche ou plante de la liste blanche du bot (WildRocks, WildPlants) au palier de la ressource ; deux sortes par palier si possible.
    private (int Id, string Name, string Tag) Other
    {
        get
        {
            var list = Kind == HarvestKind.Pierre
                ? WildRocks.Allowed.Where(x => x.Value.Tier == Tier).Select(x => (x.Key, x.Value.Name, x.Value.Tag)).ToList()
                : WildPlants.Allowed.Where(x => x.Value.Tier == Tier).Select(x => (x.Key, x.Value.Name, x.Value.Tag)).ToList();
            return list.Count == 0 ? (990_100 + Tier, "Unknown Thing", "Unknown") : list[(int)(Id % (ulong)list.Count)];
        }
    }

    // Identifiant de ressource du jeu (WildTrees) ; arbres plantés : identifiants du jeu (BitJita) ou inventés hors liste.
    public int ResourceId => Kind != HarvestKind.Bois ? Other.Id : PlantedKind switch
    {
        "Planted Pine Tree" => 3011009,
        "Fully Grown Pine Tree" => 3012009,
        "Fertile Pine Tree Sapling" => 3_990_001,
        "Fertile Pine Tree" => 3_990_002,
        "Fertile Mature Pine Tree" => 3_990_003,
        not null => 3_990_000,
        null => WildTreesCopy.IdOf(Name) is var id and > 0 ? id : 990_000 + Tier,
    };

    public void Fell(DateTimeOffset regrow)
    {
        Alive = false;
        Health = 0;
        RegrowAt = AnnouncedAt = regrow;
    }

    // Repousse plus lente que prévu : le vrai retour recule, l'heure annoncée reste.
    public void Delay(TimeSpan by) => RegrowAt = RegrowAt is { } at ? at + by : null;

    // Revenu ailleurs (nouvelle entité) ou perdu : celui-ci ne repousse plus ; l'heure annoncée reste (la mémoire du bot l'attend).
    public void Gone() => RegrowAt = null;

    public void Regrow(int health)
    {
        Alive = true;
        Health = MaxHealth = health;
        RegrowAt = AnnouncedAt = null;
    }
}

public sealed class SimCart(P pos, int slots, int cap)
{
    public P Pos { get; set; } = pos;
    public bool Out { get; set; } = true;
    public bool Held { get; set; }
    public CargoBox[] Slots { get; } = Enumerable.Range(0, slots).Select(_ => new CargoBox(cap)).ToArray();
    public List<Stack> Items { get; } = [];
    public int Used => Slots.Count(s => s.Qty > 0);
    public int Total => Slots.Sum(s => s.Qty);

    public bool Add(int item)
    {
        var box = Slots.FirstOrDefault(s => s.Qty > 0 && s.Item == item && s.Qty < s.Cap) ?? Slots.FirstOrDefault(s => s.Qty == 0);
        if (box is null)
        {
            return false;
        }
        box.Item = item;
        box.Qty++;
        return true;
    }
}

public sealed class CargoBox(int cap)
{
    public int Item { get; set; }
    public int Qty { get; set; }
    public int Cap { get; } = cap;
}

public sealed class SimGoat(P pos, int slots, int cargoSlots, int cap)
{
    public CargoBox[] Cargo { get; } = Enumerable.Range(0, cargoSlots).Select(_ => new CargoBox(cap)).ToArray();

    public bool AddCargo(int item)
    {
        var box = Cargo.FirstOrDefault(s => s.Qty > 0 && s.Item == item && s.Qty < s.Cap) ?? Cargo.FirstOrDefault(s => s.Qty == 0);
        if (box is null)
        {
            return false;
        }
        box.Item = item;
        box.Qty++;
        return true;
    }

    public P Pos { get; set; } = pos;
    public bool Out { get; set; }

    // Monté dessus (Maj+B l'a prise : capacité 1) : le serveur la montre « tirée ».
    public bool Mounted { get; set; }
    public int SlotCount { get; } = slots;
    public List<Stack> Items { get; } = [];
}

public sealed class SimEnemy(P pos, DateTimeOffset leaves)
{
    // Un ennemi ne s'éloigne pas à plus de 15 cases de son point d'apparition (laisse).
    public P Home { get; } = pos;
    public P Pos { get; set; } = pos;
    public DateTimeOffset Leaves { get; } = leaves;
    // Marche franchie par un Jakyl (Enemies.MaxStepOf).
    public const int MaxStep = 6;
    public DateTimeOffset NextBite { get; set; }
    // Coup moyen du jeu (DATA/Enemy, fiche 09, 2.3) : Jakyl 8-16, Alpha Jakyl 15-27, King Jakyl 36-66.
    public const double JakylBite = 12, AlphaBite = 21, KingBite = 51;
    public double Bite { get; init; } = JakylBite;
    // Vitesse max du jeu ÷ joueur à pied (18) : Jakyl 20, Alpha et King Jakyl 24.
    public double SpeedVsWalk => Bite >= AlphaBite ? 24.0 / 18 : 20.0 / 18;
    // Combat (poursuite à vitesse max), retour au repos (ne réagit plus), morsure lancée (coup à cette heure).
    public bool Engaged { get; set; }
    public bool Returning { get; set; }
    public DateTimeOffset? BiteAt { get; set; }
    public bool HasBitten { get; set; }
}

public sealed class SimRival(SimTree tree, DateTimeOffset until)
{
    public SimTree Tree { get; } = tree;
    public DateTimeOffset Until { get; } = until;
    public DateTimeOffset NextHit { get; set; } = DateTimeOffset.MinValue;
}

// Ce qui s'est vraiment passé (le monde fait foi), et les anomalies vues.
public sealed class SimTally
{
    public long Hits;
    public int TreesFelled;
    public int YoungFelled;
    public int LogsCut;
    public int LogsLost;
    public int ItemsGot;
    public int ItemsLost;
    public int Meals;
    // Dont repas de la fenêtre (AppAutoEat).
    public int AutoMeals;
    public int Spawned { get; set; }
    // Premier coup porté de la nuit, et chèvre sortie à ce moment.
    public DateTimeOffset? FirstCutAt { get; set; }
    public bool FirstCutWithGoat { get; set; }
    public int Bites;
    public int Deaths;
    // Repousse dans le morceau (25/12) : arbres revenus ailleurs, arbres perdus ; chaînes de coups arrêtées faute d'endurance.
    public int RegrownElsewhere;
    public int RegrowLost;
    public int StaminaStops;
    public int AppResumesLost;
    // Temps entre un arrêt faute d'endurance et le coup suivant (repos compris : ≈ 40 s au mieux avec le bonus du repas).
    public TimeSpan StaminaStopTime;
    public int DeepWater;
    public int LogsDeposited;
    public int Deposits;
    public int ItemsDeposited;
    public int FoodOrToolsDeposited;
    public List<(DateTimeOffset At, string Kind, string Text)> Anomalies { get; } = [];
    // Pannes injectées (pas des anomalies du bot).
    public List<(DateTimeOffset At, string Kind, string Text)> Events { get; } = [];

    public void Anomaly(DateTimeOffset at, string kind, string text)
    {
        // Une anomalie répétée n'est gardée qu'une fois par minute (troncs qui tombent un par un).
        if (Anomalies.Count > 0 && Anomalies[^1].Kind == kind && at - Anomalies[^1].At < TimeSpan.FromMinutes(1))
        {
            return;
        }
        Anomalies.Add((at, kind, text));
    }
}

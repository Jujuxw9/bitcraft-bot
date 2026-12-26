using BitcraftBot.Engine;
using BitcraftBot.Engine.Deposit;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// Chantier 5 (trajets longs, 21/12) : chemin sur la grille hexagonale, tronçons, tâche « Aller à … » rejouée sur un
// terrain factice (lac, falaise, mur invisible au relief = bâtiment), avec chariot et chèvre.
public class EngineLongTripTests
{
    // Terrain factice : sol plat (hauteur 10) partout, sauf les cases réglées.
    private sealed class Ground
    {
        public Dictionary<(int, int), (short, short)> Cells { get; } = [];

        public HashSet<(int, int)> Unknown { get; } = [];

        public (short Elevation, short Water)? At(int e, int n) =>
            Unknown.Contains((e, n)) ? null : Cells.TryGetValue((e, n), out var c) ? c : ((short)10, (short)0);

        public void Lake(int e0, int n0, int e1, int n1, short depth = 8)
        {
            for (var e = e0; e <= e1; e++)
            {
                for (var n = n0; n <= n1; n++)
                {
                    Cells[(e, n)] = (10, (short)(10 + depth));
                }
            }
        }

        public void Plateau(int e0, int n0, int e1, int n1, short height)
        {
            for (var e = e0; e <= e1; e++)
            {
                for (var n = n0; n <= n1; n++)
                {
                    Cells[(e, n)] = (height, 0);
                }
            }
        }
    }

    // Monde de trajet factice : la marche avance en ligne droite et s'arrête devant un mur (invisible au relief).
    private sealed class FakeTrip(EngineHarness h, Ground ground) : ITripServices
    {
        public HashSet<(int, int)> Walls { get; } = [];

        public List<(double E, double N)> Legs { get; } = [];

        public Func<ServerPosition?> GoatAt { get; set; } = () => null;

        public bool CartDropsOnLeg { get; set; }

        public Action<double, double>? OnStep { get; set; }

        public int Retakes;

        public int Drops;

        public List<ClaimInfo> ClaimList { get; } = [];

        public IReadOnlyList<ClaimInfo> Claims => ClaimList;

        public ServerPosition? Stash { get; set; }

        // Chariot à cette distance derrière le personnage (petites cases) ; poussé au loin au premier lâcher.
        public double CartBehind { get; set; }

        public double PushedOnFirstDrop { get; set; }

        // Place du chariot au premier lâcher.
        public ServerPosition? FirstDrop { get; private set; }

        public Task<SkillResult> DropCartAsync(CancellationToken token)
        {
            Drops++;
            FirstDrop ??= h.World.Cart?.Position;
            h.World.UpdateCart(c => c with { Held = false, Position = new ServerPosition(c.Position.X - (Drops == 1 ? PushedOnFirstDrop : 0), c.Position.Z) });
            return Task.FromResult(SkillResult.Ok());
        }

        public Func<int, int, (short Elevation, short Water)?> Terrain(double east, double north, double radius) => ground.At;

        public ServerPosition? Goat => GoatAt();

        public bool TakeRefused { get; set; }

        public Task<SkillResult> TakeCartAsync(CancellationToken token)
        {
            Retakes++;
            if (TakeRefused)
            {
                return Task.FromResult(SkillResult.Failed("la chèvre est plus près", canRetry: true));
            }
            if (Drops > 0 && PushedOnFirstDrop > 0 && h.World.Cart is { } far)
            {
                Pos = (far.Position.ScreenEast, far.Position.ScreenNorth); // prendre le chariot met le personnage à côté
            }
            h.World.UpdateCart(c => c with { Held = true });
            return Task.FromResult(SkillResult.Ok());
        }

        // Marches figées : tant que > 0, la marche ne bouge pas et ne rend la main qu'à l'annulation.
        public int FrozenWalks { get; set; }

        // Prochains tronçons ratés avant tout clic (NotSent), sans bouger.
        public int NotSentWalks { get; set; }

        // Fin de la marche d'avant pendant ce tronçon jamais parti (cases vers l'est).
        public double DriftWhenNotSent { get; set; }

        // 24/12 : écran qui refuse les gestes jusqu'à cette heure : chaque tronçon attend 20 s (comme la fenêtre) puis ne part pas.
        public DateTimeOffset RefusedUntil { get; set; } = DateTimeOffset.MinValue;

        // v0.5.27 : jeu planté (processus absent) ; la marche en cours s'arrête là, sans jamais rendre la main d'elle-même.
        public bool Crashed { get; set; }

        public bool GameGone() => Crashed;

        public string? GesturesRefused() => h.Clock.Now < RefusedUntil ? "le jeu n'est pas prêt (jeu sans ses barres)" : null;

        // Attente d'un tronçon refusé par l'écran avant de rendre la main (0 = refus immédiat, sans attente).
        public TimeSpan RefusedWait { get; set; } = TimeSpan.FromSeconds(20);

        // Un appel sur deux figé (1er, 3e…) : les départs par une case voisine marchent, les tronçons se figent.
        public bool FreezeOdd { get; set; }

        public async Task<SkillResult> WalkLegAsync(double east, double north, CancellationToken token)
        {
            Legs.Add((east, north));
            if (GesturesRefused() is { } refused)
            {
                if (RefusedWait > TimeSpan.Zero)
                {
                    await h.Skills.WaitAsync(RefusedWait, token);
                }
                return SkillResult.Failed($"pas parti : {refused}", canRetry: true) with { NotSent = true };
            }
            if (NotSentWalks > 0)
            {
                NotSentWalks--;
                Pos = (Pos.E + DriftWhenNotSent, Pos.N);
                return SkillResult.Failed("le personnage marche encore", canRetry: true) with { NotSent = true };
            }
            if (FrozenWalks > 0 || (FreezeOdd && Legs.Count % 2 == 1))
            {
                FrozenWalks--;
                await Task.Delay(Timeout.Infinite, token);
            }
            Assert.True(TripLegs.Dist(Pos.E, Pos.N, east, north) <= 30.01, "tronçon de plus de 30 cases");
            // 27/12 : pas joignable tout droit : le jeu fait lui-même le détour, case par case.
            var held = h.World.Cart is { Held: true };
            if (!PathCheck.CheckLeg(Pos.E, Pos.N, east, north, ground.At).Allowed
                && GameWalk.Path(HexPathfinder.CellOf(Pos.E, Pos.N), HexPathfinder.CellOf(east, north), ground.At, held) is { } route)
            {
                foreach (var c in route)
                {
                    var (re, rn) = TripLegs.Center(c);
                    if (await StraightAsync(re, rn, token) is { Outcome: not SkillOutcome.Ok } stopped)
                    {
                        return stopped;
                    }
                }
                return SkillResult.Ok();
            }
            return await StraightAsync(east, north, token);
        }

        private async Task<SkillResult> StraightAsync(double east, double north, CancellationToken token)
        {
            var (e, n) = Pos;
            var len = TripLegs.Dist(e, n, east, north);
            var steps = (int)Math.Ceiling(len / 0.25);
            for (var i = 1; i <= steps; i++)
            {
                var t = i / (double)steps;
                var ne = e + (east - e) * t;
                var nn = n + (north - n) * t;
                var c = HexPathfinder.CellOf(ne, nn);
                var cell = ground.At(c.E, c.N);
                Assert.False(cell is { } v && v.Water - v.Elevation >= PathCheck.SwimDepth, $"nage en E {c.E}, N {c.N}");
                if (Walls.Contains(c))
                {
                    await h.Skills.WaitAsync(TimeSpan.FromSeconds(5), token);
                    return SkillResult.Failed("bloqué devant un obstacle", canRetry: true);
                }
                if (Crashed)
                {
                    await Task.Delay(Timeout.Infinite, token);
                }
                Pos = (ne, nn);
                OnStep?.Invoke(ne, nn);
                if (h.World.Cart is { Held: true })
                {
                    h.World.UpdateCart(k => k with { Position = new ServerPosition(ne * 3 - CartBehind, nn * 3) });
                }
            }
            await h.Skills.WaitAsync(TimeSpan.FromSeconds(len), token);
            if (CartDropsOnLeg)
            {
                CartDropsOnLeg = false;
                h.World.UpdateCart(c => c with { Held = false });
            }
            return SkillResult.Ok();
        }

        public (double E, double N) Pos
        {
            get => h.World.Snapshot?.Position is { } p ? (p.ScreenEast, p.ScreenNorth) : (0, 0);
            set => h.World.Update(s => s with { Position = new ServerPosition(value.E * 3, value.N * 3) });
        }
    }

    private static (EngineHarness H, Ground G, FakeTrip T) Setup(double e, double n)
    {
        var h = new EngineHarness();
        var g = new Ground();
        var t = new FakeTrip(h, g);
        h.World.Snapshot = new PlayerSnapshot { Health = 100, Satiation = 100 };
        t.Pos = (e, n);
        return (h, g, t);
    }

    [Fact]
    public void HexNeighborsAreSixAndSymmetric()
    {
        foreach (var (e, n) in new[] { (10, 10), (10, 11), (0, 0), (7, 3) })
        {
            var ns = HexPathfinder.Neighbors(e, n).ToList();
            Assert.Equal(6, ns.Distinct().Count());
            foreach (var x in ns)
            {
                Assert.Contains((e, n), HexPathfinder.Neighbors(x.E, x.N));
                Assert.Equal(1, HexPathfinder.Distance((e, n), x));
            }
        }
        Assert.Equal(10, HexPathfinder.Distance((0, 0), (10, 0)));
    }

    [Fact]
    public void PathGoesAroundLakeAndCliff()
    {
        var g = new Ground();
        g.Lake(40, -20, 50, 20);           // lac profond en travers
        g.Plateau(60, -30, 62, 30, 30);    // falaise (écart 20)
        var r = HexPathfinder.Find((0, 0), (100, 0), g.At);
        Assert.True(r.Found, r.Refusal);
        var prev = (0, 0);
        foreach (var c in r.Cells)
        {
            Assert.Null(HexPathfinder.StepRefusal(g.At(prev.Item1, prev.Item2), g.At(c.E, c.N), true));
            Assert.Contains(c, HexPathfinder.Neighbors(prev.Item1, prev.Item2));
            prev = c;
        }
        Assert.True(HexPathfinder.Distance(r.Cells[^1], (100, 0)) <= 2);
    }

    [Fact]
    public void NoPathWhenGoalWalledByCliffs()
    {
        var g = new Ground();
        g.Plateau(80, -10, 120, 10, 40);
        g.Plateau(95, -3, 105, 3, 10); // cuvette au milieu du plateau : creux de 30
        var r = HexPathfinder.Find((0, 0), (100, 0), g.At, new HexPathOptions { AllowUnknown = false });
        Assert.False(r.Found);
        Assert.NotNull(r.Refusal);
    }

    [Fact]
    public void CartPrefersDryDetourOverFord()
    {
        var g = new Ground();
        g.Lake(20, -6, 22, 6, depth: 2); // gué peu profond, contournable
        var foot = HexPathfinder.Find((0, 0), (40, 0), g.At);
        var cart = HexPathfinder.Find((0, 0), (40, 0), g.At, new HexPathOptions { WithCart = true });
        Assert.True(foot.ShallowCells > 0);
        Assert.Equal(0, cart.ShallowCells);
    }

    [Fact]
    public void LegsAreCheckedAndShort()
    {
        var g = new Ground();
        var r = HexPathfinder.Find((0, 0), (100, 40), g.At);
        var leg = TripLegs.Next(r.Cells, 0.5, 0.5, g.At)!;
        Assert.True(TripLegs.Dist(0.5, 0.5, leg.East, leg.North) <= TripLegs.DefaultMaxLeg);
        Assert.True(TripLegs.Dist(0.5, 0.5, leg.East, leg.North) >= TripLegs.DefaultMaxLeg - 2);
    }

    [Fact]
    public void ClaimFoundByName()
    {
        var claims = new[]
        {
            new ClaimInfo(1, "Snowrest", 0, true, new ServerPosition(300, 300), 10, 0),
            new ClaimInfo(2, "Riverwood", 0, false, new ServerPosition(3000, 6000), 10, 0),
        };
        Assert.Equal((1000.0, 2000.0), TripDestinations.ClaimCenter(claims, "riverwood"));
        Assert.Null(TripDestinations.ClaimCenter(claims, "Atlantis"));
    }

    [Fact]
    public async Task LongTripOnFlatGroundArrives()
    {
        var (h, _, t) = Setup(0.5, 0.5);
        var stop = await h.RunAsync(new TripTask(new LongTripRequest(200, 60, "Riverwood"), t));
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.Contains("arrivé à Riverwood", stop.Reason);
        Assert.InRange(t.Legs.Count, 7, 14);
        Assert.True(TripLegs.Dist(t.Pos.E, t.Pos.N, 200, 60) <= 3);
    }

    // Coin dangereux (rayon 15) entre le bot et le but, avec le chariot : jamais traversé, même quand un lac et une falaise
    // ferment un côté ou poussent vers le coin.
    [Theory]
    [InlineData("plat")]
    [InlineData("lac au nord")]
    [InlineData("falaise des deux côtés")]
    public async Task DangerSpotIsNeverCrossed(string kind)
    {
        var (h, g, t) = Setup(0.5, 0.5);
        if (kind == "lac au nord")
        {
            g.Lake(30, 10, 70, 120);
        }
        if (kind == "falaise des deux côtés")
        {
            g.Plateau(45, 24, 46, 90, 40);
            g.Plateau(45, -90, 46, -24, 40);
        }
        h.World.Cart = new(77, h.World.Snapshot!.Position!.Value, true, 0, 1, 1) { Slots = [new CargoSlot(null, 0, 250)] };
        var spot = new AvoidSpot(new ServerPosition(50 * 3, 0), 15);
        var seen = new List<double>();
        t.OnStep = (e, n) => seen.Add(TripLegs.Dist(e, n, 50, 0));
        var stop = await h.RunAsync(new TripTask(new LongTripRequest(100, 0, "zone", WithCart: true) { Avoid = [spot] }, t));
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.True(seen.Min() > 15, $"{seen.Min():0.0}");
    }

    // Départ dans le coin, but à l'opposé : sortie par le plus court (jamais nettement plus près du centre), puis plus jamais dedans.
    // Départ ou but juste dehors : jamais dedans. Pas de 0,25 case.
    [Theory]
    [InlineData(47, 0, 100, 0)]
    [InlineData(44, 0, 100, 0)]
    [InlineData(44, 3, 100, -7)]
    [InlineData(36, 0, 100, 0)]
    [InlineData(35.2, 0, 100, 0)]
    [InlineData(34.8, 0, 100, 0)]
    [InlineData(33.5, 0, 100, 0)]
    [InlineData(50, 14, 50, -60)]
    [InlineData(0.5, 0.5, 65.2, 0)]
    [InlineData(34.8, 0, 65.2, 0)]
    [InlineData(50, 0, 100, 0)]
    public async Task DangerSpotIsLeftTheShortWay(double e0, double n0, double e1, double n1)
    {
        var (h, _, t) = Setup(e0, n0);
        var start = TripLegs.Dist(e0, n0, 50, 0);
        var seen = new List<double>();
        t.OnStep = (e, n) => seen.Add(TripLegs.Dist(e, n, 50, 0));
        var stop = await h.RunAsync(new TripTask(new LongTripRequest(e1, n1, "zone") { Avoid = [new AvoidSpot(new ServerPosition(50 * 3, 0), 15)] }, t));
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.True(seen.Min() > Math.Min(15, start) - 1, $"au plus près {seen.Min():0.0}, départ {start:0.0}");
        Assert.True(seen.SkipWhile(d => d <= 15).All(d => d > 15), "retour dans le coin");
        var cells = seen.Count(d => d <= 15) * 0.25;
        Assert.True(cells <= Math.Max(0, 15 - start) * 1.3 + 2, $"{cells:0.0} cases dans le coin, départ {start:0.0}");
    }

    // Retour au stash ou reprise du chariot : le coin est contourné, départ dedans compris.
    [Theory]
    [InlineData(0.5, false)]
    [InlineData(40, false)]
    [InlineData(0.5, true)]
    public async Task SoftDangerSpotIsAvoidedWhenPossible(double e0, bool cart)
    {
        var (h, _, t) = Setup(e0, 0.5);
        if (cart)
        {
            h.World.Cart = new(77, h.World.Snapshot!.Position!.Value, true, 0, 1, 1) { Slots = [new CargoSlot(null, 0, 250)] };
        }
        var start = TripLegs.Dist(e0, 0.5, 50, 0);
        var seen = new List<double>();
        t.OnStep = (e, n) => seen.Add(TripLegs.Dist(e, n, 50, 0));
        var stop = await h.RunAsync(new TripTask(new LongTripRequest(100, 0, "Riverwood", WithCart: cart), t) { Soft = [Spot] });
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.True(seen.Min() > Math.Min(15, start) - 1, $"au plus près {seen.Min():0.0}");
    }

    private static readonly AvoidSpot Spot = new(new ServerPosition(50 * 3, 0), 15);

    // Jamais bloquant : but dans le coin (chariot laissé là), départ et but dedans, ou seul passage dans le coin.
    [Theory]
    [InlineData(0.5, 50, false)]
    [InlineData(45, 56, false)]
    [InlineData(0.5, 100, true)]
    public async Task SoftDangerSpotNeverBlocksTheTrip(double e0, double e1, bool wall)
    {
        var (h, g, t) = Setup(e0, 0.5);
        if (wall)
        {
            g.Plateau(49, 6, 50, 700, 40);
            g.Plateau(49, -700, 50, -6, 40);
        }
        var stop = await h.RunAsync(new TripTask(new LongTripRequest(e1, 0, "chariot"), t) { Soft = [Spot] });
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.True(TripLegs.Dist(t.Pos.E, t.Pos.N, e1, 0) <= 3);
    }

    // Relecture du 22/12 : le détour menait dans un endroit sans tronçon possible, et le trajet échouait alors que le chemin normal passait.
    // Terrains tirés au hasard (lacs, plateaux, murs, coins) : ces graines échouaient.
    [Theory]
    [InlineData(385)]
    [InlineData(1635)]
    [InlineData(2628)]
    public async Task SoftDetourDeadEndFallsBackToTheNormalPath(int seed)
    {
        var r = new Random(seed);
        var (h, g, t) = Setup(0.5, 0.5);
        double goal = r.Next(20, 160);
        bool Near(double e, double n, int e0, int n0, int e1, int n1) => e0 - 3 <= e && e1 + 3 >= e && n0 - 3 <= n && n1 + 3 >= n;
        for (var i = 0; i < r.Next(0, 14); i++)
        {
            int e = r.Next(-20, 180), n = r.Next(-60, 60), w = r.Next(1, 25), d = r.Next(1, 40);
            if (Near(0, 0, e, n, e + w, n + d) || Near(goal, 0, e, n, e + w, n + d))
            {
                continue;
            }
            if (r.Next(2) == 0)
            {
                g.Lake(e, n, e + w, n + d);
            }
            else
            {
                g.Plateau(e, n, e + w, n + d, 40);
            }
        }
        for (var i = 0; i < r.Next(0, 8); i++)
        {
            int e = r.Next(3, 160), n = r.Next(-25, 25);
            for (var k = 0; k < 8 && Math.Abs(e - goal) >= 4; k++)
            {
                t.Walls.Add((e, n + k));
            }
        }
        var spots = Enumerable.Range(0, r.Next(1, 5)).Select(_ => new AvoidSpot(new ServerPosition(r.Next(-10, 170) * 3, r.Next(-20, 20) * 3), 15)).ToList();
        var stop = await h.RunAsync(new TripTask(new LongTripRequest(goal, 0, "Riverwood"), t) { Soft = spots });
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
    }

    // Seul passage dans le coin : pas de trajet, le bot ne bouge pas.
    [Fact]
    public async Task OnlyWayThroughADangerSpotIsRefusedWithoutMoving()
    {
        var (h, g, t) = Setup(0.5, 0.5);
        g.Plateau(49, 6, 50, 700, 40);
        g.Plateau(49, -700, 50, -6, 40);
        var stop = await h.RunAsync(new TripTask(new LongTripRequest(100, 0, "zone") { Avoid = [new AvoidSpot(new ServerPosition(50 * 3, 0), 15)] }, t));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.StartsWith(LongTrip.NoPath, stop.Reason);
        Assert.Empty(t.Legs);
        // Même terrain sans coin dangereux : le passage est pris.
        Assert.Equal(StopKind.Fin, (await h.RunAsync(new TripTask(new LongTripRequest(100, 0, "zone"), t))).Kind);
    }

    [Fact]
    public async Task LongTripAroundLakeNeverSwims()
    {
        var (h, g, t) = Setup(0.5, 0.5);
        g.Lake(50, -40, 70, 40);
        var stop = await h.RunAsync(new TripTask(new LongTripRequest(120, 0, "Riverwood"), t));
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
    }

    [Fact]
    public async Task WallUnknownToTerrainIsLearnedAndAvoided()
    {
        var (h, _, t) = Setup(0.5, 0.5);
        // Bâtiment de 9 cases de large en travers du chemin, invisible au relief.
        for (var n = -4; n <= 4; n++)
        {
            for (var e = 30; e <= 31; e++)
            {
                t.Walls.Add((e, n));
            }
        }
        var task = new TripTask(new LongTripRequest(80, 0, "Riverwood"), t);
        var stop = await h.RunAsync(task);
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason + "\n");
        Assert.NotEmpty(task.Trip!.Blocked);
        Assert.True(task.Trip.Stucks >= 1);
    }

    [Fact]
    public async Task EnclosedByWallsStopsAfterFiveStucks()
    {
        var (h, _, t) = Setup(0.5, 0.5);
        for (var e = -60; e <= 60; e++)
        {
            for (var n = -60; n <= 60; n++)
            {
                if (HexPathfinder.Distance((0, 0), (e, n)) is 6 or 7)
                {
                    t.Walls.Add((e, n));
                }
            }
        }
        var stop = await h.RunAsync(new TripTask(new LongTripRequest(100, 0, "Riverwood"), t));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains("bloqué", stop.Reason);
    }

    [Fact]
    public async Task TooFarIsRefused()
    {
        var (h, _, t) = Setup(0.5, 0.5);
        var stop = await h.RunAsync(new TripTask(new LongTripRequest(5000, 0, "Lune"), t));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Empty(t.Legs);
    }

    [Fact]
    public async Task CartMustBeHeldAndIsRetakenOnTheWay()
    {
        var (h, _, t) = Setup(0.5, 0.5);
        var noCart = await h.RunAsync(new TripTask(new LongTripRequest(60, 0, "Riverwood", WithCart: true), new NoRetake(t)));
        Assert.Equal(StopKind.Echec, noCart.Kind);
        Assert.Contains("aucun chariot", noCart.Reason);

        h.World.Cart = new CartInfo(9, new ServerPosition(0, 0), Held: true, 0, 4, 4);
        t.CartDropsOnLeg = true;
        var stop = await h.RunAsync(new TripTask(new LongTripRequest(60, 0, "Riverwood", WithCart: true), t));
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.Equal(1, t.Retakes);
    }

    [Fact]
    public async Task GoatLeftBehindStopsTheTrip()
    {
        var (h, _, t) = Setup(0.5, 0.5);
        var missing = await h.RunAsync(new TripTask(new LongTripRequest(60, 0, "Riverwood", WithGoat: true), t));
        Assert.Contains("chèvre pas sortie", missing.Reason);

        t.Pos = (0.5, 0.5);
        t.GoatAt = () => new ServerPosition(0, 0); // la chèvre reste au départ
        var stop = await h.RunAsync(new TripTask(new LongTripRequest(60, 0, "Riverwood", WithGoat: true), t));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains("chèvre à la traîne", stop.Reason);

        t.Pos = (0.5, 0.5);
        t.GoatAt = () => new ServerPosition(t.Pos.E * 3 - 6, t.Pos.N * 3); // la chèvre suit à 2 cases
        var ok = await h.RunAsync(new TripTask(new LongTripRequest(60, 0, "Riverwood", WithGoat: true), t));
        Assert.True(ok.Kind == StopKind.Fin, ok.Reason);
    }

    // 24/12 : une chèvre coincée derrière un obstacle ne finit plus la nuit : attendue deux fois, puis le trajet continue sans elle.
    [Fact]
    public async Task AGoatThatNeverComesIsWaitedForTwiceThenLeft()
    {
        var (h, _, t) = Setup(0.5, 0.5);
        t.GoatAt = () => new ServerPosition(-60, 0);
        var trip = new LongTrip(h.World, t, h.Skills.WaitAsync, (_, _) => { });
        async Task<SkillResult> Go(double east) => await trip.RunAsync(new LongTripRequest(east, 0, "Riverwood", WithGoat: true), default);
        Assert.Contains("chèvre à la traîne", (await Go(40)).Reason);
        Assert.True((await Go(40)).IsOk);
        var before = h.Clock.Now;
        Assert.True((await Go(80)).IsOk);
        Assert.True(h.Clock.Now - before < TimeSpan.FromSeconds(60), "encore attendue");
        // Revenue : attendue de nouveau.
        t.GoatAt = () => new ServerPosition(t.Pos.E * 3 - 6, t.Pos.N * 3);
        Assert.True((await Go(100)).IsOk);
        t.GoatAt = () => new ServerPosition(0, 0);
        Assert.Contains("chèvre à la traîne", (await Go(140)).Reason);
    }

    // 24/12 : dépôt raté ou interrompu, chariot chargé garé au stash : il n'est jamais repris (la chèvre chargée peut être plus près que lui).
    [Theory]
    [InlineData(308, 0)]    // déjà à portée des deux : aucun pas
    [InlineData(360, 12)]   // reparti plus loin : revient à pied
    [InlineData(296, -30)]
    public async Task ACartParkedAtTheStashIsJoinedOnFootNeverRetaken(double x, double z)
    {
        var (h, _, t) = Setup(x / 3, z / 3);
        t.ClaimList.Add(new ClaimInfo(2, "Riverwood", 0, false, new ServerPosition(270, 0), 10, 0));
        t.Stash = new ServerPosition(300, 0);
        t.GoatAt = () => new ServerPosition(t.Pos.E * 3 - 6, t.Pos.N * 3);
        h.World.Cart = new CartInfo(9, new ServerPosition(307, 0), Held: false, 4, 4, 0);
        var stop = await h.RunAsync(new LongTripTask(TravelTarget.Depot, t));
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.Equal((0, 0), (t.Retakes, t.Drops));
        Assert.Equal(x == 308, t.Legs.Count == 0);
        Assert.True(LongTrip.ReadyToDeposit(h.World.Cart!, t.Stash.Value, h.World.Snapshot!.Position!.Value));
    }

    // Chariot chargé lâché trop loin du stash, chèvre chargée plus près que lui : au stash à pied, pour la vider. Loin de la ville : échec.
    [Theory]
    [InlineData(330, true)]
    [InlineData(900, false)]
    public async Task ACartThatCannotBeRetakenNearTheStashIsLeftWhileTheGoatIsEmptied(double x, bool ok)
    {
        var (h, _, t) = Setup(x / 3 + 1, 0);
        t.ClaimList.Add(new ClaimInfo(2, "Riverwood", 0, false, new ServerPosition(270, 0), 10, 0));
        t.Stash = new ServerPosition(300, 0);
        t.TakeRefused = true;
        t.GoatAt = () => new ServerPosition(t.Pos.E * 3 - 3, t.Pos.N * 3);
        h.World.Cart = new CartInfo(9, new ServerPosition(x, 0), Held: false, 4, 4, 0);
        var stop = await h.RunAsync(new LongTripTask(TravelTarget.Depot, t));
        Assert.Equal(ok, stop.Kind == StopKind.Fin);
        Assert.Equal(ok, h.World.Snapshot!.Position!.Value.DistanceTo(t.Stash.Value) <= DepositProcedure.ArrivedTiles);
        Assert.Equal(new ServerPosition(x, 0), h.World.Cart!.Position);
    }

    // Chariot garé impossible à rejoindre à pied : trajet d'avant (chariot repris), jamais un abandon.
    [Fact]
    public async Task AParkedCartThatCannotBeJoinedIsTakenAsBefore()
    {
        var (h, _, t) = Setup(120, 0);
        t.ClaimList.Add(new ClaimInfo(2, "Riverwood", 0, false, new ServerPosition(372, 0), 10, 0));
        t.Stash = new ServerPosition(300, 0);
        for (var n = -40; n <= 40; n++)
        {
            t.Walls.Add((109, n));
        }
        h.World.Cart = new CartInfo(9, new ServerPosition(307, 0), Held: false, 4, 4, 0);
        await h.RunAsync(new LongTripTask(TravelTarget.Depot, t));
        Assert.Contains(h.Log.Lines, l => l.Message.Contains("chariot garé pas rejoint"));
    }

    // Centre de la colonie entouré de murs : le bot va droit au stash, qui est le vrai but.
    [Fact]
    public async Task ABlockedTownCenterDoesNotKeepTheCartFromTheStash()
    {
        var (h, _, t) = Setup(0.5, 0.5);
        t.ClaimList.Add(new ClaimInfo(2, "Riverwood", 0, false, new ServerPosition(300, 0), 10, 0));
        t.Stash = new ServerPosition(300, 90);
        for (var e = 93; e <= 107; e++)
        {
            for (var n = -7; n <= 7; n++)
            {
                if (Math.Max(Math.Abs(e - 100), Math.Abs(n)) >= 5)
                {
                    t.Walls.Add((e, n));
                }
            }
        }
        h.World.Cart = new CartInfo(9, new ServerPosition(0, 0), Held: false, 4, 4, 0);
        var stop = await h.RunAsync(new LongTripTask(TravelTarget.Depot, t));
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.False(h.World.Cart!.Held);
        Assert.True(SettlementStash.GameDistance(h.World.Cart.Position, t.Stash.Value) <= SettlementStash.VehicleReach);
    }

    // Où que soit le chariot autour du stash, arrivé à une place choisie (à l'écart d'arrivée près), le personnage est à portée des deux.
    [Fact]
    public void JoinSpotsReachBothTheCartAndTheStash()
    {
        var stash = new ServerPosition(300, 600);
        for (var angle = 0.0; angle < 360; angle += 15)
        {
            for (var r = 3.0; r <= 10; r += 0.5)
            {
                var (sin, cos) = Math.SinCos(angle * Math.PI / 180);
                var cart = new ServerPosition(stash.X + r * cos, stash.Z + r * sin);
                if (!LongTrip.ParkedAt(new CartInfo(9, cart, false, 1, 1, 0), stash))
                {
                    continue;
                }
                foreach (var spot in LongTrip.JoinSpots(cart, stash))
                {
                    for (var off = 0; off < 360; off += 45)
                    {
                        var (s2, c2) = Math.SinCos(off * Math.PI / 180);
                        var me = new ServerPosition(spot.X + 3 * LongTrip.JoinArrival * c2, spot.Z + 3 * LongTrip.JoinArrival * s2);
                        Assert.True(LongTrip.ReadyToDeposit(new CartInfo(9, cart, false, 1, 1, 0), stash, me), $"angle {angle}, r {r}, arrivée {off}");
                    }
                }
            }
        }
    }

    [Fact]
    public async Task CycleSkillGoesToRiverwoodReadOnServerAndDropsCart()
    {
        var (h, _, t) = Setup(0.5, 0.5);
        t.ClaimList.Add(new ClaimInfo(2, "Riverwood", 0, false, new ServerPosition(300, 120), 10, 0)); // E 100, N 40
        h.World.Cart = new CartInfo(9, new ServerPosition(0, 0), Held: false, 4, 4, 0);
        var task = new LongTripTask(TravelTarget.Depot, t);
        var stop = await h.RunAsync(task);
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason + "\n");
        Assert.True(TripLegs.Dist(t.Pos.E, t.Pos.N, 100, 40) <= 3);
        Assert.Equal(1, t.Retakes);
        Assert.Equal(1, t.Drops);

        // Retour au point de coupe (position donnée) : même chemin à l'envers, chariot repris.
        var back = await h.RunAsync(new LongTripTask(new TravelTarget("point de coupe", new ServerPosition(3, 3)), t));
        Assert.True(back.Kind == StopKind.Fin, back.Reason);
        Assert.True(TripLegs.Dist(t.Pos.E, t.Pos.N, 1, 1) <= 3);
        Assert.Equal(2, t.Drops);
    }

    // Simulateur du 22/12 (dur 3012, réaliste 3033) : le chariot était lâché à plus de 10 petites cases du stash.
    [Theory]
    [InlineData(0, 1)]
    [InlineData(9, 2)] // lâché puis trouvé trop loin : repris une fois
    public async Task CartIsParkedWithinReachOfTheStash(double pushed, int drops)
    {
        var (h, _, t) = Setup(0.5, 0.5);
        t.ClaimList.Add(new ClaimInfo(2, "Riverwood", 0, false, new ServerPosition(300, 0), 10, 0));
        t.Stash = new ServerPosition(312, 0);
        (t.CartBehind, t.PushedOnFirstDrop) = (3, pushed);
        h.World.Cart = new CartInfo(9, new ServerPosition(0, 0), Held: false, 4, 4, 0);
        var stop = await h.RunAsync(new LongTripTask(TravelTarget.Depot, t));
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.Equal(drops, t.Drops);
        Assert.False(h.World.Cart!.Held);
        Assert.True(SettlementStash.GameDistance(h.World.Cart.Position, t.Stash.Value) <= SettlementStash.VehicleReach);
    }

    // Graine essai 4116 : ce côté du stash est bloqué ; un autre côté passe, le chariot finit à portée.
    [Fact]
    public async Task BlockedSideOfTheStashIsApproachedFromAnother()
    {
        var (h, _, t) = Setup(0.5, 0.5);
        t.ClaimList.Add(new ClaimInfo(2, "Riverwood", 0, false, new ServerPosition(300, 0), 10, 0));
        t.Stash = new ServerPosition(312, 0);
        t.CartBehind = 6;
        for (var n = -2; n <= 1; n++)
        {
            t.Walls.Add((101, n));
        }
        h.World.Cart = new CartInfo(9, new ServerPosition(0, 0), Held: false, 4, 4, 0);
        var stop = await h.RunAsync(new LongTripTask(TravelTarget.Depot, t));
        var log = string.Join("\n", h.Log.Lines.Select(l => l.Message));
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.Contains("essai par un autre côté", log);
        Assert.False(h.World.Cart!.Held);
        Assert.True(SettlementStash.GameDistance(h.World.Cart.Position, t.Stash.Value) <= SettlementStash.VehicleReach, log);
    }

    // Relecture : chercher un autre côté ne doit jamais finir plus mal. Encore utilisable (8 à 10) : lâché là, sans détour. Aucun côté
    // ne passe : chariot et personnage reviennent à la place d'avant.
    [Theory]
    [InlineData(101, 5, 306)]
    [InlineData(100, 20, 309)]
    [InlineData(100, 8, 312)]
    [InlineData(99, 30, 315)]
    public async Task LookingForAnotherSideNeverEndsFarther(int wall, int half, double stashX)
    {
        var (h, _, t) = Setup(0.5, 0.5);
        t.ClaimList.Add(new ClaimInfo(2, "Riverwood", 0, false, new ServerPosition(300, 0), 10, 0));
        var stash = new ServerPosition(stashX, 0);
        (t.Stash, t.CartBehind) = (stash, 3);
        for (var n = -half; n <= half; n++)
        {
            t.Walls.Add((wall, n));
        }
        h.World.Cart = new CartInfo(9, new ServerPosition(0, 0), Held: false, 4, 4, 0);
        var stop = await h.RunAsync(new LongTripTask(TravelTarget.Depot, t));
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.False(h.World.Cart!.Held);
        var first = SettlementStash.GameDistance(t.FirstDrop!.Value, stash);
        var last = SettlementStash.GameDistance(h.World.Cart.Position, stash);
        Assert.Equal(first <= SettlementStash.VehicleReach, t.Drops == 1);
        Assert.True(last <= SettlementStash.VehicleReach || last <= first + 3, $"{first:0.0} puis {last:0.0}");
    }

    // Bâtiment au milieu : impossible d'approcher ; deux blocages, chariot lâché là, trajet réussi (le dépôt jugera).
    [Fact]
    public async Task StashThatCannotBeApproachedDoesNotFailTheTrip()
    {
        var (h, _, t) = Setup(0.5, 0.5);
        t.ClaimList.Add(new ClaimInfo(2, "Riverwood", 0, false, new ServerPosition(300, 0), 10, 0));
        t.Stash = new ServerPosition(330, 0);
        t.CartBehind = 3;
        for (var n = -60; n <= 60; n++)
        {
            t.Walls.Add((102, n));
        }
        var start = h.Clock.Now;
        var trip = TimeSpan.FromSeconds(100); // 100 cases, 1 s chacune
        h.World.Cart = new CartInfo(9, new ServerPosition(0, 0), Held: false, 4, 4, 0);
        var stop = await h.RunAsync(new LongTripTask(TravelTarget.Depot, t));
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.False(h.World.Cart!.Held);
        // Repris une seule fois, pour les autres côtés.
        Assert.InRange(t.Drops, 1, 2);
        Assert.True(h.Clock.Now - start < trip + LongTrip.ParkTime + LongTrip.SidesMax + TimeSpan.FromSeconds(60), $"{h.Clock.Now - start}");
    }

    [Fact]
    public async Task UnknownDepotIsARetryableFailure()
    {
        var (h, _, t) = Setup(0.5, 0.5);
        var stop = await h.RunAsync(new LongTripTask(TravelTarget.Depot, t));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains("Riverwood", stop.Reason);
        Assert.Empty(t.Legs);
    }

    [Fact]
    public async Task UnreadTerrainWaitsThenStopsWithoutStucks()
    {
        var (h, g, t) = Setup(0.5, 0.5);
        for (var e = 15; e <= 60; e++)
        {
            for (var n = -200; n <= 200; n++)
            {
                g.Unknown.Add((e, n));
            }
        }
        var task = new TripTask(new LongTripRequest(80, 0, "Riverwood"), t);
        var stop = await h.RunAsync(task);
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains("aucun tronçon vérifiable", stop.Reason);
        Assert.Equal(0, task.Trip!.Stucks);
    }

    [Fact]
    public async Task FarCartIsLeftAndTripGoesOn()
    {
        var (h, _, t) = Setup(0.5, 0.5);
        t.ClaimList.Add(new ClaimInfo(2, "Riverwood", 0, false, new ServerPosition(150, 0), 10, 0));
        h.World.Cart = new CartInfo(9, new ServerPosition(300, 300), Held: false, 0, 4, 4); // à 140 cases
        var stop = await h.RunAsync(new LongTripTask(TravelTarget.Depot, t));
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.Equal(0, t.Retakes);
        Assert.True(h.Log.Has(BitcraftBot.Core.Logging.LogLevel.Alerte, "laissé sur place"));
    }

    [Fact]
    public async Task FrozenDepartureRestartsThroughNeighbourCell()
    {
        var (h, _, t) = Setup(0.5, 0.5);
        t.FrozenWalks = 1;
        var start = h.Clock.Now;
        var task = new TripTask(new LongTripRequest(60, 0, "Riverwood"), t);
        var stop = await h.RunAsync(task);
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.True(h.Log.Has(BitcraftBot.Core.Logging.LogLevel.Info, "reparti par la case voisine"));
        Assert.True(h.Clock.Now - start < TimeSpan.FromMinutes(5));
    }

    [Fact]
    public async Task FrozenWalkWhileCuttingFailsClearlyWithinTwoMinutes()
    {
        var (h, _, t) = Setup(0.5, 0.5);
        h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 0, 42, null) });
        t.FrozenWalks = int.MaxValue;
        var start = h.Clock.Now;
        var stop = await h.RunAsync(new TripTask(new LongTripRequest(60, 0, "Riverwood"), t));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains("marche figée", stop.Reason);
        Assert.Contains("coupe encore en cours", stop.Reason);
        Assert.True(h.Clock.Now - start < TimeSpan.FromMinutes(2.5), $"{(h.Clock.Now - start).TotalSeconds:0} s");
        Assert.Equal(3, t.Legs.Count); // le tronçon + 2 cases voisines
    }

    [Fact]
    public async Task RepeatedFreezesStopAfterTwoNeighbourRestarts()
    {
        var (h, _, t) = Setup(0.5, 0.5);
        t.FreezeOdd = true;
        var start = h.Clock.Now;
        var stop = await h.RunAsync(new TripTask(new LongTripRequest(100, 0, "Riverwood"), t));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains("marche figée", stop.Reason);
        Assert.True(h.Clock.Now - start < TimeSpan.FromMinutes(4), $"{(h.Clock.Now - start).TotalSeconds:0} s");
    }

    // Tâche d'essai : un LongTripRequest direct, dans un geste.
    private sealed class TripTask(LongTripRequest request, ITripServices services) : BotTask
    {
        public LongTrip? Trip { get; private set; }

        public IReadOnlyList<AvoidSpot>? Soft { get; init; }

        public override string Name => "Trajet d'essai";

        public override async Task<TaskEnd> RunAsync(TaskContext context)
        {
            Trip = new LongTrip(context.World, services, context.Skills.WaitAsync, context.Log)
            {
                BetweenLegs = _ => context.CheckGuardsAsync(),
                AvoidWhenPossible = Soft is { } spots ? () => spots : null,
            };
            var r = await Trip.RunAsync(request, context.Token);
            return r.IsOk ? TaskEnd.Finished("arrivé à " + request.Label) : TaskEnd.Failed(r.Reason ?? "raté");
        }
    }

    // Même monde, sans reprise du chariot.
    private sealed class NoRetake(ITripServices inner) : ITripServices
    {
        public Func<int, int, (short Elevation, short Water)?> Terrain(double east, double north, double radius) => inner.Terrain(east, north, radius);

        public Task<SkillResult> WalkLegAsync(double east, double north, CancellationToken token) => inner.WalkLegAsync(east, north, token);
    }

    // Relecture du 22/12 : clic au sol et fuite. Places cliquées : sur la ligne, dans l'ordre, jamais au-delà du but.
    [Theory]
    [InlineData(20)]
    [InlineData(4)]
    [InlineData(2)]
    public void GroundTargetsStayOnTheLineAndNeverPassTheGoal(double cases)
    {
        var me = new ServerPosition(300, 300);
        var goal = new ServerPosition(300 + cases * 3, 300);
        foreach (var steps in new[] { WalkRule.FleeSteps, WalkRule.GroundSteps(cases) })
        {
            var targets = WalkRule.GroundTargets(me, goal, steps);
            Assert.NotEmpty(targets);
            Assert.All(targets, t =>
            {
                Assert.Equal(300, t.Z, 3);
                Assert.InRange(t.X, 300.1, goal.X + 0.001);
            });
            Assert.Equal(targets.OrderByDescending(t => t.X), targets);
        }
    }

    // Attaque pendant un clic au sol : la fuite attend la fin du geste annulé, puis part ; un geste qui ne finit pas la refuse.
    [Theory]
    [InlineData(1.2, true)]
    [InlineData(60, false)]
    public async Task FlightWaitsForTheCancelledGestureToEnd(double endsAfter, bool free)
    {
        var elapsed = TimeSpan.Zero;
        var ok = await GestureTurn.WaitAsync(() => elapsed.TotalSeconds < endsAfter,
            (d, _) => { elapsed += d; return Task.CompletedTask; }, CancellationToken.None);
        Assert.Equal(free, ok);
        Assert.True(elapsed <= GestureTurn.Max + GestureTurn.Poll);
    }

    [Fact]
    public async Task WaitingForAGestureStopsWithTheToken()
    {
        using var cts = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => GestureTurn.WaitAsync(() => true,
            (_, t) => { cts.Cancel(); t.ThrowIfCancellationRequested(); return Task.CompletedTask; }, cts.Token));
    }

    [Theory]
    [InlineData(true, 50, false, true)]   // récolte seule : la fenêtre fuit
    [InlineData(true, 50, true, false)]   // cycle complet : le moteur fuit, pas la fenêtre
    [InlineData(true, 0, false, false)]   // faim
    [InlineData(false, 50, false, false)]
    public void OnlyOneFlightAtATime(bool attacked, double satiation, bool cycle, bool flees) =>
        Assert.Equal(flees, WalkRule.WindowFlees(attacked, satiation, cycle));

    // --- Essai réel du 24/12 (v0.5.23) : premier trajet, zone à 25 cases, chariot tiré. ---

    // Buttes et mares au hasard autour du départ.
    private static void Hills(Ground g, int seed)
    {
        var random = new Random(seed);
        var bumps = Enumerable.Range(0, 70).Select(_ => (E: random.Next(-15, 45), N: random.Next(-20, 20), R: random.Next(1, 5),
            H: random.Next(5, 30), Water: random.Next(4) == 0)).ToList();
        foreach (var b in bumps)
        {
            foreach (var c in TripLegs.CellsWithin((b.E, b.N), b.R))
            {
                g.Cells[c] = b.Water ? ((short)10, (short)18) : ((short)(10 + b.H), (short)0);
            }
        }
    }

    // Un chemin existe, le relief est lu, mais aucun point du chemin n'est joignable en ligne droite : le bot attendait 30 s puis
    // abandonnait. 27/12 : le jeu fait le détour lui-même, sans pas d'à-côté (FakeTrip vérifie l'absence de nage à chaque pas).
    [Theory]
    [InlineData(53)]
    [InlineData(113)]
    [InlineData(210)]
    public async Task KnownTerrainWithoutDirectLegLeavesThroughAnotherCell(int seed)
    {
        var (h, g, t) = Setup(0.2, 0.1);
        Hills(g, seed);
        var path = HexPathfinder.Find((0, 0), (25, 0), g.At, new HexPathOptions { WithCart = true, GoalTolerance = 1 });
        Assert.True(path.Found, path.Refusal);
        Assert.Null(TripLegs.Next(path.Cells, 0.2, 0.1, g.At));

        var from = t.Pos;
        t.OnStep = (e, n) =>
        {
            var (a, b) = (HexPathfinder.CellOf(from.E, from.N), HexPathfinder.CellOf(e, n));
            Assert.True(Math.Abs(g.At(a.E, a.N)!.Value.Elevation - g.At(b.E, b.N)!.Value.Elevation) <= GameWalk.StepWithCart, $"escalade en {b}");
            from = (e, n);
        };
        h.World.Cart = new CartInfo(9, new ServerPosition(0, 0), Held: true, 1, 2, 2);
        var stop = await h.RunAsync(new TripTask(new LongTripRequest(25, 0, "zone", WithCart: true), t));
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.False(h.Log.Has(BitcraftBot.Core.Logging.LogLevel.Detail, "attente du relief"));
    }

    // Relecture : après un dégagement, un coin dangereux sur la route est toujours contourné.
    [Theory]
    [InlineData(53)]
    [InlineData(210)]
    public async Task ADangerIsStillAvoidedAfterLeavingThroughAnotherCell(int seed)
    {
        var (h, g, t) = Setup(0.2, 0.1);
        Hills(g, seed);
        var closest = double.MaxValue;
        t.OnStep = (e, n) => closest = Math.Min(closest, TripLegs.Dist(e, n, 90, 0));
        var stop = await h.RunAsync(new TripTask(new LongTripRequest(150, 0, "stash"), t)
        {
            Soft = [new AvoidSpot(new ServerPosition(90 * 3, 0), 10)],
        });
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.True(closest > 10, $"passé à {closest:0.0} cases du centre");
    }

    // Départ dans un couloir tordu d'une seule case entre deux falaises : refusé en ligne droite, mais le jeu y passe tout seul (27/12).
    [Fact]
    public async Task ANarrowCorridorIsLeftByTheGamePath()
    {
        var (h, g, t) = Setup(0.2, 0.1);
        Hills(g, 401);
        var stop = await h.RunAsync(new TripTask(new LongTripRequest(25, 0, "zone"), t));
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.True(h.Log.Has(BitcraftBot.Core.Logging.LogLevel.Info, "le jeu fait le détour"));
    }

    // « Le personnage marche encore » : aucun clic parti, donc aucune case bloquée (9 marquées à tort le 24/12). Répété au même
    // endroit : traité comme un blocage, et le trajet s'arrête au bout du nombre de ratés habituel.
    [Theory]
    [InlineData(0)]
    [InlineData(0.8)]
    public async Task AnUnsentLegBlocksNoCell(double drift)
    {
        var (h, _, t) = Setup(0, 0);
        t.NotSentWalks = 1;
        t.DriftWhenNotSent = drift;
        var task = new TripTask(new LongTripRequest(25, 0, "zone"), t);
        var stop = await h.RunAsync(task);
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.Empty(task.Trip!.Blocked);

        (h, _, t) = Setup(0, 0);
        t.NotSentWalks = int.MaxValue;
        stop = await h.RunAsync(new TripTask(new LongTripRequest(25, 0, "zone"), t));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.InRange(t.Legs.Count, 2, 5);
    }

    // Relecture du 24/12 : tronçon court arrêté par son délai sans avoir bougé (limite de gestes par minute, carte lente) : le geste
    // n'est jamais parti non plus, aucune case n'est bloquée et le trajet finit.
    [Fact]
    public async Task ALegTimedOutWithoutMovingBlocksNoCell()
    {
        var (h, _, t) = Setup(0, 0);
        t.FrozenWalks = 1;
        var task = new TripTask(new LongTripRequest(10, 0, "zone"), t);
        var stop = await h.RunAsync(task);
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.True(h.Log.Has(BitcraftBot.Core.Logging.LogLevel.Alerte, "tronçon trop long"));
        Assert.True(h.Log.Has(BitcraftBot.Core.Logging.LogLevel.Alerte, "0 case(s) marquée(s) bloquée(s)"));
        Assert.Empty(task.Trip!.Blocked);
    }

    // Simulateur du 24/12 (pannes d'écran, nuits « dur » 74004, 74008…) : l'écran qui refuse les gestes 4 min (carte zoomée mal lue,
    // carte pas encore refermée) passait pour une marche figée puis un blocage : zone abandonnée, puis arrêt définitif. Maintenant le
    // trajet attend l'écran, sans case bloquée, et arrive.
    // 24/12 (v0.5.25, échec 3 fois sur 5 sur le PC) : le temps refusé n'était compté qu'entre deux relectures de l'écran ; un
    // tronçon refusé avant la première relecture passait pour un blocage et une marche figée. Refus immédiat (0 s) : le cas
    // qui le montrait à chaque fois.
    [Theory]
    [InlineData(20)]
    [InlineData(0)]
    public async Task AScreenRefusingGesturesIsNeitherAFrozenWalkNorAWall(int refusedWait)
    {
        var (h, _, t) = Setup(0, 0);
        t.RefusedWait = TimeSpan.FromSeconds(refusedWait);
        t.RefusedUntil = h.Clock.Now + TimeSpan.FromMinutes(4);
        var task = new TripTask(new LongTripRequest(40, 0, "zone"), t);
        var stop = await h.RunAsync(task);
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.Empty(task.Trip!.Blocked);
        Assert.False(h.Log.Has(BitcraftBot.Core.Logging.LogLevel.Alerte, "immobile depuis"));
        Assert.True(h.Log.Has(BitcraftBot.Core.Logging.LogLevel.Info, "l'écran refuse les gestes"));
    }

    // Écran qui ne revient jamais : 10 min au plus d'attente, puis les règles d'avant (le trajet échoue, la relance prend la suite).
    // Refus immédiat compris : l'attente entre deux essais compte dans les 10 min.
    [Theory]
    [InlineData(20)]
    [InlineData(0)]
    public async Task AScreenThatNeverComesBackStillEndsTheTrip(int refusedWait)
    {
        var (h, _, t) = Setup(0, 0);
        t.RefusedWait = TimeSpan.FromSeconds(refusedWait);
        t.RefusedUntil = DateTimeOffset.MaxValue;
        var start = h.Clock.Now;
        var stop = await h.RunAsync(new TripTask(new LongTripRequest(40, 0, "zone"), t));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.True(h.Clock.Now - start < TimeSpan.FromMinutes(16), $"{(h.Clock.Now - start).TotalMinutes:0} min");
        Assert.True(h.Clock.Now - start >= TimeSpan.FromMinutes(10), $"{(h.Clock.Now - start).TotalMinutes:0} min : l'écran n'a pas été attendu");
    }

    // v0.5.27 (grande série v0.5.26, réaliste 73014) : jeu planté au milieu d'un tronçon. Avant : marche figée, cases marquées
    // bloquées, départs par une case voisine. Maintenant : le trajet s'arrête dans la seconde, sans case marquée ni nouvel essai.
    [Fact]
    public async Task AGameCrashMidLegStopsTheTripWithoutMarkingCells()
    {
        var (h, _, t) = Setup(0, 0);
        DateTimeOffset? crashedAt = null;
        t.OnStep = (e, _) =>
        {
            if (e >= 25 && !t.Crashed)
            {
                t.Crashed = true;
                crashedAt = h.Clock.Now;
            }
        };
        var task = new TripTask(new LongTripRequest(60, 0, "zone"), t);
        var stop = await h.RunAsync(task);
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains(LongTrip.GameGoneReason, stop.Reason);
        Assert.Empty(task.Trip!.Blocked);
        Assert.Equal(0, task.Trip.Stucks);
        Assert.NotNull(crashedAt);
        Assert.True(h.Clock.Now - crashedAt!.Value < TimeSpan.FromSeconds(5), $"{(h.Clock.Now - crashedAt.Value).TotalSeconds:0} s");
        Assert.False(h.Log.Has(BitcraftBot.Core.Logging.LogLevel.Alerte, "immobile depuis"));
    }

    // Jeu déjà fermé au départ : aucun tronçon envoyé.
    [Fact]
    public async Task AClosedGameSendsNoLeg()
    {
        var (h, _, t) = Setup(0, 0);
        t.Crashed = true;
        var stop = await h.RunAsync(new TripTask(new LongTripRequest(40, 0, "zone"), t));
        Assert.Contains(LongTrip.GameGoneReason, stop.Reason);
        Assert.Empty(t.Legs);
    }

    [Fact]
    public void StandingIsProvedByTheServerOrByAStillPosition()
    {
        var t0 = new DateTime(2026, 12, 24, 0, 59, 45);
        var (a, b) = (new ServerPosition(10, 10), new ServerPosition(11, 10));
        var watch = new StandWatch();
        Assert.False(watch.Standing(t0, a, walking: true));
        Assert.False(watch.Standing(t0.AddSeconds(2.9), b, walking: true));   // il avance encore
        Assert.False(watch.Standing(t0.AddSeconds(5), b, walking: true));
        Assert.True(watch.Standing(t0.AddSeconds(5.1), b, walking: false));
        Assert.False(watch.Stale);
        Assert.True(watch.Standing(t0.AddSeconds(6), b, walking: true));      // destination jamais effacée
        Assert.True(watch.Stale);
        Assert.False(watch.Standing(t0.AddSeconds(7), null, null));
    }

    // --- Simulateur 22/12 : nuits dures. ---

    // Au ras d'une eau profonde (la marge d'une case refusait tout) : pas courts le long du bord, puis trajet normal. Jamais de nage
    // (FakeTrip le vérifie à chaque pas).
    [Fact]
    public async Task ATripStartsAtTheEdgeOfDeepWater()
    {
        var (h, g, t) = Setup(9.3, 5.5);
        g.Lake(10, -40, 25, 20);
        var trip = new LongTrip(h.World, t, h.Skills.WaitAsync, (_, _) => { });
        var r = await trip.RunAsync(new LongTripRequest(12, 40, "but"), CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
    }

    [Fact]
    public void AShortLegIsAllowedAtTheEdgeButNeverTowardsTheWater()
    {
        var g = new Ground();
        g.Lake(10, 0, 20, 20);
        // Le long du bord et vers la terre : refusé par la marge d'une case, permis en pas court.
        Assert.False(PathCheck.Check(9.4, 10.5, 9.4, 13.4, g.At).Allowed);
        Assert.True(PathCheck.CheckLeg(9.4, 10.5, 8.4, 13.2, g.At).Allowed);
        // Vers l'eau (même sans l'atteindre), dans l'eau, ou au-delà de 3 cases : refusé.
        Assert.False(PathCheck.CheckLeg(8.4, 10.5, 9.5, 12.5, g.At).Allowed);
        Assert.False(PathCheck.CheckLeg(9.4, 10.5, 11.5, 10.5, g.At).Allowed);
        Assert.False(PathCheck.CheckLeg(9.4, 10.5, 8.9, 15.5, g.At).Allowed);
        // Relief pas lu : refusé.
        g.Unknown.Add((8, 12));
        Assert.False(PathCheck.CheckLeg(9.4, 10.5, 8.4, 13.2, g.At).Allowed);
    }

    // Personnage tombé dans l'eau : il en sort tout droit, il n'y retourne pas.
    [Fact]
    public void AWalkMayLeaveDeepWaterButNeverEnterIt()
    {
        var g = new Ground();
        g.Lake(10, 0, 20, 20);
        Assert.True(PathCheck.CheckGround(11.5, 10.5, 8.5, 10.5, g.At).Allowed);
        Assert.False(PathCheck.CheckGround(11.5, 10.5, 12.5, 10.5, g.At).Allowed);
        g.Lake(6, 0, 7, 20);
        Assert.False(PathCheck.CheckGround(11.5, 10.5, 4.5, 10.5, g.At).Allowed);
        Assert.False(PathCheck.CheckGround(9.5, 10.5, 4.5, 10.5, g.At).Allowed);
        Assert.True(HexPathfinder.Find((12, 10), (0, 30), g.At).Found);
    }

    // Clics d'une fuite : la ligne entière est contrôlée, pas seulement l'arrivée (mare étroite entre les deux).
    [Fact]
    public void FleeClicksNeverCrossDeepWater()
    {
        var g = new Ground();
        g.Lake(14, 0, 15, 20);
        var me = new ServerPosition(10 * 3, 10 * 3);
        IReadOnlyList<ServerPosition> Dry(double east, double north) =>
            WalkRule.DryTargets(me, WalkRule.GroundTargets(me, new ServerPosition(east * 3, north * 3), WalkRule.FleeSteps), g.At);
        // Vers la mare : seule la distance qui s'arrête avant reste (6 et 5 la traversent ou y finissent).
        Assert.Equal([3.0], Dry(30, 10).Select(p => Math.Round(p.ScreenDistanceTo(me), 1)));
        Assert.Equal(WalkRule.FleeSteps.Count, Dry(-10, 10).Count);
        // Relief pas lu : aucun clic.
        Assert.Empty(WalkRule.DryTargets(me, [new ServerPosition(15, 31.5)], (_, _) => null));
    }

    // Tests corsés 24/12 (dur 74006) : loup avant que le relief soit lu sous le personnage : fuite à l'aveugle plutôt que rien.
    // Relief lu sous le personnage : la règle de l'eau reste entière.
    [Fact]
    public void FleeWithoutReliefGoesBlindButNeverIgnoresKnownWater()
    {
        var g = new Ground();
        g.Lake(14, 0, 15, 20);
        var me = new ServerPosition(10 * 3, 10 * 3);
        var targets = WalkRule.GroundTargets(me, new ServerPosition(30 * 3, 10 * 3), WalkRule.FleeSteps);
        Assert.Equal(targets, WalkRule.FleeTargets(me, targets, (_, _) => null, out var blind));
        Assert.True(blind);
        Assert.Equal(targets, WalkRule.FleeTargets(me, targets, null, out blind));
        Assert.True(blind);
        Assert.Equal([3.0], WalkRule.FleeTargets(me, targets, g.At, out blind).Select(p => Math.Round(p.ScreenDistanceTo(me), 1)));
        Assert.False(blind);
        // Dernier contrôle : à l'aveugle, seulement les ressources.
        Assert.NotNull(WalkRule.RealTarget(me, me, targets[0], (_, _) => null, [], blind: true));
        Assert.Null(WalkRule.RealTarget(me, me, targets[0], (_, _) => null, []));
    }

    // Relecture : une berge haute reste une escalade, même en sortant de l'eau.
    [Fact]
    public void LeavingWaterNeverClimbsAHighBank()
    {
        var g = new Ground();
        g.Plateau(-40, -40, 60, 60, 30);
        g.Lake(10, 0, 12, 20);
        Assert.False(PathCheck.CheckGround(11.5, 10.5, 8.5, 10.5, g.At).Allowed);
        Assert.False(PathCheck.CheckLeg(11.5, 10.5, 8.7, 10.5, g.At).Allowed);
        Assert.False(HexPathfinder.Find((11, 10), (0, 10), g.At).Found);
    }

    // Relecture : au sec, une demi-case de déviation ne doit jamais tomber dans l'eau.
    [Fact]
    public void AGroundClickKeepsHalfACellFromTheWater()
    {
        var g = new Ground();
        g.Lake(10, 0, 20, 12);
        Assert.False(PathCheck.CheckGround(9.3, 10.5, 9.3, 15.5, g.At).Allowed);
        Assert.True(PathCheck.CheckGround(8.9, 10.5, 8.9, 15.5, g.At).Allowed);
    }

    // Simulateur 22/12 : cases bloquées apprises tout autour : chemin trouvé, aucun tronçon ; elles sont oubliées au lieu d'échouer.
    [Fact]
    public async Task BlockedCellsAllAroundAreForgotten()
    {
        var (h, _, t) = Setup(50.5, 50.5);
        var trip = new LongTrip(h.World, t, h.Skills.WaitAsync, (_, _) => { });
        var hits = (HashSet<(int E, int N)>)typeof(LongTrip).GetField("_hits", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(trip)!;
        foreach (var c in HexPathfinder.Neighbors(50, 50).SelectMany(c => HexPathfinder.Neighbors(c.E, c.N)).Where(c => HexPathfinder.Distance(c, (50, 50)) == 2))
        {
            hits.Add(c);
        }
        var r = await trip.RunAsync(new LongTripRequest(80, 50, "but"), CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
    }

    // Tests corsés 24/12 (dur 74021, 74035) : oublier les cases bloquées garde d'abord celles où la marche a vraiment buté ; tout n'est
    // oublié qu'au second oubli.
    [Fact]
    public void ForgettingKeepsTheCellsWhereTheWalkReallyHitFirst()
    {
        var (h, _, t) = Setup(50.5, 50.5);
        var trip = new LongTrip(h.World, t, h.Skills.WaitAsync, (_, _) => { });
        const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        var hits = (HashSet<(int E, int N)>)typeof(LongTrip).GetField("_hits", F)!.GetValue(trip)!;
        var blocked = (HashSet<(int E, int N)>)typeof(LongTrip).GetField("_blocked", F)!.GetValue(trip)!;
        hits.Add((60, 50));
        blocked.UnionWith([(60, 50), (61, 50), (59, 50)]);
        var forget = typeof(LongTrip).GetMethod("Forget", F)!;
        forget.Invoke(trip, null);
        Assert.Equal([(60, 50)], blocked);
        Assert.Contains((60, 50), hits);
        forget.Invoke(trip, null);
        Assert.Empty(blocked);
        Assert.Empty(hits);
    }

    // Relecture : personnage qui a avancé pendant la visée : le pixel tombe plus loin, dans le lac ou sur un arbre.
    [Fact]
    public void AClickAimedWhileWalkingIsCheckedWhereItReallyLands()
    {
        var g = new Ground();
        g.Lake(14, 0, 20, 20);
        static ServerPosition S(double e, double n) => new(e * 3, n * 3);
        Assert.NotNull(WalkRule.RealTarget(S(8, 10.5), S(8, 10.5), S(12.5, 10.5), g.At, [S(12.5, 10.5)]));
        Assert.Null(WalkRule.RealTarget(S(8, 10.5), S(10, 10.5), S(12.5, 10.5), g.At, []));
        Assert.NotNull(WalkRule.RealTarget(S(8, 10.5), S(6, 10.5), S(4, 10.5), g.At, []));
        Assert.Null(WalkRule.RealTarget(S(8, 10.5), S(6, 10.5), S(4, 10.5), g.At, [S(2, 10.5)]));
    }
}

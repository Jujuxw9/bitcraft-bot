using BitcraftBot.Engine;
using BitcraftBot.Engine.Deposit;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// Chantier 6 (21/12) : dépôt au Settlement Stash. Sac + chariot + chèvre vidés, nourriture et outils gardés, preuve serveur.
public class EngineDepositTests
{
    private const ulong Me = 7;
    private const ulong StashBuilding = 900;
    private const int Log = 1001;      // cargo : tronc
    private const int Bark = 50;       // objet : écorce
    private const int Bread = 60;      // nourriture
    private const int Axe = 70;        // outil

    private static readonly DepositPlanner Planner = new(id => id == Bread, id => id == Axe);

    // Monde factice : inventaires modifiables, position, sacs au sol.
    private sealed class World : IDepositWorld
    {
        public Dictionary<ulong, List<ItemStackInfo>> Inv { get; } = new();
        public ServerPosition Position { get; set; } = new(0, 0);
        public bool StashKnown { get; set; } = true;
        public bool StashReadable { get; set; } = true;
        public List<GroundBag> Bags { get; } = [];
        public const ulong BagId = 1, CartId = 2, GoatId = 3, StashId = 4;

        public World()
        {
            Inv[BagId] = [];
            Inv[CartId] = [];
            Inv[GoatId] = [];
            Inv[StashId] = [];
        }

        public PlayerSnapshot? Snapshot => new() { EntityId = Me, Position = Position, GroundBags = Bags.ToList(), BagFreeSlots = BagFree };

        public int? BagFree { get; set; }

        public BagLayout? StashPockets { get; set; }

        public StashSite? Stash => StashKnown ? new StashSite(StashBuilding, new ServerPosition(100, 0)) : null;

        public InventoryInfo? StashInventory => StashReadable ? Make(StashId, StashBuilding, Me, Inv[StashId]) : null;

        public IReadOnlyList<DepositSource> Sources =>
        [
            new(SourceKind.Sac, Make(BagId, Me, 0, Inv[BagId])),
            .. (CartGone ? Array.Empty<DepositSource>() : [new DepositSource(SourceKind.Chariot, Make(CartId, 500, Me, Inv[CartId]))]),
            new(SourceKind.Chevre, Make(GoatId, 501, Me, Inv[GoatId])),
        ];

        private static InventoryInfo Make(ulong id, ulong owner, ulong playerOwner, List<ItemStackInfo> stacks) =>
            new(id, owner, playerOwner, 0, 0, stacks.ToList());

        public static ulong IdOf(DepositSource s) => s.Inventory.EntityId;

        public bool CartGone { get; set; }

        public bool CartTooFar { get; set; }

        public bool LoadedCartOutOfReach => CartTooFar;

        public ServerPosition? LoadedCart { get; set; }

        // Déplace UNE pile vers le stash, comme un Maj + clic dans le jeu.
        public void Move(ulong from, int item, bool cargo)
        {
            var stack = Inv[from].FirstOrDefault(s => s.ItemId == item && s.IsCargo == cargo);
            if (stack is null)
            {
                return;
            }
            Inv[from].Remove(stack);
            Inv[StashId].Add(stack);
        }
    }

    // Personnage arrivé, chariot à sa portée mais pas à celle du stash : M éloignerait le personnage du chariot.
    [Theory]
    [InlineData(82, 1)]
    [InlineData(92, 0)]
    public async Task CartOutOfReachOfTheStashIsBroughtCloserBeforeOpening(double cartX, int walks)
    {
        var w = new World { Position = new(90, 0), LoadedCart = new ServerPosition(cartX, 0) };
        w.Inv[World.CartId].Add(new(7, 100, true));
        var s = new Skills(w);
        var clock = DateTimeOffset.UnixEpoch;
        var r = await new DepositProcedure(w, s, new DepositPlanner(_ => false, _ => false), (d, _) => { clock += d; return Task.CompletedTask; }, () => clock).RunAsync(default);
        Assert.True(r.IsOk, r.Reason);
        Assert.Equal(walks, s.Walks);
    }

    private sealed class Skills(World w) : IDepositSkills
    {
        public int Opens, Closes, Stores, Walks;
        public bool BringWorks { get; set; } = true;

        public Task<SkillResult> BringCartAsync(CancellationToken token)
        {
            if (!BringWorks)
            {
                return Task.FromResult(SkillResult.Failed("chariot pas pris", canRetry: true));
            }
            (w.CartTooFar, w.CartGone) = (false, false);
            return Task.FromResult(SkillResult.Ok());
        }
        public Func<DepositMove, SkillResult>? OnStore { get; set; }
        public bool WalkArrives { get; set; } = true;
        public Action? OnWalk { get; set; }

        public Task<SkillResult> GoToAsync(ServerPosition target, double within, CancellationToken token)
        {
            Walks++;
            OnWalk?.Invoke();
            w.LoadedCart = w.LoadedCart is null ? null : new ServerPosition(target.X - 4, target.Z);
            if (WalkArrives)
            {
                w.Position = new ServerPosition(target.X - 1, target.Z);
            }
            return Task.FromResult(SkillResult.Ok());
        }

        public Task<SkillResult> OpenStashAsync(StashSite site, CancellationToken token)
        {
            Opens++;
            return Task.FromResult(SkillResult.Ok());
        }

        public Task<SkillResult> StoreAsync(DepositMove move, CancellationToken token)
        {
            Stores++;
            if (OnStore is { } f)
            {
                return Task.FromResult(f(move));
            }
            w.Move(World.IdOf(move.Source), move.ItemId, move.IsCargo);
            return Task.FromResult(SkillResult.Ok());
        }

        public Task<SkillResult> CloseAsync(CancellationToken token)
        {
            Closes++;
            return Task.FromResult(SkillResult.Ok());
        }
    }

    // E-012 : baies cueillies : le surplus part pile par pile, la quantité du départ reste, et le dépôt est prouvé.
    [Fact]
    public async Task Picked_food_leaves_but_the_start_amount_stays()
    {
        var w = new World();
        w.Inv[World.BagId].AddRange([new(Bread, 50, false), new(Bread, 49, false), new(Bread, 20, false), new(Bark, 5, false)]);
        var s = new Skills(w)
        {
            OnStore = m =>
            {
                var piles = w.Inv[World.BagId].Where(x => x.ItemId == m.ItemId).ToList();
                var pile = piles.OrderByDescending(x => x.Quantity).First(x => piles.Sum(p => p.Quantity) - x.Quantity >= m.Keep);
                w.Inv[World.BagId].Remove(pile);
                w.Inv[World.StashId].Add(pile);
                return SkillResult.Ok();
            },
        };
        var clock = DateTimeOffset.UnixEpoch;
        var planner = new DepositPlanner(id => id == Bread, _ => false, _ => 20);
        var r = await new DepositProcedure(w, s, planner, (d, _) => { clock += d; return Task.CompletedTask; }, () => clock).RunAsync(default);
        Assert.True(r.IsOk, r.Reason);
        Assert.Equal([new ItemStackInfo(Bread, 20, false)], w.Inv[World.BagId]);
        Assert.Equal(99, w.Inv[World.StashId].Where(x => x.ItemId == Bread).Sum(x => x.Quantity));
        // Deuxième dépôt : plus rien à ranger.
        Assert.True((await new DepositProcedure(w, s, planner, (d, _) => { clock += d; return Task.CompletedTask; }, () => clock).RunAsync(default)).IsOk);
        Assert.Equal(3, s.Stores);
    }

    // Repas automatique pendant le dépôt de la cueillette : pas une perte. Bien plus qu'un repas disparu : toujours une perte.
    [Theory]
    [InlineData(1, true)]
    [InlineData(40, false)]
    public async Task A_meal_during_the_deposit_is_not_a_loss(int eaten, bool ok)
    {
        var w = new World();
        w.Inv[World.BagId].AddRange([new(Bread, 50, false), new(Bread, 50, false)]);
        var s = new Skills(w)
        {
            OnStore = m =>
            {
                w.Inv[World.BagId].Clear();
                w.Inv[World.BagId].Add(new(Bread, 50 - eaten, false));
                w.Inv[World.StashId].Add(new(Bread, 50, false));
                return SkillResult.Ok();
            },
        };
        var clock = DateTimeOffset.UnixEpoch;
        var planner = new DepositPlanner(id => id == Bread, _ => false, _ => 30);
        var r = await new DepositProcedure(w, s, planner, (d, _) => { clock += d; return Task.CompletedTask; }, () => clock).RunAsync(default);
        Assert.Equal(ok, r.IsOk);
    }

    private static (World W, Skills S, DepositProcedure P) Make()
    {
        var w = new World();
        var s = new Skills(w);
        var clock = DateTimeOffset.UnixEpoch;
        var p = new DepositProcedure(w, s, Planner, (d, _) => { clock += d; return Task.CompletedTask; }, () => clock);
        return (w, s, p);
    }

    // Bilan du matin : troncs comptés pile par pile, seulement ceux prouvés au stash, même si un arrêt coupe le dépôt.
    [Theory]
    [InlineData(false, false, 280)]
    [InlineData(true, false, 250)]
    [InlineData(true, true, 280)]
    public async Task ProvenTrunksAreToldEvenWhenTheDepositIsHalted(bool haltAfterFirst, bool movedBeforeHalt, int expected)
    {
        var w = new World();
        w.Inv[World.BagId].Add(new(Bark, 10, false));
        w.Inv[World.CartId].AddRange([new(Log, 250, true), new(Log, 30, true)]);
        var s = new Skills(w);
        var stored = 0;
        s.OnStore = m =>
        {
            if (haltAfterFirst && stored > 0)
            {
                if (movedBeforeHalt)
                {
                    w.Move(World.IdOf(m.Source), m.ItemId, m.IsCargo);
                }
                return SkillResult.Halted("F8");
            }
            w.Move(World.IdOf(m.Source), m.ItemId, m.IsCargo);
            return SkillResult.Ok();
        };
        var clock = DateTimeOffset.UnixEpoch;
        var p = new DepositProcedure(w, s, Planner, (d, _) => { clock += d; return Task.CompletedTask; }, () => clock, trunksStored: n => stored += n);
        var r = await p.RunAsync(CancellationToken.None);
        Assert.Equal(haltAfterFirst ? SkillOutcome.Halted : SkillOutcome.Ok, r.Outcome);
        Assert.Equal(expected, stored);
    }

    // Un TRANSFER vide tout le véhicule dès la première ligne : tout doit quand même être compté au bilan, une seule fois.
    [Theory]
    [InlineData(false, 8 + 2)]
    [InlineData(true, 8 + 2 + 40)]
    public async Task ReportCountsEverythingAVehicleTransferMoves(bool countItems, int expected)
    {
        var w = new World();
        w.Inv[World.CartId].AddRange([new(Log, 3, true), new(1002, 5, true), new(Bark, 40, false)]);
        w.Inv[World.GoatId].Add(new(Log, 2, true));
        var s = new Skills(w);
        s.OnStore = m =>
        {
            foreach (var x in w.Inv[World.IdOf(m.Source)].ToList())
            {
                w.Move(World.IdOf(m.Source), x.ItemId, x.IsCargo);
            }
            return SkillResult.Ok();
        };
        var stored = 0;
        var clock = DateTimeOffset.UnixEpoch;
        var p = new DepositProcedure(w, s, Planner, (d, _) => { clock += d; return Task.CompletedTask; }, () => clock,
            trunksStored: n => stored += n, countItems: countItems);
        Assert.True((await p.RunAsync(default)).IsOk);
        Assert.Equal(expected, stored);
    }

    [Fact]
    public void PlanKeepsFoodAndToolsInBagOnly()
    {
        var w = new World();
        w.Inv[World.BagId].AddRange([new(Bark, 10, false), new(Bread, 5, false), new(Axe, 1, false), new(Log, 1, true)]);
        w.Inv[World.CartId].AddRange([new(Log, 250, true), new(Log, 30, true)]);
        w.Inv[World.GoatId].Add(new(Bread, 3, false));
        var plan = Planner.Plan(w.Sources);
        Assert.DoesNotContain(plan, m => m.Source.Kind == SourceKind.Sac && (m.ItemId == Bread || m.ItemId == Axe));
        Assert.Contains(plan, m => m.Source.Kind == SourceKind.Sac && m.ItemId == Bark && m.Quantity == 10);
        Assert.Contains(plan, m => m.Source.Kind == SourceKind.Sac && m.ItemId == Log && m.IsCargo);
        // Deux piles de troncs du chariot = une ligne de 280.
        Assert.Contains(plan, m => m.Source.Kind == SourceKind.Chariot && m.ItemId == Log && m.Quantity == 280);
        // Dans la chèvre, même la nourriture est rangée : la réserve du bot reste le sac.
        Assert.Contains(plan, m => m.Source.Kind == SourceKind.Chevre && m.ItemId == Bread);
    }

    [Fact]
    public async Task EmptiesBagCartAndGoatWithServerProof()
    {
        var (w, s, p) = Make();
        w.Inv[World.BagId].AddRange([new(Bark, 10, false), new(Bread, 5, false), new(Axe, 1, false)]);
        w.Inv[World.CartId].Add(new(Log, 250, true));
        w.Inv[World.GoatId].Add(new(Log, 100, true));
        var r = await p.RunAsync(CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
        Assert.Equal(1, s.Walks);
        Assert.Equal(1, s.Opens);
        Assert.Equal(1, s.Closes);
        Assert.Empty(w.Inv[World.CartId]);
        Assert.Empty(w.Inv[World.GoatId]);
        Assert.Equal(2, w.Inv[World.BagId].Count); // pain et hache gardés
        Assert.Equal(350, w.Inv[World.StashId].Where(x => x.ItemId == Log).Sum(x => x.Quantity));
    }

    [Fact]
    public async Task NothingToDepositIsOkWithoutWalking()
    {
        var (w, s, p) = Make();
        w.Inv[World.BagId].Add(new(Bread, 5, false));
        var r = await p.RunAsync(CancellationToken.None);
        Assert.True(r.IsOk);
        Assert.Equal(0, s.Walks);
        Assert.Equal(0, s.Opens);
    }

    [Fact]
    public async Task MissingStashFailsForGood()
    {
        var (w, _, p) = Make();
        w.StashKnown = false;
        w.Inv[World.BagId].Add(new(Bark, 1, false));
        var r = await p.RunAsync(CancellationToken.None);
        Assert.False(r.IsOk);
        Assert.False(r.CanRetry);
        Assert.Contains("introuvable", r.Reason);
    }

    [Fact]
    public async Task NotArrivedFailsRetryable()
    {
        var (w, s, p) = Make();
        s.WalkArrives = false;
        w.Inv[World.BagId].Add(new(Bark, 1, false));
        var r = await p.RunAsync(CancellationToken.None);
        Assert.False(r.IsOk);
        Assert.True(r.CanRetry);
        Assert.Equal(0, s.Opens);
    }

    [Fact]
    public async Task GestureOkButNothingMovedIsPartial()
    {
        var (w, s, p) = Make();
        w.Position = new ServerPosition(99, 0);
        w.Inv[World.BagId].Add(new(Bark, 10, false));
        s.OnStore = _ => SkillResult.Ok(); // le geste dit Ok, le serveur ne montre rien
        var r = await p.RunAsync(CancellationToken.None);
        Assert.False(r.IsOk);
        Assert.True(r.CanRetry);
        Assert.Contains("dépôt partiel", r.Reason);
        Assert.Equal(DepositProcedure.StoreTries, s.Stores);
        Assert.Equal(1, s.Closes);
    }

    [Fact]
    public async Task ItemsLeavingBagWithoutReachingStashAreFlaggedAsLost()
    {
        var (w, s, p) = Make();
        w.Position = new ServerPosition(99, 0);
        w.Inv[World.BagId].Add(new(Bark, 10, false));
        s.OnStore = m =>
        {
            w.Inv[World.BagId].Clear(); // tombé au sol au lieu du stash
            w.Bags.Add(new GroundBag(42, new ServerPosition(99, 0), 0, "N", Me, BagOwner.AMoi, null, null, []));
            return SkillResult.Ok();
        };
        var r = await p.RunAsync(CancellationToken.None);
        Assert.False(r.IsOk);
        Assert.False(r.CanRetry);
        Assert.Contains("perdus", r.Reason);
    }

    // 24/12 : les sacs au sol sont lus autour du personnage : un vieux sac près du stash, vu en arrivant, n'est pas une perte.
    [Fact]
    public async Task AnOldBagSeenOnArrivalIsNotALoss()
    {
        var (w, s, p) = Make();
        w.Position = new ServerPosition(0, 0);
        w.Inv[World.BagId].Add(new(Bark, 5, false));
        s.OnWalk = () => w.Bags.Add(new GroundBag(42, new ServerPosition(90, 0), 0, "N", Me, BagOwner.AMoi, null, null, []));
        var r = await p.RunAsync(CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
        Assert.Equal(1, s.Walks);
    }

    // Le stash monte en retard sur le serveur : attendu avant de parler de perte (qui finit la nuit). Jamais arrivé : toujours une perte.
    [Theory]
    [InlineData(12, true)]
    [InlineData(60, false)]
    public async Task AStashReadLateIsNotALoss(int seconds, bool ok)
    {
        var w = new World { Position = new(99, 0) };
        w.Inv[World.CartId].Add(new(Log, 250, true));
        var clock = DateTimeOffset.UnixEpoch;
        DateTimeOffset? due = null;
        var s = new Skills(w)
        {
            OnStore = _ =>
            {
                w.Inv[World.CartId].Clear();
                due = clock.AddSeconds(seconds);
                return SkillResult.Ok();
            },
        };
        var r = await new DepositProcedure(w, s, Planner, (d, _) =>
        {
            clock += d;
            if (clock >= due)
            {
                due = null;
                w.Inv[World.StashId].Add(new(Log, 250, true));
            }
            return Task.CompletedTask;
        }, () => clock).RunAsync(default);
        Assert.Equal(ok, r.CanRetry || r.IsOk);
        Assert.Equal(ok, r.Reason?.Contains("perdus") != true);
    }

    // Stash plein d'objets : chariot vidé, sac pas rangé mais loin d'être plein : la récolte continue au deuxième raté. Sac presque plein : non.
    [Theory]
    [InlineData(12, true)]
    [InlineData(3, false)]
    [InlineData(null, false)]
    public async Task ABagThatCannotBeStoredEndsTheNightOnlyWhenNearlyFull(int? free, bool accepted)
    {
        var w = new World { Position = new(99, 0), BagFree = free };
        w.Inv[World.BagId].Add(new(Bark, 5, false));
        w.Inv[World.CartId].Add(new(Log, 250, true));
        var s = new Skills(w);
        s.OnStore = m =>
        {
            if (m.Source.Kind == SourceKind.Sac)
            {
                return SkillResult.Failed("stash plein", canRetry: true);
            }
            w.Move(World.CartId, m.ItemId, m.IsCargo);
            return SkillResult.Ok();
        };
        var clock = DateTimeOffset.UnixEpoch;
        var state = new GoatDepositState();
        Task<SkillResult> Run() => new DepositProcedure(w, s, Planner, (d, _) => { clock += d; return Task.CompletedTask; }, () => clock, goat: state).RunAsync(default);
        Assert.False((await Run()).IsOk);
        Assert.Equal(accepted, (await Run()).IsOk);
        Assert.Empty(w.Inv[World.CartId]);
        Assert.Single(w.Inv[World.BagId]);
        // Rangé de nouveau : compteur remis à zéro.
        s.OnStore = null;
        Assert.True((await Run()).IsOk);
        Assert.Equal(0, state.BagMisses);
    }

    // Tests corsés du dépôt (24/12) : toutes les cases d'objets du stash prises, les troncs du chariot rentrent mais pas ses écorces. Avant, le
    // dépôt restait « partiel » à chaque essai et la nuit finissait vers 300 troncs. Maintenant : au deuxième raté, la récolte continue si le sac
    // a de la place ; jamais si un tronc reste dehors.
    [Theory]
    [InlineData(12, true, true)]
    [InlineData(3, true, false)]
    [InlineData(12, false, false)]
    public async Task ObjectsRefusedByAStashWithNoFreeItemPocketDoNotEndTheNight(int free, bool logsFit, bool accepted)
    {
        var w = new World { Position = new(99, 0), BagFree = free };
        w.StashPockets = new BagLayout([.. Enumerable.Range(0, 4).Select(i => new PocketInfo(100, new ItemStackInfo(900 + i, 1, false))), new PocketInfo(60_000_000, null)], 4);
        w.Inv[World.CartId].Add(new(Log, 250, true));
        w.Inv[World.CartId].Add(new(Bark, 50, false));
        var s = new Skills(w);
        s.OnStore = m =>
        {
            if (!m.IsCargo || !logsFit)
            {
                return SkillResult.Ok();
            }
            w.Move(World.CartId, m.ItemId, m.IsCargo);
            return SkillResult.Ok();
        };
        var clock = DateTimeOffset.UnixEpoch;
        var state = new GoatDepositState();
        Task<SkillResult> Run() => new DepositProcedure(w, s, Planner, (d, _) => { clock += d; return Task.CompletedTask; }, () => clock, goat: state).RunAsync(default);
        Assert.False((await Run()).IsOk);
        var second = await Run();
        Assert.Equal(accepted, second.IsOk);
        Assert.Equal(logsFit, !w.Inv[World.CartId].Any(x => x.IsCargo));
        Assert.Contains(w.Inv[World.CartId], x => x.ItemId == Bark);
    }

    // Chariot pas ramené (chèvre chargée plus près que lui) : la chèvre et le sac sont vidés, le chariot reste à faire. Jamais accepté sans lui.
    [Fact]
    public async Task ACartThatCannotBeBroughtDoesNotKeepTheGoatLoaded()
    {
        var (w, s, p) = Make();
        s.BringWorks = false;
        w.Position = new ServerPosition(99, 0);
        w.Inv[World.CartId].Add(new(Log, 250, true));
        w.Inv[World.GoatId].Add(new(Log, 100, true));
        w.Inv[World.BagId].Add(new(Bark, 5, false));
        (w.CartTooFar, w.CartGone) = (true, true);
        var r = await p.RunAsync(CancellationToken.None);
        Assert.False(r.IsOk);
        Assert.True(r.CanRetry);
        Assert.Contains("hors de portée", r.Reason);
        Assert.Empty(w.Inv[World.GoatId]);
        Assert.Empty(w.Inv[World.BagId]);
        Assert.Single(w.Inv[World.CartId]);
    }

    [Fact]
    public async Task StopsTryingAfterThreeRefusalsInARow()
    {
        var (w, s, p) = Make();
        w.Position = new ServerPosition(99, 0);
        w.Inv[World.BagId].AddRange([new(10, 1, false), new(11, 1, false), new(12, 1, false), new(13, 1, false), new(14, 1, false)]);
        s.OnStore = _ => SkillResult.Failed("stash plein", canRetry: false);
        var r = await p.RunAsync(CancellationToken.None);
        Assert.False(r.IsOk);
        Assert.Equal(DepositProcedure.FailuresInARow, s.Stores);
        Assert.Contains("pas essayé", r.Reason);
    }

    [Fact]
    public async Task SixCargoStacksInTheCartAreAllStoredOneByOne()
    {
        var (w, s, p) = Make();
        w.Position = new ServerPosition(99, 0);
        for (var i = 0; i < 6; i++)
        {
            w.Inv[World.CartId].Add(new(Log, 250, true));
        }
        var r = await p.RunAsync(CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
        Assert.Equal(6, s.Stores);
        Assert.Empty(w.Inv[World.CartId]);
        Assert.Equal(1500, w.Inv[World.StashId].Sum(x => x.Quantity));
    }

    [Fact]
    public async Task SecondGestureWaitsForItsOwnProof()
    {
        // Le stash répond tard : chaque geste doit attendre SA preuve, pas celle du geste d'avant.
        var (w, s, p) = Make();
        w.Position = new ServerPosition(99, 0);
        w.Inv[World.BagId].AddRange([new(Bark, 10, false), new(Bark, 10, false)]);
        var r = await p.RunAsync(CancellationToken.None);
        Assert.True(r.IsOk, r.Reason);
        Assert.Equal(2, s.Stores);
    }

    [Fact]
    public async Task VehicleThatLeavesTheReadAreaIsNotCountedAsLost()
    {
        var (w, s, p) = Make();
        w.Position = new ServerPosition(99, 0);
        // Assemblage du 21/12 : les véhicules sont vidés avant le sac. Le chariot disparaît de la lecture après sa première pile :
        // sa seconde pile est laissée (« plus à portée »), sans fausse perte.
        w.Inv[World.BagId].Add(new(Bark, 10, false));
        w.Inv[World.CartId].AddRange([new(Log, 250, true), new(Bark, 5, false)]);
        s.OnStore = m =>
        {
            w.CartGone = true; // le chariot n'est plus lu
            w.Move(World.IdOf(m.Source), m.ItemId, m.IsCargo);
            return SkillResult.Ok();
        };
        var r = await p.RunAsync(CancellationToken.None);
        Assert.False(r.IsOk);
        Assert.True(r.CanRetry);
        Assert.Contains("plus à portée", r.Reason);
        Assert.DoesNotContain("perdus", r.Reason);
    }

    [Fact]
    public void FarOrHiddenVehiclesAreNotSources()
    {
        var mine = new List<InventoryInfo> { new(1, Me, 0, 0, 0, []) };
        var vehicles = new List<InventoryInfo> { new(2, 500, Me, 0, 0, []), new(3, 501, Me, 0, 0, []), new(4, 502, Me, 0, 0, []) };
        var spots = new Dictionary<ulong, ServerPosition> { [500] = new(3, 0), [501] = new(500, 0) }; // 502 caché : pas de position
        var sources = SettlementStash.Sources(mine, vehicles, Me, 500, spots, new ServerPosition(0, 0));
        Assert.Equal([SourceKind.Sac, SourceKind.Chariot], sources.Select(x => x.Kind));
    }

    [Fact]
    public async Task LoopCancellationIsRethrownSoTheLoopDecides()
    {
        // Le jeton de la boucle annulé (F8 ou délai de 10 min) : l'exception remonte ; ctx.GestureAsync rend Halted ou réessai.
        var (w, s, p) = Make();
        w.Position = new ServerPosition(99, 0);
        w.Inv[World.BagId].Add(new(Bark, 10, false));
        using var cts = new CancellationTokenSource();
        s.OnStore = _ =>
        {
            cts.Cancel();
            throw new OperationCanceledException(cts.Token);
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => p.RunAsync(cts.Token));
        Assert.Equal(0, s.Closes);
    }

    [Fact]
    public async Task SafetyHaltFromAGestureEndsHalted()
    {
        var (w, s, p) = Make();
        w.Position = new ServerPosition(99, 0);
        w.Inv[World.BagId].Add(new(Bark, 10, false));
        using var cts = new CancellationTokenSource();
        s.OnStore = _ => SkillResult.Halted("F8");
        var r = await p.RunAsync(cts.Token);
        Assert.Equal(SkillOutcome.Halted, r.Outcome);
        Assert.Equal(0, s.Closes);
    }

    [Fact]
    public async Task UnreadableStashInventoryIsNotProof()
    {
        var (w, s, p) = Make();
        w.Position = new ServerPosition(99, 0);
        w.StashReadable = false;
        w.Inv[World.BagId].Add(new(Bark, 10, false));
        var r = await p.RunAsync(CancellationToken.None);
        Assert.False(r.IsOk);
    }

    [Fact]
    public void PicksTheNearestBankWhereJulienHasAPersonalInventory()
    {
        var mine = new List<InventoryInfo>
        {
            new(1, Me, 0, 0, 0, []),          // sac
            new(2, 800, Me, 0, 0, []),        // banque lointaine
            new(3, StashBuilding, Me, 0, 0, []),
            new(4, 0, Me, 0, 0, []),          // banque régionale : ignorée
        };
        var banks = new Dictionary<ulong, ServerPosition>
        {
            [800] = new(1000, 1000),
            [StashBuilding] = new(10, 10),
            [801] = new(1, 1), // pas d'inventaire à Julien
        };
        var site = SettlementStash.Pick(mine, banks, Me, new ServerPosition(0, 0));
        Assert.Equal(StashBuilding, site!.BuildingId);
        Assert.Equal(3UL, SettlementStash.InventoryOf(mine, site, Me)!.EntityId);
        Assert.Null(SettlementStash.Pick(mine, new Dictionary<ulong, ServerPosition> { [801] = new(1, 1) }, Me, null));
    }

    [Fact]
    public void SourcesAreBagThenVehiclesNeverTheBelt()
    {
        var mine = new List<InventoryInfo> { new(1, Me, 0, 0, 0, []), new(5, Me, 0, 1, 0, []) };
        var vehicles = new List<InventoryInfo> { new(2, 500, Me, 0, 0, []), new(3, 501, Me, 0, 0, []) };
        var sources = SettlementStash.Sources(mine, vehicles, Me, 500);
        Assert.Equal([SourceKind.Sac, SourceKind.Chariot, SourceKind.Chevre], sources.Select(x => x.Kind));
        Assert.DoesNotContain(sources, x => x.Inventory.EntityId == 5);
    }

    // Relecture du 22/12 : le long trajet se dit arrivé à 3 cases de l'écran (9 petites cases) : le dépôt doit l'accepter,
    // sinon il échoue à chaque essai sans jamais bouger.
    [Fact]
    public async Task ArrivalOfTheLongTripIsCloseEnoughForTheDeposit()
    {
        Assert.True(DepositProcedure.ArrivedTiles >= new LongTripSettings().ArrivalCells * 3);
        var (w, s, p) = Make();
        s.WalkArrives = false;
        w.Position = new ServerPosition(w.Stash!.Position.X - 9, w.Stash.Position.Z);
        w.Inv[World.BagId].Add(new(Bark, 1, false));
        await p.RunAsync(CancellationToken.None);
        Assert.Equal(1, s.Opens);
    }

    // Relecture du 22/12 : sac vide et chariot plein un peu trop loin : jamais « rien à ranger » ; il est ramené puis vidé.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LoadedCartOutOfReachIsNeverTakenForAnEmptyDeposit(bool bringWorks)
    {
        var (w, s, p) = Make();
        s.BringWorks = bringWorks;
        w.Position = new ServerPosition(99, 0);
        w.Inv[World.CartId].Add(new(Log, 5, true));
        (w.CartTooFar, w.CartGone) = (true, true);
        var r = await p.RunAsync(CancellationToken.None);
        Assert.True(r.IsOk == bringWorks, r.Reason);
        Assert.Equal(bringWorks ? 0 : 1, w.Inv[World.CartId].Count);
    }

    [Theory]
    [InlineData(9, 5, false)]
    [InlineData(12, 5, true)]
    [InlineData(12, 0, false)]
    [InlineData(300, 5, false)]
    public void OnlyALoadedCartNearbyButOutOfReachIsFetched(double x, int quantity, bool expected)
    {
        var vehicles = new List<InventoryInfo> { new(2, 500, Me, 0, 0, quantity > 0 ? [new(Log, quantity, true)] : []) };
        var spots = new Dictionary<ulong, ServerPosition> { [500] = new(x, 0) };
        Assert.Equal(expected, SettlementStash.LoadedCartOutOfReach(vehicles, 500, spots, new ServerPosition(0, 0)));
    }
}

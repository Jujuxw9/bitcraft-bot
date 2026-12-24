using System.Text.Json;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// v0.5.9 (E-003, point de reprise) : sauvé après chaque action, repris au F3 seulement si le serveur confirme que rien n'a changé.
public class EngineCheckpointTests
{
    private static ServerPosition At(double east, double north) => new(east * 3, north * 3);

    private static NearbyResource Tree(ulong id, double east, double north) =>
        new(id, 27, "Mature Spruce Tree", 2, "Tree", At(east, north), 0) { Health = 100, MaxHealth = 100 };

    private const int Trunk = 250000;

    private static CartInfo CartWith(ServerPosition at, params CargoSlot[] slots) =>
        new(77, at, false, slots.Count(s => !s.IsEmpty), slots.Length, slots.Count(s => s.Quantity < s.Capacity)) { Slots = slots };

    private static CartInfo AddTrunk(CartInfo c)
    {
        var slots = c.Slots.ToList();
        var i = slots.FindIndex(s => s.IsEmpty);
        if (i >= 0)
        {
            slots[i] = slots[i] with { ItemId = Trunk, Quantity = 1 };
        }
        return CartWith(c.Position, slots.ToArray());
    }

    private sealed class MemoryStore : ICheckpointStore
    {
        public TaskCheckpoint? Point;
        public int Saves;
        public bool Broken;

        public TaskCheckpoint? Load() => Broken ? throw new InvalidDataException("fichier abîmé") : Point;

        public void Save(TaskCheckpoint checkpoint)
        {
            Saves++;
            Point = checkpoint;
        }

        public void Clear()
        {
            Broken = false;
            Point = null;
        }
    }

    // Trois arbres autour du personnage (100, 100), chariot en (101, 100) avec « cases » cases vides.
    private static (EngineHarness H, MemoryStore Store) World(int cases)
    {
        var h = new EngineHarness();
        var store = new MemoryStore();
        h.Runner.Checkpoints = store;
        var me = At(100, 100);
        h.World.Snapshot = new PlayerSnapshot
        {
            Position = me, Destination = me, Health = 100, Satiation = 50, Stamina = 100, MaxStamina = 100,
            Resources = [Tree(1, 103, 100), Tree(2, 100, 103), Tree(3, 98, 100)],
        };
        h.World.Cart = CartWith(At(101, 100), Enumerable.Range(0, cases).Select(_ => new CargoSlot(null, 0, 1)).ToArray());
        return (h, store);
    }

    // Gestes du banc d'essai, plus un clic au sol (IDangerSkills) qui arrête une récolte affichée.
    private sealed class FleeSkills(EngineHarness h, Action onFlee) : ISkills, IDangerSkills
    {
        public Task<SkillResult> FleeTowardAsync(ServerPosition point, bool sprint, CancellationToken token)
        {
            onFlee();
            return Task.FromResult(SkillResult.Ok());
        }

        public Task<SkillResult> GetUpAsync(CancellationToken token) => Task.FromResult(SkillResult.Ok());

        public Task<SkillResult> SignOutViaMenuAsync(CancellationToken token) => Task.FromResult(SkillResult.Failed("non", canRetry: false));

        public Task<SkillResult> FirstHitAsync(NearbyResource resource, CancellationToken token) => h.Skills.FirstHitAsync(resource, token);

        public Task<SkillResult> WalkNearAsync(NearbyResource resource, CancellationToken token) => h.Skills.WalkNearAsync(resource, token);

        public Task<SkillResult> EatAsync(CancellationToken token) => h.Skills.EatAsync(token);

        public Task WaitAsync(TimeSpan duration, CancellationToken token) => h.Skills.WaitAsync(duration, token);
    }

    private static void Strike(EngineHarness h, ulong id) =>
        h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, id, null), LastExtract = new ExtractInfo(id, 10) });

    private static void Fell(EngineHarness h, ulong id)
    {
        h.World.Update(s => s with { Resources = s.Resources.Where(r => r.EntityId != id).ToList(), Action = null });
        h.World.UpdateCart(AddTrunk);
    }

    // Premier lancement : l'arbre 3 tombe, puis F8 pendant la coupe de l'arbre 1 (points qui baissent).
    private static async Task FirstRunStoppedOnTree1(EngineHarness h)
    {
        h.Skills.Hit = (tree, _) =>
        {
            Strike(h, tree.EntityId);
            if (tree.EntityId == 3)
            {
                h.Clock.At(TimeSpan.FromSeconds(20), () => Fell(h, 3));
            }
            else
            {
                h.Clock.At(TimeSpan.FromSeconds(10), () => h.World.Update(s => s with
                {
                    Resources = s.Resources.Select(r => r.EntityId == tree.EntityId ? r with { Health = 60 } : r).ToList(),
                }));
                h.Clock.At(TimeSpan.FromSeconds(30), () => h.Runner.Stop("arrêt demandé (F8)"));
            }
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Equal(StopKind.ArretDemande, stop.Kind);
    }

    private static void HitAndFell(EngineHarness h) =>
        h.Skills.Hit = (tree, _) =>
        {
            Strike(h, tree.EntityId);
            h.Clock.At(TimeSpan.FromSeconds(20), () => Fell(h, tree.EntityId));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };

    private static bool Logged(EngineHarness h, string part) => h.Log.Lines.Any(l => l.Message.Contains(part, StringComparison.Ordinal));

    [Fact]
    public async Task StopMidCutSavesTheTreeAndCounters()
    {
        var (h, store) = World(5);
        await FirstRunStoppedOnTree1(h);
        var cp = store.Point!;
        Assert.Equal(1UL, cp.TreeId);
        Assert.Equal(1, cp.Counters[HarvestWoodLoop.TreesCut]);
        Assert.Equal(2, cp.Tier);
        Assert.Equal(77UL, cp.CartEntityId);
        Assert.Contains(Trunk, cp.LearnedCargo);
    }

    // v0.5.16 (relecture) : un arbre repris d'un point de reprise repasse par la règle du terrain plat (TreeWanted) : en pente,
    // il n'est pas frappé en premier.
    [Fact]
    public async Task ResumedTreeOnASlopeIsNotHitFirst()
    {
        var (h, _) = World(3);
        await FirstRunStoppedOnTree1(h);
        h.World.Update(s => s with { Action = null, Position = At(100, 101.5), Destination = At(100, 101.5) });
        var before = h.Skills.Hits.Count;
        HitAndFell(h);
        var stop = await h.RunAsync(new HarvestWoodLoop(2, new HarvestOptions(TreeWanted: r => r.EntityId != 1)));
        Assert.NotEqual(1UL, h.Skills.Hits.Skip(before).FirstOrDefault());
        Assert.DoesNotContain(1UL, h.Skills.Hits.Skip(before));
        Assert.False(Logged(h, "entamé, frappé en premier"));
    }

    // Simulateur du 23/12 (graine 74014) : après une fuite, l'arbre entamé est dans le coin dangereux (TreeAllowed faux) : pas repris,
    // et pas compté « frappé par erreur ».
    [Fact]
    public async Task ResumedTreeThatIsNoLongerAllowedIsNotHit()
    {
        var (h, _) = World(3);
        await FirstRunStoppedOnTree1(h);
        h.World.Update(s => s with { Action = null, Position = At(100, 101.5), Destination = At(100, 101.5) });
        var before = h.Skills.Hits.Count;
        HitAndFell(h);
        await h.RunAsync(new HarvestWoodLoop(2, new HarvestOptions(TreeAllowed: r => r.EntityId != 1)));
        Assert.NotEmpty(h.Skills.Hits.Skip(before));
        Assert.DoesNotContain(1UL, h.Skills.Hits.Skip(before));
        Assert.False(Logged(h, "frappé par erreur"));
    }

    [Fact]
    public async Task F3ResumesCountersAndHitsTheStartedTreeFirst()
    {
        var (h, store) = World(3);
        await FirstRunStoppedOnTree1(h);
        // Pendant l'arrêt, la coupe s'est arrêtée ; le personnage s'est rapproché de l'arbre 2 (le plus proche maintenant).
        h.World.Update(s => s with { Action = null, Position = At(100, 101.5), Destination = At(100, 101.5) });
        var before = h.Skills.Hits.Count;
        HitAndFell(h);
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal(1UL, h.Skills.Hits.Skip(before).First());
        Assert.True(Logged(h, "Reprise du point de"));
        Assert.True(Logged(h, "entamé, frappé en premier"));
        // 1 arbre avant l'arrêt + les deux restants : le compteur a continué.
        Assert.Equal(3, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.CheckpointResumes]);
        // Fin normale : point effacé.
        Assert.Null(store.Point);
    }

    // Simulateur 22/12 (relief, graine 2342) : l'arbre entamé du point de reprise tombe pendant l'arrêt ; le premier coup suivant rate
    // et le jeu montre encore la récolte sur l'arbre tombé. C'est l'arbre du bot : pas une chose inconnue, la coupe continue.
    [Fact]
    public async Task ResumedTreeFelledDuringTheStopIsNotUnknownWhenStillShown()
    {
        var (h, store) = World(3);
        await FirstRunStoppedOnTree1(h);
        h.World.Update(s => s with { Resources = s.Resources.Where(r => r.EntityId != 1).ToList(), Action = null });
        var first = true;
        h.Skills.Hit = (tree, _) =>
        {
            if (first)
            {
                first = false;
                h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, 1, null) });
                // Attente faite d'un coup : avec WaitAsync, la surveillance du geste avance la même horloge en parallèle (essai
                // raté une fois sur GitHub : plus de 60 s passées).
                h.Clock.Advance(TimeSpan.FromSeconds(4));
                return Task.FromResult(SkillResult.Failed("contour vert pas vu", canRetry: true));
            }
            Strike(h, tree.EntityId);
            h.Clock.At(TimeSpan.FromSeconds(20), () => Fell(h, tree.EntityId));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        // Le clic au sol (fuite) arrête la récolte affichée.
        var skills = new FleeSkills(h, () => h.World.Update(s => s with { Action = null }));
        var runner = new TaskRunner(h.World, skills, h.Gate, h.Log) { Checkpoints = store };
        Assert.Null(runner.Start(new HarvestWoodLoop(2)));
        await runner.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        var stop = runner.Status.LastStop!;
        Assert.NotEqual(StopCause.ArbreInterdit, stop.Cause);
        Assert.True(Logged(h, "abattu pendant l'arrêt"));
        Assert.True(Logged(h, "arbre tombé pendant le premier coup"));
        Assert.Contains("plus d'arbre", stop.Reason);
    }

    [Fact]
    public async Task CutStillRunningAfterTheStopIsFollowedWithoutANewHit()
    {
        var (h, _) = World(3);
        await FirstRunStoppedOnTree1(h);
        var before = h.Skills.Hits.Count;
        h.Clock.At(TimeSpan.FromSeconds(20), () => Fell(h, 1));
        HitAndFell(h);
        await h.RunAsync(new HarvestWoodLoop(2));
        Assert.NotEqual(1UL, h.Skills.Hits.Skip(before).First());
        Assert.Equal(3, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
    }

    [Fact]
    public async Task ResumeDuringAStaminaRestWaitsForTheCutToRestartAlone()
    {
        var (h, _) = World(3);
        await FirstRunStoppedOnTree1(h);
        // Repos d'endurance : plus d'action, endurance basse ; la reprise de la fenêtre relance la coupe 20 s plus tard.
        h.World.Update(s => s with { Action = null, Stamina = 30 });
        h.Clock.At(TimeSpan.FromSeconds(20), () => Strike(h, 1));
        h.Clock.At(TimeSpan.FromSeconds(40), () => Fell(h, 1));
        var before = h.Skills.Hits.Count;
        HitAndFell(h);
        await h.RunAsync(new HarvestWoodLoop(2));
        Assert.True(Logged(h, "endurance pas pleine : attente"));
        Assert.DoesNotContain(1UL, h.Skills.Hits.Skip(before));
        Assert.False(h.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.Misses));
        Assert.Equal(3, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
    }

    [Fact]
    public async Task TreeFelledDuringTheStopIsNotCounted()
    {
        var (h, _) = World(3);
        await FirstRunStoppedOnTree1(h);
        Fell(h, 1);
        HitAndFell(h);
        await h.RunAsync(new HarvestWoodLoop(2));
        Assert.True(Logged(h, "abattu pendant l'arrêt, pas compté"));
        // 1 avant l'arrêt + l'arbre 2 seulement.
        Assert.Equal(2, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
    }

    // Tiré, le chariot a suivi le personnage (fuite, relance) : le point reste bon.
    [Fact]
    public async Task MovedCartInHandStillResumes()
    {
        var (h, _) = World(3);
        await FirstRunStoppedOnTree1(h);
        h.World.UpdateCart(c => CartWith(At(99, 103), c.Slots.ToArray()) with { Held = true });
        HitAndFell(h);
        await h.RunAsync(new HarvestWoodLoop(2));
        Assert.False(Logged(h, "écarté : chariot déplacé"));
        Assert.True(h.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.CheckpointResumes));
    }

    [Fact]
    public async Task MovedCartMeansANormalStart()
    {
        var (h, store) = World(3);
        await FirstRunStoppedOnTree1(h);
        h.World.UpdateCart(c => CartWith(At(99, 103), c.Slots.ToArray()));
        HitAndFell(h);
        await h.RunAsync(new HarvestWoodLoop(2));
        Assert.True(Logged(h, "écarté : chariot déplacé"));
        Assert.False(h.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.CheckpointResumes));
        // Départ normal : le compteur repart de zéro (seul l'arbre encore en coupe près du chariot déplacé est compté).
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
    }

    [Fact]
    public async Task OtherTierDoesNotLoseThePoint()
    {
        var (h, store) = World(3);
        await FirstRunStoppedOnTree1(h);
        var saved = store.Point;
        // F3 en T3 par erreur : aucun arbre T3, fin normale tout de suite ; le point du T2 reste.
        var stop = await h.RunAsync(new HarvestWoodLoop(3));
        Assert.True(Logged(h, "écarté : autre palier (T2 sauvé, T3 demandé)"));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Same(saved, store.Point);
        // Puis F3 en T2 : repris.
        h.World.Update(s => s with { Action = null });
        HitAndFell(h);
        await h.RunAsync(new HarvestWoodLoop(2));
        Assert.True(Logged(h, "entamé, frappé en premier"));
    }

    [Fact]
    public async Task LongCutSavesEveryFiveMinutes()
    {
        var (h, store) = World(1);
        h.Skills.Hit = (tree, _) =>
        {
            Strike(h, tree.EntityId);
            for (var i = 1; i <= 24; i++)
            {
                var hp = 100 - i * 4;
                h.Clock.At(TimeSpan.FromSeconds(30 * i), () => h.World.Update(s => s with
                {
                    Resources = s.Resources.Select(r => r.EntityId == tree.EntityId ? r with { Health = hp } : r).ToList(),
                }));
            }
            h.Clock.At(TimeSpan.FromMinutes(12) + TimeSpan.FromSeconds(1), () => h.Runner.Stop("arrêt demandé (F8)"));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var start = h.Clock.Now;
        await h.RunAsync(new HarvestWoodLoop(2));
        // Début de la coupe, puis à 5 et 10 min ; v0.5.13 (D4) : plus le marquage « retenu » de l'arrêt F8.
        Assert.Equal(4, store.Saves);
        Assert.True(store.Point!.SavedAt - start >= TimeSpan.FromMinutes(10));
        Assert.Equal(3UL, store.Point.TreeId);
        Assert.Equal("arrêt demandé (F8)", store.Point.HeldBy);
    }

    [Fact]
    public async Task SaveErrorNeverStopsTheTask()
    {
        var h = new EngineHarness();
        h.Runner.Checkpoints = new ThrowingStore();
        var me = At(100, 100);
        h.World.Snapshot = new PlayerSnapshot { Position = me, Destination = me, Health = 100, Satiation = 50, Resources = [Tree(1, 103, 100)] };
        h.World.Cart = CartWith(At(101, 100), new CargoSlot(null, 0, 1));
        HitAndFell(h);
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.True(Logged(h, "Point de reprise pas sauvé : disque plein"));
    }

    private sealed class ThrowingStore : ICheckpointStore
    {
        public TaskCheckpoint? Load() => null;

        public void Save(TaskCheckpoint checkpoint) => throw new IOException("disque plein");

        public void Clear() => throw new IOException("disque plein");
    }

    [Fact]
    public async Task NullListsInTheFileDoNotCrash()
    {
        var (h, store) = World(1);
        store.Point = new TaskCheckpoint
        {
            Tier = 2, SavedAt = h.Clock.Now, CartEntityId = 77, CartX = 303, CartZ = 300, Counters = null!, Blacklist = null!, LearnedCargo = null!,
        };
        HitAndFell(h);
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.True(Logged(h, "Reprise du point de"));
    }

    [Fact]
    public async Task FailuresInARowSurviveAStopAndF3()
    {
        // Relecture croisée du 19/12 : deux échecs avant l'arrêt + un après = 3 échecs de suite, la tâche s'arrête.
        var (h, store) = World(3);
        store.Point = new TaskCheckpoint
        {
            Tier = 2, SavedAt = h.Clock.Now, CartEntityId = 77, CartX = 303, CartZ = 300,
            Failures = ["« A » : aucun contour vert", "« B » : aucun contour vert"],
        };
        h.Skills.Hit = (_, _) => Task.FromResult(SkillResult.Failed("aucun contour vert", canRetry: true));
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.StartsWith("3 échecs de suite", stop.Reason);
        Assert.Single(h.Skills.Hits);
    }

    [Fact]
    public async Task UnreadablePointIsIgnoredAndCleared()
    {
        var (h, store) = World(1);
        store.Broken = true;
        HitAndFell(h);
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.True(Logged(h, "Point de reprise illisible"));
    }

    [Fact]
    public void RuleChecksAgeTierCartAndPlayer()
    {
        var now = new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);
        var cp = new TaskCheckpoint { Tier = 4, SavedAt = now - TimeSpan.FromMinutes(30), CartEntityId = 77, CartX = 303, CartZ = 300 };
        var snap = new PlayerSnapshot { Position = At(100, 100) };
        var cart = CartWith(At(101, 100));
        Assert.Null(CheckpointRule.WhyNot(cp, now, TaskCheckpoint.WoodTask, 4, snap, cart));
        Assert.Contains("trop vieux", CheckpointRule.WhyNot(cp with { SavedAt = now - TimeSpan.FromHours(3) }, now, "bois", 4, snap, cart));
        Assert.Contains("autre palier", CheckpointRule.WhyNot(cp, now, "bois", 3, snap, cart));
        Assert.Contains("même chariot", CheckpointRule.WhyNot(cp with { CartEntityId = 5 }, now, "bois", 4, snap, cart));
        Assert.Contains("aucun chariot", CheckpointRule.WhyNot(cp, now, "bois", 4, snap, null));
        Assert.Contains("déplacé", CheckpointRule.WhyNot(cp, now, "bois", 4, snap, CartWith(At(105, 100))));
        // Essai du 24/12 : point du cycle sauvé avant la première coupe, chariot pas enregistré.
        var noCart = cp with { CartEntityId = null, CartX = 0, CartZ = 0 };
        Assert.Null(CheckpointRule.WhyNot(noCart, now, "bois", 4, snap, CartWith(At(105, 100))));
        Assert.Contains("cases du chariot", CheckpointRule.WhyNot(noCart, now, "bois", 4, new PlayerSnapshot { Position = At(130, 100) }, cart));
        Assert.Contains("cases du chariot", CheckpointRule.WhyNot(cp, now, "bois", 4, new PlayerSnapshot { Position = At(130, 100) }, cart));
        Assert.Contains("autre format", CheckpointRule.WhyNot(cp with { Version = 99 }, now, "bois", 4, snap, cart));
    }

    [Fact]
    public void PointSurvivesAJsonRoundTrip()
    {
        var cp = new TaskCheckpoint
        {
            Tier = 4,
            SavedAt = new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.FromHours(1)),
            Counters = new() { [HarvestWoodLoop.TreesCut] = 3 },
            Blacklist = new() { [123456789012UL] = new DateTimeOffset(2026, 12, 19, 12, 10, 0, TimeSpan.Zero) },
            LearnedCargo = [250000],
            CartEntityId = 77,
            CartX = 303,
            TreeId = 9,
            TreeName = "Mature Pine Tree",
        };
        var back = JsonSerializer.Deserialize<TaskCheckpoint>(JsonSerializer.Serialize(cp))!;
        Assert.Equal(cp.SavedAt, back.SavedAt);
        Assert.Equal(3, back.Counters[HarvestWoodLoop.TreesCut]);
        Assert.Equal(cp.Blacklist[123456789012UL], back.Blacklist[123456789012UL]);
        Assert.Equal([250000], back.LearnedCargo);
        Assert.Equal(9UL, back.TreeId);
        Assert.Equal(cp.CartPosition, back.CartPosition);
    }
}

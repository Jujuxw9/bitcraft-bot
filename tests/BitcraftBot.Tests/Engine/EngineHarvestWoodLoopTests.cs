using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// Moteur : la tâche « Récolter du bois » avec un faux monde et de faux savoir-faire.
public class EngineHarvestWoodLoopTests
{
    private static ServerPosition At(double east, double north) => new(east * 3, north * 3);

    private static NearbyResource Tree(ulong id, string name, double east, double north, int tier = 2) =>
        new(id, 1, name, tier, "Tree", At(east, north), 0) { Health = 100, MaxHealth = 100 };

    // Personnage en (100, 100), chariot en (101, 100) avec « cases » cases de cargaison vides.
    private static EngineHarness World(int cases, params NearbyResource[] trees) => World(cases, At(101, 100), trees);

    private static EngineHarness World(int cases, ServerPosition cart, params NearbyResource[] trees)
    {
        var h = new EngineHarness();
        var me = At(100, 100);
        h.World.Snapshot = new PlayerSnapshot { Position = me, Destination = me, Health = 100, Satiation = 50, Resources = trees };
        h.World.Cart = new CartInfo(77, cart, false, 0, cases, cases);
        // Marche : arrivée à 2 cases à l'est de l'arbre, arrêté.
        h.Skills.Walk = (tree, _) =>
        {
            var p = new ServerPosition(tree.Position.X + 6, tree.Position.Z);
            h.World.Update(s => s with { Position = p, Destination = p });
            return Task.FromResult(SkillResult.Ok());
        };
        return h;
    }

    // Le serveur montre la récolte de « struck », puis l'arbre tombe après « fellAfter » (un tronc va au chariot).
    private static void Strike(EngineHarness h, ulong struck, TimeSpan? fellAfter)
    {
        h.World.Update(s => s with
        {
            Action = new ActionInfo("Extract", 0, 1000, struck, null),
            LastExtract = new ExtractInfo(struck, 10),
        });
        if (fellAfter is { } after)
        {
            h.Clock.At(after, () =>
            {
                h.World.Update(s => s with { Resources = s.Resources.Where(r => r.EntityId != struck).ToList(), Action = null });
                h.World.UpdateCart(c => c with { CargoUsed = c.CargoUsed + 1, CargoFree = c.CargoFree - 1 });
            });
        }
    }

    private static void HitAndFell(EngineHarness h, TimeSpan? fellAfter = null) =>
        h.Skills.Hit = (tree, _) =>
        {
            Strike(h, tree.EntityId, fellAfter ?? TimeSpan.FromSeconds(20));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };

    private static readonly NearbyResource[] Forest =
    [
        Tree(1, "Mature Spruce Tree", 103, 100),
        Tree(2, "Mature Spruce Tree", 100, 103),
        Tree(3, "Mature Spruce Tree", 98, 100),
        Tree(4, "Young Spruce Tree", 101, 99),
    ];

    [Fact]
    public async Task ThreeTreesInARowThenCartFull()
    {
        var h = World(3, Forest);
        HitAndFell(h);
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Contains("chariot plein", stop.Reason);
        Assert.Contains("3/3", stop.Reason);
        // Les trois mûrs, chacun une fois, le jeune jamais ; le plus proche d'abord.
        Assert.Equal([3UL, 1UL, 2UL], h.Skills.Hits.ToArray());
        Assert.Equal(3, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
        Assert.False(h.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.Misses));
        Assert.Contains(h.Statuses, s => s.StepName == "Couper « Mature Spruce Tree »");
        Assert.Equal("Récolter du bois T2", stop.TaskName);
    }

    [Fact]
    public async Task MissedTreeGoesToTheNextOne()
    {
        var h = World(2, Forest);
        var first = true;
        h.Skills.Hit = (tree, _) =>
        {
            if (first)
            {
                first = false;
                return Task.FromResult(SkillResult.Failed("aucun contour vert", canRetry: true));
            }
            Strike(h, tree.EntityId, TimeSpan.FromSeconds(20));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Equal(StopKind.Fin, stop.Kind);
        // L'arbre raté (3) est en liste noire : pas de nouvel essai, on passe aux suivants.
        Assert.Equal([3UL, 1UL, 2UL], h.Skills.Hits.ToArray());
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.Misses]);
        Assert.Equal(2, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
    }

    [Fact]
    public async Task ThreeFailuresInARowStop()
    {
        var h = World(5, Forest);
        h.Skills.Hit = (_, _) => Task.FromResult(SkillResult.Failed("aucun contour vert", canRetry: true));
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.StartsWith("3 échecs de suite", stop.Reason);
        Assert.Equal(3, stop.Reason.Split("aucun contour vert").Length - 1);
        Assert.Equal(3, h.Skills.Hits.Count);
        Assert.Equal(3, h.Skills.Hits.Distinct().Count());
    }

    [Fact]
    public async Task FirstHitNeedsServerProofNotJustTheSkill()
    {
        var h = World(5, Forest);
        // Le savoir-faire dit « réussi », mais le serveur ne montre aucune récolte.
        h.Skills.Hit = (tree, _) => Task.FromResult(SkillResult.Ok(tree.EntityId));
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains("le serveur ne montre aucune récolte", stop.Reason);
        Assert.False(h.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.TreesCut));
    }

    [Fact]
    public async Task NeighbourStruckIsAcceptedAndCounted()
    {
        var h = World(1, Forest);
        // Visé : le mûr n° 3 ; frappé : le jeune n° 4, voisin du même palier.
        h.Skills.Hit = (_, _) =>
        {
            Strike(h, 4, TimeSpan.FromSeconds(15));
            return Task.FromResult(SkillResult.Ok(3));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.Neighbours]);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
        Assert.Contains(h.Statuses, s => s.StepName == "Couper « Young Spruce Tree »");
        Assert.DoesNotContain(h.World.Snapshot!.Resources, r => r.EntityId == 4);
    }

    [Fact]
    public async Task SafetyHaltDuringTheCutStops()
    {
        var h = World(5, Forest);
        h.Skills.Hit = (tree, _) =>
        {
            Strike(h, tree.EntityId, fellAfter: null);
            h.Clock.At(TimeSpan.FromSeconds(30), () => h.Gate.Halt = "F8 : arrêt des gestes");
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Equal(StopKind.ArretSecurite, stop.Kind);
        Assert.Contains("F8 : arrêt des gestes", stop.Reason);
        Assert.Single(h.Skills.Hits);
        Assert.Equal("Couper « Mature Spruce Tree »", h.Statuses.Last(s => s.State != EngineState.Libre).StepName);
    }

    [Fact]
    public async Task F8DuringTheWalkCancelsIt()
    {
        // Seul arbre : à 10 cases du personnage, près du chariot (laissé là-bas).
        var h = World(5, At(100, 108), Tree(1, "Mature Spruce Tree", 100, 110));
        var walkCancelled = false;
        h.Skills.Walk = async (_, token) =>
        {
            h.Runner.Stop("F8");
            try
            {
                await Task.Delay(Timeout.Infinite, token);
            }
            catch (OperationCanceledException)
            {
                walkCancelled = true;
                throw;
            }
            return SkillResult.Ok();
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Equal(StopKind.ArretDemande, stop.Kind);
        Assert.Equal("F8", stop.Reason);
        Assert.True(walkCancelled);
        Assert.Single(h.Skills.Walked);
        Assert.Empty(h.Skills.Hits);
    }

    [Fact]
    public async Task FarTreeIsWalkedToThenCut()
    {
        var h = World(1, At(100, 108), Tree(1, "Mature Spruce Tree", 100, 110));
        HitAndFell(h);
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal([1UL], h.Skills.Walked.ToArray());
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
    }

    [Fact]
    public async Task WalkWithoutServerProofIsAFailure()
    {
        var h = World(1, At(100, 108), Tree(1, "Mature Spruce Tree", 100, 110));
        // Le trajet dit « arrivé », mais le serveur montre le personnage immobile, loin de l'arbre.
        h.Skills.Walk = (_, _) => Task.FromResult(SkillResult.Ok());
        HitAndFell(h);
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        // Arbre en liste noire, plus aucun autre : fin « plus d'arbre ».
        Assert.Equal("plus d'arbre à portée du chariot", stop.Reason);
        Assert.Empty(h.Skills.Hits);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.Misses]);
    }

    [Fact]
    public async Task NoTreeNearTheCart()
    {
        // Arbres près du personnage, mais le chariot est à 20 cases.
        var h = World(5, At(120, 100), Forest);
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal("plus d'arbre à portée du chariot", stop.Reason);
        Assert.Empty(h.Skills.Hits);
        Assert.Empty(h.Skills.Walked);
    }

    [Fact]
    public async Task NoCartStops()
    {
        var h = World(5, Forest);
        h.World.Cart = null;
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains("aucun chariot", stop.Reason);
    }

    [Fact]
    public async Task InventoryFullMessageEndsTheTask()
    {
        var h = World(10, Forest);
        h.Skills.Hit = (tree, _) =>
        {
            Strike(h, tree.EntityId, TimeSpan.FromSeconds(20));
            h.Clock.At(TimeSpan.FromSeconds(10), () => h.World.InventoryFullAt = h.Clock.Now);
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Contains("inventory is full", stop.Reason);
        Assert.Single(h.Skills.Hits);
    }

    [Fact]
    public async Task OldInventoryFullMessageDoesNotCount()
    {
        var h = World(1, Forest);
        // Message vu avant le lancement de la tâche : ignoré.
        h.World.InventoryFullAt = h.Clock.Now - TimeSpan.FromMinutes(5);
        HitAndFell(h);
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Contains("1/1", stop.Reason);
        Assert.Single(h.Skills.Hits);
    }

    [Fact]
    public async Task CutWithoutAnyHitFor3MinutesIsBlocked()
    {
        var h = World(5, Forest);
        h.Skills.Hit = (tree, _) =>
        {
            Strike(h, tree.EntityId, fellAfter: null);
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var start = h.Clock.Now;
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains("coupe bloquée", stop.Reason);
        Assert.True(h.Clock.Now - start >= TimeSpan.FromMinutes(9));
    }

    [Fact]
    public async Task SlowCutWithHitsIsNotBlocked()
    {
        var h = World(1, Forest);
        h.Skills.Hit = (tree, _) =>
        {
            Strike(h, tree.EntityId, fellAfter: TimeSpan.FromMinutes(5));
            // Un coup par minute : la santé baisse, la coupe avance (plus de 3 min au total).
            for (var m = 1; m <= 4; m++)
            {
                var health = 100 - m * 20;
                h.Clock.At(TimeSpan.FromMinutes(m), () => h.World.Update(s => s with
                {
                    Resources = s.Resources.Select(r => r.EntityId == tree.EntityId ? r with { Health = health } : r).ToList(),
                }));
            }
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
    }

    [Fact]
    public async Task HaltedSkillStopsTheTask()
    {
        var h = World(5, Forest);
        h.Skills.Hit = (_, _) => Task.FromResult(SkillResult.Halted("M a lancé autre chose"));
        var stop = await h.RunAsync(new HarvestWoodLoop(2));
        Assert.Equal(StopKind.ArretSecurite, stop.Kind);
        Assert.Equal("M a lancé autre chose", stop.Reason);
        Assert.Single(h.Skills.Hits);
    }
}

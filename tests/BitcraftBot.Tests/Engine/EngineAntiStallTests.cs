using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// v0.5.9 (E-002, anti-blocage) : délai maximal des gestes, coupe arrêtée repérée et relancée, sans faux blocage pendant
// le repos d'endurance (essai réel du 19/12 rejoué : Mature Pine T4 de 80 000 points, ~75 min).
public class EngineAntiStallTests
{
    private static ServerPosition At(double east, double north) => new(east * 3, north * 3);

    private static NearbyResource Tree(ulong id, string name, double east, double north, int health = 100) =>
        new(id, WildTrees.IdOf(name), name, 4, "Tree", At(east, north), 0) { Health = health, MaxHealth = health };

    private const int Trunk = 250000;

    private static CartInfo CartWith(ServerPosition at, params CargoSlot[] slots) =>
        new(77, at, false, slots.Count(s => !s.IsEmpty), slots.Length, slots.Count(s => s.Quantity < s.Capacity)) { Slots = slots };

    private static CartInfo AddTrunk(CartInfo c)
    {
        var slots = c.Slots.ToList();
        var i = slots.FindIndex(s => s.IsEmpty);
        if (i < 0)
        {
            return c;
        }
        slots[i] = slots[i] with { ItemId = Trunk, Quantity = 1 };
        return CartWith(c.Position, slots.ToArray());
    }

    // Personnage en (100, 100), endurance pleine, chariot en (101, 100) avec « cases » cases vides.
    private static EngineHarness World(int cases, params NearbyResource[] trees)
    {
        var h = new EngineHarness();
        var me = At(100, 100);
        h.World.Snapshot = new PlayerSnapshot
        {
            Position = me, Destination = me, Health = 100, Satiation = 100, Stamina = 100, MaxStamina = 100, Resources = trees,
        };
        h.World.Cart = CartWith(At(101, 100), Enumerable.Range(0, cases).Select(_ => new CargoSlot(null, 0, 1)).ToArray());
        return h;
    }

    private static void SetHealth(EngineHarness h, ulong id, int health) =>
        h.World.Update(s => s with { Resources = s.Resources.Select(r => r.EntityId == id ? r with { Health = health } : r).ToList() });

    private static void Strike(EngineHarness h, ulong id) =>
        h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, id, null), LastExtract = new ExtractInfo(id, 10) });

    private static void Fell(EngineHarness h, ulong id)
    {
        h.World.Update(s => s with { Resources = s.Resources.Where(r => r.EntityId != id).ToList(), Action = null });
        h.World.UpdateCart(AddTrunk);
    }

    // La coupe s'arrête net : plus d'action, endurance pleine, points figés (reprise ratée).
    private static void StopCut(EngineHarness h) => h.World.Update(s => s with { Action = null, Stamina = 100 });

    [Fact]
    public async Task Replay19DecT4With8StaminaRestsAndAMealHasNoRelaunch()
    {
        // Rythme lu le 19/12 : ~1 050 points par minute, 6 min de coupe, ~35 s de repos, reprise par la fenêtre.
        var h = World(1, Tree(1, "Mature Pine Tree", 102, 100, health: 80000));
        var hits = 0;
        h.Skills.Hit = (tree, _) =>
        {
            hits++;
            Strike(h, tree.EntityId);
            var t = TimeSpan.Zero;
            var health = 80000;
            var cycle = 0;
            while (health > 0)
            {
                for (var i = 1; i <= 36 && health > 0; i++)
                {
                    t += TimeSpan.FromSeconds(10);
                    health -= 175;
                    var hp = Math.Max(0, health);
                    var stamina = 100 - i * 100.0 / 36;
                    h.Clock.At(t, () => h.World.Update(s => s with
                    {
                        Stamina = stamina,
                        Resources = s.Resources.Select(r => r.EntityId == tree.EntityId ? r with { Health = hp } : r).ToList(),
                    }));
                }
                if (health <= 0)
                {
                    h.Clock.At(t + TimeSpan.FromSeconds(1), () => Fell(h, tree.EntityId));
                    break;
                }
                cycle++;
                var rest = t;
                h.Clock.At(rest, () => h.World.Update(s => s with { Action = null, Stamina = 0 }));
                h.Clock.At(rest + TimeSpan.FromSeconds(15), () => h.World.Update(s => s with { Stamina = 30 }));
                if (cycle == 4)
                {
                    // Repas pendant ce repos : endurance pleine, action « Eat », puis 12 s sans rien avant la reprise (25/12 : moins
                    // que les 20 s laissées après un repos ; avant, 25 s sous les 45 s).
                    h.Clock.At(rest + TimeSpan.FromSeconds(35), () => h.World.Update(s => s with { Stamina = 100, Action = new ActionInfo("Eat", 0, 1000, null, null) }));
                    h.Clock.At(rest + TimeSpan.FromSeconds(45), () => h.World.Update(s => s with { Action = null }));
                    t = rest + TimeSpan.FromSeconds(57);
                }
                else
                {
                    // Endurance pleine sans aucune action pendant 12 s avant la reprise (la fenêtre : M à 95 %, confirmation 5 s,
                    // un second M au plus) : toujours pas une coupe arrêtée. 25/12 : 20 s laissées après un repos (avant 45 s).
                    h.Clock.At(rest + TimeSpan.FromSeconds(35), () => h.World.Update(s => s with { Stamina = 100 }));
                    t = rest + TimeSpan.FromSeconds(47);
                }
                h.Clock.At(t, () => Strike(h, tree.EntityId));
            }
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var start = h.Clock.Now;
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Contains("chariot plein", stop.Reason);
        Assert.Equal(1, hits);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
        Assert.False(h.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.Relaunches));
        Assert.False(h.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.Misses));
        Assert.True(h.Clock.Now - start >= TimeSpan.FromMinutes(75));
    }

    [Fact]
    public async Task StoppedCutIsRelaunchedThenFelled()
    {
        var h = World(1, Tree(1, "Mature Pine Tree", 102, 100));
        var hits = 0;
        h.Skills.Hit = (tree, _) =>
        {
            hits++;
            Strike(h, tree.EntityId);
            if (hits == 1)
            {
                h.Clock.At(TimeSpan.FromSeconds(30), () => SetHealth(h, tree.EntityId, 90));
                h.Clock.At(TimeSpan.FromSeconds(60), () => StopCut(h));
            }
            else
            {
                h.Clock.At(TimeSpan.FromSeconds(20), () => Fell(h, tree.EntityId));
            }
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var start = h.Clock.Now;
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal(2, hits);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.Relaunches]);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
        // Relance vers 45 s après l'arrêt, bien avant le filet des 3 min.
        Assert.True(h.Clock.Now - start < TimeSpan.FromMinutes(3));
        Assert.Contains(h.Statuses, s => s.StepName == "Relancer la coupe de « Mature Pine Tree »");
    }

    [Fact]
    public async Task SixRelaunchesWithoutAnyHitSendTheTreeToTheBlacklist()
    {
        // 25/12 : l'arbre a perdu des points depuis son choix (santé 100 → 50) avant l'arrêt. Avant, ces points passaient pour un coup
        // au début de chaque coupe suivant une relance ratée : le compte des relances repartait à zéro, sans fin.
        var h = World(1, Tree(1, "Mature Pine Tree", 102, 100), Tree(2, "Mature Pine Tree", 100, 103));
        DateTimeOffset? stoppedAt = null;
        DateTimeOffset? lastRelaunch = null;
        h.Skills.Hit = (tree, _) =>
        {
            if (tree.EntityId == 1)
            {
                if (h.Skills.Hits.Count(id => id == 1) == 1)
                {
                    Strike(h, 1);
                    h.Clock.At(TimeSpan.FromSeconds(1), () => SetHealth(h, 1, 50));
                    h.Clock.At(TimeSpan.FromSeconds(2), () =>
                    {
                        StopCut(h);
                        stoppedAt = h.Clock.Now;
                    });
                }
                else
                {
                    lastRelaunch = h.Clock.Now;
                }
                // Les relances : le serveur ne montre rien.
                return Task.FromResult(SkillResult.Ok(1));
            }
            Strike(h, tree.EntityId);
            h.Clock.At(TimeSpan.FromSeconds(20), () => Fell(h, tree.EntityId));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal([1UL, 1UL, 1UL, 1UL, 1UL, 1UL, 1UL, 2UL], h.Skills.Hits.ToArray());
        Assert.Equal(HarvestWoodLoop.MaxRelaunches, h.Runner.Status.Counters[HarvestWoodLoop.Relaunches]);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.Misses]);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
        // Une relance ratée : la suivante 5 s plus tard (plus 5 s de preuve du coup), pas 45 s. Replacement toutes les deux (pas
        // disponible ici : relance depuis la même place).
        Assert.Equal(2, h.Skills.Repositioned.Count(id => id == 1));
        Assert.True(lastRelaunch - stoppedAt < TimeSpan.FromSeconds(45 + 5 * 15), $"{lastRelaunch - stoppedAt}");
    }

    // Relecture croisée PR 116-121 (25/12) : relance de coupe (PR 119) et contrôle des plantations avant chaque coup (PR 121). Coupe
    // arrêtée, première relance ratée, puis un arbre est planté à côté : aucune autre relance sur cet arbre, écarté pour la nuit sans
    // compter d'échec, et le bot passe au suivant.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task APlantingSeenDuringTheRelaunchesSetsTheTreeAside(bool duringTheAim)
    {
        var h = World(1, Tree(1, "Mature Pine Tree", 102, 100), Tree(2, "Mature Pine Tree", 100, 103));
        void Planted() => h.World.Update(s => s with
        {
            Resources = s.Resources.Select(r => r.EntityId == 1 ? r with { Planting = PlantingCheck.Near } : r).ToList(),
        });
        h.Skills.Hit = (tree, _) =>
        {
            if (tree.EntityId == 1)
            {
                var n = h.Skills.Hits.Count(id => id == 1);
                if (n == 1)
                {
                    Strike(h, 1);
                    h.Clock.At(TimeSpan.FromSeconds(1), () => SetHealth(h, 1, 50));
                    h.Clock.At(TimeSpan.FromSeconds(2), () => StopCut(h));
                    return Task.FromResult(SkillResult.Ok(1));
                }
                if (n == 2 && duringTheAim)
                {
                    // Plantée pendant la visée de la première relance : le geste refuse M.
                    Planted();
                    return Task.FromResult(SkillResult.Failed("« Mature Pine Tree » n'est plus permis ou plus là juste avant M", canRetry: true));
                }
                if (n == 2)
                {
                    // Relance ratée (rien sur le serveur après la preuve de 5 s), plantée pendant l'attente de la relance suivante.
                    h.Clock.At(TimeSpan.FromSeconds(8), Planted);
                }
                return Task.FromResult(SkillResult.Ok(1));
            }
            Strike(h, tree.EntityId);
            h.Clock.At(TimeSpan.FromSeconds(20), () => Fell(h, tree.EntityId));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var misses = new MissMemory();
        var stop = await h.RunAsync(new HarvestWoodLoop(4, new HarvestOptions(Misses: misses)));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal([1UL, 1UL, 2UL], h.Skills.Hits.ToArray());
        Assert.Equal(DateTimeOffset.MaxValue, misses.Aside[1]);
        Assert.Empty(misses.InARow);
        Assert.False(h.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.Misses));
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
        Assert.Contains(h.Log.Lines, l => l.Message.Contains(duringTheAim ? "pendant la visée" : "avant le coup", StringComparison.Ordinal));
        Assert.DoesNotContain(h.Log.Lines, l => l.Message.Contains("relances sans reprise", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(19, 0)]
    [InlineData(21, 1)]
    public async Task AfterAStaminaRestTheRelaunchComesAfter20Seconds(int idleSeconds, int relaunches)
    {
        // 25/12 : la coupe s'arrête faute d'endurance, l'endurance remonte, la reprise de la fenêtre ne repart pas : relance 20 s après
        // l'endurance pleine (avant 45 s).
        var h = World(1, Tree(1, "Mature Pine Tree", 102, 100));
        var hits = 0;
        h.Skills.Hit = (tree, _) =>
        {
            hits++;
            Strike(h, tree.EntityId);
            if (hits == 1)
            {
                h.Clock.At(TimeSpan.FromSeconds(10), () => h.World.Update(s => s with { Action = null, Stamina = 0 }));
                h.Clock.At(TimeSpan.FromSeconds(30), () => h.World.Update(s => s with { Stamina = 60 }));
                h.Clock.At(TimeSpan.FromSeconds(50), () => h.World.Update(s => s with { Stamina = 100 }));
                h.Clock.At(TimeSpan.FromSeconds(50 + idleSeconds), () => Strike(h, tree.EntityId));
                h.Clock.At(TimeSpan.FromSeconds(55 + idleSeconds), () => SetHealth(h, tree.EntityId, 50));
                h.Clock.At(TimeSpan.FromSeconds(70 + idleSeconds), () => Fell(h, tree.EntityId));
            }
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal(relaunches, h.Runner.Status.Counters.GetValueOrDefault(HarvestWoodLoop.Relaunches));
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
    }

    [Fact]
    public async Task HitTheCountOfRelaunchesIsResetWhenTheCutProgresses()
    {
        // Trois arrêts sur le même arbre, chacun suivi d'une relance qui marche : jamais de liste noire.
        var h = World(1, Tree(1, "Mature Pine Tree", 102, 100));
        var hits = 0;
        h.Skills.Hit = (tree, _) =>
        {
            hits++;
            Strike(h, tree.EntityId);
            var n = hits;
            h.Clock.At(TimeSpan.FromSeconds(10), () => SetHealth(h, tree.EntityId, 100 - n * 10));
            h.Clock.At(TimeSpan.FromSeconds(20), () =>
            {
                if (n < 4)
                {
                    StopCut(h);
                }
                else
                {
                    Fell(h, tree.EntityId);
                }
            });
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal(4, hits);
        Assert.Equal(3, h.Runner.Status.Counters[HarvestWoodLoop.Relaunches]);
        Assert.False(h.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.Misses));
    }

    [Theory]
    [InlineData(44, 0)]
    [InlineData(46, 1)]
    public async Task RelaunchOnlyAfter45SecondsAtFullStamina(int idleSeconds, int relaunches)
    {
        var h = World(1, Tree(1, "Mature Pine Tree", 102, 100));
        var hits = 0;
        h.Skills.Hit = (tree, _) =>
        {
            hits++;
            Strike(h, tree.EntityId);
            if (hits == 1)
            {
                h.Clock.At(TimeSpan.FromSeconds(10), () => StopCut(h));
                h.Clock.At(TimeSpan.FromSeconds(10 + idleSeconds), () => Strike(h, tree.EntityId));
                h.Clock.At(TimeSpan.FromSeconds(15 + idleSeconds), () => SetHealth(h, tree.EntityId, 50));
                h.Clock.At(TimeSpan.FromSeconds(30 + idleSeconds), () => Fell(h, tree.EntityId));
            }
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal(relaunches, h.Runner.Status.Counters.GetValueOrDefault(HarvestWoodLoop.Relaunches));
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
    }

    [Fact]
    public async Task RelaunchRefusedDuringAnAutoResumeIsNotAFailure()
    {
        // La relance tombe pendant une reprise automatique : refusée (réessayable) ; la reprise relance la coupe elle-même.
        var h = World(1, Tree(1, "Mature Pine Tree", 102, 100));
        var hits = 0;
        h.Skills.Hit = (tree, _) =>
        {
            hits++;
            if (hits == 1)
            {
                Strike(h, tree.EntityId);
                h.Clock.At(TimeSpan.FromSeconds(5), () => StopCut(h));
                return Task.FromResult(SkillResult.Ok(tree.EntityId));
            }
            h.Clock.At(TimeSpan.FromSeconds(3), () => Strike(h, tree.EntityId));
            h.Clock.At(TimeSpan.FromSeconds(8), () => SetHealth(h, tree.EntityId, 40));
            h.Clock.At(TimeSpan.FromSeconds(20), () => Fell(h, tree.EntityId));
            return Task.FromResult(SkillResult.Failed("une reprise automatique est en cours", canRetry: true));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.Relaunches]);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
        Assert.False(h.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.Misses));
    }

    [Fact]
    public async Task JulienDoingSomethingElseIsNotRelaunched()
    {
        // Fabrication (action « Craft ») endurance pleine : pas de relance, seul le filet des 3 min joue.
        var h = World(5, Tree(1, "Mature Pine Tree", 102, 100));
        h.Skills.Hit = (tree, _) =>
        {
            Strike(h, tree.EntityId);
            h.Clock.At(TimeSpan.FromSeconds(5), () => h.World.Update(s => s with { Action = new ActionInfo("Craft", 0, 1000, null, null) }));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.False(h.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.Relaunches));
        Assert.Contains("coupe bloquée", stop.Reason + string.Join(" ", h.Log.Lines.Select(l => l.Message)));
    }

    [Fact]
    public async Task HitThatNeverReturnsIsCutByItsDeadline()
    {
        var h = World(5, Tree(1, "Mature Pine Tree", 102, 100));
        h.Skills.Hit = async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return SkillResult.Ok();
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        // Deux essais (premier coup, puis second après le replacement qui n'est pas disponible ici) : chacun coupé.
        Assert.Contains("geste trop long", string.Join(" ", h.Log.Lines.Select(l => l.Message)));
        Assert.True(h.Runner.Status.Counters[TaskContext.GestureTimeouts] >= 1);
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Contains("plus d'arbre", stop.Reason);
    }

    // Simulateur du 24/12 (pannes d'écran) : une marche qui attend 5 min que l'écran permette les gestes n'est pas « trop longue ».
    [Fact]
    public async Task ScreenRefusingGesturesDoesNotCountInTheDeadline()
    {
        var h = World(5, Tree(1, "Mature Pine Tree", 100, 112));
        h.World.Cart = h.World.Cart! with { Position = At(100, 110) };
        var refusedUntil = DateTimeOffset.MaxValue;
        h.Skills.Screen = () => h.Clock.Now < refusedUntil ? "le jeu n'est pas prêt" : null;
        h.Skills.Walk = (tree, _) =>
        {
            var done = new TaskCompletionSource<SkillResult>();
            refusedUntil = h.Clock.Now + TimeSpan.FromMinutes(5);
            h.Clock.At(TimeSpan.FromMinutes(6), () =>
            {
                var p = new ServerPosition(tree.Position.X + 6, tree.Position.Z);
                h.World.Update(s => s with { Position = p, Destination = p });
                done.SetResult(SkillResult.Ok());
            });
            return done.Task;
        };
        h.Skills.Hit = (tree, _) =>
        {
            Strike(h, tree.EntityId);
            h.Clock.At(TimeSpan.FromSeconds(20), () => Fell(h, tree.EntityId));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.DoesNotContain("geste trop long", string.Join(" ", h.Log.Lines.Select(l => l.Message)));
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
    }

    [Fact]
    public async Task PauseDuringAWalkDoesNotCountInItsDeadline()
    {
        // Relecture croisée du 19/12 : F7 pendant 5 min au milieu d'une marche de 1 min ; le délai de 4 min ne doit pas sauter.
        var h = World(5, Tree(1, "Mature Pine Tree", 100, 112));
        h.World.Cart = h.World.Cart! with { Position = At(100, 110) };
        h.Skills.Walk = (tree, _) =>
        {
            var done = new TaskCompletionSource<SkillResult>();
            h.Runner.Pause();
            h.Clock.At(TimeSpan.FromMinutes(5), () => h.Runner.Resume());
            h.Clock.At(TimeSpan.FromMinutes(6), () =>
            {
                var p = new ServerPosition(tree.Position.X + 6, tree.Position.Z);
                h.World.Update(s => s with { Position = p, Destination = p });
                done.SetResult(SkillResult.Ok());
            });
            return done.Task;
        };
        h.Skills.Hit = (tree, _) =>
        {
            Strike(h, tree.EntityId);
            h.Clock.At(TimeSpan.FromSeconds(20), () => Fell(h, tree.EntityId));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.DoesNotContain("geste trop long", string.Join(" ", h.Log.Lines.Select(l => l.Message)));
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
    }

    [Fact]
    public async Task FrozenGestureStopsTheTask()
    {
        var h = World(5, Tree(1, "Mature Pine Tree", 102, 100));
        h.Skills.Hit = async (_, token) =>
        {
            // Le geste côté fenêtre ne s'arrête jamais, même après l'annulation.
            h.Skills.Busy = "premier coup ou replacement";
            await Task.Delay(Timeout.Infinite, token);
            return SkillResult.Ok();
        };
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Contains("geste figé", stop.Reason);
        Assert.Single(h.Skills.Hits);
    }

    [Fact]
    public async Task WalkThatNeverReturnsIsCutByItsDeadline()
    {
        // Arbre à 12 cases : marche par la carte d'abord.
        var h = World(5, Tree(1, "Mature Pine Tree", 100, 112));
        h.World.Cart = h.World.Cart! with { Position = At(100, 110) };
        h.Skills.Walk = async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return SkillResult.Ok();
        };
        var start = h.Clock.Now;
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.Misses]);
        Assert.Contains("geste trop long", string.Join(" ", h.Log.Lines.Select(l => l.Message)));
        Assert.True(h.Clock.Now - start >= HarvestWoodLoop.WalkMax);
        Assert.Empty(h.Skills.Hits);
    }
}

// Règle pure de la coupe arrêtée.
public class CutStallWatchTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

    private static PlayerSnapshot Snap(double stamina, string? action = null) =>
        new() { Stamina = stamina, MaxStamina = 100, Action = action is null ? null : new ActionInfo(action, 0, 1000, null, null) };

    [Fact]
    public void FullStaminaNoActionFor45SecondsIsStalled()
    {
        var w = new CutStallWatch(T0);
        Assert.False(w.Stalled(T0, Snap(100), treeSeen: true));
        Assert.False(w.Stalled(T0 + TimeSpan.FromSeconds(44), Snap(100), treeSeen: true));
        Assert.True(w.Stalled(T0 + TimeSpan.FromSeconds(45), Snap(100), treeSeen: true));
    }

    [Fact]
    public void RestingIsNeverStalled()
    {
        var w = new CutStallWatch(T0);
        for (var i = 0; i <= 600; i += 5)
        {
            Assert.False(w.Stalled(T0 + TimeSpan.FromSeconds(i), Snap(Math.Min(97, i / 6.0)), treeSeen: true));
        }
    }

    [Fact]
    public void AnyActionUnseenTreeOrUnknownStaminaIsNeverStalled()
    {
        var w = new CutStallWatch(T0);
        var late = T0 + TimeSpan.FromMinutes(5);
        Assert.False(w.Stalled(T0, Snap(100, "Eat"), treeSeen: true));
        Assert.False(w.Stalled(late, Snap(100, "Eat"), treeSeen: true));
        Assert.False(w.Stalled(late, Snap(100, "Extract"), treeSeen: true));
        Assert.False(w.Stalled(late, Snap(100), treeSeen: false));
        Assert.False(w.Stalled(late, new PlayerSnapshot(), treeSeen: true));
    }

    [Fact]
    public void FortyFiveSecondsCountFromFullStaminaAndProgressResets()
    {
        var w = new CutStallWatch(T0);
        // 2 min de repos, puis endurance pleine : les 45 s partent de là.
        Assert.False(w.Stalled(T0 + TimeSpan.FromMinutes(2), Snap(100), treeSeen: true));
        Assert.False(w.Stalled(T0 + TimeSpan.FromSeconds(150), Snap(100), treeSeen: true));
        w.Progress(T0 + TimeSpan.FromSeconds(160));
        Assert.False(w.Stalled(T0 + TimeSpan.FromSeconds(170), Snap(100), treeSeen: true));
        Assert.False(w.Stalled(T0 + TimeSpan.FromSeconds(200), Snap(100), treeSeen: true));
        Assert.True(w.Stalled(T0 + TimeSpan.FromSeconds(215), Snap(100), treeSeen: true));
    }

    [Fact]
    public void AfterARestTwentySecondsAtFullStaminaAreEnough()
    {
        var w = new CutStallWatch(T0);
        Assert.Equal(CutStallWatch.StallGrace, w.Grace);
        // Endurance entamée par des coups (pas un repos) : 45 s restent.
        Assert.False(w.Stalled(T0 + TimeSpan.FromSeconds(5), Snap(50), treeSeen: true));
        Assert.Equal(CutStallWatch.StallGrace, w.Grace);
        Assert.False(w.Stalled(T0 + TimeSpan.FromSeconds(10), Snap(3), treeSeen: true));
        Assert.Equal(CutStallWatch.RestedGrace, w.Grace);
        Assert.False(w.Stalled(T0 + TimeSpan.FromSeconds(50), Snap(100), treeSeen: true));
        Assert.False(w.Stalled(T0 + TimeSpan.FromSeconds(69), Snap(100), treeSeen: true));
        Assert.True(w.Stalled(T0 + TimeSpan.FromSeconds(70), Snap(100), treeSeen: true));
        // Un coup lu : le repos est oublié, retour aux 45 s.
        w.Progress(T0 + TimeSpan.FromSeconds(70));
        Assert.Equal(CutStallWatch.StallGrace, w.Grace);
    }

    [Fact]
    public void AfterAFailedRelaunchFiveSecondsAreEnough()
    {
        var w = new CutStallWatch(T0, quick: true);
        Assert.False(w.Stalled(T0, Snap(100), treeSeen: true));
        Assert.False(w.Stalled(T0 + TimeSpan.FromSeconds(4), Snap(100), treeSeen: true));
        Assert.True(w.Stalled(T0 + TimeSpan.FromSeconds(5), Snap(100), treeSeen: true));
        // Jamais pendant une action ni un repos.
        var w2 = new CutStallWatch(T0, quick: true);
        Assert.False(w2.Stalled(T0 + TimeSpan.FromSeconds(30), Snap(100, "Extract"), treeSeen: true));
        Assert.False(w2.Stalled(T0 + TimeSpan.FromSeconds(60), Snap(40), treeSeen: true));
    }
}

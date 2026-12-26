using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// 27/12 (Julien) : arbres choisis un par un sur la carte, coupés dans l'ordre.
public partial class WoodCycleLoopTests
{
    private static WoodCycleLoop PickLoop(List<ulong> done, params NearbyResource[] picks) =>
        new(2, zoneSettings: new ZoneSettings()) { Picks = picks.Select(TreePick.Of).ToList(), OnPickDone = p => done.Add(p.EntityId) };

    // Trajets qui mènent vraiment au but, chariot derrière ; dépôt qui vide le chariot.
    private static CycleSkills PickSkills(EngineHarness h)
    {
        var skills = new CycleSkills(h);
        skills.Travel = target =>
        {
            MoveTo(h, target.Position ?? DepotSpot);
            h.World.Cart = h.World.Cart! with { Position = target.Position ?? DepotSpot };
            return Task.FromResult(SkillResult.Ok());
        };
        skills.Deposit = () =>
        {
            h.World.Cart = CartAt(h.World.Cart!.Position, full: false);
            return Task.FromResult(SkillResult.Ok());
        };
        return skills;
    }

    [Fact]
    public async Task PickedTreesAreCutInTheirOrderWithDepositsWhenFull()
    {
        // Le plus proche est choisi en dernier, et un voisin pas choisi est collé au premier : seul l'ordre de Julien compte.
        var (near, first, second, neighbour) = (Tree(1, 102, 100), Tree(2, 130, 100), Tree(3, 100, 130), Tree(4, 131, 101));
        var h = World(full: false, near, first, second, neighbour);
        var skills = PickSkills(h);
        var done = new List<ulong>();
        var (stop, runner) = await RunAsync(h, skills, PickLoop(done, first, second, near), new MemoryStore());
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.Equal([2UL, 3UL, 1UL], h.Skills.Hits.ToArray());
        Assert.Equal([2UL, 3UL, 1UL], done);
        // Chariot d'une case : plein après chaque arbre, donc un dépôt après chacun, le dernier compris.
        Assert.Equal(3, Counter(runner, WoodCycleLoop.Deposits));
        Assert.Contains("3 sur 3", stop.Reason);
    }

    [Fact]
    public async Task AnUnreachablePickIsLeftAndTheNextOneIsCut()
    {
        var (far, ok) = (Tree(1, 130, 100), Tree(2, 100, 130));
        var h = World(full: false, far, ok);
        var skills = PickSkills(h);
        var go = skills.Travel;
        skills.Travel = t => t.Position is { } p && p.ScreenDistanceTo(far.Position) < 4
            ? Task.FromResult(SkillResult.Failed($"{LongTrip.NoPath} arbre : falaise", canRetry: true)) : go(t);
        var done = new List<ulong>();
        var start = h.Clock.Now;
        var (stop, _) = await RunAsync(h, skills, PickLoop(done, far, ok), new MemoryStore());
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.Equal([2UL], done);
        Assert.Contains("1 sur 2", stop.Reason);
        Assert.Contains("falaise", stop.Reason);
        Assert.True(h.Clock.Now - start < TimeSpan.FromMinutes(5), "pas de longue pause");
    }

    [Fact]
    public async Task APickMissedThreeTimesIsLeftWithoutALongPause()
    {
        var (bad, ok) = (Tree(1, 103, 100), Tree(2, 100, 130));
        var h = World(full: false, bad, ok);
        var hit = h.Skills.Hit;
        h.Skills.Hit = (t, token) => t.EntityId == 1 ? Task.FromResult(SkillResult.Failed("contour pas vu", canRetry: true)) : hit(t, token);
        var done = new List<ulong>();
        var start = h.Clock.Now;
        var (stop, _) = await RunAsync(h, PickSkills(h), PickLoop(done, bad, ok), new MemoryStore());
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.Equal([2UL], done);
        Assert.Equal(WoodCycleLoop.PickTries, h.Skills.Hits.Count(x => x == 1));
        Assert.Contains("contour pas vu", stop.Reason);
        Assert.True(h.Clock.Now - start < TimeSpan.FromMinutes(5), "pas de longue pause");
    }

    // Relecture : l'arbre raté était écarté aussi dans le point de reprise ; les essais suivants ne le voyaient plus.
    [Fact]
    public async Task APickMissedOnceIsCutAtTheSecondTry()
    {
        var pick = Tree(1, 103, 100);
        var h = World(full: false, pick);
        var hit = h.Skills.Hit;
        var tries = 0;
        h.Skills.Hit = (t, token) => ++tries == 1 ? Task.FromResult(SkillResult.Failed("contour pas vu", canRetry: true)) : hit(t, token);
        var done = new List<ulong>();
        var (stop, _) = await RunAsync(h, PickSkills(h), PickLoop(done, pick), new MemoryStore());
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.Equal([1UL], done);
        Assert.Equal(2, tries);
    }

    // Chariot arrêté juste trop loin (arbre sur un rebord) : une approche précise, puis la coupe.
    [Fact]
    public async Task ACartStoppedJustTooFarIsBroughtCloser()
    {
        var pick = Tree(1, 130, 100);
        var h = World(full: false, pick);
        var skills = PickSkills(h);
        var go = skills.Travel;
        skills.Travel = t => t.Position is { } p && t.Arrival is null ? go(t with { Position = At(p.ScreenEast - 6, p.ScreenNorth) }) : go(t);
        var done = new List<ulong>();
        var (stop, _) = await RunAsync(h, skills, PickLoop(done, pick), new MemoryStore());
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.Equal([1UL], done);
        Assert.Equal(1, skills.Targets.Count(t => t.Arrival is not null));
    }

    // Une lecture incomplète du serveur, une seule fois : l'arbre reste dans la liste et il est coupé.
    [Fact]
    public async Task APickMissingFromOneReadingIsNotForgotten()
    {
        var pick = Tree(1, 103, 100);
        var h = World(full: false, Tree(2, 100, 108));
        h.Clock.At(TimeSpan.FromMilliseconds(500), () => h.World.Update(s => s with { Resources = [pick, .. s.Resources] }));
        var (stop, _) = await RunAsync(h, PickSkills(h), PickLoop([], pick), new MemoryStore());
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.Equal([1UL], h.Skills.Hits.ToArray());
    }

    [Fact]
    public async Task APickNextToAPlantedTreeIsNeverHit()
    {
        var pick = Tree(1, 103, 100);
        var h = World(full: false, pick, new NearbyResource(9, 999, "Young Pine Tree", 1, "Tree", At(104, 100), 0) { Health = 50, MaxHealth = 50 });
        var (stop, _) = await RunAsync(h, PickSkills(h), PickLoop([], pick), new MemoryStore());
        Assert.Equal(StopKind.Echec, stop.Kind);
        Assert.Empty(h.Skills.Hits);
        Assert.Contains("planté", stop.Reason);
    }

    [Fact]
    public async Task APickAlreadyGoneIsPassed()
    {
        var (gone, ok) = (Tree(1, 104, 100), Tree(2, 100, 104));
        var h = World(full: false, ok);
        var done = new List<ulong>();
        var (stop, _) = await RunAsync(h, PickSkills(h), PickLoop(done, gone, ok), new MemoryStore());
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.Equal([1UL, 2UL], done);
        Assert.Equal([2UL], h.Skills.Hits.ToArray());
    }

    // Relance après le dernier arbre : liste vide, il reste seulement à déposer.
    [Fact]
    public async Task AnEmptyListOnlyDepositsWhatIsLoaded()
    {
        var h = World(full: true, Tree(1, 103, 100));
        var skills = PickSkills(h);
        var (stop, _) = await RunAsync(h, skills, PickLoop([]), new MemoryStore());
        Assert.True(stop.Kind == StopKind.Fin, stop.Reason);
        Assert.Equal(1, skills.Count("dépôt"));
        Assert.Empty(h.Skills.Hits);
    }
}

public class PickedTreesTests
{
    private static TreePick P(ulong id) => new(id, id * 10, 5, "Mature Spruce Tree", 4);

    [Fact]
    public void ClicksAddInOrderThenEmptyTheCell()
    {
        var picks = new PickedTrees();
        Assert.Equal(7UL, picks.Click([P(7)])!.EntityId);
        // Deux arbres sur la même case : un clic chacun, puis un clic retire les deux.
        Assert.Equal(1UL, picks.Click([P(1), P(2)])!.EntityId);
        Assert.Equal(2UL, picks.Click([P(1), P(2)])!.EntityId);
        Assert.Equal([7UL, 1UL, 2UL], picks.List.Select(p => p.EntityId).ToArray());
        var copy = new PickedTrees();
        Assert.True(copy.Load(picks.Save()));
        Assert.Equal(picks.List, copy.List);
        Assert.Null(picks.Click([P(1), P(2)]));
        Assert.Equal([7UL], picks.List.Select(p => p.EntityId).ToArray());
        Assert.False(copy.Load("{pas du json"));
        Assert.Equal(0, copy.Count);
    }

    [Theory]
    [InlineData(TreeVerdict.Kept, true)]
    [InlineData(TreeVerdict.Steep, true)]
    [InlineData(TreeVerdict.CheckOnSite, true)]
    [InlineData(TreeVerdict.NotWild, false)]
    [InlineData(TreeVerdict.NearPlanted, false)]
    [InlineData(TreeVerdict.Dangerous, false)]
    [InlineData(null, false)]
    public void PlantedAndDangerousTreesCannotBePicked(TreeVerdict? verdict, bool ok) => Assert.Equal(ok, PickRule.WhyNot(verdict) is null);
}

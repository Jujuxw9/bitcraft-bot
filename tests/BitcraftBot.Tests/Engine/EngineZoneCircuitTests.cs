using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// v0.5.11 (#11 circuit de zones automatique, #20 coins dangereux) : choix de la zone suivante, sans écran ni réseau.
public class EngineZoneCircuitTests
{
    private static readonly DateTime T0 = new(2026, 12, 21, 20, 0, 0, DateTimeKind.Utc);

    private static ServerPosition At(double east, double north) => new(east * 3, north * 3);

    private static NearbyResource Tree(ulong id, double east, double north, string name = "Mature Spruce Tree", int tier = 2, int? health = 100) =>
        new(id, 1, name, tier, "Tree", At(east, north), 0) { Health = health, MaxHealth = 100 };

    // Un groupe de n arbres mûrs autour de (east, north).
    private static List<NearbyResource> Grove(ulong firstId, double east, double north, int n, string name = "Mature Spruce Tree") =>
        [.. Enumerable.Range(0, n).Select(i => Tree(firstId + (ulong)i, east + i % 3, north + i / 3, name))];

    [Fact]
    public void GoesToNearestWorthyGroveOnceHereIsEmpty()
    {
        var c = new ZoneCircuit();
        var here = At(100, 100);
        c.NoteEmpty(here, T0);
        var near = Grove(10, 140, 100, 5);
        var far = Grove(20, 220, 100, 5);
        var d = c.Next([.. near, .. far], 2, here, T0);
        Assert.Equal(ZoneDecisionKind.Move, d.Kind);
        Assert.True(d.ShouldTravel);
        Assert.Contains(d.Target!.Value, near.Select(t => t.Position));
        Assert.Equal(5, d.Trees);
    }

    [Fact]
    public void BigGroveBeatsLoneTreeEvenIfFarther()
    {
        var c = new ZoneCircuit();
        var here = At(100, 100);
        c.NoteEmpty(here, T0);
        var lone = Grove(1, 125, 100, 1);
        var big = Grove(10, 160, 100, 9);
        var d = c.Next([.. lone, .. big], 2, here, T0);
        Assert.Contains(d.Target!.Value, big.Select(t => t.Position));
    }

    [Fact]
    public void NeverCountsPlayerPlantedOrMakerOrWrongTierOrDeadTrees()
    {
        var c = new ZoneCircuit();
        var here = At(100, 100);
        c.NoteEmpty(here, T0);
        List<NearbyResource> bad =
        [
            .. Grove(1, 140, 100, 6, "Planted Spruce Tree"),
            .. Grove(10, 140, 100, 6, "Fully Grown Spruce Tree"),
            .. Grove(20, 140, 100, 6, "Maker's Tree"),
            .. Grove(30, 140, 100, 6, "Dead Spruce Tree"),
            Tree(40, 141, 101, tier: 3), Tree(41, 142, 101, tier: 3),
            Tree(50, 141, 102, health: 0), Tree(51, 142, 102, health: 0),
        ];
        var d = c.Next(bad, 2, here, T0);
        Assert.False(d.ShouldTravel);
        Assert.Null(d.Target);
        Assert.False(d.ShouldTravel);
    }

    [Fact]
    public void EmptiedZoneComesBackAfterRegrowth()
    {
        var c = new ZoneCircuit();
        var a = At(100, 100);
        var trees = Grove(1, 101, 101, 4);
        c.NoteEmpty(a, T0);
        // Seule zone connue, vidée : attendre jusqu'à sa repousse (2 h par défaut).
        var wait = c.Next(trees, 2, At(200, 200), T0.AddMinutes(30));
        Assert.Equal(ZoneDecisionKind.Wait, wait.Kind);
        Assert.Equal(T0 + c.Settings.RegrowDefault, wait.WaitUntil);
        // Après la repousse : retour.
        var back = c.Next(trees, 2, At(200, 200), T0.AddHours(2).AddMinutes(1));
        Assert.Equal(ZoneDecisionKind.Revisit, back.Kind);
    }

    [Fact]
    public void KnownRegrowTimeShortensTheWait()
    {
        var c = new ZoneCircuit();
        var a = At(100, 100);
        var stump = Tree(7, 101, 101);
        c.NoteEmpty(a, T0, [(stump, T0.AddMinutes(10))], tier: 2);
        Assert.Equal(T0.AddMinutes(10), c.Emptied[c.KeyOf(a)]);
        // Une repousse d'un autre palier ne compte pas.
        var c2 = new ZoneCircuit();
        c2.NoteEmpty(a, T0, [(Tree(8, 101, 101, tier: 4), T0.AddMinutes(10))], tier: 2);
        Assert.Equal(T0 + c2.Settings.RegrowDefault, c2.Emptied[c2.KeyOf(a)]);
    }

    [Fact]
    public void FreshZoneBeforeWaitingForRegrowth()
    {
        var c = new ZoneCircuit();
        c.NoteEmpty(At(100, 100), T0);
        var fresh = Grove(10, 180, 100, 3);
        var d = c.Next([.. Grove(1, 101, 101, 6), .. fresh], 2, At(100, 100), T0.AddMinutes(5));
        Assert.Equal(ZoneDecisionKind.Move, d.Kind);
        Assert.Contains(d.Target!.Value, fresh.Select(t => t.Position));
    }

    [Fact]
    public void TooFarIsIgnored()
    {
        var c = new ZoneCircuit(new ZoneSettings { MaxTravelCases = 50 });
        c.NoteEmpty(At(100, 100), T0);
        var d = c.Next(Grove(1, 200, 100, 9), 2, At(100, 100), T0);
        Assert.False(d.ShouldTravel);
    }

    [Fact]
    public void BlacklistedTreesDoNotCount()
    {
        var c = new ZoneCircuit();
        c.NoteEmpty(At(100, 100), T0);
        var g = Grove(1, 140, 100, 2);
        var d = c.Next(g, 2, At(100, 100), T0, new HashSet<ulong> { 1 });
        // Un seul mûr reste : note 2 (1 arbre + 1 mûr) = juste assez.
        Assert.Equal(1, d.Trees);
        var d2 = c.Next(g, 2, At(100, 100), T0, new HashSet<ulong> { 1, 2 });
        Assert.False(d2.ShouldTravel);
    }

    [Fact]
    public void LoneYoungTreeIsNotWorthATrip()
    {
        var c = new ZoneCircuit();
        c.NoteEmpty(At(100, 100), T0);
        var d = c.Next([Tree(1, 140, 100, "Young Spruce Tree")], 2, At(100, 100), T0);
        Assert.False(d.ShouldTravel);
    }

    [Fact]
    public void DangerSpotIsAvoidedUntilItExpires()
    {
        var c = new ZoneCircuit();
        c.NoteEmpty(At(100, 100), T0);
        var risky = Grove(1, 140, 100, 9);
        var safe = Grove(20, 100, 170, 3);
        c.NoteDanger(At(141, 101), T0);
        Assert.True(c.IsDangerous(At(145, 100), T0));
        Assert.Empty(c.Safe(risky, T0));
        var d = c.Next([.. risky, .. safe], 2, At(100, 100), T0.AddHours(1));
        Assert.Contains(d.Target!.Value, safe.Select(t => t.Position));
        // 3 h plus tard (attaque), le coin redevient permis.
        var later = c.Next([.. risky, .. safe], 2, At(100, 100), T0.AddHours(3).AddMinutes(1));
        Assert.Contains(later.Target!.Value, risky.Select(t => t.Position));
        Assert.Empty(c.Dangers);
    }

    [Fact]
    public void DeathKeepsTheSpotLonger()
    {
        var c = new ZoneCircuit();
        c.NoteDanger(At(0, 0), T0, death: true);
        Assert.True(c.IsDangerous(At(0, 0), T0.AddHours(5)));
        Assert.False(c.IsDangerous(At(0, 0), T0.AddHours(6).AddMinutes(1)));
    }

    [Fact]
    public void PathThroughDangerIsRefused()
    {
        var c = new ZoneCircuit();
        c.NoteEmpty(At(100, 100), T0);
        // Danger au milieu du trajet en ligne droite.
        c.NoteDanger(At(130, 100), T0);
        var behind = Grove(1, 160, 100, 9);
        var d = c.Next(behind, 2, At(100, 100), T0);
        Assert.False(d.ShouldTravel);
        Assert.True(c.PathCrossesDanger(At(100, 100), At(160, 100), T0));
        Assert.False(c.PathCrossesDanger(At(100, 100), At(100, 160), T0));
    }

    [Fact]
    public void DuplicatesBetweenLiveAndMemoryCountOnce()
    {
        var c = new ZoneCircuit();
        c.NoteEmpty(At(100, 100), T0);
        var g = Grove(1, 140, 100, 3);
        var d = c.Next([.. g, .. g], 2, At(100, 100), T0);
        Assert.Equal(3, d.Trees);
    }

    [Fact]
    public void StaysHereWhenCurrentZoneStillHasTrees()
    {
        var c = new ZoneCircuit();
        var d = c.Next(Grove(1, 101, 101, 4), 2, At(100, 100), T0);
        Assert.Equal(ZoneDecisionKind.StayHere, d.Kind);
    }

    [Fact]
    public void SaveAndLoadKeepZonesAndDangers()
    {
        var c = new ZoneCircuit();
        c.NoteEmpty(At(100, 100), T0);
        c.NoteDanger(At(50, 50), T0, death: true);
        var text = c.Save();
        var c2 = new ZoneCircuit();
        Assert.True(c2.Load(text));
        Assert.Equal(c.Emptied[c.KeyOf(At(100, 100))], c2.Emptied[c2.KeyOf(At(100, 100))]);
        Assert.True(c2.IsDangerous(At(50, 50), T0.AddHours(1)));
        Assert.False(new ZoneCircuit().Load("pas du json"));
        Assert.False(new ZoneCircuit().Load("{\"Version\":9}"));
        Assert.False(new ZoneCircuit().Load(null));
    }

    [Fact]
    public void SameInputsSameChoice()
    {
        var trees = Grove(1, 140, 100, 4).Concat(Grove(10, 100, 140, 4)).ToList();
        var a = new ZoneCircuit();
        a.NoteEmpty(At(100, 100), T0);
        var b = new ZoneCircuit();
        b.NoteEmpty(At(100, 100), T0);
        var reversed = Enumerable.Reverse(trees).ToList();
        Assert.Equal(a.Next(trees, 2, At(100, 100), T0).Zone, b.Next(reversed, 2, At(100, 100), T0).Zone);
    }

    [Fact]
    public void NothingKnownMeansNothingAndNoTrip()
    {
        var d = new ZoneCircuit().Next([], 2, At(100, 100), T0);
        Assert.Equal(ZoneDecisionKind.Nothing, d.Kind);
        Assert.False(d.ShouldTravel);
        Assert.Equal("aucune zone", d.TravelName);
    }

    [Fact]
    public void AfterDepositResumesLastCutZoneFirst()
    {
        var c = new ZoneCircuit();
        var depot = At(0, 0);
        var lastZone = Grove(1, 60, 60, 2);
        var richer = Grove(10, 30, 0, 9);
        var d = c.Next([.. lastZone, .. richer], 2, depot, T0, lastCut: At(61, 60));
        Assert.Contains(d.Target!.Value, lastZone.Select(t => t.Position));
        Assert.True(d.ShouldTravel);
        // Sans point de reprise : la plus riche et proche.
        var d2 = c.Next([.. lastZone, .. richer], 2, depot, T0);
        Assert.Contains(d2.Target!.Value, richer.Select(t => t.Position));
    }

    // Relecture 21/12, point 1 : attaqué ici, le bot doit pouvoir partir vers une zone sûre.
    [Fact]
    public void CanLeaveTheSpotWhereItWasJustAttacked()
    {
        var c = new ZoneCircuit();
        var here = At(100, 100);
        c.NoteEmpty(here, T0);
        c.NoteDanger(here, T0);
        var safe = Grove(1, 160, 100, 5);
        var d = c.Next(safe, 2, here, T0);
        Assert.Equal(ZoneDecisionKind.Move, d.Kind);
        // Mais jamais vers un point dans le coin.
        Assert.True(c.PathCrossesDanger(here, At(105, 100), T0));
    }

    // Point 2 : une zone vidée loin du bot revient grâce aux repousses présumées.
    [Fact]
    public void RegrownStumpsFarAwayBringTheZoneBack()
    {
        var c = new ZoneCircuit();
        var stumps = Grove(1, 101, 101, 4);
        c.NoteEmpty(At(101, 101), T0, [.. stumps.Select(t => (t, T0.AddMinutes(30)))], tier: 2);
        var before = c.Next([], 2, At(200, 200), T0.AddMinutes(10), regrowing: [.. stumps.Select(t => (t, T0.AddMinutes(30)))]);
        Assert.Equal(ZoneDecisionKind.Wait, before.Kind);
        var after = c.Next([], 2, At(200, 200), T0.AddMinutes(31), regrowing: [.. stumps.Select(t => (t, T0.AddMinutes(30)))]);
        Assert.Equal(ZoneDecisionKind.Revisit, after.Kind);
    }

    // Point 4 : pas de reprise de la dernière zone si le bot y a été tué.
    [Fact]
    public void LastCutInDangerIsNotResumed()
    {
        var c = new ZoneCircuit();
        var lastZone = Grove(1, 60, 60, 4);
        var other = Grove(10, 30, 0, 4);
        c.NoteDanger(At(48, 60), T0, death: true);
        var d = c.Next([.. lastZone, .. other], 2, At(0, 0), T0, lastCut: At(48, 60));
        Assert.Contains(d.Target!.Value, other.Select(t => t.Position));
    }

    // Point 5 : pas d'attente pour une zone hors de portée.
    [Fact]
    public void NoWaitForUnreachableZone()
    {
        var c = new ZoneCircuit(new ZoneSettings { MaxTravelCases = 50 });
        c.NoteEmpty(At(500, 500), T0);
        Assert.Equal(ZoneDecisionKind.Nothing, c.Next([], 2, At(0, 0), T0).Kind);
        Assert.Equal(ZoneDecisionKind.Wait, c.Next([], 2, At(480, 480), T0).Kind);
    }

    [Fact]
    public void RepeatedAttacksMergeAndCellSizeIsChecked()
    {
        var c = new ZoneCircuit();
        c.NoteDanger(At(0, 0), T0);
        c.NoteDanger(At(2, 0), T0.AddHours(1));
        Assert.Single(c.Dangers);
        Assert.Equal(T0.AddHours(4), c.Dangers[0].Until);
        Assert.False(new ZoneCircuit(new ZoneSettings { CellCases = 20 }).Load(c.Save()));
    }
}

using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// 24/12 (Julien) : cases de coupe choisies dans l'onglet Nuit : passage du chariot, sélection proposée, coupe limitée, décompte.
[Collection(DangerMemory.Name)]
public class CutAreaTests
{
    private static readonly DateTime Now = new(2026, 12, 24, 22, 0, 0, DateTimeKind.Utc);

    private static ServerPosition At(double e, double n) => new(e * 3, n * 3);

    private static NearbyResource Tree(ulong id, double e, double n, string name = "Mature Spruce Tree", int tier = 2) =>
        new(id, 27, name, tier, "Tree", At(e, n), 0) { Health = 100, MaxHealth = 100 };

    // Plat (10) partout ; falaise (sol 30) à l'est de E 300 ; relief inconnu au nord de N 200.
    private static (short, short)? Ground(int e, int n) => n > 200 ? null : e >= 300 ? ((short)30, (short)0) : ((short)10, (short)0);

    private static ZoneCircuit Zones(IEnumerable<(int E, int N)>? cells = null) =>
        new(new ZoneSettings { Home = At(100, 100), Cells = (cells ?? []).ToHashSet() }) { Terrain = Ground };

    private static (int E, int N) Cell(double e, double n) => CutArea.CellOf(At(e, n));

    [Theory]
    [InlineData(10, 0, 15, 0, true)]    // marche de 5 : permise (refus au-delà de 5)
    [InlineData(10, 0, 16, 0, false)]   // marche de 6
    [InlineData(10, 14, 10, 13, true)]  // eau de 4 et 3
    [InlineData(10, 15, 10, 10, false)] // eau de 5 : trop profonde pour le chariot
    [InlineData(10, 12, 15, 17, false)] // deux cases dans l'eau, écart de 5 (limite 4)
    public void CartPassFollowsTheGameLimitsOfTheCart(short e1, short w1, short e2, short w2, bool pass) =>
        Assert.Equal(pass, CartPass.Between((e1, w1), (e2, w2)));

    [Fact]
    public void UnknownGroundIsNeverPassable() => Assert.Null(CartPass.Between(((short)10, (short)0), null));

    [Fact]
    public void ChosenCellsSurviveASaveAndLoad()
    {
        var area = new CutArea();
        area.Add((5, 7));
        area.Add((6, 7));
        area.Remove((6, 7));
        area.Add((-3, 12));

        var copy = new CutArea();
        Assert.True(copy.Load(area.Save()));
        Assert.Equal(area.Cells.OrderBy(c => c).ToList(), copy.Cells.OrderBy(c => c).ToList());
        Assert.False(copy.Load("pas du json"));
        Assert.False(copy.Load("{\"Version\":2,\"Cells\":[]}"));
        Assert.True(copy.Load("{\"Version\":1,\"Cells\":[[1],null,[4,5]]}"));
        Assert.Equal(new[] { (4, 5) }, copy.Cells.ToList());
    }

    [Fact]
    public void WithChosenCellsTheBotOnlyGoesThere()
    {
        var known = new[] { Tree(1, 105, 100), Tree(2, 205, 100) };

        var free = Zones().Next(known, 2, At(100, 100), Now);
        var framed = Zones([Cell(205, 100)]).Next(known, 2, At(100, 100), Now);

        Assert.Equal(At(105, 100), free.Target);
        Assert.Equal(At(205, 100), framed.Target);
        Assert.True(Zones([Cell(205, 100)]).InCutArea(At(205, 100)));
        Assert.False(Zones([Cell(205, 100)]).InCutArea(At(105, 100)));
        Assert.True(Zones().InCutArea(At(105, 100)));
    }

    [Fact]
    public void EmptyChosenCellsMeanNothingElseIsCut()
    {
        var d = Zones([(250, 150)]).Next([Tree(1, 101, 100)], 2, At(100, 100), Now);

        Assert.Equal(ZoneDecisionKind.Nothing, d.Kind);
        Assert.Contains("case(s) choisie(s)", d.Reason);
    }

    [Fact]
    public void ScoutingGoesToAChosenCell()
    {
        var p = Zones([Cell(120, 150)]).ScoutPoint(At(100, 100), Now);

        Assert.NotNull(p);
        Assert.Equal(Cell(120, 150), CutArea.CellOf(p!.Value));
    }

    [Fact]
    public void CartReachStopsAtCliffsUnknownGroundAndTheRadius()
    {
        var reach = CutArea.CartReachable(At(100, 100), At(100, 100), 150, Ground);

        Assert.Contains(PathCheck.CellOf(200, 150), reach);
        Assert.DoesNotContain(PathCheck.CellOf(310, 100), reach);   // falaise
        Assert.DoesNotContain(PathCheck.CellOf(100, 210), reach);   // relief inconnu
        Assert.DoesNotContain(PathCheck.CellOf(100, -60), reach);   // hors du rayon
    }

    [Fact]
    public void ProposalKeepsCuttableReachableTreesAwayFromEnemies()
    {
        var resources = new[]
        {
            Tree(1, 150, 100),                                 // gardé
            Tree(2, 160, 120, name: "Planted Spruce Tree"),   // planté
            Tree(3, 161, 121),                                 // près du planté
            Tree(4, 320, 100),                                 // derrière la falaise
            Tree(5, 120, 60),                                  // ennemi tout près
            Tree(6, 140, 140, tier: 3),                        // autre palier
            Tree(7, 130, 150),                                 // gardé
        };
        var zones = Zones();
        var reach = CutArea.CartReachable(At(100, 100), At(100, 100), 150, Ground);

        var cells = CutArea.Propose(resources, 2, zones, reach, [At(125, 62)], Now);

        Assert.Equal(new[] { Cell(150, 100), Cell(130, 150) }.ToHashSet(), cells);
    }

    [Fact]
    public void ProposalKeepsTheTreesAnEnemyCannotWalkTo()
    {
        var resources = new List<NearbyResource> { Tree(1, 150, 100) };
        var zones = Zones();
        var reach = CutArea.CartReachable(At(100, 100), At(100, 100), 150, Ground);
        HashSet<(int E, int N)> With(int around) => CutArea.Propose(resources, 2, zones, reach, [new EnemyInfo(9, "Jakyl", At(160, 100)) { MaxStep = 6 }], new EnemyReach(),
            (e, n) => { var h = (short)(e >= 156 ? around : 0); return (h, h); }, new DateTimeOffset(Now, TimeSpan.Zero));

        Assert.Empty(With(0));
        Assert.Equal(new[] { Cell(150, 100) }.ToHashSet(), With(20));
    }

    [Fact]
    public void CountSaysWhatCanBeCutAndWhyTheRestIsLeft()
    {
        var area = new CutArea();
        var resources = new[]
        {
            Tree(1, 150, 100), Tree(2, 160, 120, name: "Planted Spruce Tree"), Tree(3, 161, 121), Tree(4, 300, 100), Tree(5, 150, 101, tier: 3),
        };
        foreach (var r in resources)
        {
            area.Add(CutArea.CellOf(r.Position));
        }

        var c = CutAreaCount.Of(area, resources, 2, Zones(), Now);

        Assert.Equal(4, c.Total);
        Assert.Equal(1, c.Kept);
        Assert.Equal(1, c.NotWild);
        Assert.Equal(1, c.NearPlanted);
        Assert.Equal(1, c.Steep);
        Assert.Contains("1 arbre(s) T2 coupable(s), 3 écarté(s)", c.Text);
        Assert.Contains("Aucune case", CutAreaCount.Of(new CutArea(), resources, 2, Zones(), Now).Text);
    }

    [Fact]
    public void TreeNearTheBaseNotYetCheckedOnSiteIsShownApart()
    {
        var near = Tree(1, 6810, 9376);
        var seen = near with { Planting = PlantingCheck.Clear };
        var guard = new PlantedGuard();

        Assert.Equal(TreeVerdict.CheckOnSite, CutArea.Judge(near, [near], 2, Zones(), guard, Now));
        Assert.NotEqual(TreeVerdict.CheckOnSite, CutArea.Judge(seen, [seen], 2, Zones(), guard, Now));
        Assert.Equal(TreeVerdict.NotWild, CutArea.Judge(near with { Name = "Planted Spruce Tree" }, [near], 2, Zones(), guard, Now));
    }
}

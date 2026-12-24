using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// 24/12 (Julien) : coins à bois choisis avant la nuit : liste gardée, coupe limitée aux coins cochés, décompte avant de lancer.
[Collection(DangerMemory.Name)]
public class WoodSpotTests
{
    private static readonly DateTime Now = new(2026, 12, 24, 22, 0, 0, DateTimeKind.Utc);

    private static ServerPosition At(double e, double n) => new(e * 3, n * 3);

    private static NearbyResource Tree(ulong id, double e, double n, string name = "Mature Spruce Tree", int tier = 2) =>
        new(id, 27, name, tier, "Tree", At(e, n), 0) { Health = 100, MaxHealth = 100 };

    private static NearbyResource Bush(ulong id, double e, double n) =>
        new(id, 2, "Bush", 1, "Fiber Plant", At(e, n), 0) { Health = 10, MaxHealth = 10 };

    // Plat (10) partout, pente forte à l'est de E 300.
    private static (short, short)? Ground(int e, int n) => e >= 300 ? ((short)(10 + (e - 300) * 3), (short)0) : ((short)10, (short)0);

    private static ZoneCircuit Zones(params WoodSpot[] spots) =>
        new(new ZoneSettings { Home = At(100, 100), Spots = spots }) { Terrain = Ground };

    [Fact]
    public void NewSpotGetsANameFromTheStashDirectionAndNamesStayUnique()
    {
        var list = new WoodSpotList();
        var a = list.Add(At(100, 140), home: At(100, 100));
        var b = list.Add(At(100, 140), home: At(100, 100));
        var c = list.Add(At(130, 70), home: At(100, 100), name: "  sud-est, le long du chemin ");

        Assert.Equal("Nord, 40 cases du stash", a.Name);
        Assert.Equal("Nord, 40 cases du stash (2)", b.Name);
        Assert.Equal("sud-est, le long du chemin", c.Name);
        Assert.Equal(WoodSpot.DefaultRadius, a.RadiusCases);
        Assert.Equal("Zone 4", list.Add(At(1, 1)).Name);
    }

    [Fact]
    public void SpotsAreToggledResizedAndSurviveASaveAndLoad()
    {
        var list = new WoodSpotList();
        list.Add(At(10, 10), name: "nord");
        list.Add(At(50, 50), name: "sud");
        list.Toggle(1);
        list.Resize(0, 500);
        list.Rename(0, "nord, foresterie");

        var copy = new WoodSpotList();
        Assert.True(copy.Load(list.Save()));

        Assert.Equal(2, copy.All.Count);
        Assert.Equal("nord, foresterie", copy.All[0].Name);
        Assert.Equal(WoodSpot.MaxRadius, copy.All[0].RadiusCases);
        Assert.False(copy.All[1].Chosen);
        Assert.Single(copy.Chosen);
        Assert.Equal(At(50, 50), copy.All[1].Center);
        Assert.False(copy.Load("pas du json"));
        Assert.False(copy.Load("{\"Version\":2,\"Spots\":[]}"));
        Assert.True(copy.Load("{\"Version\":1,\"Spots\":[null]}"));
        Assert.Empty(copy.All);
        Assert.True(copy.Load(list.Save()));
        Assert.Equal(2, copy.All.Count);
    }

    [Fact]
    public void WithChosenSpotsTheBotOnlyGoesThere()
    {
        var spot = new WoodSpot("sud-est", At(200, 100), 20);
        var known = new[] { Tree(1, 105, 100), Tree(2, 205, 100) };

        var free = Zones().Next(known, 2, At(100, 100), Now);
        var framed = Zones(spot).Next(known, 2, At(100, 100), Now);

        Assert.Equal(At(105, 100), free.Target);
        Assert.Equal(At(205, 100), framed.Target);
        Assert.True(Zones(spot).InSpots(At(210, 100)));
        Assert.False(Zones(spot).InSpots(At(105, 100)));
        Assert.True(Zones().InSpots(At(105, 100)));
        Assert.True(Zones(spot with { Chosen = false }).InSpots(At(105, 100)));
    }

    [Fact]
    public void ASpotBeyondTheBaseRadiusIsStillUsed()
    {
        // 180 cases du stash : hors du rayon automatique (150), mais à portée d'un trajet depuis le personnage.
        var spot = new WoodSpot("loin", At(280, 100), 15);
        var d = Zones(spot).Next([Tree(1, 280, 102)], 2, At(200, 100), Now);

        Assert.Equal(ZoneDecisionKind.Move, d.Kind);
        Assert.Equal(At(280, 102), d.Target);
    }

    [Fact]
    public void EmptySpotsMeanNothingOutsideThemEvenIfTreesAreNear()
    {
        var spot = new WoodSpot("vide", At(200, 100), 10);
        var d = Zones(spot).Next([Tree(1, 101, 100)], 2, At(100, 100), Now);

        Assert.Equal(ZoneDecisionKind.Nothing, d.Kind);
        Assert.Contains("vide", d.Reason);
    }

    [Fact]
    public void ScoutingStaysInsideTheChosenSpots()
    {
        var spot = new WoodSpot("nord", At(100, 160), 25);
        var p = Zones(spot).ScoutPoint(At(100, 100), Now);

        Assert.NotNull(p);
        Assert.True(spot.Contains(p!.Value));
    }

    [Fact]
    public void CountSaysWhatCanBeCutAndWhyTheRestIsLeft()
    {
        var spot = new WoodSpot("nord", At(290, 100), 20);
        var resources = new[]
        {
            Tree(1, 280, 100),                                 // gardé, buisson collé
            Bush(50, 281, 100),
            Tree(2, 280, 110),                                 // gardé
            Tree(3, 290, 90, name: "Planted Spruce Tree"),    // planté
            Tree(4, 291, 91),                                  // près du planté
            Tree(5, 306, 100),                                 // pente
            Tree(6, 282, 104, tier: 3),                        // autre palier : pas compté
            Tree(7, 200, 100),                                 // hors du coin : pas compté
        };

        var c = WoodSpotCount.Of(spot, resources, 2, Zones(spot), Now);

        Assert.Equal(5, c.Total);
        Assert.Equal(2, c.Kept);
        Assert.Equal(1, c.NotWild);
        Assert.Equal(1, c.NearPlanted);
        Assert.Equal(1, c.Steep);
        Assert.Equal(1, c.WithPlantNear);
        Assert.Equal(3, c.Refused);
        Assert.Contains("2 coupable(s), 3 écarté(s)", c.Text);
        Assert.Contains("1 pente", c.Text);
    }

    [Fact]
    public void ASpotWithNoKnownTreeSaysToGoCloser()
    {
        var c = WoodSpotCount.Of(new WoodSpot("ouest", At(10, 10), 20), [], 4, Zones(), Now);

        Assert.Equal(0, c.Total);
        Assert.Contains("approche-toi", c.Text);
    }
}

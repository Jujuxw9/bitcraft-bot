using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// 24/12 (Julien) : estimation du bois avant F3 (onglet Nuit) et rappel dans le bilan du matin.
[Collection(DangerMemory.Name)]
public class NightEstimateTests
{
    private static readonly DateTime Now = new(2026, 12, 24, 22, 0, 0, DateTimeKind.Utc);

    private static ServerPosition At(double e, double n) => new(e * 3, n * 3);

    private static NearbyResource Tree(ulong id, double e, double n, string name = "Mature Pine Tree", int? health = null) =>
        new(id, name.StartsWith("Young") ? 16 : 26, name, 4, "Tree", At(e, n), 0) { Health = health };

    private static (short, short)? Ground(int e, int n) => e >= 300 ? ((short)30, (short)0) : ((short)10, (short)0);

    private static ZoneCircuit Zones() => new(new ZoneSettings { Home = At(100, 100) }) { Terrain = Ground };

    private static CutArea AreaOf(IEnumerable<NearbyResource> trees)
    {
        var area = new CutArea();
        foreach (var t in trees)
        {
            area.Add(CutArea.CellOf(t.Position));
        }
        return area;
    }

    [Fact]
    public void CountsOnlyTreesTheBotWouldCutWithTheRealTrunkNumbers()
    {
        // Mûr (621), jeune (155), entamé à 40 000 points (≈ 310), et un arbre en pente : écarté.
        var trees = new[]
        {
            Tree(1, 150, 100), Tree(2, 160, 110, "Young Pine Tree"), Tree(3, 140, 130, health: 40_000), Tree(4, 300, 100),
        };

        var e = NightEstimate.Of(AreaOf(trees), trees, 4, Zones(), Now);

        Assert.Equal(2, e.Mature);
        Assert.Equal(1, e.Young);
        Assert.Equal(621 + 155 + 310, e.Trunks);
        Assert.Equal(e.Trunks, e.Expected);
        Assert.Equal(3, e.Deposits);
        Assert.Contains("Estimation : environ 1 086 troncs", e.Text.Replace('\u202f', ' ').Replace('\u00a0', ' '));
        Assert.Contains("Pas encore vérifiée en jeu", e.Text);
    }

    [Fact]
    public void ANightNeverPromisesMoreThanEightHoursCanCut()
    {
        var trees = Enumerable.Range(0, 10).Select(i => Tree((ulong)i + 1, 120 + i * 12, 100)).ToArray();

        var e = NightEstimate.Of(AreaOf(trees), trees, 4, Zones(), Now);

        Assert.Equal(6_210, e.Trunks);
        Assert.Equal(NightEstimate.NightCap, e.Expected);
        Assert.Equal(6, e.Deposits);
        Assert.Contains("plafond", e.Text);
    }

    [Fact]
    public void NoCellsOrNoTreeSaysSoPlainly()
    {
        var tree = Tree(1, 150, 100);
        Assert.Contains("aucune case choisie", NightEstimate.Of(new CutArea(), [tree], 4, Zones(), Now).Text);
        var area = new CutArea();
        area.Add((5000, 5000));
        Assert.Contains("rien à couper", NightEstimate.Of(area, [tree], 4, Zones(), Now).Text);
    }

    [Fact]
    public void OnlyTreesToCheckOnSiteGiveNoSureNumber()
    {
        // Près de la base (< 60 cases du stash), objets posés pas lus : à vérifier sur place.
        var near = Tree(1, 6810, 9376);
        var e = NightEstimate.Of(AreaOf([near]), [near], 4, Zones(), Now);

        Assert.Equal(0, e.Trunks);
        Assert.Equal(621, e.MaybeTrunks);
        Assert.Contains("aucun arbre sûr", e.Text);
    }

    [Fact]
    public void OtherTiersSayTheNumbersComeFromT4()
    {
        var tree = new NearbyResource(1, 27, "Mature Spruce Tree", 2, "Tree", At(150, 100), 0);
        Assert.Contains("T4 seulement", NightEstimate.Of(AreaOf([tree]), [tree], 2, Zones(), Now).Text);
    }

    private sealed class Memory : INightStore
    {
        public NightReport? Saved;

        public NightReport? Load() => Saved;

        public void Save(NightReport report) => Saved = report;
    }

    [Fact]
    public void MorningReportKeepsTheEstimateOfANewNightOnly()
    {
        var store = new Memory();
        var night = new NightTracker(store, _ => null) { NextEstimate = 2_500 };
        var at = new DateTimeOffset(2026, 12, 24, 23, 0, 0, TimeSpan.Zero);

        night.TaskStarted("Cycle complet : bois T4, dépôt à Riverwood", at);

        Assert.Equal(2_500, night.Report!.EstimatedTrunks);
        Assert.Null(night.NextEstimate);
        Assert.Contains(NightText.Rows(night.Report), x => x.Label == "Estimé au départ" && x.Value.Contains("environ 2"));

        // Relance dans la même nuit : l'estimation du départ reste.
        night.ExpectRestart("panne du serveur");
        night.NextEstimate = 99;
        night.TaskStarted("Cycle complet : bois T4, dépôt à Riverwood", at.AddHours(2));
        Assert.Equal(2_500, night.Report!.EstimatedTrunks);

        Assert.DoesNotContain(NightText.Rows(new NightReport()), x => x.Label == "Estimé au départ");
    }
}

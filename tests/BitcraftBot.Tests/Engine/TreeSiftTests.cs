using System.Diagnostics;
using BitcraftBot.Engine;
using BitcraftBot.Engine.Deposit;
using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests.EngineTests;

// Essai v0.5.22 du 23/12 : 11 s par choix d'arbre, et « 4 arbres T4 » annoncés puis « aucun arbre trouvé » sans raison.
public sealed class TreeSiftTests
{
    private static readonly ServerPosition Cart = new(300, 300);
    private static readonly HashSet<ulong> None = [];

    private static NearbyResource Res(ulong id, int rid, string name, int tier, string tag, double x, double z) =>
        new(id, rid, name, tier, tag, new ServerPosition(x, z), 0) { Health = 100, Planting = PlantingCheck.Clear };

    private static NearbyResource Pine(ulong id, double x, double z) => Res(id, 26, "Mature Pine Tree", 4, "Tree", x, z);

    private static TreeSift Sift(IReadOnlyList<NearbyResource> all, IReadOnlySet<ulong>? skip = null,
        Func<NearbyResource, bool>? allowed = null, Func<NearbyResource, bool>? wanted = null) =>
        TreeSift.Of(all, 4, Cart, skip ?? None, HarvestKind.Bois, allowed, wanted, new PlantedGuard());

    [Fact]
    public void EachRuleSaysHowManyTreesItRefuses()
    {
        var all = new List<NearbyResource>
        {
            Pine(1, 303, 300),
            Pine(2, 291, 300),
            Res(3, 4012011, "Fully Grown Pine Tree", 4, "Tree", 285, 300),
            Pine(4, 303, 306),
            Pine(5, 306, 303),
            Pine(6, 309, 300),
            Pine(7, 900, 900),
        };
        var s = Sift(all, new HashSet<ulong> { 4 }, r => r.EntityId != 5, r => r.EntityId != 6);
        Assert.Equal([1UL], s.Kept.Select(r => r.EntityId));
        Assert.Equal(6, s.InReach);
        var text = s.Text(HarvestKind.Bois);
        Assert.StartsWith("6 à portée du chariot, 1 permis, écarté(s) : ", text);
        Assert.Contains("1 planté(s)", text);
        Assert.Contains("1 à 3 cases ou moins d'un arbre interdit (« Fully Grown Pine Tree »)", text);
        Assert.Contains("1 dans un coin dangereux", text);
        Assert.Contains("1 pour le terrain", text);
        Assert.Contains("1 raté(s)", text);
        Assert.Contains("aucun arbre du palier à portée", Sift([Pine(7, 900, 900)]).Text(HarvestKind.Bois));
    }

    // Même arbre choisi que l'ancien calcul (toutes les règles sur toutes les ressources), planté ou pas, sur des forêts au hasard.
    [Fact]
    public void SameChoiceAsTheOldSlowFilter()
    {
        var rnd = new Random(23);
        for (var n = 0; n < 200; n++)
        {
            var all = Enumerable.Range(1, 60).Select(i =>
            {
                var (x, z) = (280 + rnd.Next(40), 280 + rnd.Next(40));
                return rnd.Next(12) == 0 ? Res((ulong)i, 4012011, "Fully Grown Pine Tree", 4, "Tree", x, z)
                    : rnd.Next(12) == 0 ? Res((ulong)i, 7, "Growing Pine Sapling", 4, "Sapling", x, z)
                    : rnd.Next(3) == 0 ? Res((ulong)i, 500, "Rock", 4, "Rock", x, z) : Pine((ulong)i, x, z);
            }).ToList();
            var old = TreeChooser.Choose(all.Where(r => !HarvestWoodLoop.NearPlanted(all, r, HarvestKind.Bois)).ToList(), 4, Cart, Cart, None);
            Assert.Equal(old?.EntityId, TreeChooser.Choose(Sift(all).Kept, 4, Cart, Cart, None)?.EntityId);
        }
    }

    [Fact]
    public void ThousandsOfResourcesAreSiftedFast()
    {
        var rnd = new Random(1);
        var all = Enumerable.Range(1, 8000).Select(i => i % 4 == 0 ? Pine((ulong)i, rnd.Next(600), rnd.Next(600))
            : Res((ulong)i, 500, "Mossy Limestone Outcrop", 4, "Rock", rnd.Next(600), rnd.Next(600))).ToList();
        var watch = Stopwatch.StartNew();
        Sift(all);
        // 11 s dans le jeu avant ; quelques millisecondes ici. Marge large pour une machine chargée.
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(1), $"{watch.ElapsedMilliseconds} ms");
    }

    // La liste des ressources à protéger suit chaque nouvelle lecture du serveur.
    [Fact]
    public void ANewReadingRefreshesTheGuardedTrees()
    {
        var guard = new PlantedGuard();
        var tree = Pine(1, 303, 300);
        Assert.Null(guard.Near([tree], tree));
        Assert.NotNull(guard.Near([tree, Res(2, 4012011, "Fully Grown Pine Tree", 4, "Tree", 306, 300)], tree));
    }

    // Une case du stash garde 10 000 troncs : toutes entamées ne veut pas dire plein (relecture du 23/12).
    [Theory]
    [InlineData(10_000, 7, false, true)]
    [InlineData(100, 7, false, false)]
    [InlineData(100, 8, false, true)]
    [InlineData(10_000, 7, true, false)]
    public void StashIsFullOnlyWithoutAnyRoomForThisCargo(int quantity, int item, bool oneEmpty, bool full)
    {
        var used = new PocketInfo(60_000_000, new ItemStackInfo(item, quantity, true));
        var stash = new BagLayout([new PocketInfo(1, null), used, oneEmpty ? new PocketInfo(60_000_000, null) : used], 1);
        Assert.Equal(full, DepositProcedure.NoCargoRoom(stash, 7));
        Assert.False(DepositProcedure.NoCargoRoom(null, 7));
    }
}

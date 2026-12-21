using BitcraftBot.Engine;
using BitcraftBot.Server.Protocol;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// v0.5.11 (Julien 21/12 : ne jamais couper un arbre planté ou fertile) : liste blanche des arbres sauvages.
public class EngineWildTreesTests
{
    private static NearbyResource R(int resourceId, string name, string? tag = "Tree", int tier = 4) =>
        new(1, resourceId, name, tier, tag, new ServerPosition(300, 300), 0) { Health = 100, MaxHealth = 100 };

    [Theory]
    [InlineData(26, "Mature Pine Tree")]
    [InlineData(16, "Young Pine Tree")]
    [InlineData(27, "Mature Spruce Tree")]
    [InlineData(21, "Mature Oak Tree")]
    public void WildTreesAreAllowed(int id, string name)
    {
        Assert.True(WildTrees.IsWild(R(id, name)));
        Assert.True(ResourceNames.IsTreeTarget(R(id, name)));
        Assert.Null(WildTrees.Refusal(R(id, name)));
    }

    // Tous les stades plantés par un joueur (données du jeu) et les arbres fertiles (BitJita), avec leurs vrais identifiants.
    [Theory]
    [InlineData(3010009, "Planted Pine Sapling")]
    [InlineData(3011009, "Planted Pine Tree")]
    [InlineData(3012009, "Fully Grown Pine Tree")]
    [InlineData(3012010, "Fully Grown Spruce Tree")]
    [InlineData(1287145585, "Fertile Pine Tree Sapling")]
    [InlineData(1572145085, "Fertile Pine Tree")]
    [InlineData(150181629, "Fertile Mature Pine Tree")]
    [InlineData(1298672194, "Fertile Spruce Tree Sapling")]
    [InlineData(1424086219, "Maker's Tree")]
    [InlineData(470959611, "Growing Beech Sapling")]
    public void PlantedFertileAndMakerAreRefused(int id, string name)
    {
        Assert.False(WildTrees.IsWild(R(id, name)));
        Assert.False(ResourceNames.IsTreeTarget(R(id, name)));
        Assert.False(ResourceNames.IsHarvestTarget(R(id, name)));
        Assert.NotNull(WildTrees.Refusal(R(id, name)));
    }

    // Même si un arbre fertile adulte portait le nom d'un sauvage, son identifiant le trahit ; et l'inverse.
    [Fact]
    public void NameAndIdMustBothMatch()
    {
        Assert.False(WildTrees.IsWild(R(150181629, "Mature Pine Tree")));   // identifiant fertile, nom sauvage
        Assert.False(WildTrees.IsWild(R(26, "Fertile Mature Pine Tree")));  // identifiant sauvage, nom fertile
        Assert.False(WildTrees.IsWild(R(26, "Mature Spruce Tree")));        // identifiant d'un autre arbre
        Assert.False(WildTrees.IsWild(R(26, "Mature Pine Tree", tag: "Plantable Tree")));
        Assert.False(WildTrees.IsWild(R(26, "Mature Pine Tree", tag: null)));
        Assert.False(WildTrees.IsWild(R(999, "Mysterious Tree")));          // inconnu = refusé
        Assert.False(WildTrees.IsWild(null));
    }

    [Fact]
    public void ChooserAndZonesNeverPickPlanted()
    {
        var at = new ServerPosition(300, 300);
        var fertile = new NearbyResource(1, 150181629, "Fertile Mature Pine Tree", 4, "Tree", new ServerPosition(303, 300), 0) { Health = 100 };
        var planted = new NearbyResource(2, 3012009, "Fully Grown Pine Tree", 4, "Tree", new ServerPosition(306, 300), 0) { Health = 100 };
        Assert.Null(TreeChooser.Choose([fertile, planted], 4, at, at, new HashSet<ulong>()));
        var wild = new NearbyResource(3, 26, "Mature Pine Tree", 4, "Tree", new ServerPosition(309, 300), 0) { Health = 100 };
        Assert.Equal(3UL, TreeChooser.Choose([fertile, planted, wild], 4, at, at, new HashSet<ulong>())!.EntityId);
    }

    [Fact]
    public void T4WildPineIdsMatchGameData()
    {
        Assert.Equal(26, WildTrees.IdOf("Mature Pine Tree"));
        Assert.Equal(16, WildTrees.IdOf("Young Pine Tree"));
        Assert.Equal(0, WildTrees.IdOf("Fully Grown Pine Tree"));
    }

    // Objets posés (arbres fertiles…) lus sur le serveur : un arbre sauvage à 3 cases ou moins est refusé.
    private static TableCache Cache(bool withFertile)
    {
        var cache = new TableCache();
        var loc = new List<Row>
        {
            Row.Parse("{\"entity_id\":1,\"x\":300,\"z\":300}", null),   // pin sauvage collé au fertile
            Row.Parse("{\"entity_id\":2,\"x\":330,\"z\":300}", null),   // pin sauvage à 10 cases
        };
        if (withFertile)
        {
            loc.Add(Row.Parse("{\"entity_id\":9,\"x\":303,\"z\":300}", null));
        }
        cache.Apply(new TableChange("location_state", loc, []));
        cache.Apply(new TableChange("resource_state",
        [
            Row.Parse("{\"entity_id\":1,\"resource_id\":26,\"direction_index\":0}", null),
            Row.Parse("{\"entity_id\":2,\"resource_id\":26,\"direction_index\":0}", null),
        ], []));
        if (withFertile)
        {
            cache.Apply(new TableChange("placeable_state", [Row.Parse("{\"entity_id\":9,\"owner_entity_id\":5,\"placeable_id\":150181629,\"direction_index\":0}", null)], []));
        }
        return cache;
    }

    private static ResourceLabel? Pine(int id) => id == 26 ? new ResourceLabel("Mature Pine Tree", 4, "Tree", 100) : null;

    [Fact]
    public void TreeNextToFertileIsRefusedFarOneAllowed()
    {
        var list = SnapshotBuilder.NearbyResources(Cache(true), new ServerPosition(300, 300), Pine, placeablesRead: true);
        var near = list.Single(r => r.EntityId == 1);
        var far = list.Single(r => r.EntityId == 2);
        Assert.Equal(PlantingCheck.Near, near.Planting);
        Assert.False(WildTrees.IsWild(near));
        Assert.Contains("objet posé", WildTrees.Refusal(near));
        Assert.Equal(PlantingCheck.Clear, far.Planting);
        Assert.True(WildTrees.IsWild(far));
    }

    [Fact]
    public void NotReadMeansUnknownAndBaseIsRefused()
    {
        var list = SnapshotBuilder.NearbyResources(Cache(true), new ServerPosition(300, 300), Pine);
        Assert.All(list, r => Assert.Equal(PlantingCheck.Unknown, r.Planting));
        // Loin de la base : permis ; près de la base : refusé tant que les objets posés ne sont pas lus.
        Assert.True(WildTrees.IsWild(list[0]));
        var home = WildTrees.BaseGuardCenter;
        var nearBase = R(26, "Mature Pine Tree") with { Position = new ServerPosition(home.X + 90, home.Z) };
        Assert.False(WildTrees.IsWild(nearBase));
        Assert.Contains("près de la base", WildTrees.Refusal(nearBase));
        Assert.True(WildTrees.IsWild(nearBase with { Planting = PlantingCheck.Clear }));
        Assert.False(WildTrees.IsWild(nearBase with { Planting = PlantingCheck.Near }));
        var farFromBase = R(26, "Mature Pine Tree") with { Position = new ServerPosition(home.X + 3 * 61, home.Z) };
        Assert.True(WildTrees.IsWild(farFromBase));
    }

    [Fact]
    public void ReadButNoPlaceableMeansClear()
    {
        var list = SnapshotBuilder.NearbyResources(Cache(false), new ServerPosition(300, 300), Pine, placeablesRead: true);
        Assert.All(list, r => Assert.Equal(PlantingCheck.Clear, r.Planting));
    }

    [Fact]
    public void PlaceableQueriesOnlyWhenAsked()
    {
        var area = new Area(0, 10, 0, 10);
        Assert.DoesNotContain(Queries.FollowPlayer("ab", 1, area), q => q.Contains("placeable_state"));
        Assert.Contains(Queries.FollowPlayer("ab", 1, area, withPlaceables: true), q => q.Contains("JOIN placeable_state"));
    }

    [Fact]
    public void PlaceablesCoverNeighbourChunks()
    {
        var area = new Area(100, 110, 100, 110); // un seul morceau
        Assert.Single(area.ChunkIndexes());
        Assert.Equal(9 * 2, Queries.Placeables(area).Count);
    }
}

using BitcraftBot.Engine;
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
}

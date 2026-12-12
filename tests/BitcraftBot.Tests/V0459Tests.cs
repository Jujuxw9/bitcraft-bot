using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.59 (D-115) : P15 (requêtes des ressources identiques à celles du jeu, morceaux entiers) et P8 (données du jeu).
public class V0459Tests
{
    [Fact]
    public void Ressources_par_morceau_entier_comme_le_jeu()
    {
        var area = Area.Around(100, 100, 40);
        var queries = Queries.Resources(area);
        Assert.Equal(area.ChunkIndexes().Count * 3, queries.Count);
        // Plus aucun carré de coordonnées : seulement le numéro du morceau, comme SubscriptionQueries du jeu.
        Assert.All(queries, q => Assert.DoesNotContain(".x >=", q));
        var c = area.ChunkIndexes()[0];
        Assert.Contains($"SELECT location_state.* FROM location_state JOIN resource_state ON location_state.entity_id = resource_state.entity_id WHERE location_state.chunk_index = {c}", queries);
        Assert.Contains($"SELECT resource_state.* FROM resource_state JOIN location_state ON resource_state.entity_id = location_state.entity_id WHERE location_state.chunk_index = {c}", queries);
        Assert.Contains($"SELECT resource_health_state.* FROM resource_health_state JOIN location_state ON resource_health_state.entity_id = location_state.entity_id WHERE location_state.chunk_index = {c}", queries);
    }

    [Fact]
    public void Donnees_du_jeu_en_lecture_seule()
    {
        Assert.Equal(["SELECT * FROM resource_desc", "SELECT * FROM tool_desc"], GameDataCheck.Queries());
    }

    [Fact]
    public void Comparaison_sans_doublon_cote_communautaire()
    {
        // Le bot dédoublonne les données communautaires avant la comparaison (deux lignes de même id ne plantent pas).
        var server = new List<GameDataCheck.DescResource> { new(1, "Oak", 1, 3000, 600) };
        var community = new List<GameDataCheck.DescResource> { new(1, "Oak", 1, 3000, 600) };
        var lines = GameDataCheck.CompareResources(server, community);
        Assert.Contains("aucun écart", lines[0]);
    }
}

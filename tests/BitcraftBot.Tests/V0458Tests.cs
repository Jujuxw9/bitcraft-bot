using BitcraftBot.Server.Protocol;
using BitcraftBot.Server.World;
using Xunit;
using static BitcraftBot.Server.World.GameDataCheck;

namespace BitcraftBot.Tests;

// v0.4.58 (ligne 15 du 07/12, P8, D-114) : données du jeu lues sur le serveur, comparées à la source communautaire.
public class V0458Tests
{
    private static Row R(string json) => Row.Parse(json, null);

    [Fact]
    public void Lit_les_ressources_et_les_outils_du_serveur()
    {
        var res = ReadResources([
            R("""{"id":1,"name":"Oak Tree","tier":1,"max_health":100,"scheduled_respawn_time":600}"""),
            R("""{"id":1,"name":"Doublon","tier":9,"max_health":1,"scheduled_respawn_time":0}"""),
            R("""{"name":"Sans id"}"""),
        ]);
        Assert.Equal([new DescResource(1, "Oak Tree", 1, 100, 600)], res);
        var tools = ReadTools([R("""{"item_id":50,"tool_type":1,"level":2}""")]);
        Assert.Equal([new DescTool(50, 1, 2)], tools);
    }

    [Fact]
    public void Le_serveur_passe_avant_la_source_communautaire_qui_reste_en_secours()
    {
        IReadOnlyList<DescTool> community = [new DescTool(1, 1, 1)];
        Assert.Equal("serveur", Choose<DescTool>([new DescTool(2, 1, 1)], community).Source);
        Assert.StartsWith("BitCraft_GameData", Choose<DescTool>([], community).Source);
        Assert.Same(community, Choose(null, community).Rows);
    }

    [Fact]
    public void Aucun_ecart_donne_une_seule_ligne()
    {
        IReadOnlyList<DescResource> a = [new DescResource(1, "Oak Tree", 1, 100, 600)];
        var lines = CompareResources(a, a);
        Assert.Single(lines);
        Assert.Contains("aucun écart", lines[0]);
    }

    [Fact]
    public void Les_ecarts_sont_listes_et_limites()
    {
        IReadOnlyList<DescResource> server = [new DescResource(1, "Oak Tree", 1, 120, 600), new DescResource(2, "Pine", 2, 200, 0)];
        IReadOnlyList<DescResource> community = [new DescResource(1, "Oak Tree", 1, 100, 300), new DescResource(3, "Old", 1, 50, 0)];
        var lines = CompareResources(server, community);
        Assert.Contains("3 écart(s)", lines[0]);
        Assert.Contains(lines, l => l.Contains("PV 100 → 120") && l.Contains("repousse 300 s → 600 s"));
        Assert.Contains(lines, l => l.Contains("Ressource 2") && l.Contains("absente des données communautaires"));
        Assert.Contains(lines, l => l.Contains("Ressource 3") && l.Contains("absente du serveur"));
        var cut = CompareResources(server, community, maxLines: 1);
        Assert.Equal(3, cut.Count);
        Assert.Contains("2 autre(s)", cut[^1]);
    }

    [Fact]
    public void Ecarts_des_outils()
    {
        var lines = CompareTools([new DescTool(1, 1, 2), new DescTool(2, 4, 1)], [new DescTool(1, 1, 1), new DescTool(3, 1, 1)]);
        Assert.Contains("3 écart(s)", lines[0]);
        Assert.Contains(lines, l => l.Contains("niveau 1 → 2"));
    }

    [Fact]
    public void Requetes_en_lecture_seule_une_par_table()
    {
        var q = Queries();
        Assert.Equal(["SELECT * FROM resource_desc", "SELECT * FROM tool_desc"], q);
        Assert.All(q, s => Assert.StartsWith("SELECT ", s));
    }
}

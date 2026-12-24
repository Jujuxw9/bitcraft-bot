using BitcraftBot.Sim;
using BitcraftBot.Sim.Corses;

namespace BitcraftBot.Tests.SimTests;

// 24/12 : famille « coupe » des tests corsés (Corses/Familles/Coupe.cs) : ce que le monde simulé fait de ses pannes.
[Collection(DangerMemory.Name)]
public class CoupeSimTests
{
    private static (SimWorld World, SimTree Tree) Monde()
    {
        var w = new SimWorld(NuitCalme.Pour(11));
        var tree = w.Trees.First(t => t.Alive && !t.Planted);
        w.Me = tree.Pos + new P(4, 0);
        return (w, tree);
    }

    private static readonly Coupe.Reglage Toujours = new(MauvaisArbre: 1, PlanteParHeure: 0, RepousseLente: 0, RetardMaxMin: 0, EnduranceParHeure: 0, OutilParHeure: 0);

    // M touche la première forme sous la souris : un arbre planté DEVANT, sur la ligne personnage → arbre visé, prend le coup.
    [Fact]
    public void UnArbrePlanteDevantPrendLeCoup()
    {
        var (w, tree) = Monde();
        w.Trees.RemoveAll(t => t != tree && (t.Pos.DistanceTo(tree.Pos) < 6 || t.Pos.DistanceTo(w.Me) < 6));
        var devant = w.AddTree(tree.Tier, tree.Pos + new P(2, 0.3), 3090, "Planted Pine Tree");
        Assert.Same(devant, Coupe.MauvaisArbre(w, new Random(1), Toujours, tree));
        Assert.Same(tree, Coupe.MauvaisArbre(w, new Random(1), Toujours with { MauvaisArbre = 0 }, tree));
    }

    // Repousse plus lente que prévu : le bot voit l'heure ANNONCÉE, oubliée 15 min après ; l'arbre revient plus tard.
    [Fact]
    public void RepousseEnRetardGardeLHeureAnnoncee()
    {
        var (w, tree) = Monde();
        var annonce = w.Now + TimeSpan.FromMinutes(10);
        tree.Fell(annonce);
        tree.Delay(TimeSpan.FromMinutes(30));
        Assert.Contains(w.Regrowing, g => g.Resource.EntityId == tree.Id && g.ReturnsAt == annonce.UtcDateTime);
        w.Advance(TimeSpan.FromMinutes(26));
        Assert.False(tree.Alive);
        Assert.DoesNotContain(w.Regrowing, g => g.Resource.EntityId == tree.Id);
        w.Advance(TimeSpan.FromMinutes(15));
        Assert.True(tree.Alive);
    }

    // Chaque coup est une action : une coupe de plus de 30 min ne fait pas déconnecter le personnage (inactivité) quand l'arbre tombe.
    [Fact]
    public void UneLongueCoupeNEstPasDeLInactivite()
    {
        var (w, tree) = Monde();
        w.Me = tree.Pos + new P(1, 0);
        w.FaultsOn = true;
        tree.Health = 100_000;
        w.StartCut(tree);
        w.Advance(TimeSpan.FromMinutes(40));
        tree.Health = 1;
        w.Advance(TimeSpan.FromSeconds(10));
        Assert.False(tree.Alive);
        Assert.True(w.SignedIn);
        Assert.DoesNotContain(w.Tally.Events, e => e.Kind == "inactivité");
    }

    // Outil cassé : le coup part, rien ne porte, la coupe s'arrête.
    [Fact]
    public void OutilCasseArreteLaCoupe()
    {
        var (w, tree) = Monde();
        w.Me = tree.Pos + new P(1, 0);
        w.StartCut(tree);
        w.Advance(TimeSpan.FromSeconds(5));
        var hits = w.Tally.Hits;
        Assert.True(hits > 0);
        w.ToolBroken = true;
        w.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal(hits, w.Tally.Hits);
        Assert.Null(w.Cutting);
    }
}

using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.49 (ligne 4 du 07/12, vérif de la ligne 3) : direction du personnage plus prudente.
public class V0449Tests
{
    // Position en cases affichées (le serveur compte 3 fois plus).
    private static ServerPosition At(double east, double north) => new(east * 3, north * 3);

    private static ActionInfo Act(string type, long start) => new(type, start, 1_000, 5, null);

    [Fact]
    public void HarvestStartedInTheSameReadAsTheEndOfTheWalkLosesTheFacing()
    {
        var f = new FacingTracker();
        f.Update(At(0, 0), Act("PlayerMove", 100));
        // Même lecture : dernier pas de la marche et récolte déjà commencée (le personnage s'est tourné vers l'arbre).
        f.Update(At(3, 0), Act("Extract", 900));
        Assert.Null(f.Heading);
    }

    [Fact]
    public void OldActionStillShownAfterTheWalkKeepsTheFacing()
    {
        var f = new FacingTracker();
        // Récolte terminée, encore affichée par le serveur quand la marche commence.
        f.Update(At(0, 0), Act("Extract", 100));
        f.Update(At(0, 3), Act("Extract", 100));
        Assert.Equal(0, f.Heading!.Value, 1);
        f.Update(At(0, 3), Act("Extract", 100));
        Assert.NotNull(f.Heading);
        // Nouvelle récolte : direction perdue.
        f.Update(At(0, 3), Act("Extract", 5_000));
        Assert.Null(f.Heading);
    }

    [Fact]
    public void NewHarvestAfterAWalkLosesTheFacingWhateverTheClocks()
    {
        var f = new FacingTracker();
        f.Update(At(0, 0), Act("PlayerMove", 9_000_000));
        f.Update(At(-2, 0), Act("PlayerMove", 9_000_000));
        Assert.Equal(270, f.Heading!.Value, 1);
        // Heure du serveur en retard sur le PC : la récolte reste vue comme nouvelle.
        f.Update(At(-2, 0), Act("Extract", 1));
        Assert.Null(f.Heading);
    }

    [Fact]
    public void TeleportJumpMakesTheFacingUnknown()
    {
        var f = new FacingTracker();
        f.Update(At(0, 0), null);
        f.Update(At(2, 0), null);
        Assert.NotNull(f.Heading);
        f.Update(At(500, 300), null);
        Assert.Null(f.Heading);
        Assert.Contains("téléportation", f.Why, StringComparison.Ordinal);
        // La marche suivante redonne une direction, depuis le point d'arrivée.
        f.Update(At(500, 298), null);
        Assert.Equal(180, f.Heading!.Value, 1);
    }
}

using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests;

// v0.5.4 : direction lue sur la goutte de la mini-carte après une marche.
public class V0504Tests
{
    // Vraies directions, mesurées en alignant les troncs sur les images de Julien (sur son PC seulement, hors Git).
    [Theory]
    [InlineData("20261212_analyse_points-arbres_121040", 291)]
    [InlineData("20261212_analyse_points-arbres_121146", 267.5)]
    [InlineData("20261212_analyse_points-arbres_121206", 24)]
    [InlineData("20261212_analyse_points-arbres_192329", 82)]
    [InlineData("20261213_analyse_points-arbres_141337", 120)]
    [InlineData("20261213_analyse_points-arbres_141359", 95)]
    [InlineData("20261213_analyse_points-arbres_141416", 68.5)]
    [InlineData("20261213_analyse_points-arbres_141443", 3)]
    public async Task Goutte_apres_une_marche(string file, double real)
    {
        var path = Path.Combine(HudReaderReferenceTests.FindRepoRoot(), "images", "analyse", file + ".png");
        if (!File.Exists(path))
        {
            return;
        }
        var read = MinimapDrop.Read(await HudReaderReferenceTests.LoadFrameAsync(path), out var why);
        Assert.True(read is not null, why);
        Assert.InRange(Math.Abs(((read!.Value - real + 540) % 360) - 180), 0, 4);
    }

    // Accueil, connexion, chargement : pas de mini-carte, pas de direction inventée.
    [Fact]
    public async Task Pas_de_goutte_hors_du_jeu()
    {
        var folder = Path.Combine(HudReaderReferenceTests.FindRepoRoot(), "images", "analyse");
        if (!Directory.Exists(folder))
        {
            return;
        }
        foreach (var file in Directory.GetFiles(folder, "20261213_analyse_ecran-*.png"))
        {
            Assert.Null(MinimapDrop.Read(await HudReaderReferenceTests.LoadFrameAsync(file), out _));
        }
    }

    [Fact]
    public void La_goutte_sert_apres_une_marche_jamais_pendant_une_coupe()
    {
        var at = new ServerPosition(300, 300);
        var walked = new PlayerSnapshot
        {
            Position = at,
            Destination = at,
            LastMove = new MoveSegment(new ServerPosition(298, 300), at),
            Resources = [new NearbyResource(5, 16, "Young Spruce Tree", 3, "Tree", new ServerPosition(300, 302), 2)],
        };
        var heading = new HeadingTracker();
        heading.Update(walked);
        heading.Update(walked);
        Assert.True(heading.FromWalk);
        var chopping = walked with { Action = new ActionInfo("Extract", 1, 1600, 5, null) };
        heading.Update(chopping);
        heading.Update(chopping);
        Assert.False(heading.FromWalk);
        // Coupe finie sans bouger : la goutte n'a pas été remise à jour.
        heading.Update(walked);
        Assert.False(heading.FromWalk);
        heading.Update(walked with { LastMove = new MoveSegment(at, new ServerPosition(303, 300)) });
        Assert.True(heading.FromWalk);
    }
}

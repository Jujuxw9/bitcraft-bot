using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests;

// v0.5.3 : direction pendant une coupe avec le chariot (distance hexagonale), accueil classé par Julien, touches attendues.
public class V0503Tests
{
    private static double Gap(double a, double b) => Math.Abs(((a - b + 540) % 360) - 180);

    // Image du 12/12 à 19:23:38 : places retrouvées d'après les points du journal. Troncs mesurés à l'écran : 89,5°.
    // L'ancien calcul donnait 110°.
    [Fact]
    public void Coupe_de_19h23_le_chariot_tourne_vers_l_arbre()
    {
        var heading = new HeadingTracker();
        ServerPosition before = new(20414.8, 28152.31), at = new(20415.5, 28153);
        var s = new PlayerSnapshot
        {
            Position = at,
            Destination = at,
            MountedOn = 9,
            LastMove = new MoveSegment(before, at),
            Resources = [new NearbyResource(5, 12, "Young Beech Tree", 1, "Tree", new ServerPosition(20417, 28153), 2)],
            Action = new ActionInfo("Extract", 1, 1600, 5, null),
        };
        for (var i = 0; i < 50; i++)
        {
            heading.Update(s);
        }
        Assert.InRange(Gap(heading.Heading!.Value, 89.5), 0, 2);
    }

    [Theory]
    [InlineData(5.7735, 0, 1)]
    [InlineData(2.88675, 5, 1)]
    [InlineData(0, 10, 2)]
    public void Distance_en_cases_hexagonales(double x, double z, double cells) =>
        Assert.Equal(cells, HeadingTracker.HexDistance((0, 0), (x, z)), 3);

    [Fact]
    public void L_accueil_classe_par_Julien_est_clique_et_rien_d_autre()
    {
        var welcome = new ScreenReading(GameScreen.Appris, "", Learned: ScreenCatalog.WelcomeCategory);
        var shop = new ScreenReading(GameScreen.Appris, "", Learned: "Construction");
        Assert.Equal(GameScreen.Accueil, StartupScreens.ScreenOf(welcome));
        Assert.Equal(GameScreen.Appris, StartupScreens.ScreenOf(shop));
        Assert.Null(StartupScreens.ScreenOf(null));
        Assert.Null(ScreenGate.WhyNot(new GateInput { Reading = welcome, Startup = GameScreen.Accueil }));
        // Hors du démarrage, un écran appris ne donne toujours aucun droit.
        Assert.NotNull(ScreenGate.WhyNot(new GateInput { Reading = welcome }));
        Assert.NotNull(ScreenGate.WhyNot(new GateInput { Reading = shop, Startup = GameScreen.Accueil }));
    }

    [Fact]
    public void Touches_attendues_par_le_bot()
    {
        // Réglages d'origine : Interact n'a aucune touche, et la riposte est cochée. Tout le reste est bon.
        var problems = GameSettingsNeeds.Problems(GameSettingsInventory.Build(_ => null, azerty: true));
        Assert.Equal(2, problems.Count);
        Assert.Contains("Interact", problems[0]);
        Assert.Contains("Retaliate", problems[1]);
    }

    [Fact]
    public void Releve_garde_puis_relu_sans_difference()
    {
        var report = GameSettingsInventory.Build(_ => null, azerty: true);
        var back = System.Text.Json.JsonSerializer.Deserialize<GameSettingsReport>(System.Text.Json.JsonSerializer.Serialize(report))!;
        Assert.Empty(GameSettingsInventory.Compare(back, report));
    }
}

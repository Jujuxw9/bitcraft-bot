using BitcraftBot.Input.Actions;
using BitcraftBot.Input.Human;
using BitcraftBot.Perception.Screen;

namespace BitcraftBot.Tests;

// v0.5.2 (D-118) : clics de démarrage faits par le bot.
public class V0502Tests
{
    private static readonly DateTime T0 = new(2026, 12, 12, 19, 0, 0);

    private static DateTime At(double s) => T0.AddSeconds(s);

    // Une lecture neuve de l'écran à chaque appel.
    private static StartupStep See(StartupPlan plan, GameScreen? screen, double s, bool inGame = false) => plan.Next(screen, At(s), inGame, At(s));

    [Fact]
    public void Demarrage_complet()
    {
        var plan = new StartupPlan(T0);
        Assert.Equal(StartupStep.Attendre, See(plan, null, 1));
        Assert.Equal(StartupStep.Attendre, See(plan, GameScreen.Accueil, 2));
        Assert.Equal(StartupStep.CliquerAccueil, See(plan, GameScreen.Accueil, 3));
        plan.Clicked(StartupStep.CliquerAccueil, At(3));
        Assert.Equal(StartupStep.Attendre, See(plan, GameScreen.Connexion, 4));
        Assert.Equal(StartupStep.Attendre, See(plan, GameScreen.Connexion, 5));
        Assert.Equal(StartupStep.CliquerEntrer, See(plan, GameScreen.Connexion, 12));
        plan.Clicked(StartupStep.CliquerEntrer, At(12));
        Assert.Equal(StartupStep.Attendre, See(plan, GameScreen.Chargement, 30));
        Assert.Equal(StartupStep.Fini, See(plan, GameScreen.Chargement, 31, inGame: true));
    }

    [Fact]
    public void Jamais_plus_de_deux_clics_par_ecran_ni_apres_5_minutes()
    {
        var plan = new StartupPlan(T0);
        var clicks = 0;
        var step = StartupStep.Attendre;
        for (var s = 1; s < 120 && step != StartupStep.Abandon; s++)
        {
            step = See(plan, GameScreen.Connexion, s);
            if (step == StartupStep.CliquerEntrer)
            {
                clicks++;
                plan.Clicked(step, At(s));
            }
        }
        Assert.Equal(StartupStep.Abandon, step);
        Assert.Equal(2, clicks);
        Assert.Equal(StartupStep.Abandon, See(new StartupPlan(T0), GameScreen.Chargement, 301));
    }

    [Fact]
    public void Une_vieille_lecture_ou_une_seule_lecture_ne_suffit_pas()
    {
        var plan = new StartupPlan(T0);
        Assert.Equal(StartupStep.Attendre, plan.Next(GameScreen.Accueil, At(1), false, At(1)));
        Assert.Equal(StartupStep.Attendre, plan.Next(GameScreen.Accueil, At(1), false, At(2)));
        Assert.Equal(StartupStep.Attendre, plan.Next(GameScreen.Accueil, At(3), false, At(9)));
    }

    [Theory]
    [InlineData("ENTER BITCRAFT", true)]
    [InlineData("ENTER B1TCRAFT", true)]
    [InlineData("LOG OUT", false)]
    [InlineData("ENTER", false)]
    [InlineData("", false)]
    public void Mot_du_bouton(string text, bool ok) => Assert.Equal(ok, StartupScreens.IsEnterText(text));

    // Écran encore en chargement (bouton plus haut) ou bouton gris : vus un par un.
    private static readonly string[] Loading = ["233837", "185205", "140908", "130943"];

    // Captures de Julien, sur son PC seulement (hors Git).
    [Fact]
    public async Task Bouton_lu_sur_les_vraies_captures()
    {
        var folder = Path.Combine(HudReaderReferenceTests.FindRepoRoot(), "images", "analyse");
        if (BitcraftBot.Perception.Ocr.OcrReader.TryCreate() is not { } ocr || !Directory.Exists(folder))
        {
            return;
        }
        var wrong = new List<string>();
        foreach (var file in Directory.GetFiles(folder, "*_ecran-*.png"))
        {
            var frame = await HudReaderReferenceTests.LoadFrameAsync(file);
            if (frame.Width != 1920 || frame.Height != 1080)
            {
                continue;
            }
            var name = Path.GetFileName(file);
            var expected = !name.Contains("ecran-connexion") || Loading.Any(name.Contains) ? EnterButtonState.Absent
                : name.Contains("20261125") && name.Contains("234638") ? EnterButtonState.Survole : (EnterButtonState?)null;
            var read = await StartupScreens.ReadEnterAsync(ocr, frame);
            if (expected is null ? read == EnterButtonState.Absent : read != expected)
            {
                wrong.Add(Path.GetFileName(file));
            }
        }
        Assert.True(wrong.Count == 0, string.Join(", ", wrong));
    }

    [Fact]
    public void Les_autres_actions_restent_bloquees_hors_du_jeu()
    {
        var login = new GateInput { Reading = new ScreenReading(GameScreen.Connexion, "") };
        Assert.NotNull(ScreenGate.WhyNot(login));
        Assert.Null(ScreenGate.WhyNot(login with { Startup = GameScreen.Connexion }));
        Assert.NotNull(ScreenGate.WhyNot(login with { Startup = GameScreen.Accueil }));
        Assert.NotNull(ScreenGate.WhyNot(login with { Startup = GameScreen.EnJeu }));
    }

    // La souris de Julien au-dessus de « LOG OUT » au moment d'appuyer : aucun clic.
    private sealed class Mouse(bool userHolds) : IInputDevice
    {
        private (int X, int Y) _at = (389, 737);
        public int Clicks { get; private set; }
        public (int X, int Y) CursorPosition() => _at;
        public bool IsForeground(IntPtr window) => true;
        public void MoveTo(int x, int y) => _at = userHolds ? _at : (x, y);
        public void LeftDown() => Clicks++;
        public void LeftUp() { }
        public void KeyDown(ushort scanCode) { }
        public void KeyUp(ushort scanCode) { }
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public async Task Pas_de_clic_si_la_souris_n_est_pas_sur_le_bouton(bool userHolds, int clicks)
    {
        var mouse = new Mouse(userHolds);
        var controller = new ActionController(mouse, new ActionContext { GameWindow = () => new IntPtr(1), GameVisible = () => true },
            new ActionOptions { StopOnMouseMove = false }, new Random(1), (_, _) => Task.CompletedTask);
        await controller.ClickAsync("Entrer", 389, 661, new SafeArea(0, 0, 1919, 1079), new HumanMouse(new Random(1)), new SafeArea(200, 640, 579, 681));
        Assert.Equal(clicks, mouse.Clicks);
    }
}

using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Ocr;
using BitcraftBot.Perception.Screen;
using Xunit;

namespace BitcraftBot.Tests.Replay;

// Rejeu, sur les vraies images gardées par le bot (images/analyse, hors de Git) et sur les captures du Settlement Stash
// du 21/12, des reconnaissances d'écran dont dépend une nuit seule : démarrage (accueil, connexion, bouton ENTER BITCRAFT),
// écran « en jeu » ou non, fenêtres du jeu (sac, chariot, chèvre, banque, stash), porte de l'écran (ScreenGate) et dépôt.
// Sans lecteur de texte Windows ou sans les images : rien n'est vérifié.
public class ScreenReplayTests
{
    // Images classées par le bot sous un nom de démarrage, mais qui montrent autre chose (classement de l'époque faux).
    // 29/11 12:38:12 : nommée « ecran-accueil », c'est le jeu avec le journal de quêtes ouvert.
    private static readonly string[] MisnamedStartup = ["20261129_analyse_ecran-accueil_123812.png"];

    // Écrans de connexion où le bouton ENTER BITCRAFT n'est PAS cliquable : gris (le jeu charge encore, 28/11 et 5/12), ou
    // pas encore affiché (fondu d'arrivée : 23/11, 24/11, 18/12). Le bot doit attendre, jamais cliquer.
    private static readonly string[] EnterNotReady =
    [
        "20261123_analyse_ecran-connexion_233837.png",
        "20261124_analyse_ecran-connexion_185205.png",
        "20261128_analyse_ecran-connexion_140908.png",
        "20261205_analyse_ecran-connexion_130943.png",
        "20261218_analyse_ecran-connexion_204146.png",
    ];

    [Fact]
    public async Task StartupScreensSavedByTheBotAreRecognized()
    {
        if (OcrReader.TryCreate() is not { } ocr)
        {
            return;
        }
        var classifier = new GameScreenClassifier(ocr);
        var seen = 0;
        foreach (var (category, expected) in new[] { ("ecran-accueil", GameScreen.Accueil), ("ecran-connexion", GameScreen.Connexion), ("ecran-chargement", GameScreen.Chargement) })
        {
            foreach (var path in ReplayCaptures.Category(category))
            {
                var name = Path.GetFileName(path);
                var frame = await ReplayCaptures.LoadAsync(path);
                var reading = await classifier.ClassifyAsync(frame);
                var ready = await StartupScreens.EnterReadyAsync(ocr, frame);
                if (MisnamedStartup.Contains(name))
                {
                    // Le jeu, pas l'accueil : aucun clic de démarrage.
                    Assert.NotEqual(GameScreen.Accueil, reading.Screen);
                    Assert.False(ready, name);
                    continue;
                }
                seen++;
                Assert.True(expected == StartupScreens.ScreenOf(reading), $"{name} : {reading.Screen} ({reading.Evidence})");
                // ENTER BITCRAFT cliquable seulement sur la connexion, et jamais sur un bouton gris ou absent.
                Assert.True(ready == (expected == GameScreen.Connexion && !EnterNotReady.Contains(name)), $"{name} : bouton prêt = {ready}");
            }
        }
        if (seen > 0)
        {
            // 21/12 : 49 accueils, 63 connexions, 63 chargements sur le PC de Julien.
            Assert.True(seen >= 100, $"seulement {seen} images de démarrage");
        }
    }

    // Images prises en jeu par le bot (après W, points des arbres, premier coup) : jamais un écran de démarrage, jamais
    // de bouton ENTER BITCRAFT (un clic de démarrage en plein jeu serait un clic au hasard dans le monde).
    [Fact]
    public async Task InGameCapturesNeverLookLikeStartup()
    {
        if (OcrReader.TryCreate() is not { } ocr)
        {
            return;
        }
        var classifier = new GameScreenClassifier(ocr);
        foreach (var path in new[] { "apres-w", "points-arbres", "premier-coup-vise", "premier-coup" }.SelectMany(ReplayCaptures.Category))
        {
            var frame = await ReplayCaptures.LoadAsync(path);
            var reading = await classifier.ClassifyAsync(frame);
            Assert.True(reading.Screen is not (GameScreen.Accueil or GameScreen.Connexion or GameScreen.Chargement or GameScreen.Voile),
                $"{Path.GetFileName(path)} : {reading.Screen} ({reading.Evidence})");
            Assert.False(await StartupScreens.EnterReadyAsync(ocr, frame), Path.GetFileName(path));
        }
    }

    // Sac et chariot ouverts en jeu (29/11, thème sombre) : fenêtres vues et titres lus ; la porte de l'écran bloque tout
    // geste, sauf pendant le dépôt (fenêtres du dépôt permises).
    [Theory]
    [InlineData("20261129_analyse_ecran-inconnu_115024")]
    [InlineData("20261129_analyse_ecran-inconnu_115148")]
    [InlineData("20261129_analyse_ecran-inconnu_115330")]
    [InlineData("20261129_analyse_ecran-inconnu_115447")]
    [InlineData("20261129_analyse_ecran-inconnu_115548")]
    public async Task BagAndCartWindowsBlockTheGateExceptDuringTheDeposit(string name)
    {
        if (await ReadAsync(ReplayCaptures.Analyse(name)) is not var (reading, windows))
        {
            return;
        }
        Assert.Equal(GameScreen.EnJeu, reading.Screen);
        Assert.NotNull(StashScreen.Single(windows, StashScreen.IsInventory));
        Assert.NotNull(StashScreen.Single(windows, StashScreen.IsCart));
        Assert.Null(StashScreen.Single(windows, StashScreen.IsStash));
        Assert.False(StashScreen.BagTargetIsStash(windows));
        Assert.Contains("fenêtre du jeu ouverte", ScreenGate.WhyNot(Gate(reading, windows)));
        Assert.Null(ScreenGate.WhyNot(Gate(reading, windows) with { WindowAllowed = StashScreen.IsDepositWindow }));
    }

    // 29/11 11:57 et 11:58 : titre du chariot pas lu (bandeau vide). Le dépôt ne doit pas deviner : pas de chariot trouvé,
    // et la fenêtre sans titre n'est pas une fenêtre du dépôt (la porte reste fermée).
    [Theory]
    [InlineData("20261129_analyse_ecran-inconnu_115706")]
    [InlineData("20261129_analyse_ecran-inconnu_115830")]
    public async Task UnreadCartTitleIsNeverGuessed(string name)
    {
        if (await ReadAsync(ReplayCaptures.Analyse(name)) is not var (reading, windows))
        {
            return;
        }
        Assert.Null(StashScreen.Single(windows, StashScreen.IsCart));
        Assert.Contains(windows, w => w.Kind == WindowKind.Fenetre && string.IsNullOrWhiteSpace(w.Title));
        Assert.NotNull(ScreenGate.WhyNot(Gate(reading, windows) with { WindowAllowed = StashScreen.IsDepositWindow }));
    }

    // 8/12 : sac et fenêtre de la CHÈVRE ouverts (titre « <surnom> GOAT (I) », 368 × 138 : une rangée de cargaison).
    // Le titre de la chèvre était « À VÉRIFIER » (StashScreen.IsGoat) : vérifié ici. Bouton TRANSFER lu en bas.
    [Theory]
    [InlineData("20261208_analyse_ecran-inconnu_192435")]
    [InlineData("20261208_analyse_ecran-inconnu_192539")]
    public async Task GoatWindowIsRecognizedWithItsTransferButton(string name)
    {
        if (OcrReader.TryCreate() is not { } ocr || await ReadAsync(ReplayCaptures.Analyse(name)) is not var (reading, windows))
        {
            return;
        }
        var goat = StashScreen.Single(windows, StashScreen.IsGoat);
        Assert.NotNull(goat);
        Assert.Null(StashScreen.Single(windows, StashScreen.IsCart));
        Assert.True(StashScreen.IsDepositWindow(goat!));
        Assert.Equal((368, 138), (goat!.Area.Width, goat.Area.Height));
        var frame = await ReplayCaptures.LoadAsync(ReplayCaptures.Analyse(name)!);
        Assert.NotNull(StashScreen.Transfer(await ocr.ReadLinesAsync(frame, BottomHalf(goat, frame), TextStyle.DarkText, 120, scale: 2)));
        Assert.Null(ScreenGate.WhyNot(Gate(reading, windows) with { WindowAllowed = StashScreen.IsDepositWindow }));
    }

    // 29/11 15:24 : sac, BANQUE et chariot ouverts. La banque n'est pas une fenêtre du dépôt : porte fermée même pendant
    // le dépôt (le bot ne doit jamais rien envoyer vers la banque).
    [Fact]
    public async Task BankWindowKeepsTheGateClosedDuringTheDeposit()
    {
        if (await ReadAsync(ReplayCaptures.Analyse("20261129_analyse_ecran-inconnu_152426")) is not var (reading, windows))
        {
            return;
        }
        Assert.Contains(windows, w => w.Title.Contains("BANK", StringComparison.Ordinal) && !StashScreen.IsDepositWindow(w));
        Assert.Contains("BANK", ScreenGate.WhyNot(Gate(reading, windows) with { WindowAllowed = StashScreen.IsDepositWindow }));
        Assert.False(StashScreen.BagTargetIsStash(windows));
    }

    // Carte du monde (16/11) : la porte est fermée, sauf pour un trajet que le bot a lui-même lancé par la carte.
    [Fact]
    public async Task WorldMapClosesTheGateUnlessTheBotOpenedIt()
    {
        if (await ReadAsync(ReplayCaptures.Analyse("20261116_analyse_carte-monde-dezoom_001")) is not var (reading, windows))
        {
            return;
        }
        Assert.Equal(GameScreen.Carte, reading.Screen);
        Assert.Equal("carte du monde ouverte", ScreenGate.WhyNot(Gate(reading, windows)));
        Assert.Null(ScreenGate.WhyNot(Gate(reading, windows) with { MapAllowed = true }));
    }

    // Settlement Stash du 21/12 (captures de Julien) : 1 = sac et chariot ouverts, stash pas encore ouvert ; 2 et 3 =
    // bâtiment survolé (étiquette « Settlement Stash ») ; 4 = fenêtre du stash ouverte, cible du Transfer (cadre jaune).
    [Fact]
    public async Task SettlementStashCapturesOf21Dec()
    {
        if (OcrReader.TryCreate() is not { } ocr || ReplayCaptures.Depot("4-fenetre-stash-ouverte") is not { } openPath)
        {
            return;
        }
        // Étiquette du bâtiment : lue sur 2 et 3, jamais sur 1 (rien survolé).
        foreach (var (name, label) in new[] { ("1-loin-sans-contour", false), ("2-loin-survole", true), ("3-pres-survole", true) })
        {
            if (ReplayCaptures.Depot(name) is not { } path)
            {
                continue;
            }
            var frame = await ReplayCaptures.LoadAsync(path);
            var lines = await ocr.ReadLinesAsync(frame, new ScreenRect(0, 120, 1920, 700), TextStyle.BrightText, 170);
            Assert.True(label == lines.Any(l => StashScreen.IsBuildingLabel(l.Text)), name);
            var (_, windows) = (await ReadAsync(path))!.Value;
            Assert.Null(StashScreen.Single(windows, StashScreen.IsStash));
            Assert.False(StashScreen.BagTargetIsStash(windows));
            Assert.NotNull(StashScreen.Single(windows, StashScreen.IsCart));
        }

        var open = await ReplayCaptures.LoadAsync(openPath);
        var (reading, all) = (await ReadAsync(openPath))!.Value;
        Assert.Equal(GameScreen.EnJeu, reading.Screen);
        var stash = StashScreen.Single(all, StashScreen.IsStash);
        Assert.NotNull(stash);
        Assert.True(stash!.Active);
        Assert.True(StashScreen.BagTargetIsStash(all));
        // Titre du stash dans son bandeau (clic qui en fait la cible du Transfer).
        var band = new ScreenRect(stash.Area.X, stash.Area.Y - 110, stash.Area.Width, 110);
        Assert.NotNull(StashScreen.Title(await ocr.ReadLinesAsync(open, band, TextStyle.BrightText, 200, scale: 2)));
        // Bouton TRANSFER du chariot, en bas de sa fenêtre.
        var cart = StashScreen.Single(all, StashScreen.IsCart);
        Assert.NotNull(cart);
        Assert.False(cart!.Active);
        Assert.NotNull(StashScreen.Transfer(await ocr.ReadLinesAsync(open, BottomHalf(cart, open), TextStyle.DarkText, 120, scale: 2)));
        // Pendant le dépôt, les trois fenêtres sont permises ; hors dépôt, la porte reste fermée.
        Assert.All(all, w => Assert.True(StashScreen.IsDepositWindow(w), w.French));
        Assert.NotNull(ScreenGate.WhyNot(Gate(reading, all)));
        Assert.Null(ScreenGate.WhyNot(Gate(reading, all) with { WindowAllowed = StashScreen.IsDepositWindow }));
    }

    private static GateInput Gate(ScreenReading reading, IReadOnlyList<OpenWindow> windows) =>
        new() { Reading = reading, ReadingAge = TimeSpan.FromSeconds(1), Windows = windows };

    // Même zone que le dépôt (MainWindow.Stash) : moitié basse de la fenêtre, 40 px de plus, coupée au bord de l'image.
    private static ScreenRect BottomHalf(OpenWindow w, Frame frame)
    {
        var top = w.Area.Y + w.Area.Height / 2;
        return new ScreenRect(w.Area.X, top, Math.Min(w.Area.Width, frame.Width - w.Area.X), Math.Min(w.Area.Height / 2 + 40, frame.Height - top));
    }

    // Écran et fenêtres titrées, comme le bot (GameWindows.Detect puis ReadTitleAsync). null : image ou lecteur absent.
    private static async Task<(ScreenReading Reading, IReadOnlyList<OpenWindow> Windows)?> ReadAsync(string? path)
    {
        if (path is null || OcrReader.TryCreate() is not { } ocr)
        {
            return null;
        }
        var frame = await ReplayCaptures.LoadAsync(path);
        var reading = await new GameScreenClassifier(ocr).ClassifyAsync(frame);
        var windows = new List<OpenWindow>();
        foreach (var w in GameWindows.Detect(frame))
        {
            windows.Add(await GameWindows.ReadTitleAsync(ocr, frame, w));
        }
        return (reading, windows);
    }
}

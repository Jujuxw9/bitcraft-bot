using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Ocr;
using BitcraftBot.Perception.Screen;
using Xunit;

namespace BitcraftBot.Tests.Replay;

// Rejeu, geste par geste, du dépôt au Settlement Stash (MainWindow.Stash / StashBag) sur les vraies captures (hors de Git) :
// 4-fenetre-stash-ouverte (21/12 : sac, stash, chariot), la chèvre du 8/12 (19:24:35), et un fond de jeu sans fenêtre (image
// « apres-w » gardée par le bot). Pour les positions sans capture, la VRAIE fenêtre (cadre, bandeau, croix, et un peu du
// monde autour) est recopiée ailleurs sur le fond. Image ou lecteur de texte absent : rien n'est vérifié.
public class DepositReplayTests
{
    private const string StashCapture = "4-fenetre-stash-ouverte";
    private const string GoatCapture = "20261208_analyse_ecran-inconnu_192435";

    // Cadres mesurés sur les captures (GameWindows.Detect).
    private static readonly ScreenRect Inv = new(14, 121, 314, 642);
    private static readonly ScreenRect Stash = new(458, 293, 908, 478);
    private static readonly ScreenRect Cart = new(1517, 488, 368, 206);
    private static readonly ScreenRect Goat = new(1526, 856, 368, 138);

    // Positions d'origine des boutons TRANSFER, du titre du stash et de la croix (lus sur les captures, 21/12 et 8/12).
    private static readonly (int X, int Y) CartTransfer = (1733 + 48, 661 + 6);
    private static readonly (int X, int Y) GoatTransfer = (1742 + 48, 961 + 6);

    private sealed record Scene(Frame Frame, IReadOnlyList<OpenWindow> Windows);

    private sealed class Sources
    {
        public required OcrReader Ocr { get; init; }
        public required Frame Depot { get; init; }
        public required Frame Goat { get; init; }
        public required Frame Ground { get; init; }
    }

    private static async Task<Sources?> LoadAsync()
    {
        if (OcrReader.TryCreate() is not { } ocr || ReplayCaptures.Depot(StashCapture) is not { } depot || ReplayCaptures.Analyse(GoatCapture) is not { } goat)
        {
            return null;
        }
        Frame? ground = null;
        foreach (var path in ReplayCaptures.Category("apres-w"))
        {
            var f = await ReplayCaptures.LoadAsync(path);
            if (f.Width == 1920 && f.Height == 1080 && GameWindows.Detect(f).Count == 0)
            {
                ground = f;
                break;
            }
        }
        return ground is null ? null : new Sources { Ocr = ocr, Depot = await ReplayCaptures.LoadAsync(depot), Goat = await ReplayCaptures.LoadAsync(goat), Ground = ground };
    }

    // Région recopiée pour déplacer une fenêtre : cadre, bandeau du titre (110 px), croix (à droite) et bords.
    private static ScreenRect Cut(ScreenRect a) => new(a.X - 6, a.Y - 112, a.Width + 36, a.Height + 118);

    private static Frame Copy(Frame f) => new() { Pixels = (byte[])f.Pixels.Clone(), Width = f.Width, Height = f.Height, CapturedAt = f.CapturedAt, Source = f.Source };

    // Recopie la fenêtre « area » de « src » pour que son cadre arrive en « to ».
    private static void Move(Frame dst, Frame src, ScreenRect area, (int X, int Y) to)
    {
        var (dx, dy) = (to.X - area.X, to.Y - area.Y);
        var r = Cut(area);
        for (var y = Math.Max(0, r.Y); y < Math.Min(src.Height, r.Y + r.Height); y++)
        {
            for (var x = Math.Max(0, r.X); x < Math.Min(src.Width, r.X + r.Width); x++)
            {
                var (tx, ty) = (x + dx, y + dy);
                if (tx >= 0 && ty >= 0 && tx < dst.Width && ty < dst.Height)
                {
                    Array.Copy(src.Pixels, (y * src.Width + x) * 4, dst.Pixels, (ty * dst.Width + tx) * 4, 4);
                }
            }
        }
    }

    private static async Task<Scene> SceneAsync(OcrReader ocr, Frame frame)
    {
        var list = new List<OpenWindow>();
        foreach (var w in GameWindows.Detect(frame))
        {
            list.Add(await GameWindows.ReadTitleAsync(ocr, frame, w));
        }
        return new Scene(frame, list);
    }

    private static (int X, int Y) Center(ScreenRect r) => (r.X + r.Width / 2, r.Y + r.Height / 2);

    private static bool In((int X, int Y) p, ScreenRect r) => p.X >= r.X && p.X < r.X + r.Width && p.Y >= r.Y && p.Y < r.Y + r.Height;

    // Clic du Transfer d'un véhicule, comme EngineStoreAsync : fenêtre unique, aucune fenêtre qui la chevauche, bouton lu dans
    // la zone basse et entièrement dans le cadre. null = aucun clic.
    private static async Task<(int X, int Y)?> VehicleTransferAsync(OcrReader ocr, Scene s, Func<string?, bool> rule)
    {
        if (StashScreen.Single(s.Windows, rule) is not { } w || StashScreen.Overlapping(w, s.Windows) is not null)
        {
            return null;
        }
        var lines = await ocr.ReadLinesAsync(s.Frame, StashScreen.TransferZone(w, s.Frame.Width, s.Frame.Height), TextStyle.DarkText, 120, scale: 2);
        return StashScreen.TransferOf(w, lines) is { } b ? Center(b) : null;
    }

    // Clic sur le titre du stash (cible du Transfer), comme EngineStoreAsync. null = aucun clic.
    private static async Task<(int X, int Y)?> StashTitleAsync(OcrReader ocr, Scene s)
    {
        if (StashScreen.Single(s.Windows, StashScreen.IsStash) is not { } stash)
        {
            return null;
        }
        var lines = await ocr.ReadLinesAsync(s.Frame, StashScreen.TitleBand(stash, s.Frame.Width, s.Frame.Height), TextStyle.BrightText, 200, scale: 2);
        return StashScreen.Title(lines) is { } t ? Center(t) : null;
    }

    // Centre des pixels crème (la croix « X ») autour du point cliqué pour fermer.
    private static (int X, int Y)? CrossCenter(Frame f, (int X, int Y) p)
    {
        long sx = 0, sy = 0, n = 0;
        for (var y = Math.Max(0, p.Y - 45); y < Math.Min(f.Height, p.Y + 15); y++)
        {
            for (var x = Math.Max(0, p.X - 30); x < Math.Min(f.Width, p.X + 30); x++)
            {
                var i = (y * f.Width + x) * 4;
                if (f.Pixels[i + 2] > 215 && f.Pixels[i + 1] > 205 && f.Pixels[i] > 170)
                {
                    sx += x;
                    sy += y;
                    n++;
                }
            }
        }
        return n < 20 ? null : ((int)(sx / n), (int)(sy / n));
    }

    // Croix de fermeture (WindowFrames.CloseButton) : dans le losange de la croix, à 20 px au plus de son centre (|dx| + |dy|).
    private static void AssertClosesOn(Frame f, OpenWindow w, string where)
    {
        var p = WindowFrames.CloseButton(w);
        var c = CrossCenter(f, p);
        Assert.True(c is { } k && Math.Abs(k.X - p.X) + Math.Abs(k.Y - p.Y) <= 20, $"{where} : croix de {w.French} visée en {p}, croix vue en {c}");
    }

    // Toute la suite des gestes, sur une scène où sac, stash et un véhicule sont ouverts sans se chevaucher.
    private static async Task AssertFullDepositAsync(Sources src, Scene s, (int X, int Y) inv, (int X, int Y) stash, (int X, int Y) vehicle, bool goat, string where)
    {
        var ocr = src.Ocr;
        var inventory = StashScreen.Single(s.Windows, StashScreen.IsInventory);
        var st = StashScreen.Single(s.Windows, StashScreen.IsStash);
        Assert.True(inventory is not null && st is not null, $"{where} : {string.Join(", ", s.Windows.Select(w => w.French))}");
        Assert.Equal(new ScreenRect(inv.X, inv.Y, Inv.Width, Inv.Height), inventory!.Area);
        Assert.Equal(new ScreenRect(stash.X, stash.Y, Stash.Width, Stash.Height), st!.Area);
        Assert.All(s.Windows, w => Assert.Null(StashScreen.Overlapping(w, s.Windows)));
        Assert.All(s.Windows, w => Assert.True(StashScreen.IsDepositWindow(w), $"{where} : {w.French}"));

        // Titre du stash : clic dans son bandeau, au-dessus de son cadre.
        var title = await StashTitleAsync(ocr, s);
        Assert.NotNull(title);
        Assert.InRange(title!.Value.X, stash.X, stash.X + Stash.Width);
        Assert.InRange(title.Value.Y, stash.Y - 110, stash.Y);
        // Cible du Maj + clic du sac : le stash seul. La chèvre du 8/12 a le cadre jaune (cible) : le sac refuse alors, tant que
        // le clic sur le titre du stash ne l'a pas rendue grise (à voir en jeu).
        Assert.True(StashScreen.BagTargetIsStash(s.Windows) == !goat, where);

        // TRANSFER du véhicule : son bouton à lui, déplacé avec lui ; jamais dans le sac.
        var rule = goat ? (Func<string?, bool>)StashScreen.IsGoat : StashScreen.IsCart;
        var (origin, button) = goat ? (Goat, GoatTransfer) : (Cart, CartTransfer);
        var transfer = await VehicleTransferAsync(ocr, s, rule);
        Assert.NotNull(transfer);
        var expected = (button.X + vehicle.X - origin.X, button.Y + vehicle.Y - origin.Y);
        Assert.True(Math.Abs(transfer!.Value.X - expected.Item1) <= 3 && Math.Abs(transfer.Value.Y - expected.Item2) <= 3, $"{where} : TRANSFER en {transfer}, attendu {expected}");
        Assert.False(In(transfer.Value, inventory.Area), where);

        // Sac : forme reconnue, 5 premières cases pleines (comme le 21/12), case visée = case de la poche, déplacée avec la fenêtre.
        Assert.Null(BagGrid.CheckLayout(inventory, 25));
        Assert.Equal(Enumerable.Range(0, 25).Select(i => i < 5), BagGrid.Occupancy(s.Frame, inventory, 25));
        Assert.Empty(BagGrid.Mismatches(BagGrid.Occupancy(s.Frame, inventory, 25), Enumerable.Range(0, 25).Select(i => (bool?)(i < 5)).ToList()));
        for (var pocket = 0; pocket < 5; pocket++)
        {
            var cell = BagGrid.Cell(inventory, pocket, 25)!.Value;
            Assert.Equal((inv.X + 24 + pocket * 54, inv.Y + 107), (cell.X, cell.Y));
            Assert.True(BagGrid.IsOccupied(s.Frame, cell), $"{where} : case {pocket + 1}");
        }

        // Fermeture : croix de chaque fenêtre.
        foreach (var w in s.Windows)
        {
            AssertClosesOn(s.Frame, w, where);
        }
    }

    // Les trois fenêtres du 21/12 recopiées sur un fond de jeu, à leur place puis ailleurs ; la chèvre du 8/12 à la place du
    // chariot, puis avec lui.
    [Fact]
    public async Task EveryGestureFollowsTheRealWindowsWhereverTheyAre()
    {
        if (await LoadAsync() is not { } src)
        {
            return;
        }
        var layouts = new (string Name, (int X, int Y) Inv, (int X, int Y) Stash, (int X, int Y) Vehicle, bool Goat)[]
        {
            ("places du 21/12", (14, 121), (458, 293), (1517, 488), false),
            ("sac à droite, chariot à gauche", (1500, 200), (500, 400), (40, 300), false),
            ("stash en haut, chariot en bas à droite", (300, 150), (700, 150), (1530, 760), false),
            ("chèvre à droite en haut", (14, 121), (458, 293), (1450, 300), true),
            ("chèvre en bas à gauche", (1590, 300), (600, 150), (40, 880), true),
        };
        foreach (var (name, inv, stash, vehicle, goat) in layouts)
        {
            var f = Copy(src.Ground);
            Move(f, src.Depot, Inv, inv);
            Move(f, src.Depot, Stash, stash);
            if (goat)
            {
                Move(f, src.Goat, Goat, vehicle);
            }
            else
            {
                Move(f, src.Depot, Cart, vehicle);
            }
            await AssertFullDepositAsync(src, await SceneAsync(src.Ocr, f), inv, stash, vehicle, goat, name);
        }
    }

    // Chariot ET chèvre ouverts ensemble (chèvre à sa place du 8/12, sous le chariot) : chacun son bouton TRANSFER.
    [Fact]
    public async Task CartAndGoatTogetherEachKeepTheirOwnTransfer()
    {
        if (await LoadAsync() is not { } src)
        {
            return;
        }
        var f = Copy(src.Depot);
        Move(f, src.Goat, Goat, (Goat.X, Goat.Y));
        var s = await SceneAsync(src.Ocr, f);
        Assert.Equal(CartTransfer, await VehicleTransferAsync(src.Ocr, s, StashScreen.IsCart) is { } c ? (c.X, c.Y) : default);
        Assert.Equal(GoatTransfer, await VehicleTransferAsync(src.Ocr, s, StashScreen.IsGoat) is { } g ? (g.X, g.Y) : default);
        // Ni le chariot ni la chèvre ne sont la cible (cadre jaune) ? Ici la chèvre recopiée est jaune : le Maj + clic du sac
        // pourrait aller chez elle, donc le sac refuse.
        Assert.False(StashScreen.BagTargetIsStash(s.Windows));
    }

    // DÉFAUT TROUVÉ (22/12) : sac rangé SOUS le chariot, son bouton TRANSFER dépasse juste sous le chariot, dans la bande lue
    // (moitié basse + 40 px). L'ancienne règle prenait le TRANSFER le plus bas : celui du SAC (nourriture comprise).
    [Fact]
    public async Task BagUnderTheCartNeverLendsItsTransferButton()
    {
        if (await LoadAsync() is not { } src)
        {
            return;
        }
        var f = Copy(src.Ground);
        Move(f, src.Depot, Stash, (Stash.X, Stash.Y));
        Move(f, src.Depot, Inv, (1400, 250));
        Move(f, src.Depot, Cart, (Cart.X, Cart.Y));
        var s = await SceneAsync(src.Ocr, f);
        var cart = StashScreen.Single(s.Windows, StashScreen.IsCart);
        var inventory = StashScreen.Single(s.Windows, StashScreen.IsInventory);
        Assert.NotNull(cart);
        Assert.NotNull(inventory);
        var lines = await src.Ocr.ReadLinesAsync(f, StashScreen.TransferZone(cart!, f.Width, f.Height), TextStyle.DarkText, 120, scale: 2);
        // Le bouton du sac est bien lu dans la zone (c'est lui que l'ancienne règle prenait)...
        Assert.Contains(lines, l => l.Text.Contains("TRANSFER", StringComparison.Ordinal) && In(Center(l.Box), inventory!.Area) && !In(Center(l.Box), cart!.Area));
        // ...mais le bouton retenu est dans le cadre du chariot, et la fenêtre chevauchée bloque tout clic.
        Assert.True(StashScreen.TransferOf(cart!, lines) is { } b && In(Center(b), cart!.Area));
        Assert.Same(inventory, StashScreen.Overlapping(cart!, s.Windows));
        Assert.Null(await VehicleTransferAsync(src.Ocr, s, StashScreen.IsCart));
        // Le Maj + clic du sac refuse aussi (sac chevauché).
        Assert.NotNull(StashScreen.Overlapping(inventory!, s.Windows));
    }

    // Recouvrements partiels : la fenêtre du dessous n'est plus reconnue (morceau de cadre sans titre) ou elle est chevauchée :
    // aucun clic chez elle.
    [Fact]
    public async Task PartlyCoveredWindowsGetNoClick()
    {
        if (await LoadAsync() is not { } src)
        {
            return;
        }
        // Chèvre posée sur la moitié basse du chariot.
        var f = Copy(src.Ground);
        Move(f, src.Depot, Stash, (Stash.X, Stash.Y));
        Move(f, src.Depot, Inv, (Inv.X, Inv.Y));
        Move(f, src.Depot, Cart, (Cart.X, Cart.Y));
        Move(f, src.Goat, Goat, (1540, 640));
        var s = await SceneAsync(src.Ocr, f);
        Assert.Null(await VehicleTransferAsync(src.Ocr, s, StashScreen.IsCart));
        // La chèvre, dessus, garde SON bouton (déplacé avec elle).
        Assert.Equal((GoatTransfer.X + 1540 - Goat.X, GoatTransfer.Y + 640 - Goat.Y), await VehicleTransferAsync(src.Ocr, s, StashScreen.IsGoat));

        // Sac sur la moitié basse du chariot.
        f = Copy(src.Ground);
        Move(f, src.Depot, Stash, (Stash.X, Stash.Y));
        Move(f, src.Depot, Cart, (Cart.X, Cart.Y));
        Move(f, src.Depot, Inv, (1450, 600));
        s = await SceneAsync(src.Ocr, f);
        Assert.Null(await VehicleTransferAsync(src.Ocr, s, StashScreen.IsCart));

        // Stash posé sur le sac, en entier puis sur sa dernière colonne seulement : pas de Maj + clic dans le sac.
        foreach (var x in new[] { 60, 268 })
        {
            f = Copy(src.Ground);
            Move(f, src.Depot, Inv, (Inv.X, Inv.Y));
            Move(f, src.Depot, Cart, (Cart.X, Cart.Y));
            Move(f, src.Depot, Stash, (x, Stash.Y));
            s = await SceneAsync(src.Ocr, f);
            Assert.True(StashScreen.Single(s.Windows, StashScreen.IsInventory) is not { } inv || StashScreen.Overlapping(inv, s.Windows) is not null, $"stash en x = {x}");
        }
    }

    // Arrêts propres sur la vraie capture du 21/12 : écran ≠ serveur, case vide, fenêtre manquante, titre illisible.
    [Fact]
    public async Task StopsWithoutClickingWhenTheScreenDisagrees()
    {
        if (await LoadAsync() is not { } src)
        {
            return;
        }
        var s = await SceneAsync(src.Ocr, src.Depot);
        var inventory = StashScreen.Single(s.Windows, StashScreen.IsInventory)!;
        var screen = BagGrid.Occupancy(s.Frame, inventory, 25);
        // Serveur : une pile en case 6 que l'écran ne montre pas, ou case 1 vide alors qu'elle est pleine à l'écran.
        var server = Enumerable.Range(0, 25).Select(i => (bool?)(i < 5)).ToList();
        Assert.Equal([5], BagGrid.Mismatches(screen, server.Select((v, i) => i == 5 ? true : v).ToList()));
        Assert.Equal([0], BagGrid.Mismatches(screen, server.Select((v, i) => i == 0 ? false : v).ToList()));
        // Poche verrouillée (null) : pas comparée.
        Assert.Empty(BagGrid.Mismatches(screen, server.Select((v, i) => i == 5 ? null : v).ToList()));
        // Case vide visée (case 8, case de cargo) : vide à l'écran, donc aucun clic.
        Assert.False(BagGrid.IsOccupied(s.Frame, BagGrid.Cell(inventory, 7, 25)!.Value));
        Assert.False(BagGrid.IsOccupied(s.Frame, BagGrid.CargoCell(inventory)));
        // Grille d'une autre taille que le serveur (30 cases) : refus.
        Assert.NotNull(BagGrid.CheckLayout(inventory, 30));

        // Fenêtre manquante : sans stash (21/12, image 1) ni chariot (8/12), aucun titre ni Transfer.
        if (ReplayCaptures.Depot("1-loin-sans-contour") is { } far)
        {
            var noStash = await SceneAsync(src.Ocr, await ReplayCaptures.LoadAsync(far));
            Assert.Null(await StashTitleAsync(src.Ocr, noStash));
            Assert.False(StashScreen.BagTargetIsStash(noStash.Windows));
        }
        var goatOnly = await SceneAsync(src.Ocr, src.Goat);
        Assert.Null(await VehicleTransferAsync(src.Ocr, goatOnly, StashScreen.IsCart));
        Assert.Null(await StashTitleAsync(src.Ocr, goatOnly));

        // Titre illisible : texte « SETTLEMENT STASH » effacé (couleur du bandeau) : stash pas reconnu, aucun clic.
        var blank = Copy(src.Depot);
        var fill = (262 * blank.Width + 720) * 4;
        for (var y = 246; y < 278; y++)
        {
            for (var x = 724; x < 1098; x++)
            {
                Array.Copy(blank.Pixels, fill, blank.Pixels, (y * blank.Width + x) * 4, 4);
            }
        }
        var unread = await SceneAsync(src.Ocr, blank);
        Assert.Null(StashScreen.Single(unread.Windows, StashScreen.IsStash));
        Assert.Null(await StashTitleAsync(src.Ocr, unread));
        Assert.False(StashScreen.BagTargetIsStash(unread.Windows));
    }

    // Sur les vraies captures non retouchées, aucune fenêtre du dépôt n'est vue comme chevauchée (pas de refus pour rien),
    // et chaque croix visée est sur la croix de la fenêtre.
    [Theory]
    [InlineData(true, StashCapture)]
    [InlineData(true, "1-loin-sans-contour")]
    [InlineData(false, GoatCapture)]
    [InlineData(false, "20261208_analyse_ecran-inconnu_192539")]
    [InlineData(false, "20261129_analyse_ecran-inconnu_115024")]
    [InlineData(false, "20261129_analyse_ecran-inconnu_115148")]
    [InlineData(false, "20261129_analyse_ecran-inconnu_115330")]
    [InlineData(false, "20261129_analyse_ecran-inconnu_115447")]
    [InlineData(false, "20261129_analyse_ecran-inconnu_115548")]
    public async Task RealCapturesAreNotRefusedAndCloseOnTheCross(bool depot, string name)
    {
        if (OcrReader.TryCreate() is not { } ocr || (depot ? ReplayCaptures.Depot(name) : ReplayCaptures.Analyse(name)) is not { } path)
        {
            return;
        }
        var s = await SceneAsync(ocr, await ReplayCaptures.LoadAsync(path));
        var mine = s.Windows.Where(StashScreen.IsDepositWindow).ToList();
        Assert.NotEmpty(mine);
        foreach (var w in mine)
        {
            Assert.Null(StashScreen.Overlapping(w, s.Windows));
            AssertClosesOn(s.Frame, w, name);
        }
    }
}

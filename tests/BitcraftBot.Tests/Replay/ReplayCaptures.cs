using BitcraftBot.Perception.Capture;

namespace BitcraftBot.Tests.Replay;

// Captures réelles de Julien pour les tests de rejeu. Elles restent sur son PC, jamais dans Git (D-026) :
// - images/analyse/ (ignoré par « images/** » dans .gitignore) : images gardées par le bot pendant les essais ;
// - images/analyse/depot/ ou la variable BITCRAFT_CAPTURES_DEPOT : les 4 captures du Settlement Stash du 21/12
//   (1-loin-sans-contour, 2-loin-survole, 3-pres-survole, 4-fenetre-stash-ouverte).
// Capture absente (autre PC, intégration continue) : le test concerné ne vérifie rien et passe.
internal static class ReplayCaptures
{
    public static string AnalyseFolder => Path.Combine(HudReaderReferenceTests.FindRepoRoot(), "images", "analyse");

    public static string DepotFolder => Environment.GetEnvironmentVariable("BITCRAFT_CAPTURES_DEPOT") is { Length: > 0 } env
        ? env
        : Path.Combine(AnalyseFolder, "depot");

    // Chemin d'une image gardée par le bot (nom sans « .png »), ou null si elle n'est pas sur ce PC.
    public static string? Analyse(string name) => Existing(Path.Combine(AnalyseFolder, name + ".png"));

    public static string? Depot(string name) => Existing(Path.Combine(DepotFolder, name + ".png"));

    // Toutes les images gardées d'une catégorie (« ecran-connexion »…), triées par nom.
    public static IReadOnlyList<string> Category(string category) =>
        Directory.Exists(AnalyseFolder)
            ? Directory.GetFiles(AnalyseFolder, $"*_analyse_{category}_*.png").OrderBy(f => f, StringComparer.Ordinal).ToList()
            : [];

    // Les captures faites à la main par Julien font parfois 1 à 20 pixels de moins que 1920 × 1080 (bord de fenêtre) :
    // complétées en noir à droite et en bas, comme le test du sac (BagDepositTests).
    public static async Task<Frame> LoadAsync(string path)
    {
        var f = await FrameLoader.LoadAsync(path);
        return f.Width is >= 1900 and < 1920 && f.Height is >= 1060 and < 1080 ? Pad(f, 1920, 1080) : f;
    }

    public static Frame Pad(Frame f, int width, int height)
    {
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < Math.Min(height, f.Height); y++)
        {
            Array.Copy(f.Pixels, y * f.Stride, pixels, y * width * 4, Math.Min(width, f.Width) * 4);
        }
        return new Frame { Pixels = pixels, Width = width, Height = height, CapturedAt = f.CapturedAt, Source = new ScreenRect(0, 0, width, height) };
    }

    // L'image « points-arbres » est l'image de départ du premier coup, avec les points visés peints en magenta
    // (MainWindow.TreePoints : B 220, V 70, R 255). Pour rejouer la comparaison du bot, ces points sont repris de l'image
    // du survol : sinon l'écorce rouge sombre sous les points compterait comme un contour rouge apparu.
    public static Frame Unpaint(Frame painted, Frame look)
    {
        var pixels = (byte[])painted.Pixels.Clone();
        if (look.Pixels.Length == pixels.Length)
        {
            for (var i = 0; i + 3 < pixels.Length; i += 4)
            {
                if (pixels[i] == 220 && pixels[i + 1] == 70 && pixels[i + 2] == 255)
                {
                    (pixels[i], pixels[i + 1], pixels[i + 2]) = (look.Pixels[i], look.Pixels[i + 1], look.Pixels[i + 2]);
                }
            }
        }
        return new Frame { Pixels = pixels, Width = painted.Width, Height = painted.Height, CapturedAt = painted.CapturedAt, Source = painted.Source };
    }

    // Chemin complet aux séparateurs Windows (la lecture d'image de Windows refuse les « / »).
    private static string? Existing(string path) => File.Exists(path) ? Path.GetFullPath(path) : null;
}

using System.Text.Json;
using BitcraftBot.Perception.Capture;

namespace BitcraftBot.Perception.Screen;

// v0.5.0 (D-116, Julien 12/12 : « il faut que le bot apprenne ; il faut taguer, indexer ») : écrans que le bot ne
// reconnaît pas, classés par Julien. Le bot garde une empreinte de chaque image classée (48 × 27 couleurs moyennes) et
// reconnaît ensuite les écrans semblables.
// Sécurité : un écran appris donne un NOM, jamais le droit d'agir. « En jeu » se prouve seulement par les repères du HUD.
public sealed class ScreenCatalog
{
    public const int Columns = 48;
    public const int Rows = 27;

    public const string WelcomeCategory = "Accueil ou titre";

    // Catégories proposées à Julien (il peut aussi en écrire une autre).
    public static readonly string[] Categories =
    [
        WelcomeCategory, "Connexion", "Chargement", "File d'attente", "Reconnexion", "Mort", "Confirmation (oui / non)",
        "Dialogue avec un personnage", "Construction", "Carte", "Boutique ou menu plein écran", "Téléportation ou cinématique",
        "En jeu, interface cachée", "Autre programme sur le jeu",
    ];

    // Nombre d'exemples à partir duquel le bot cherche ce qu'ils ont en commun.
    private const int EnoughExamples = 3;
    private const int StableRange = 14;
    private const int MinStableCells = 60;
    private const int CellTolerance = 18;
    public const double SameImage = 0.92;
    private const double SameCategory = 0.95;

    public sealed record Example(string Category, string Print, DateTime LearnedAt);

    private readonly object _lock = new();
    private readonly List<(Example Example, byte[] Print)> _examples = [];

    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _examples.Count;
            }
        }
    }

    public void Learn(string category, byte[] print, DateTime at)
    {
        var name = category.Trim();
        if (name.Length == 0 || print.Length != Columns * Rows * 3)
        {
            return;
        }
        lock (_lock)
        {
            _examples.Add((new Example(name, Convert.ToBase64String(print), at), print));
        }
    }

    // Catégorie apprise la plus proche, ou null. Share : part des cases qui correspondent.
    public (string Category, double Share)? Recognize(byte[] print)
    {
        (string, double)? best = null;
        lock (_lock)
        {
            foreach (var group in _examples.GroupBy(e => e.Example.Category, StringComparer.OrdinalIgnoreCase))
            {
                var prints = group.Select(e => e.Print).ToList();
                // Image presque identique à un exemple.
                var share = prints.Max(p => Similarity(p, print));
                var ok = share >= SameImage;
                // Assez d'exemples : on compare seulement les parties qui ne changent jamais (l'interface, pas le paysage).
                if (!ok && prints.Count >= EnoughExamples && StableShare(prints, print) is { } stable && stable >= SameCategory)
                {
                    (share, ok) = (stable, true);
                }
                if (ok && (best is not { } b || share > b.Item2))
                {
                    best = (group.First().Example.Category, share);
                }
            }
        }
        return best;
    }

    private static double? StableShare(List<byte[]> prints, byte[] print)
    {
        int cells = 0, hits = 0;
        for (var c = 0; c < Columns * Rows; c++)
        {
            var stable = true;
            var near = true;
            for (var k = c * 3; k < c * 3 + 3 && stable; k++)
            {
                int min = 255, max = 0, sum = 0;
                foreach (var p in prints)
                {
                    min = Math.Min(min, p[k]);
                    max = Math.Max(max, p[k]);
                    sum += p[k];
                }
                stable = max - min <= StableRange;
                near &= Math.Abs(print[k] - sum / prints.Count) <= StableRange;
            }
            if (stable)
            {
                cells++;
                hits += near ? 1 : 0;
            }
        }
        return cells < MinStableCells ? null : hits / (double)cells;
    }

    public static double Similarity(byte[] a, byte[] b)
    {
        var hits = 0;
        for (var c = 0; c < a.Length; c += 3)
        {
            if (Math.Abs(a[c] - b[c]) <= CellTolerance && Math.Abs(a[c + 1] - b[c + 1]) <= CellTolerance && Math.Abs(a[c + 2] - b[c + 2]) <= CellTolerance)
            {
                hits++;
            }
        }
        return hits / (a.Length / 3.0);
    }

    // Empreinte : couleur moyenne de chaque case (36 points par case).
    public static byte[] Print(Frame frame)
    {
        var print = new byte[Columns * Rows * 3];
        for (var row = 0; row < Rows; row++)
        {
            for (var col = 0; col < Columns; col++)
            {
                int r = 0, g = 0, b = 0;
                for (var sy = 0; sy < 6; sy++)
                {
                    var y = (int)((row + (sy + 0.5) / 6) * frame.Height / Rows);
                    for (var sx = 0; sx < 6; sx++)
                    {
                        var i = (y * frame.Width + (int)((col + (sx + 0.5) / 6) * frame.Width / Columns)) * 4;
                        b += frame.Pixels[i];
                        g += frame.Pixels[i + 1];
                        r += frame.Pixels[i + 2];
                    }
                }
                var c = (row * Columns + col) * 3;
                print[c] = (byte)(r / 36);
                print[c + 1] = (byte)(g / 36);
                print[c + 2] = (byte)(b / 36);
            }
        }
        return print;
    }

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public void Save(string path)
    {
        List<Example> list;
        lock (_lock)
        {
            list = _examples.Select(e => e.Example).ToList();
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        // Écriture à côté puis remplacement : un arrêt au milieu ne perd pas ce qui est appris.
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(list, Json));
        File.Move(temp, path, overwrite: true);
    }

    public static ScreenCatalog Load(string path)
    {
        var catalog = new ScreenCatalog();
        if (!File.Exists(path))
        {
            return catalog;
        }
        foreach (var e in JsonSerializer.Deserialize<List<Example>>(File.ReadAllText(path)) ?? [])
        {
            catalog.Learn(e.Category, Convert.FromBase64String(e.Print), e.LearnedAt);
        }
        return catalog;
    }
}

using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Forme d'un repère de la carte : arbre que le bot coupera (rond plein cerclé de blanc), à vérifier sur place ou d'un autre palier
// (rond plein), écarté (anneau vide), bâtiment (carré).
public enum NightDotShape : byte { Cuttable, Plain, Refused, Square }

// Repère à dessiner : centre cartésien du jeu, rayon en cases, couleur 0xRRGGBB, plus petite taille de case (pixels) où il est montré.
public readonly record struct NightDot(float X, float Y, float Radius, uint Rgb, NightDotShape Shape, float MinCell = 0);

// Fond de la carte de l'onglet Nuit, un tableau par information (colonne = est, ligne = nord). Ne change plus une fois construit :
// lu par le fil de calcul pendant que l'interface continue.
public sealed class NightCells
{
    // Voisines d'une case dans l'ordre des directions : E, NE, NO, O, SO, SE (l'opposée de k est k + 3).
    public const int Directions = 6;

    private readonly uint[] _ground;
    private readonly byte[] _red;

    public NightCells((int E, int N) home, int radius, Func<(int E, int N), uint> color, Func<int, int, (short Elevation, short Water)?> terrain)
    {
        (Home, Radius) = (home, radius);
        Size = 2 * radius + 5;
        (E0, N0) = (home.E - radius - 2, home.N - radius - 2);
        _ground = new uint[Size * Size];
        _red = new byte[Size * Size];
        var heights = new (short Elevation, short Water)?[Size * Size];
        for (var i = 0; i < _ground.Length; i++)
        {
            var c = CellAt(i);
            if (InRange(c))
            {
                _ground[i] = color(c) | 0xFF000000u;
                heights[i] = terrain(c.E, c.N);
            }
        }
        // Bord commun de deux cases où le chariot ne passe pas (relief connu des deux côtés). Deux cases d'eau profonde : pas de
        // trait (le lac entier serait rouge), seul son bord l'est.
        for (var i = 0; i < _ground.Length; i++)
        {
            if (heights[i] is not { } a)
            {
                continue;
            }
            var c = CellAt(i);
            for (var k = 0; k < 3; k++)
            {
                var j = IndexOf(Neighbor(c, k));
                if (j >= 0 && heights[j] is { } b && CartPass.Between(a, b) == false && !(Deep(a) && Deep(b)))
                {
                    _red[i] |= (byte)(1 << k);
                    _red[j] |= (byte)(1 << (k + 3));
                }
            }
        }
    }

    public (int E, int N) Home { get; }

    public int Radius { get; }

    internal int Size { get; }

    internal int E0 { get; }

    internal int N0 { get; }

    internal ReadOnlySpan<uint> Ground => _ground;

    internal ReadOnlySpan<byte> Red => _red;

    // Bord rouge entre une case et sa voisine dans la direction k (tests).
    public bool IsRed((int E, int N) c, int k) => IndexOf(c) is >= 0 and var i && (_red[i] >> k & 1) != 0;

    public static (int E, int N) Neighbor((int E, int N) c, int k)
    {
        var odd = c.N & 1;
        return k switch
        {
            0 => (c.E + 1, c.N),
            1 => (c.E + odd, c.N + 1),
            2 => (c.E + odd - 1, c.N + 1),
            3 => (c.E - 1, c.N),
            4 => (c.E + odd - 1, c.N - 1),
            _ => (c.E + odd, c.N - 1),
        };
    }

    private (int E, int N) CellAt(int i) => (E0 + i % Size, N0 + i / Size);

    // -1 : hors de la carte.
    internal int IndexOf((int E, int N) c)
    {
        int x = c.E - E0, y = c.N - N0;
        return x < 0 || y < 0 || x >= Size || y >= Size ? -1 : y * Size + x;
    }

    private bool InRange((int E, int N) c)
    {
        var (e, n) = PathCheck.CenterOf(c.E, c.N);
        var (he, hn) = PathCheck.CenterOf(Home.E, Home.N);
        var dy = (n - hn) * NightRaster.Row;
        return (e - he) * (e - he) + dy * dy <= (double)Radius * Radius;
    }

    private static bool Deep((short Elevation, short Water) t) => t.Water - t.Elevation > CartPass.MaxWater;

    // Une valeur par case : bit 7 = case de l'ensemble, bits 0 à 5 = bord de l'ensemble dans cette direction.
    internal byte[] Mask(IEnumerable<(int E, int N)> cells)
    {
        var mask = new byte[Size * Size];
        var inside = new List<((int E, int N) Cell, int Index)>();
        foreach (var c in cells)
        {
            if (IndexOf(c) is >= 0 and var i && _ground[i] != 0)
            {
                mask[i] = 0x80;
                inside.Add((c, i));
            }
        }
        foreach (var (c, i) in inside)
        {
            for (var k = 0; k < Directions; k++)
            {
                if (IndexOf(Neighbor(c, k)) is not (>= 0 and var j) || (mask[j] & 0x80) == 0)
                {
                    mask[i] |= (byte)(1 << k);
                }
            }
        }
        return mask;
    }
}

// Tout ce qui est peint dans l'image de la carte. Immuable.
public sealed class NightScene(NightCells cells, IEnumerable<(int E, int N)> claimed, IEnumerable<(int E, int N)> paved,
    IEnumerable<(int E, int N)> threatened, IReadOnlySet<(int E, int N)> selected, IReadOnlyList<NightDot> dots)
{
    public NightCells Cells => cells;

    // Sélection peinte dans l'image : la fenêtre montre à part les cases changées depuis.
    public IReadOnlySet<(int E, int N)> Selected => selected;

    internal byte[] Claimed { get; } = cells.Mask(claimed);

    internal byte[] Paved { get; } = cells.Mask(paved);

    // Cases où un ennemi vu peut venir.
    internal byte[] Threatened { get; } = cells.Mask(threatened);

    internal byte[] Chosen { get; } = cells.Mask(selected);

    internal IReadOnlyList<NightDot> Dots => dots;
}

// 26/12 (Julien : « 2 fps ») : la carte était redessinée en entier (des dizaines de milliers de traits et de ronds) à chaque
// mouvement de la souris. Elle est maintenant peinte pixel par pixel dans une image un peu plus grande que la vue, HORS du fil de
// l'interface ; déplacer la carte ne fait que glisser cette image. Règle pure, sans fenêtre : testée partout.
public static class NightRaster
{
    public static readonly double Row = Math.Sqrt(3) / 2;

    public const uint Background = 0xFF10141A;
    private const uint RedLine = 0xF03C32;
    private const uint ClaimLine = 0xECC85A;
    private const uint ClaimFill = 0xECD68C;
    private const uint PavedFill = 0xBEA87A;
    private const uint Chosen = 0xFFFFFF;
    private const uint Dark = 0x080A0E;

    // Directions des 3 premières voisines (E, NE, NO) ; les 3 autres sont leurs opposées.
    private static readonly double[] DirX = [1, 0.5, -0.5];
    private static readonly double[] DirY = [0, Math.Sqrt(3) / 2, Math.Sqrt(3) / 2];

    // Peint « px » (w × h, ARGB opaque, nord en haut) : le centre de l'image est le point (viewX, viewY), une case fait « cell » pixels.
    // scale : pixels de l'écran par unité de la fenêtre (1 à 100 %), pour garder la largeur des traits.
    public static void Render(NightScene scene, double viewX, double viewY, double cell, double scale, uint[] px, int w, int h, int threads)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(px.Length, w * h);
        var bands = Math.Max(1, threads);
        Parallel.For(0, bands, new ParallelOptions { MaxDegreeOfParallelism = bands }, b =>
        {
            int from = h * b / bands, to = h * (b + 1) / bands;
            for (var j = from; j < to; j++)
            {
                RenderRow(scene, viewX, viewY, cell, scale, px.AsSpan(j * w, w), j, h);
            }
            foreach (var d in scene.Dots)
            {
                DrawDot(d, viewX, viewY, cell, scale, px, w, h, from, to);
            }
        });
    }

    private static void RenderRow(NightScene scene, double viewX, double viewY, double cell, double scale, Span<uint> row, int j, int h)
    {
        var cells = scene.Cells;
        var ground = cells.Ground;
        var red = cells.Red;
        var size = cells.Size;
        var dip = cell / scale;
        // Demi-largeurs des traits (pixels) : rouge, colonie, sélection.
        var redHalf = (dip >= 10 ? 1.25 : dip >= 5 ? 0.75 : 0.5) * scale;
        var claimHalf = (dip >= 5 ? 1.0 : 0.6) * scale;
        var gridAlpha = dip >= 14 ? 55 : 0;
        var chosenWidth = (dip >= 10 ? 2.5 : 1.0) * scale;
        var chosenFrom = dip >= 10 ? redHalf : 0;
        // En dessous : le pixel est au milieu de sa case, aucun trait ne le touche.
        var near = Math.Max(chosenFrom + chosenWidth, Math.Max(redHalf, claimHalf)) + 1;

        var y = viewY - (j + 0.5 - h / 2.0) / cell;
        var low = (int)Math.Floor(y / Row);
        double dyLow = y - low * Row, dyHigh = dyLow - Row;
        double offLow = (low & 1) == 1 ? 0.5 : 0, offHigh = 0.5 - offLow;
        for (var i = 0; i < row.Length; i++)
        {
            var x = viewX + (i + 0.5 - row.Length / 2.0) / cell;
            // Case hexagonale : le centre le plus proche, sur la rangée du dessous ou du dessus.
            double eLow = Math.Floor(x - offLow + 0.5), eHigh = Math.Floor(x - offHigh + 0.5);
            double dxLow = x - offLow - eLow, dxHigh = x - offHigh - eHigh;
            var down = dxLow * dxLow + dyLow * dyLow <= dxHigh * dxHigh + dyHigh * dyHigh;
            var (dx, dy) = down ? (dxLow, dyLow) : (dxHigh, dyHigh);
            int cx = (int)(down ? eLow : eHigh) - cells.E0, cy = (down ? low : low + 1) - cells.N0;
            if (cx < 0 || cy < 0 || cx >= size || cy >= size || ground[cy * size + cx] is 0)
            {
                row[i] = Background;
                continue;
            }
            var at = cy * size + cx;
            var c = ground[at];
            byte claimed = scene.Claimed[at], chosen = scene.Chosen[at];
            if (scene.Paved[at] != 0)
            {
                c = Mix(c, PavedFill, 170);
            }
            if (claimed != 0)
            {
                c = Mix(c, ClaimFill, 34);
            }
            if (scene.Threatened[at] != 0)
            {
                c = Mix(c, RedLine, 60);
            }
            if (chosen != 0)
            {
                c = Mix(c, Chosen, 70);
            }
            int redness = 0, claim = 0, choice = 0, grid = 0;
            for (var k = 0; k < 3; k++)
            {
                var dot = dx * DirX[k] + dy * DirY[k];
                var side = dot >= 0 ? k : k + 3;
                var gap = (0.5 - Math.Abs(dot)) * cell;
                if (gap >= near)
                {
                    continue;
                }
                if (gridAlpha > 0)
                {
                    grid = Math.Max(grid, (int)(gridAlpha * Cover(0.5 * scale - gap)));
                }
                if ((red[at] >> side & 1) != 0)
                {
                    redness = Math.Max(redness, (int)(255 * Cover(redHalf - gap)));
                }
                if ((claimed >> side & 1) != 0)
                {
                    claim = Math.Max(claim, (int)(235 * Cover(2 * claimHalf - gap)));
                }
                if ((chosen >> side & 1) != 0)
                {
                    // À l'intérieur du bord : le trait rouge reste visible entre deux cases.
                    choice = Math.Max(choice, (int)(255 * Math.Min(Cover(chosenFrom + chosenWidth - gap), Cover(gap - chosenFrom))));
                }
            }
            c = grid > 0 ? Mix(c, 0, grid) : c;
            c = redness > 0 ? Mix(c, RedLine, redness) : c;
            c = claim > 0 ? Mix(c, ClaimLine, claim) : c;
            row[i] = choice > 0 ? Mix(c, Chosen, choice) : c;
        }
    }

    private static void DrawDot(in NightDot d, double viewX, double viewY, double cell, double scale, uint[] px, int w, int h, int from, int to)
    {
        var dip = cell / scale;
        if (dip < d.MinCell || dip < 3)
        {
            return;
        }
        double x = (d.X - viewX) * cell + w / 2.0, y = (viewY - d.Y) * cell + h / 2.0;
        var r = d.Shape == NightDotShape.Square ? Math.Clamp(d.Radius * dip, 2.5, 7) * scale : d.Radius * cell;
        var fine = dip >= 10;
        var rim = !fine ? 0 : (d.Shape == NightDotShape.Cuttable ? 2 : 1) * scale;
        var reach = r + rim + 1;
        int y0 = Math.Max(from, (int)Math.Floor(y - reach)), y1 = Math.Min(to - 1, (int)Math.Ceiling(y + reach));
        int x0 = Math.Max(0, (int)Math.Floor(x - reach)), x1 = Math.Min(w - 1, (int)Math.Ceiling(x + reach));
        if (y0 > y1 || x0 > x1)
        {
            return;
        }
        // Écarté : anneau vide de la couleur du palier ; de loin, trop petit pour un anneau, rond pâle.
        var hole = d.Shape == NightDotShape.Refused && fine ? r - Math.Max(1.5 * scale, r * 0.3) : -1;
        var strength = d.Shape == NightDotShape.Refused && !fine ? 120 : 255;
        var rimColor = d.Shape == NightDotShape.Cuttable ? Chosen : Dark;
        for (var j = y0; j <= y1; j++)
        {
            for (var i = x0; i <= x1; i++)
            {
                double dx = i + 0.5 - x, dy = j + 0.5 - y;
                var dist = d.Shape == NightDotShape.Square ? Math.Max(Math.Abs(dx), Math.Abs(dy)) : Math.Sqrt(dx * dx + dy * dy);
                if (dist >= reach)
                {
                    continue;
                }
                ref var p = ref px[j * w + i];
                if (rim > 0)
                {
                    p = Mix(p, rimColor, (int)(230 * Math.Min(Cover(r + rim - dist), Cover(dist - r))));
                }
                p = Mix(p, d.Rgb, (int)(strength * Math.Min(Cover(r - dist), hole > 0 ? Cover(dist - hole) : 1)));
            }
        }
    }

    // Part du pixel couverte (bord adouci) : 1 à un demi-pixel à l'intérieur, 0 à un demi-pixel à l'extérieur.
    private static double Cover(double inside) => Math.Clamp(inside + 0.5, 0, 1);

    private static uint Mix(uint under, uint over, int alpha)
    {
        if (alpha <= 0)
        {
            return under;
        }
        if (alpha >= 255)
        {
            return 0xFF000000u | over;
        }
        var a = (uint)alpha;
        var rb = ((under & 0xFF00FF) * (255 - a) + (over & 0xFF00FF) * a + 0x800080) >> 8 & 0xFF00FF;
        var g = ((under & 0x00FF00) * (255 - a) + (over & 0x00FF00) * a + 0x008000) >> 8 & 0x00FF00;
        return 0xFF000000u | rb | g;
    }
}

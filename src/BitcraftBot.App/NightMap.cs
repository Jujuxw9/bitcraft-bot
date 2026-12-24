using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// 24/12 (Julien) : carte de l'onglet Nuit. Grandes cases du jeu autour du stash (nord en haut, est à droite), relief lu,
// arbres par palier, cases choisies pour la coupe, trait rouge entre deux cases où le chariot ne passe pas (CartPass).
// Clic gauche (glisser) : choisir ; clic droit : retirer ; molette : zoom ; Ctrl + glisser ou bouton du milieu : déplacer.
// Une case au relief pas lu est grise et n'a jamais de trait : rien n'est montré comme passable sans preuve.
public sealed class NightMap : FrameworkElement
{
    // Cases montrées et choisissables : à ce rayon du stash au plus (la portée d'un trajet du bot est de 150 cases).
    public const int Radius = 145;

    private static readonly double Row = ResourceMap.RowFactor;
    private static readonly Brush Background = Frozen(Color.FromRgb(0x14, 0x18, 0x1E));
    private static readonly Pen RedPen = FrozenPen(Color.FromRgb(235, 64, 52), 2);
    private static readonly Pen EnemyPen = FrozenPen(Color.FromArgb(160, 235, 64, 52), 1.5);
    private static readonly Brush EnemyBrush = Frozen(Color.FromRgb(235, 64, 52));
    private static readonly Brush StashBrush = Frozen(Color.FromRgb(210, 182, 93));
    private static readonly Brush PlayerBrush = Frozen(Color.FromRgb(95, 168, 224));
    private static readonly Pen DarkPen = FrozenPen(Color.FromArgb(220, 10, 12, 16), 1);
    private static readonly Pen HoverPen = FrozenPen(Colors.White, 1.5);
    private static readonly Typeface Font = new("Segoe UI");

    public static readonly Color UnknownColor = Color.FromRgb(0x2A, 0x2D, 0x33);
    public static readonly Color DeepWaterColor = Color.FromRgb(0x1E, 0x3A, 0x5F);
    public static readonly Color ShallowColor = Color.FromRgb(0x35, 0x68, 0x94);
    public static readonly Color LandColor = Color.FromRgb(0x4A, 0x58, 0x3A);
    public static readonly Color CuttableColor = Color.FromRgb(0x4C, 0xD9, 0x64);
    public static readonly Color RefusedColor = Color.FromRgb(0xE0, 0x9A, 0x30);
    public static readonly Color CheckColor = Color.FromRgb(0xE8, 0xE0, 0x60);
    public static readonly Color SelectedColor = Color.FromRgb(0x3A, 0xA0, 0xFF);

    private (int E, int N) _home;
    private Func<int, int, (short Elevation, short Water)?> _terrain = (_, _) => null;
    private IReadOnlyDictionary<(int E, int N), NightTree> _trees = new Dictionary<(int E, int N), NightTree>();
    private IReadOnlySet<(int E, int N)> _selected = new HashSet<(int E, int N)>();
    private IReadOnlyList<ServerPosition> _enemies = [];
    private ServerPosition? _player;
    private double _dangerRadius = 15;
    private int _tier = 4;
    private WriteableBitmap? _image;
    private List<(double X1, double Y1, double X2, double Y2)> _red = [];

    // Vue : case au centre (coordonnées de l'écran du jeu) et taille d'une case en pixels.
    private double _viewE;
    private double _viewN;
    private double _cell = 4;
    private (int E, int N)? _hover;
    private Point? _panFrom;
    private bool? _painting;

    public NightMap()
    {
        ClipToBounds = true;
        Focusable = true;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
    }

    // Rayon du pinceau en cases (0 : une case, 1 : 7 cases, 2 : 19 cases).
    public int BrushSize { get; set; } = 1;

    // Cases ajoutées (true) ou retirées (false) d'un coup de pinceau.
    public event Action<IReadOnlyCollection<(int E, int N)>, bool>? Painted;

    public event Action<(int E, int N)?>? HoverChanged;

    // Coup de pinceau fini (souris relâchée) : moment d'enregistrer et de recompter.
    public event Action? PaintEnded;

    // Sélection changée pendant un coup de pinceau : seule l'image est refaite.
    public void SetSelection(IReadOnlySet<(int E, int N)> selected)
    {
        _selected = selected;
        Rebuild();
    }

    public (int E, int N) Home => _home;

    public (short Elevation, short Water)? GroundAt((int E, int N) c) => _terrain(c.E, c.N);

    public NightTree? TreeAt((int E, int N) c) => _trees.GetValueOrDefault(c);

    public bool CanPaint((int E, int N) c) => Distance(c, _home) <= Radius;

    // Nouveau relief (rarement) : image et traits rouges refaits.
    public void SetGround(ServerPosition stash, Func<int, int, (short Elevation, short Water)?> terrain)
    {
        var home = PathCheck.CellOf(stash.ScreenEast, stash.ScreenNorth);
        if (home != _home)
        {
            (_viewE, _viewN) = PathCheck.CenterOf(home.E, home.N);
        }
        _home = home;
        _terrain = terrain;
        _red = RedEdges();
        Rebuild();
    }

    public void SetContent(int tier, IReadOnlyDictionary<(int E, int N), NightTree> trees, IReadOnlySet<(int E, int N)> selected,
        IReadOnlyList<ServerPosition> enemies, ServerPosition? player, double dangerRadius)
    {
        _tier = tier;
        _trees = trees;
        _selected = selected;
        _enemies = enemies;
        _player = player;
        _dangerRadius = dangerRadius;
        Rebuild();
    }

    public void Recenter()
    {
        (_viewE, _viewN) = PathCheck.CenterOf(_home.E, _home.N);
        _cell = 4;
        InvalidateVisual();
    }

    // Vue sur un point (coordonnées de l'écran du jeu), case de « cell » pixels.
    public void ZoomTo(double cell, double east, double north)
    {
        (_cell, _viewE, _viewN) = (Math.Clamp(cell, 1.5, 40), east, north);
        InvalidateVisual();
    }

    // Une case par pixel en hauteur, deux en largeur (les rangées impaires sont décalées d'une demi-case vers l'est).
    private int Width2 => 2 * (2 * Radius + 1) + 1;

    private int Height1 => 2 * Radius + 1;

    private void Rebuild()
    {
        int w = Width2, h = Height1;
        var px = new byte[w * h * 4];
        var e0 = _terrain(_home.E, _home.N)?.Elevation ?? 0;
        for (var y = 0; y < h; y++)
        {
            var n = _home.N + Radius - y;
            var shift = (n & 1) == 0 ? 0 : 1;
            for (var i = 0; i <= 2 * Radius; i++)
            {
                var c = (E: _home.E - Radius + i, N: n);
                if (!CanPaint(c))
                {
                    continue;
                }
                var color = CellColor(c, e0);
                for (var k = 0; k < 2; k++)
                {
                    var o = (y * w + 2 * i + shift + k) * 4;
                    px[o] = color.B;
                    px[o + 1] = color.G;
                    px[o + 2] = color.R;
                    px[o + 3] = 255;
                }
            }
        }
        _image = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgra32, null);
        _image.WritePixels(new Int32Rect(0, 0, w, h), px, w * 4, 0);
        InvalidateVisual();
    }

    private Color CellColor((int E, int N) c, short e0)
    {
        Color color;
        if (_terrain(c.E, c.N) is not { } g)
        {
            color = UnknownColor;
        }
        else if (g.Water - g.Elevation >= PathCheck.SwimDepth)
        {
            color = DeepWaterColor;
        }
        else if (g.Water > g.Elevation)
        {
            color = ShallowColor;
        }
        else
        {
            var f = 1 + Math.Clamp(g.Elevation - e0, -40, 40) / 80.0;
            color = Color.FromRgb(Scale(LandColor.R, f), Scale(LandColor.G, f), Scale(LandColor.B, f));
        }
        if (_trees.TryGetValue(c, out var t) && t.Tier == _tier && t.Verdict is { } v)
        {
            color = v is TreeVerdict.Kept or TreeVerdict.KeptUnread ? CuttableColor : v == TreeVerdict.CheckOnSite ? CheckColor : RefusedColor;
        }
        return _selected.Contains(c) ? Mix(color, SelectedColor, 0.7) : color;
    }

    private static byte Scale(byte v, double f) => (byte)Math.Clamp(v * f, 0, 255);

    private static Color Mix(Color a, Color b, double t) =>
        Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    // Bords entre deux cases voisines connues où le chariot ne passe pas, en coordonnées du jeu (est, nord).
    private List<(double, double, double, double)> RedEdges()
    {
        var list = new List<(double, double, double, double)>();
        for (var n = _home.N - Radius; n <= _home.N + Radius; n++)
        {
            for (var e = _home.E - Radius; e <= _home.E + Radius; e++)
            {
                if (!CanPaint((e, n)) || _terrain(e, n) is not { } here)
                {
                    continue;
                }
                var (ce, _) = PathCheck.CenterOf(e, n);
                foreach (var (ne, nn) in new[] { (e + 1, n) }.Concat(HexPathfinder.Neighbors(e, n).Where(x => x.N == n + 1)))
                {
                    if (CartPass.Between(here, _terrain(ne, nn)) != false)
                    {
                        continue;
                    }
                    if (nn == n)
                    {
                        list.Add((ce + 0.5, n - 0.5, ce + 0.5, n + 0.5));
                    }
                    else
                    {
                        var (oe, _) = PathCheck.CenterOf(ne, nn);
                        list.Add((Math.Max(ce, oe) - 0.5, n + 0.5, Math.Min(ce, oe) + 0.5, n + 0.5));
                    }
                }
            }
        }
        return list;
    }

    private static double Distance((int E, int N) a, (int E, int N) b)
    {
        var (ae, an) = PathCheck.CenterOf(a.E, a.N);
        var (be, bn) = PathCheck.CenterOf(b.E, b.N);
        return Math.Sqrt((ae - be) * (ae - be) + (an - bn) * (an - bn) * Row * Row);
    }

    private Point ToScreen(double east, double north) =>
        new((east - _viewE) * _cell + ActualWidth / 2, -(north - _viewN) * _cell * Row + ActualHeight / 2);

    private (int E, int N) CellAt(Point p)
    {
        var north = _viewN - (p.Y - ActualHeight / 2) / (_cell * Row);
        var n = (int)Math.Round(north, MidpointRounding.AwayFromZero);
        var east = _viewE + (p.X - ActualWidth / 2) / _cell - ((n & 1) == 0 ? 0 : 0.5);
        return ((int)Math.Round(east, MidpointRounding.AwayFromZero), n);
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Background, null, new Rect(0, 0, ActualWidth, ActualHeight));
        if (_image is null)
        {
            return;
        }
        var topLeft = ToScreen(_home.E - Radius - 0.5, _home.N + Radius + 0.5);
        dc.DrawImage(_image, new Rect(topLeft.X, topLeft.Y, Width2 / 2.0 * _cell, Height1 * _cell * Row));

        var view = new Rect(-20, -20, ActualWidth + 40, ActualHeight + 40);
        if (_cell >= 3)
        {
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                foreach (var (x1, y1, x2, y2) in _red)
                {
                    var a = ToScreen(x1, y1);
                    if (!view.Contains(a))
                    {
                        continue;
                    }
                    g.BeginFigure(a, false, false);
                    g.LineTo(ToScreen(x2, y2), true, false);
                }
            }
            geo.Freeze();
            dc.DrawGeometry(null, _cell >= 8 ? RedPen : new Pen(RedPen.Brush, 1), geo);
        }

        // Arbres des autres paliers (point) et palier de chaque arbre (chiffre) quand la case est assez grande.
        if (_cell >= 6)
        {
            foreach (var (c, t) in _trees)
            {
                var (e, n) = PathCheck.CenterOf(c.E, c.N);
                var p = ToScreen(e, n);
                if (!view.Contains(p))
                {
                    continue;
                }
                if (_cell >= 14)
                {
                    var text = new FormattedText($"T{t.Tier}", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                        Font, Math.Min(12, _cell * 0.55), t.Tier == _tier ? Brushes.Black : TierColors.Of(t.Tier), 1.0);
                    dc.DrawText(text, new Point(p.X - text.Width / 2, p.Y - text.Height / 2));
                }
                else if (t.Tier != _tier)
                {
                    dc.DrawEllipse(TierColors.Of(t.Tier), DarkPen, p, _cell * 0.18, _cell * 0.18);
                }
            }
        }

        foreach (var foe in _enemies)
        {
            var p = ToScreen(foe.ScreenEast, foe.ScreenNorth);
            dc.DrawEllipse(null, EnemyPen, p, _dangerRadius * _cell, _dangerRadius * _cell * Row);
            dc.DrawEllipse(EnemyBrush, DarkPen, p, 5, 5);
        }
        var stash = ToScreen(PathCheck.CenterOf(_home.E, _home.N).East, _home.N);
        dc.DrawRectangle(StashBrush, DarkPen, new Rect(stash.X - 6, stash.Y - 6, 12, 12));
        if (_player is { } me)
        {
            dc.DrawEllipse(PlayerBrush, DarkPen, ToScreen(me.ScreenEast, me.ScreenNorth), 6, 6);
        }
        if (_hover is { } h && _cell >= 4)
        {
            var (he, hn) = PathCheck.CenterOf(h.E, h.N);
            var a = ToScreen(he - 0.5 - BrushSize, hn + 0.5 + BrushSize);
            var b = ToScreen(he + 0.5 + BrushSize, hn - 0.5 - BrushSize);
            dc.DrawRectangle(null, HoverPen, new Rect(a, b));
        }
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        var p = e.GetPosition(this);
        var before = (E: _viewE + (p.X - ActualWidth / 2) / _cell, N: _viewN - (p.Y - ActualHeight / 2) / (_cell * Row));
        _cell = Math.Clamp(_cell * (e.Delta > 0 ? 1.25 : 0.8), 1.5, 40);
        _viewE = before.E - (p.X - ActualWidth / 2) / _cell;
        _viewN = before.N + (p.Y - ActualHeight / 2) / (_cell * Row);
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        Focus();
        var p = e.GetPosition(this);
        if (e.ChangedButton == MouseButton.Middle || e.ChangedButton == MouseButton.Left && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            _panFrom = p;
        }
        else if (e.ChangedButton is MouseButton.Left or MouseButton.Right)
        {
            _painting = e.ChangedButton == MouseButton.Left;
            Paint(CellAt(p));
        }
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        if (_panFrom is { } from)
        {
            _viewE -= (p.X - from.X) / _cell;
            _viewN += (p.Y - from.Y) / (_cell * Row);
            _panFrom = p;
            InvalidateVisual();
        }
        var cell = CellAt(p);
        if (_painting is not null)
        {
            Paint(cell);
        }
        if (cell != _hover)
        {
            _hover = cell;
            HoverChanged?.Invoke(cell);
            InvalidateVisual();
        }
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        _panFrom = null;
        if (_painting is not null)
        {
            _painting = null;
            PaintEnded?.Invoke();
        }
        ReleaseMouseCapture();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        _hover = null;
        HoverChanged?.Invoke(null);
        InvalidateVisual();
    }

    private void Paint((int E, int N) center)
    {
        if (_painting is not { } add)
        {
            return;
        }
        var cells = new HashSet<(int E, int N)> { center };
        for (var r = 0; r < BrushSize; r++)
        {
            cells.UnionWith(cells.SelectMany(c => HexPathfinder.Neighbors(c.E, c.N)).ToList());
        }
        var changed = cells.Where(c => CanPaint(c) && _selected.Contains(c) != add).ToList();
        if (changed.Count > 0)
        {
            Painted?.Invoke(changed, add);
        }
    }

    private static Brush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private static Pen FrozenPen(Color c, double width)
    {
        var p = new Pen(Frozen(c), width);
        p.Freeze();
        return p;
    }
}

// Arbre montré dans une case : le plus intéressant de la case (palier choisi d'abord). Verdict : seulement pour le palier choisi.
public sealed record NightTree(int Tier, string Name, TreeVerdict? Verdict);

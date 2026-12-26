using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// 24/12 (Julien), V2 : carte de l'onglet Nuit. Grandes cases HEXAGONALES du relief (celles des coordonnées N et E, 7 petites
// cases chacune), couleurs officielles des biomes de la carte du jeu, ombre du relief, zones pas découvertes assombries
// (comme la carte du jeu), tous les arbres de chaque grande case, cases choisies, trait rouge sur le bord commun de deux
// cases où le chariot ne passe pas (CartPass), ennemis, colonies, objets posés, stash, personnage.
// Modes : Déplacer (glisser la carte), Choisir, Retirer (pinceau). Molette : zoom autour de la souris ; bouton du milieu :
// déplacer dans tous les modes. Une case au relief pas lu est grise et n'a jamais de trait : rien n'est passable sans preuve.
public sealed class NightMap : FrameworkElement
{
    // Cases montrées et choisissables : à ce rayon du stash au plus (la portée d'un trajet du bot est de 150 cases).
    public const int Radius = 145;

    // Taille d'une case dans l'image du fond (pixels) : les hexagones y sont exacts ; au-delà, contour dessiné case par case.
    private const int ImageCell = 9;
    private const double MinCell = 2;
    private const double MaxCell = 60;

    private static readonly double Row = Math.Sqrt(3) / 2;
    private static readonly double Side = 1 / Math.Sqrt(3);

    private static readonly Brush Background = Frozen(Color.FromRgb(0x10, 0x14, 0x1A));
    private static readonly Brush RedBrush = Frozen(Color.FromRgb(240, 60, 50));
    private static readonly Pen GridPen = FrozenPen(Color.FromArgb(55, 0, 0, 0), 1);
    private static readonly Brush SelectedFill = Frozen(Color.FromArgb(105, 58, 160, 255));
    private static readonly Pen SelectedPen = FrozenPen(Color.FromArgb(230, 90, 180, 255), 1);
    private static readonly Pen EnemyRing = FrozenPen(Color.FromArgb(170, 240, 60, 50), 1.5);
    private static readonly Brush EnemyBrush = Frozen(Color.FromRgb(240, 60, 50));
    private static readonly Brush StashBrush = Frozen(Color.FromRgb(210, 182, 93));
    private static readonly Brush PlayerBrush = Frozen(Color.FromRgb(95, 168, 224));
    private static readonly Brush ClaimBrush = Frozen(Color.FromRgb(236, 214, 140));
    private static readonly Brush PlacedBrush = Frozen(Color.FromRgb(200, 200, 210));
    private static readonly Pen DarkPen = FrozenPen(Color.FromArgb(230, 8, 10, 14), 1);
    private static readonly Pen HoverPen = FrozenPen(Colors.White, 1.5);
    private static readonly Brush LabelBack = Frozen(Color.FromArgb(200, 12, 16, 22));
    private static readonly Brush ClaimFill = Frozen(Color.FromArgb(34, 236, 214, 140));
    private static readonly Pen ClaimPen = FrozenPen(Color.FromArgb(235, 236, 200, 90), 2);
    private static readonly Brush PavedFill = Frozen(Color.FromArgb(170, 190, 168, 122));
    private static readonly Brush BuildingBrush = Frozen(Color.FromRgb(245, 238, 220));
    private static readonly Typeface Font = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    public static readonly Color CuttableColor = Color.FromRgb(0x4C, 0xD9, 0x64);
    public static readonly Color CheckColor = Color.FromRgb(0xE8, 0xE0, 0x60);
    public static readonly Color RefusedColor = Color.FromRgb(0xE0, 0x7A, 0x30);
    public static readonly Color SelectedColor = Color.FromRgb(0x3A, 0xA0, 0xFF);
    public static readonly Color UnknownColor = Color.FromRgb(0x18, 0x22, 0x2E);

    private (int E, int N) _home = PathCheck.CellOf(ZoneSettings.RiverwoodStash.ScreenEast, ZoneSettings.RiverwoodStash.ScreenNorth);
    private int _groundBuild;
    private NightGround _ground = NightGround.Empty;
    private IReadOnlyDictionary<(int E, int N), IReadOnlyList<NightTree>> _trees = new Dictionary<(int E, int N), IReadOnlyList<NightTree>>();
    private IReadOnlySet<(int E, int N)> _selected = new HashSet<(int E, int N)>();
    private IReadOnlyList<ServerPosition> _enemies = [];
    private IReadOnlyList<(string Name, ServerPosition At)> _claims = [];
    private IReadOnlyList<ServerPosition> _placed = [];
    private ServerPosition? _player;
    private double _dangerRadius = 15;
    private int _tier = 4;

    private IReadOnlySet<(int E, int N)> _claimed = new HashSet<(int E, int N)>();
    private IReadOnlySet<(int E, int N)> _paved = new HashSet<(int E, int N)>();
    private IReadOnlyList<(string Name, ServerPosition At)> _buildings = [];
    private Geometry? _claimArea;
    private Geometry? _claimEdges;
    private Geometry? _pavedArea;

    private BitmapSource? _image;
    private Geometry? _red;
    private Geometry? _selection;
    private readonly Dictionary<Color, Geometry> _treeDots = [];

    // Vue : point au centre (x = est, y = nord × √3/2 : coordonnées cartésiennes du jeu) et taille d'une case en pixels.
    private double _viewX;
    private double _viewY;
    private double _cell = 5;
    private (int E, int N)? _hover;
    private Point? _panFrom;
    private bool? _painting;

    public NightMap()
    {
        ClipToBounds = true;
        Focusable = true;
        // 26/12 : la vue s'ouvre sur le stash. Sans cela elle partait de N 0, E 0 et la carte restait noire jusqu'à « Recentrer »
        // (SetGround ne la déplace que si le stash change).
        Recenter();
    }

    public NightMapMode Mode { get; set; } = NightMapMode.Move;

    // Rayon du pinceau en cases (0 : une case, 1 : 7 cases, 2 : 19 cases).
    public int BrushSize { get; set; } = 1;

    // Cases ajoutées (true) ou retirées (false) d'un coup de pinceau.
    public event Action<IReadOnlyCollection<(int E, int N)>, bool>? Painted;

    // Coup de pinceau fini (souris relâchée) : moment d'enregistrer et de recompter.
    public event Action? PaintEnded;

    public event Action<(int E, int N)?>? HoverChanged;

    public (int E, int N) Home => _home;

    public NightGround Ground => _ground;

    public IReadOnlyList<NightTree> TreesAt((int E, int N) c) => _trees.TryGetValue(c, out var t) ? t : [];

    public bool IsClaimed((int E, int N) c) => _claimed.Contains(c);

    public bool IsPaved((int E, int N) c) => _paved.Contains(c);

    public IEnumerable<string> BuildingsAt((int E, int N) c) => _buildings.Where(b => CellOf(Fixed(b.At)) == c).Select(b => b.Name);

    // 24/12 : colonie (grandes cases qui ont au moins une petite case de colonie), chemins pavés, bâtiments, lus sur le serveur.
    public void SetBase(IReadOnlySet<(int E, int N)> claimed, IReadOnlySet<(int E, int N)> paved, IReadOnlyList<(string Name, ServerPosition At)> buildings)
    {
        (_claimed, _paved, _buildings) = (claimed, paved, buildings);
        _claimArea = Hexes(claimed);
        _pavedArea = Hexes(paved);
        // Bord de la colonie : côté commun d'une case de colonie et d'une voisine qui n'en est pas.
        var edges = new StreamGeometry();
        using (var g = edges.Open())
        {
            foreach (var c in claimed)
            {
                foreach (var o in HexPathfinder.Neighbors(c.E, c.N))
                {
                    if (!claimed.Contains(o))
                    {
                        Edge(g, c, o);
                    }
                }
            }
        }
        edges.Freeze();
        _claimEdges = edges;
        InvalidateVisual();
    }

    private static Geometry Hexes(IEnumerable<(int E, int N)> cells)
    {
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            foreach (var c in cells)
            {
                Hex(g, CenterOf(c), true);
            }
        }
        geo.Freeze();
        return geo;
    }

    // Côté commun de deux grandes cases voisines.
    private static void Edge(StreamGeometryContext g, (int E, int N) a, (int E, int N) b)
    {
        var (p, q) = (CenterOf(a), CenterOf(b));
        var mid = new Point((p.X + q.X) / 2, (p.Y + q.Y) / 2);
        var d = q - p;
        d.Normalize();
        var perp = new Vector(-d.Y, d.X) * (Side / 2);
        g.BeginFigure(mid + perp, false, false);
        g.LineTo(mid - perp, true, false);
    }

    public bool CanPaint((int E, int N) c) => InRange(c, _home);

    private static bool InRange((int E, int N) c, (int E, int N) home) => Distance(c, home) <= Radius;

    // Centre cartésien d'une grande case : x = est (rangées impaires +0,5), y = nord × √3/2.
    public static Point CenterOf((int E, int N) c)
    {
        var (e, n) = PathCheck.CenterOf(c.E, c.N);
        return new Point(e, n * Row);
    }

    // Grande case d'un point cartésien : arrondi hexagonal du jeu.
    public static (int E, int N) CellOf(Point p) => PathCheck.CellOf(p.X, p.Y / Row);

    private static double Distance((int E, int N) a, (int E, int N) b) => (CenterOf(a) - CenterOf(b)).Length;

    // Nouveau relief ou nouvelles zones découvertes : fond et traits rouges refaits HORS du fil de l'interface (près d'une
    // seconde de calcul), puis affichés ; un calcul dépassé par un plus récent est jeté.
    public void SetGround(ServerPosition stash, NightGround ground)
    {
        var home = PathCheck.CellOf(stash.ScreenEast, stash.ScreenNorth);
        if (home != _home)
        {
            var c = CenterOf(home);
            (_viewX, _viewY) = (c.X, c.Y);
        }
        _home = home;
        _ground = ground;
        var build = ++_groundBuild;
        Task.Run(() => (Image: BuildImage(home, ground), Red: BuildRedEdges(home, ground))).ContinueWith(t =>
        {
            if (t.IsCompletedSuccessfully && build == _groundBuild)
            {
                (_image, _red) = t.Result;
                InvalidateVisual();
            }
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    public void SetContent(int tier, IReadOnlyDictionary<(int E, int N), IReadOnlyList<NightTree>> trees, IReadOnlySet<(int E, int N)> selected,
        IReadOnlyList<ServerPosition> enemies, IReadOnlyList<(string Name, ServerPosition At)> claims, IReadOnlyList<ServerPosition> placed,
        ServerPosition? player, double dangerRadius)
    {
        (_tier, _trees, _enemies, _claims, _placed, _player, _dangerRadius) = (tier, trees, enemies, claims, placed, player, dangerRadius);
        BuildTreeDots();
        SetSelection(selected);
    }

    // Sélection changée (pendant un coup de pinceau aussi) : seul son dessin est refait.
    public void SetSelection(IReadOnlySet<(int E, int N)> selected)
    {
        _selected = selected;
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            foreach (var c in selected)
            {
                Hex(g, CenterOf(c), true);
            }
        }
        geo.Freeze();
        _selection = geo;
        InvalidateVisual();
    }

    public void Recenter()
    {
        var c = CenterOf(_home);
        (_viewX, _viewY, _cell) = (c.X, c.Y, 5);
        InvalidateVisual();
    }

    // Vue sur un point (coordonnées de l'écran du jeu), case de « cell » pixels.
    public void ZoomTo(double cell, double east, double north)
    {
        (_cell, _viewX, _viewY) = (Math.Clamp(cell, MinCell, MaxCell), east, north * Row);
        InvalidateVisual();
    }

    // ---- Fond : chaque pixel prend la couleur de la grande case qui le contient (hexagones exacts, arrondi du jeu).

    private (double X0, double Y0, double X1, double Y1) Extent() => Extent(_home);

    private static (double X0, double Y0, double X1, double Y1) Extent((int E, int N) home)
    {
        var c = CenterOf(home);
        return (c.X - Radius - 1, c.Y - Radius - 1, c.X + Radius + 1, c.Y + Radius + 1);
    }

    private static BitmapSource BuildImage((int E, int N) home, NightGround ground)
    {
        var (x0, y0, x1, y1) = Extent(home);
        int w = (int)((x1 - x0) * ImageCell), h = (int)((y1 - y0) * ImageCell);
        var px = new uint[w * h];
        var colors = new Dictionary<(int E, int N), uint>();
        for (var j = 0; j < h; j++)
        {
            var y = y1 - (j + 0.5) / ImageCell;
            for (var i = 0; i < w; i++)
            {
                var cell = CellOf(new Point(x0 + (i + 0.5) / ImageCell, y));
                if (!colors.TryGetValue(cell, out var argb))
                {
                    colors[cell] = argb = InRange(cell, home) ? ground.Color(cell) : 0;
                }
                px[j * w + i] = argb;
            }
        }
        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
        bmp.Freeze();
        return bmp;
    }

    private static void Hex(StreamGeometryContext g, Point c, bool filled)
    {
        g.BeginFigure(Corner(c, 0), filled, true);
        for (var k = 1; k < 6; k++)
        {
            g.LineTo(Corner(c, k), true, true);
        }
    }

    // Coins d'un hexagone pointe en haut (rayon = côté = 1/√3 de la largeur d'une case).
    private static Point Corner(Point c, int k)
    {
        var a = Math.PI / 180 * (90 + 60 * k);
        return new Point(c.X + Side * Math.Cos(a), c.Y + Side * Math.Sin(a));
    }

    // Bord commun de deux cases voisines où le chariot ne passe pas (relief connu des deux côtés).
    private static Geometry BuildRedEdges((int E, int N) home, NightGround ground)
    {
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            for (var n = home.N - Radius - 1; n <= home.N + Radius + 1; n++)
            {
                for (var e = home.E - Radius - 1; e <= home.E + Radius + 1; e++)
                {
                    var here = (E: e, N: n);
                    if (!InRange(here, home) || ground.Terrain(e, n) is not { } a)
                    {
                        continue;
                    }
                    foreach (var other in new[] { (E: e + 1, N: n) }.Concat(HexPathfinder.Neighbors(e, n).Where(x => x.N == n + 1)))
                    {
                        // Deux cases d'eau profonde : pas de trait (le lac entier serait rouge), seul son bord l'est.
                        var b = ground.Terrain(other.E, other.N);
                        if (!InRange(other, home) || CartPass.Between(a, b) != false || Deep(a) && b is { } bb && Deep(bb))
                        {
                            continue;
                        }
                        Edge(g, here, other);
                    }
                }
            }
        }
        geo.Freeze();
        return geo;
    }

    private static bool Deep((short Elevation, short Water) t) => t.Water - t.Elevation > CartPass.MaxWater;

    // Arbres : un point par arbre (4 au plus par grande case), couleur du palier ; au palier choisi, couleur du verdict.
    private void BuildTreeDots()
    {
        var groups = new Dictionary<Color, (StreamGeometry Geo, StreamGeometryContext Ctx)>();
        foreach (var (cell, list) in _trees)
        {
            var c = CenterOf(cell);
            for (var i = 0; i < list.Count && i < 4; i++)
            {
                var t = list[i];
                var color = t.Tier == _tier && t.Verdict is { } v ? VerdictColor(v) : TierColor(t.Tier);
                if (!groups.TryGetValue(color, out var group))
                {
                    // Nonzero : deux points qui se chevauchent restent pleins (EvenOdd y ferait un trou).
                    var geo = new StreamGeometry { FillRule = FillRule.Nonzero };
                    groups[color] = group = (geo, geo.Open());
                }
                var o = list.Count == 1 ? new Vector(0, 0) : new Vector(Math.Cos(i * Math.PI / 2 + Math.PI / 4), Math.Sin(i * Math.PI / 2 + Math.PI / 4)) * 0.2;
                var r = (t.Tier == _tier ? 0.2 : 0.13) * (list.Count == 1 ? 1.25 : 1);
                Circle(group.Ctx, c + o, r);
            }
        }
        _treeDots.Clear();
        foreach (var (color, group) in groups)
        {
            group.Ctx.Close();
            group.Geo.Freeze();
            _treeDots[color] = group.Geo;
        }
    }

    private static void Circle(StreamGeometryContext g, Point c, double r)
    {
        g.BeginFigure(new Point(c.X + r, c.Y), true, true);
        g.ArcTo(new Point(c.X - r, c.Y), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
        g.ArcTo(new Point(c.X + r, c.Y), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
    }

    public static Color VerdictColor(TreeVerdict v) => v switch
    {
        TreeVerdict.Kept or TreeVerdict.KeptUnread => CuttableColor,
        TreeVerdict.CheckOnSite => CheckColor,
        _ => RefusedColor,
    };

    public static Color TierColor(int tier) => TierColors.Of(tier) is SolidColorBrush b ? b.Color : Colors.Gray;

    // ---- Dessin

    // Cartésien du jeu → écran : nord en haut.
    private Matrix View => new(_cell, 0, 0, -_cell, ActualWidth / 2 - _viewX * _cell, ActualHeight / 2 + _viewY * _cell);

    private Point ToScreen(Point world) => View.Transform(world);

    private Point ToWorld(Point screen)
    {
        var m = View;
        m.Invert();
        return m.Transform(screen);
    }

    // Géométrie gardée en coordonnées du jeu : la vue ne la refait pas, et le trait garde sa largeur à l'écran.
    private void Draw(DrawingContext dc, Geometry geo, Brush? fill, Pen? pen)
    {
        var group = new GeometryGroup { Transform = new MatrixTransform(View) };
        group.Children.Add(geo);
        dc.DrawGeometry(fill, pen, group);
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Background, null, new Rect(0, 0, ActualWidth, ActualHeight));
        if (_image is null)
        {
            return;
        }
        var (x0, y0, x1, y1) = Extent();
        // Fond net quand on zoome au-delà de sa taille (contours d'hexagones francs), lissé quand on dézoome.
        var back = new DrawingGroup();
        RenderOptions.SetBitmapScalingMode(back, _cell > ImageCell ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
        back.Children.Add(new ImageDrawing(_image, new Rect(ToScreen(new Point(x0, y1)), ToScreen(new Point(x1, y0)))));
        dc.DrawDrawing(back);

        var a = ToWorld(new Point(0, 0));
        var b = ToWorld(new Point(ActualWidth, ActualHeight));
        var visible = new Rect(new Point(a.X - 1, b.Y - 1), new Point(b.X + 1, a.Y + 1));

        // Contour des cases quand elles sont assez grandes (seulement celles à l'écran).
        if (_cell >= 14)
        {
            var grid = new StreamGeometry();
            using (var g = grid.Open())
            {
                foreach (var c in VisibleCells(visible))
                {
                    Hex(g, CenterOf(c), false);
                }
            }
            grid.Freeze();
            Draw(dc, grid, null, GridPen);
        }
        if (_pavedArea is not null)
        {
            Draw(dc, _pavedArea, PavedFill, null);
        }
        if (_claimArea is not null)
        {
            Draw(dc, _claimArea, ClaimFill, null);
        }
        if (_selection is not null)
        {
            Draw(dc, _selection, SelectedFill, _cell >= 8 ? SelectedPen : null);
        }
        if (_red is not null && _cell >= 2.5)
        {
            Draw(dc, _red, null, new Pen(RedBrush, _cell >= 10 ? 2.5 : _cell >= 5 ? 1.5 : 1));
        }
        if (_cell >= 3)
        {
            foreach (var (color, geo) in _treeDots)
            {
                Draw(dc, geo, new SolidColorBrush(color), _cell >= 10 ? DarkPen : null);
            }
        }
        // Nombre d'arbres et palier quand on zoome fort.
        if (_cell >= 30)
        {
            foreach (var c in VisibleCells(visible))
            {
                if (!_trees.TryGetValue(c, out var list) || list.Count == 0)
                {
                    continue;
                }
                var text = string.Join(" ", list.GroupBy(t => t.Tier).OrderByDescending(g => g.Key).Select(g => g.Count() > 1 ? $"{g.Count()}×T{g.Key}" : $"T{g.Key}"));
                Label(dc, text, ToScreen(CenterOf(c)) + new Vector(0, _cell * 0.38), 10);
            }
        }

        if (_claimEdges is not null)
        {
            Draw(dc, _claimEdges, null, ClaimPen);
        }
        if (_cell >= 4)
        {
            foreach (var (name, at) in _buildings)
            {
                var p = ToScreen(Fixed(at));
                var k = Math.Clamp(_cell * 0.22, 3, 7);
                dc.DrawRectangle(BuildingBrush, DarkPen, new Rect(p.X - k, p.Y - k, 2 * k, 2 * k));
                if (_cell >= 18)
                {
                    Label(dc, name, p + new Vector(0, -k - 9), 10);
                }
            }
        }
        foreach (var (name, at) in _claims)
        {
            var p = ToScreen(Fixed(at));
            dc.DrawRectangle(ClaimBrush, DarkPen, new Rect(p.X - 5, p.Y - 5, 10, 10));
            Label(dc, name, p + new Vector(0, -16), 11);
        }
        if (_cell >= 6)
        {
            foreach (var at in _placed)
            {
                var p = ToScreen(Fixed(at));
                dc.DrawRectangle(PlacedBrush, DarkPen, new Rect(p.X - 2.5, p.Y - 2.5, 5, 5));
            }
        }
        foreach (var foe in _enemies)
        {
            var p = ToScreen(new Point(foe.ScreenEast, foe.ScreenNorth * Row));
            // Rayon de danger mesuré en cases de l'écran du jeu (nord non réduit) : ellipse dans le repère cartésien.
            dc.DrawEllipse(null, EnemyRing, p, _dangerRadius * _cell, _dangerRadius * Row * _cell);
            dc.DrawEllipse(EnemyBrush, DarkPen, p, 5, 5);
        }
        var stash = ToScreen(CenterOf(_home));
        dc.DrawRectangle(StashBrush, DarkPen, new Rect(stash.X - 7, stash.Y - 7, 14, 14));
        Label(dc, "Stash", stash + new Vector(0, 18), 11);
        if (_player is { } me)
        {
            dc.DrawEllipse(PlayerBrush, DarkPen, ToScreen(new Point(me.ScreenEast, me.ScreenNorth * Row)), 6, 6);
        }
        if (_hover is { } h && (Mode != NightMapMode.Move || _painting is not null))
        {
            var brush = new StreamGeometry();
            using (var g = brush.Open())
            {
                foreach (var c in BrushCells(h))
                {
                    Hex(g, CenterOf(c), false);
                }
            }
            brush.Freeze();
            Draw(dc, brush, null, HoverPen);
        }
        Label(dc, $"Zoom : {_cell:0} px par case", new Point(70, ActualHeight - 14), 11);
    }

    // Objet posé (colonie, table) : petite case entière, décalée d'une demi-petite-case sur les rangées impaires (OfFixed).
    private static Point Fixed(ServerPosition at) => new((at.X + (((int)at.Z & 1) == 1 ? 0.5 : 0)) / 3, at.ScreenNorth * Row);

    private IEnumerable<(int E, int N)> VisibleCells(Rect world)
    {
        for (var n = (int)Math.Floor(world.Top / Row) - 1; n <= (int)Math.Ceiling(world.Bottom / Row) + 1; n++)
        {
            for (var e = (int)Math.Floor(world.Left) - 1; e <= (int)Math.Ceiling(world.Right) + 1; e++)
            {
                if (CanPaint((e, n)))
                {
                    yield return (e, n);
                }
            }
        }
    }

    private static void Label(DrawingContext dc, string text, Point center, double size)
    {
        var f = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Font, size, Brushes.White, 1.0);
        var r = new Rect(center.X - f.Width / 2 - 3, center.Y - f.Height / 2 - 1, f.Width + 6, f.Height + 2);
        dc.DrawRoundedRectangle(LabelBack, null, r, 3, 3);
        dc.DrawText(f, new Point(r.X + 3, r.Y + 1));
    }

    // ---- Souris

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        var p = e.GetPosition(this);
        var before = ToWorld(p);
        _cell = Math.Clamp(_cell * Math.Pow(1.0015, e.Delta), MinCell, MaxCell);
        _viewX = before.X - (p.X - ActualWidth / 2) / _cell;
        _viewY = before.Y + (p.Y - ActualHeight / 2) / _cell;
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        Focus();
        var p = e.GetPosition(this);
        if (e.ChangedButton == MouseButton.Middle || e.ChangedButton == MouseButton.Left && Mode == NightMapMode.Move)
        {
            _panFrom = p;
            Cursor = Cursors.SizeAll;
        }
        else if (e.ChangedButton is MouseButton.Left or MouseButton.Right)
        {
            // Clic droit : retirer, dans tous les modes.
            _painting = e.ChangedButton == MouseButton.Left && Mode == NightMapMode.Add;
            Paint(CellOf(ToWorld(p)));
        }
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        if (_panFrom is { } from)
        {
            _viewX -= (p.X - from.X) / _cell;
            _viewY += (p.Y - from.Y) / _cell;
            _panFrom = p;
            InvalidateVisual();
        }
        var cell = CellOf(ToWorld(p));
        if (_painting is not null)
        {
            Paint(cell);
        }
        if (cell != _hover)
        {
            _hover = cell;
            HoverChanged?.Invoke(cell);
            if (Mode != NightMapMode.Move || _painting is not null)
            {
                InvalidateVisual();
            }
        }
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        _panFrom = null;
        Cursor = null;
        if (_painting is not null)
        {
            _painting = null;
            PaintEnded?.Invoke();
            InvalidateVisual();
        }
        ReleaseMouseCapture();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        _panFrom = null;
        Cursor = null;
        if (_painting is not null)
        {
            _painting = null;
            PaintEnded?.Invoke();
        }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        _hover = null;
        HoverChanged?.Invoke(null);
        InvalidateVisual();
    }

    private HashSet<(int E, int N)> BrushCells((int E, int N) center)
    {
        var cells = new HashSet<(int E, int N)> { center };
        for (var r = 0; r < BrushSize; r++)
        {
            cells.UnionWith(cells.SelectMany(c => HexPathfinder.Neighbors(c.E, c.N)).ToList());
        }
        return cells;
    }

    private void Paint((int E, int N) center)
    {
        if (_painting is not { } add)
        {
            return;
        }
        var changed = BrushCells(center).Where(c => CanPaint(c) && _selected.Contains(c) != add).ToList();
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

public enum NightMapMode { Move, Add, Remove }

// Un arbre d'une grande case. Verdict : seulement pour le palier choisi.
public sealed record NightTree(int Tier, string Name, TreeVerdict? Verdict);

// Relief lu autour du stash : biomes, hauteurs, eau, zones découvertes (explored null : pas lues, rien n'est assombri).
public sealed class NightGround
{
    public static readonly NightGround Empty = new([], null);

    private readonly Dictionary<(int X, int Z), TerrainChunk> _chunks;
    private readonly ExploredChunks? _explored;

    public NightGround(IEnumerable<TerrainChunk> chunks, ExploredChunks? explored)
    {
        _chunks = chunks.Where(c => c.Dimension == TerrainChunk.Overworld).GroupBy(c => (c.ChunkX, c.ChunkZ)).ToDictionary(g => g.Key, g => g.First());
        _explored = explored;
    }

    public bool HasExplored => _explored is not null;

    private (TerrainChunk Chunk, int Index)? At(int e, int n)
    {
        var (cx, cz) = TerrainChunk.ChunkOf(e, n);
        return _chunks.TryGetValue((cx, cz), out var chunk) ? (chunk, chunk.CellIndex(e - cx * TerrainChunk.Size, n - cz * TerrainChunk.Size)) : null;
    }

    public (short Elevation, short Water)? Terrain(int e, int n) => At(e, n) is { } a ? (a.Chunk.Elevations[a.Index], a.Chunk.WaterLevels[a.Index]) : null;

    public bool? Explored(int e, int n) => At(e, n) is { } a ? _explored?.IsExplored(a.Chunk.ChunkX, a.Chunk.ChunkZ) ?? true : null;

    public string? BiomeName(int e, int n) => At(e, n) is { } a ? TerrainColors.BiomeName(a.Chunk.Biomes[a.Index]) : null;

    private double? Surface(int e, int n) => Terrain(e, n) is { } t ? Math.Max(t.Elevation, t.Water) : null;

    // Couleur ARGB (même ordre d'octets que Bgra32) d'une grande case : biome, eau, ombre du relief, zone pas découverte.
    public uint Color((int E, int N) c)
    {
        if (At(c.E, c.N) is not { } a)
        {
            return TerrainColors.Unknown;
        }
        var here = Surface(c.E, c.N)!.Value;
        var shade = TerrainColors.Shade(Surface(c.E - 1, c.N) ?? here, Surface(c.E + 1, c.N) ?? here, Surface(c.E, c.N + 1) ?? here, Surface(c.E, c.N - 1) ?? here);
        // Couleurs de la carte du jeu, un peu éclaircies : les points des arbres et les traits restent lisibles.
        return Brighter(TerrainColors.Cell(a.Chunk.Biomes[a.Index], a.Chunk.BiomeDensity[a.Index], a.Chunk.Elevations[a.Index], a.Chunk.WaterLevels[a.Index],
            shade, Explored(c.E, c.N) ?? true), 1.3);
    }

    private static uint Brighter(uint argb, double f)
    {
        uint Ch(int shift) => (uint)Math.Min(255, (int)Math.Round(((argb >> shift) & 0xFF) * f)) << shift;
        return (argb & 0xFF000000u) | Ch(16) | Ch(8) | Ch(0);
    }
}

using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// 24/12 (Julien), V2 : carte de l'onglet Nuit. Grandes cases HEXAGONALES du relief (celles des coordonnées N et E, 7 petites
// cases chacune), couleurs officielles des biomes de la carte du jeu, ombre du relief, zones pas découvertes assombries
// (comme la carte du jeu), tous les arbres de chaque grande case, cases choisies, trait rouge sur le bord commun de deux
// cases où le chariot ne passe pas (CartPass), ennemis, colonies, objets posés, stash, personnage.
// Modes : Déplacer (glisser la carte), Choisir, Retirer (pinceau). Molette : zoom autour de la souris ; bouton du milieu :
// déplacer dans tous les modes. Une case au relief pas lu est grise et n'a jamais de trait : rien n'est passable sans preuve.
//
// 26/12 (Julien : « 2 fps ») : tout ce qui est nombreux (cases, traits, arbres, bâtiments) est peint par NightRaster dans une image
// plus grande que la vue, sur un autre fil. Un mouvement de souris ne fait que glisser cette image ; une nouvelle est peinte
// quand la vue approche de son bord, quand le zoom change ou quand les données changent. Le reste (ennemis, stash, personnage,
// pinceau, quelques textes) est redessiné par-dessus, au plus une fois par image affichée.
public sealed class NightMap : FrameworkElement
{
    // Cases montrées et choisissables : à ce rayon du stash au plus (la portée d'un trajet du bot est de 150 cases).
    public const int Radius = 145;

    private const double MinCell = 2;
    private const double MaxCell = 60;
    // Image peinte : la vue plus cette part de chaque côté ; repeinte quand il en reste moins de la moitié.
    private const double Spare = 0.35;
    // Fils de calcul au plus : le jeu et le bot tournent à côté.
    private static readonly int Threads = Math.Clamp(Environment.ProcessorCount / 2, 1, 4);

    private static readonly Brush Background = Frozen(Color.FromRgb(0x10, 0x14, 0x1A));
    private static readonly Brush EnemyBrush = Frozen(Color.FromRgb(240, 60, 50));
    private static readonly Brush StashBrush = Frozen(Color.FromRgb(210, 182, 93));
    private static readonly Brush PlayerBrush = Frozen(Color.FromRgb(255, 77, 210));
    private static readonly Brush ClaimBrush = Frozen(Color.FromRgb(236, 214, 140));
    private static readonly Pen DarkPen = FrozenPen(Color.FromArgb(230, 8, 10, 14), 1);
    private static readonly Pen HoverPen = FrozenPen(Colors.White, 1.5);
    private static readonly Brush LabelBack = Frozen(Color.FromArgb(200, 12, 16, 22));
    private static readonly Brush WarnBack = Frozen(Color.FromArgb(230, 126, 42, 42));
    private static readonly Pen PickPen = FrozenPen(Color.FromRgb(255, 170, 40), 2.5);
    private static readonly Brush PickBack = Frozen(Color.FromRgb(176, 92, 8));
    private static readonly Brush AddedFill = Frozen(Color.FromArgb(70, 255, 255, 255));
    private static readonly Brush RemovedFill = Frozen(Color.FromArgb(90, 0, 0, 0));
    private static readonly Typeface Font = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    public static readonly Color PlayerColor = Color.FromRgb(255, 77, 210);
    public static readonly Color UnknownColor = Color.FromRgb(0x18, 0x22, 0x2E);

    private (int E, int N) _home = PathCheck.CellOf(ZoneSettings.RiverwoodStash.ScreenEast, ZoneSettings.RiverwoodStash.ScreenNorth);
    private int _groundBuild;
    private NightGround _ground = NightGround.Empty;
    private NightCells? _cells;
    private IReadOnlyDictionary<(int E, int N), IReadOnlyList<NightTree>> _trees = new Dictionary<(int E, int N), IReadOnlyList<NightTree>>();
    private IReadOnlySet<(int E, int N)> _selected = new HashSet<(int E, int N)>();
    private IReadOnlyList<ServerPosition> _enemies = [];
    private IReadOnlyList<(string Name, ServerPosition At)> _claims = [];
    private IReadOnlyList<ServerPosition> _placed = [];
    private ServerPosition? _player;
    private IReadOnlyList<TreePick> _picks = [];
    private IReadOnlySet<(int E, int N)> _threatened = new HashSet<(int E, int N)>();
    private int _tier = 4;

    private IReadOnlySet<(int E, int N)> _claimed = new HashSet<(int E, int N)>();
    private IReadOnlySet<(int E, int N)> _paved = new HashSet<(int E, int N)>();
    private IReadOnlyList<(string Name, ServerPosition At)> _buildings = [];
    private List<NightDot> _dots = [];

    // Vue : point au centre (x = est, y = nord × √3/2 : coordonnées cartésiennes du jeu) et taille d'une case en pixels.
    private double _viewX;
    private double _viewY;
    private double _cell = 5;
    private (int E, int N)? _hover;
    private Point? _panFrom;
    private bool? _painting;

    // Image affichée et vue pour laquelle elle a été peinte (taille en pixels de l'écran).
    private sealed record Shown(NightScene Scene, double X, double Y, double Cell, double Scale, int W, int H);

    private readonly DrawingVisual _mapVisual = new();
    private readonly DrawingVisual _marks = new();
    private readonly MatrixTransform _slide = new();
    private readonly Dictionary<(string Text, double Size), FormattedText> _texts = [];
    private WriteableBitmap? _bitmap;
    private Shown? _shown;
    private NightScene? _scene;
    private uint[] _px = [];
    private bool _rendering;
    private bool _refreshAsked;

    public NightMap()
    {
        ClipToBounds = true;
        Focusable = true;
        UseLayoutRounding = true;
        _mapVisual.Transform = _slide;
        RenderOptions.SetBitmapScalingMode(_mapVisual, BitmapScalingMode.Linear);
        AddVisualChild(_mapVisual);
        AddVisualChild(_marks);
        SizeChanged += (_, _) => Refresh();
        IsVisibleChanged += (_, _) => Refresh();
        // 26/12 : la vue s'ouvre sur le stash. Sans cela elle partait de N 0, E 0 et la carte restait noire jusqu'à « Recentrer »
        // (SetGround ne la déplace que si le stash change).
        Recenter();
    }

    protected override int VisualChildrenCount => 2;

    protected override Visual GetVisualChild(int index) => index switch
    {
        0 => _mapVisual,
        1 => _marks,
        _ => throw new ArgumentOutOfRangeException(nameof(index)),
    };

    public NightMapMode Mode { get; set; } = NightMapMode.Move;

    // Rayon du pinceau en cases (0 : une case, 1 : 7 cases, 2 : 19 cases).
    public int BrushSize { get; set; } = 1;

    // Cases ajoutées (true) ou retirées (false) d'un coup de pinceau.
    public event Action<IReadOnlyCollection<(int E, int N)>, bool>? Painted;

    // 27/12 : clic sur une grande case en mode « Arbres ».
    public event Action<(int E, int N)>? CellPicked;

    // Arbres choisis dans l'ordre, avec leur numéro.
    public void SetPicks(IReadOnlyList<TreePick> picks)
    {
        _picks = picks;
        Refresh();
    }

    // Coup de pinceau fini (souris relâchée) : moment d'enregistrer et de recompter.
    public event Action? PaintEnded;

    public event Action<(int E, int N)?>? HoverChanged;

    // Image pas peinte : l'erreur va au journal.
    public event Action<Exception>? Failed;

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
        _dots = BuildDots();
        SceneChanged();
    }

    public bool CanPaint((int E, int N) c) => InRange(c, _home);

    private static bool InRange((int E, int N) c, (int E, int N) home) => Distance(c, home) <= Radius;

    // Centre cartésien d'une grande case : x = est (rangées impaires +0,5), y = nord × √3/2.
    public static Point CenterOf((int E, int N) c)
    {
        var (e, n) = PathCheck.CenterOf(c.E, c.N);
        return new Point(e, n * NightRaster.Row);
    }

    // Grande case d'un point cartésien : arrondi hexagonal du jeu.
    public static (int E, int N) CellOf(Point p) => PathCheck.CellOf(p.X, p.Y / NightRaster.Row);

    private static double Distance((int E, int N) a, (int E, int N) b) => (CenterOf(a) - CenterOf(b)).Length;

    // Nouveau relief ou nouvelles zones découvertes : couleurs et traits rouges refaits HORS du fil de l'interface, puis affichés ;
    // un calcul dépassé par un plus récent est jeté.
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
        Task.Run(() => new NightCells(home, Radius, ground.Color, ground.Terrain)).ContinueWith(t =>
        {
            if (t.IsCompletedSuccessfully && build == _groundBuild)
            {
                _cells = t.Result;
                SceneChanged();
            }
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    public void SetContent(int tier, IReadOnlyDictionary<(int E, int N), IReadOnlyList<NightTree>> trees, IReadOnlySet<(int E, int N)> selected,
        IReadOnlyList<ServerPosition> enemies, IReadOnlySet<(int E, int N)> threatened, IReadOnlyList<(string Name, ServerPosition At)> claims,
        IReadOnlyList<ServerPosition> placed, ServerPosition? player)
    {
        (_tier, _trees, _enemies, _claims, _placed, _player) = (tier, trees, enemies, claims, placed, player);
        var dots = BuildDots();
        var same = _selected.SetEquals(selected) && _threatened.SetEquals(threatened) && _dots.SequenceEqual(dots);
        // Rien de neuf dans l'image (cas courant, toutes les 3 s) : seuls les repères du dessus sont redessinés.
        if (same)
        {
            Refresh();
            return;
        }
        (_dots, _threatened) = (dots, threatened);
        SetSelection(selected);
    }

    // Sélection changée (pendant un coup de pinceau aussi) : copiée, l'appelant garde et change la sienne.
    public void SetSelection(IReadOnlySet<(int E, int N)> selected)
    {
        _selected = selected.ToHashSet();
        SceneChanged();
    }

    public void Recenter()
    {
        var c = CenterOf(_home);
        (_viewX, _viewY, _cell) = (c.X, c.Y, 5);
        Refresh();
    }

    // Vue sur un point (coordonnées de l'écran du jeu), case de « cell » pixels.
    public void ZoomTo(double cell, double east, double north)
    {
        (_cell, _viewX, _viewY) = (Math.Clamp(cell, MinCell, MaxCell), east, north * NightRaster.Row);
        Refresh();
    }

    // Arbres (4 au plus par grande case, couleur du palier ; la forme dit ce que le bot en fera), bâtiments, objets posés.
    private List<NightDot> BuildDots()
    {
        var dots = new List<NightDot>(_trees.Count + _buildings.Count + _placed.Count);
        foreach (var at in _placed)
        {
            var p = Fixed(at);
            dots.Add(new NightDot((float)p.X, (float)p.Y, 0.05f, 0xC8C8D2, NightDotShape.Square, 6));
        }
        foreach (var (_, at) in _buildings)
        {
            var p = Fixed(at);
            dots.Add(new NightDot((float)p.X, (float)p.Y, 0.2f, 0xF5EEDC, NightDotShape.Square, 4));
        }
        foreach (var (cell, list) in _trees)
        {
            var c = CenterOf(cell);
            for (var i = 0; i < list.Count && i < 4; i++)
            {
                var t = list[i];
                var o = list.Count == 1 ? new Vector(0, 0) : new Vector(Math.Cos(i * Math.PI / 2 + Math.PI / 4), Math.Sin(i * Math.PI / 2 + Math.PI / 4)) * 0.2;
                var r = (t.Tier == _tier ? 0.2 : 0.11) * (list.Count == 1 ? 1.25 : 1);
                var color = TierColor(t.Tier);
                dots.Add(new NightDot((float)(c.X + o.X), (float)(c.Y + o.Y), (float)r, (uint)(color.R << 16 | color.G << 8 | color.B),
                    t.Tier == _tier && t.Verdict is { } v ? ShapeOf(v) : NightDotShape.Plain));
            }
        }
        return dots;
    }

    private static NightDotShape ShapeOf(TreeVerdict v) => v switch
    {
        TreeVerdict.Kept or TreeVerdict.KeptUnread => NightDotShape.Cuttable,
        TreeVerdict.CheckOnSite => NightDotShape.Plain,
        _ => NightDotShape.Refused,
    };

    // Raison courte écrite sur une case choisie dont un arbre ne sera pas coupé (null : il le sera).
    private static string? ShortWhy(TreeVerdict v) => v switch
    {
        TreeVerdict.NotWild => "planté ou pas sauvage",
        TreeVerdict.NearPlanted => "près d'un planté",
        TreeVerdict.Dangerous => "danger",
        TreeVerdict.DeepWater => "eau profonde",
        TreeVerdict.Steep => "pente",
        _ => null,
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

    // Le contenu de l'image a changé : la scène est refaite au prochain passage.
    private void SceneChanged()
    {
        _scene = null;
        Refresh();
    }

    // Plusieurs mouvements de souris entre deux images de l'écran : un seul passage.
    private void Refresh()
    {
        if (_refreshAsked)
        {
            return;
        }
        _refreshAsked = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
        {
            _refreshAsked = false;
            if (!IsVisible || ActualWidth < 1 || ActualHeight < 1)
            {
                return;
            }
            Slide();
            DrawMarks();
            RenderIfNeeded();
        });
    }

    protected override void OnRender(DrawingContext dc) => dc.DrawRectangle(Background, null, new Rect(0, 0, ActualWidth, ActualHeight));

    // Place l'image déjà peinte sous la vue actuelle.
    private void Slide()
    {
        if (_shown is not { } s)
        {
            return;
        }
        var k = _cell / s.Cell;
        double w = s.W / s.Scale, h = s.H / s.Scale;
        var x = ActualWidth / 2 + (s.X - _viewX) * _cell - w * k / 2;
        var y = ActualHeight / 2 - (s.Y - _viewY) * _cell - h * k / 2;
        if (k == 1)
        {
            // Pixels de l'image sur ceux de l'écran : reste net.
            (x, y) = (Math.Round(x * s.Scale) / s.Scale, Math.Round(y * s.Scale) / s.Scale);
        }
        _slide.Matrix = new Matrix(k, 0, 0, k, x, y);
    }

    private bool NeedsRender(double scale)
    {
        if (_shown is not { } s || _scene is null || !ReferenceEquals(s.Scene, _scene) || s.Cell != _cell || s.Scale != scale)
        {
            return true;
        }
        // Reste de l'image au-delà de la vue, de chaque côté.
        var restX = s.W / s.Scale / 2 - Math.Abs(s.X - _viewX) * _cell - ActualWidth / 2;
        var restY = s.H / s.Scale / 2 - Math.Abs(s.Y - _viewY) * _cell - ActualHeight / 2;
        return restX < ActualWidth * Spare / 2 || restY < ActualHeight * Spare / 2;
    }

    // Une image à la fois ; à la fin, une autre si la vue ou les données ont encore changé.
    private async void RenderIfNeeded()
    {
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        if (_rendering || _cells is not { } cells || !NeedsRender(scale))
        {
            return;
        }
        _rendering = true;
        try
        {
            int w = (int)Math.Ceiling(ActualWidth * (1 + 2 * Spare) * scale), h = (int)Math.Ceiling(ActualHeight * (1 + 2 * Spare) * scale);
            if (_px.Length < w * h)
            {
                _px = new uint[w * h];
            }
            var (x, y, cell, px, scene) = (_viewX, _viewY, _cell, _px, _scene);
            var (claimed, paved, threatened, selected, dots) = (_claimed, _paved, _threatened, _selected, _dots);
            var fresh = scene is null;
            var made = await Task.Run(() =>
            {
                var s = scene ?? new NightScene(cells, claimed, paved, threatened, selected, dots);
                NightRaster.Render(s, x, y, cell * scale, scale, px, w, h, Threads);
                return s;
            });
            // Données changées pendant le calcul : l'image est montrée quand même, la suivante suit aussitôt.
            if (fresh && ReferenceEquals(cells, _cells) && ReferenceEquals(claimed, _claimed) && ReferenceEquals(paved, _paved) && ReferenceEquals(threatened, _threatened)
                && ReferenceEquals(selected, _selected) && ReferenceEquals(dots, _dots))
            {
                _scene = made;
            }
            if (_bitmap is null || _bitmap.PixelWidth != w || _bitmap.PixelHeight != h || _shown?.Scale != scale)
            {
                _bitmap = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgr32, null);
                using var dc = _mapVisual.RenderOpen();
                dc.DrawImage(_bitmap, new Rect(0, 0, w / scale, h / scale));
            }
            _bitmap.WritePixels(new Int32Rect(0, 0, w, h), px, w * 4, 0);
            _shown = new Shown(made, x, y, cell, scale, w, h);
            // Tout de suite : sinon la nouvelle image s'afficherait un instant à la place de l'ancienne.
            Slide();
            DrawMarks();
        }
        catch (Exception ex)
        {
            // L'ancienne image reste ; nouvel essai au prochain changement (pas tout de suite : boucle sans fin).
            Failed?.Invoke(ex);
            return;
        }
        finally
        {
            _rendering = false;
        }
        Refresh();
    }

    // Repères peu nombreux, au-dessus de l'image.
    private void DrawMarks()
    {
        using var dc = _marks.RenderOpen();
        if (_shown is not { } shown)
        {
            Label(dc, "Relief en cours de lecture (bot connecté)…", new Point(ActualWidth / 2, ActualHeight / 2), 14);
            return;
        }
        var screen = new Rect(-60, -30, ActualWidth + 120, ActualHeight + 60);
        // Coup de pinceau pas encore dans l'image : montré tout de suite.
        if (!ReferenceEquals(shown.Scene.Selected, _selected))
        {
            Cells(dc, _selected.Where(c => !shown.Scene.Selected.Contains(c)), AddedFill, null, screen);
            Cells(dc, shown.Scene.Selected.Where(c => !_selected.Contains(c)), RemovedFill, null, screen);
        }
        // Case choisie, arbre du palier que le bot ne coupera pas : pourquoi.
        if (_cell >= 24)
        {
            foreach (var c in _selected)
            {
                var p = ToScreen(CenterOf(c));
                if (screen.Contains(p) && _trees.TryGetValue(c, out var list)
                    && list.Select(t => t.Verdict is { } v ? ShortWhy(v) : null).FirstOrDefault(x => x is not null) is { } why)
                {
                    Label(dc, why, p + new Vector(0, _cell * 0.42), 10, WarnBack);
                }
            }
        }
        foreach (var (name, at) in _claims)
        {
            var p = ToScreen(Fixed(at));
            dc.DrawRectangle(ClaimBrush, DarkPen, new Rect(p.X - 5, p.Y - 5, 10, 10));
            Label(dc, name, p + new Vector(0, -16), 11);
        }
        foreach (var foe in _enemies)
        {
            var p = ToScreen(new Point(foe.ScreenEast, foe.ScreenNorth * NightRaster.Row));
            dc.DrawEllipse(EnemyBrush, DarkPen, p, 5, 5);
        }
        var stash = ToScreen(CenterOf(_home));
        dc.DrawRectangle(StashBrush, DarkPen, new Rect(stash.X - 7, stash.Y - 7, 14, 14));
        Label(dc, "Stash", stash + new Vector(0, 18), 11);
        // Numéros par-dessus tout : c'est l'ordre du bot. Plusieurs arbres sur la même case : numéros à la suite.
        foreach (var g in _picks.Select((p, i) => (Cell: CutArea.CellOf(p.At), Number: i + 1)).GroupBy(x => x.Cell))
        {
            var p = ToScreen(CenterOf(g.Key));
            if (screen.Contains(p))
            {
                Cells(dc, [g.Key], null, PickPen, screen);
                Label(dc, string.Join(" ", g.Select(x => x.Number)), p, 13, PickBack);
            }
        }
        if (_player is { } me)
        {
            dc.DrawEllipse(PlayerBrush, DarkPen, ToScreen(new Point(me.ScreenEast, me.ScreenNorth * NightRaster.Row)), 6, 6);
        }
        if (_hover is { } h && (Mode != NightMapMode.Move || _painting is not null))
        {
            Cells(dc, Mode == NightMapMode.Pick ? [h] : BrushCells(h), null, HoverPen, screen);
        }
    }

    // Hexagones de quelques cases, à l'écran seulement.
    private void Cells(DrawingContext dc, IEnumerable<(int E, int N)> cells, Brush? fill, Pen? pen, Rect screen)
    {
        var geo = new StreamGeometry();
        var side = _cell / Math.Sqrt(3);
        using (var g = geo.Open())
        {
            foreach (var c in cells)
            {
                var p = ToScreen(CenterOf(c));
                if (!screen.Contains(p))
                {
                    continue;
                }
                // Pointe en haut (rayon = côté = 1/√3 de la largeur d'une case).
                g.BeginFigure(new Point(p.X, p.Y - side), fill is not null, true);
                for (var k = 1; k < 6; k++)
                {
                    var a = Math.PI / 180 * (60 * k - 90);
                    g.LineTo(new Point(p.X + side * Math.Cos(a), p.Y + side * Math.Sin(a)), true, true);
                }
            }
        }
        geo.Freeze();
        dc.DrawGeometry(fill, pen, geo);
    }

    // Objet posé (colonie, table) : petite case entière, décalée d'une demi-petite-case sur les rangées impaires (OfFixed).
    private static Point Fixed(ServerPosition at) => new((at.X + (((int)at.Z & 1) == 1 ? 0.5 : 0)) / 3, at.ScreenNorth * NightRaster.Row);

    private void Label(DrawingContext dc, string text, Point center, double size, Brush? back = null)
    {
        if (!_texts.TryGetValue((text, size), out var f))
        {
            _texts[(text, size)] = f = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Font, size, Brushes.White, 1.0);
        }
        var r = new Rect(center.X - f.Width / 2 - 3, center.Y - f.Height / 2 - 1, f.Width + 6, f.Height + 2);
        dc.DrawRoundedRectangle(back ?? LabelBack, null, r, 3, 3);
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
        Refresh();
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
        else if (Mode == NightMapMode.Pick)
        {
            // Un clic = un arbre : ni pinceau, ni capture de la souris.
            if (e.ChangedButton is MouseButton.Left or MouseButton.Right && CellOf(ToWorld(p)) is var c && CanPaint(c))
            {
                CellPicked?.Invoke(c);
            }
            e.Handled = true;
            return;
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
            Refresh();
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
                Refresh();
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
            Refresh();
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
        Refresh();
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

public enum NightMapMode { Move, Add, Remove, Pick }

// Un arbre d'une grande case. Verdict : seulement pour le palier choisi. At : position du serveur (coordonnées du jeu : ScreenText).
public sealed record NightTree(int Tier, string Name, TreeVerdict? Verdict, ulong EntityId = 0, ServerPosition At = default);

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

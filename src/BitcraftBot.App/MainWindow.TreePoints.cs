using System.Windows;
using System.Windows.Threading;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server;
using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// v0.5.0 (D-116, étape 2) : après chaque W de Julien, les points calculés des arbres proches sont dessinés 6 s.
// AUCUNE action : ni souris ni clavier. Une image avec les points est gardée pour mesurer l'écart (images\analyse).
public partial class MainWindow
{
    private const string SightLog = "Points sur les arbres";
    private const double SightRange = 12;
    private const int MaxTreePoints = 12;
    private static readonly TimeSpan PointsShownFor = TimeSpan.FromSeconds(6);
    private static readonly TimeSpan SightCaptureInterval = TimeSpan.FromSeconds(5);

    private readonly HeadingTracker _heading = new();
    private TreePointsWindow? _treePoints;
    private DispatcherTimer? _treePointsTimer;
    private DateTime _sightCapturedAt = DateTime.MinValue;

    private void InitTreePoints() => TreePointsCheck.IsChecked = _settings.TreePointsEnabled;

    private void TreePointsCheck_Click(object sender, RoutedEventArgs e)
    {
        _settings.TreePointsEnabled = TreePointsCheck.IsChecked == true;
        _settings.Save(LocalSettings.DefaultPath);
        _log.Info(SightLog, _settings.TreePointsEnabled ? "Activés : appuyer sur W devant des arbres." : "Coupés.");
        HideTreePoints();
    }

    // Position du personnage quand les points ont été dessinés ; null = rien d'affiché.
    private ServerPosition? _pointsFrom;

    // v0.5.3 : les points sont fixes à l'écran. Dès que le personnage bouge, ils ne valent plus rien.
    private void HideTreePointsIfMoved(PlayerSnapshot s)
    {
        if (_pointsFrom is { } from && (s.Walking == true || (s.Position is { } at && at.DistanceTo(from) > 0.1)))
        {
            HideTreePoints();
        }
    }

    private void HideTreePoints()
    {
        _pointsFrom = null;
        _treePointsTimer?.Stop();
        _treePoints?.Hide();
    }

    // Appelé quand W est tapée dans le jeu : le recentrage dure 0,3 s.
    private async void ShowTreePointsAfterW() => await GuardAsync("Points sur les arbres après W", ShowTreePointsAfterWAsync);

    private async Task ShowTreePointsAfterWAsync()
    {
        if (!_settings.TreePointsEnabled)
        {
            return;
        }
        HideTreePoints();
        // v0.5.1 : le jeu lit la direction du personnage au moment de l'appui, pas après le recentrage.
        if (_serverReader is { State: ReaderState.Connecte } now)
        {
            _heading.Update(now.Snapshot());
        }
        var moves = _cameraMoves;
        var (cap, capWhy, source) = await ReadHeadingAsync();
        await Task.Delay(Input.Actions.GameKeys.CameraResetSettle);
        if (_stopping || moves != _cameraMoves || CurrentGame() is not { } game || _serverReader is not { State: ReaderState.Connecte } reader)
        {
            return;
        }
        var (points, why) = LocateTrees(reader, game.ClientArea, cap, capWhy);
        if (why is not null)
        {
            _log.Info(SightLog, $"Pas de points : {why}.");
            return;
        }
        _treePoints ??= new TreePointsWindow();
        _treePoints.ShowPoints(game.ClientArea.X, game.ClientArea.Y, game.ClientArea.Width, game.ClientArea.Height, points);
        if (_treePointsTimer is null)
        {
            _treePointsTimer = new DispatcherTimer { Interval = PointsShownFor };
            _treePointsTimer.Tick += (_, _) => HideTreePoints();
        }
        _treePointsTimer.Start();
        _pointsFrom = reader.Snapshot().Position;
        _log.Info(SightLog, $"{points.Count(p => p.CanAim)} arbre(s) visable(s) sur {points.Count}, cap {cap:0}° ({source}){(_lastSnapshot?.Action?.Type == "Extract" ? " (pendant une récolte)" : "")} : "
            + string.Join(" ; ", points.Select(p => $"{p.Tree.Name} à {p.Tree.ScreenDistance:0.0} → ({p.X:0}, {p.Y:0}){(p.Reason is { } r ? $" {r}" : "")}")) + ".");
        if (DateTime.Now - _sightCapturedAt >= SightCaptureInterval)
        {
            _sightCapturedAt = DateTime.Now;
            FireAndLog(Task.Run(() => KeepSightCaptureAsync(points)), "Image des points des arbres");
        }
    }

    // v0.5.4 et v0.5.5 : direction du personnage, celle que W donnera à la caméra.
    // Après une marche : la goutte de la mini-carte. Avec le chariot, si le calcul est d'accord à 4° près, c'est lui le plus juste
    // (7 images sur 7). Pendant et après une coupe : le calcul.
    private async Task<(double? Heading, string Why, string Source)> ReadHeadingAsync()
    {
        var (heading, why, mounted) = (_heading.Heading, _heading.Why, _lastSnapshot?.MountedOn is not null);
        if (!_heading.FromWalk || heading is not { } computed)
        {
            return (heading, why, "calcul");
        }
        // Capture hors du fil de l'interface (elle le figeait quelques dizaines de ms).
        if (await Task.Run(CaptureGameNow) is not { } map)
        {
            return (heading, why, "calcul");
        }
        if (await Task.Run(() => MinimapDrop.Read(map, out _)) is not { } seen)
        {
            return (heading, why, "calcul, goutte pas lue");
        }
        return mounted && CameraHeading.Gap(seen, computed) <= 4
            ? (computed, why, $"calcul, goutte {seen:0}°")
            : (seen, why, $"goutte, calcul {computed:0}°");
    }

    // Caméra après W et hauteurs du sol autour du personnage, ou la raison de ne pas pouvoir calculer.
    private (GameCamera Camera, GroundMap Ground)? BuildSight(PlayerSnapshot s, double? cap, string capWhy, out string why, bool standing = false, bool fleeing = false)
    {
        why = s.Position is null ? "position pas lue"
            : s.Indoors ? "personnage dans un bâtiment"
            : !Engine.WalkRule.MayAim(s.Walking, standing, fleeing) ? "le personnage marche encore : s'arrêter, puis W"
            : cap is null ? $"direction du personnage inconnue ({capWhy}) : faire deux pas, puis W"
            : "";
        if (why.Length > 0 || s.Position is not { } me || cap is not { } heading)
        {
            return null;
        }
        var cell = WorldGeometry.CellOfMoving(me);
        var ground = new GroundMap(_terrainStore?.Around(cell.East, cell.North, SightRange + 2) ?? []);
        if (ground.PlayerHeight(cell) is not { } feet)
        {
            why = "terrain pas encore lu ici";
            return null;
        }
        var (x, z) = WorldGeometry.OfMoving(me);
        return (new GameCamera(new WorldPoint(x, feet, z), heading, Driving: s.MountedOn is not null), ground);
    }

    private (IReadOnlyList<TreePoint> Points, string? Why) LocateTrees(ServerReader reader, ScreenRect area, double? cap, string capWhy)
    {
        var s = reader.Snapshot();
        if (BuildSight(s, cap, capWhy, out var why) is not { } sight)
        {
            return ([], why);
        }
        var (camera, ground) = sight;
        var trees = s.Resources.Where(r => r.IsTree && r.ScreenDistance <= SightRange && r.Health is not <= 0);
        var points = TreeSight.Locate(camera, ground, trees, area.Width, area.Height,
                (px, py) => HoverOutline.IsInterface(px / area.Width, py / area.Height))
            .Where(p => p.Reason != "hors de l'écran").Take(MaxTreePoints).ToList();
        return points.Count == 0 ? (points, $"aucun arbre connu à l'écran à moins de {SightRange:0} cases") : (points, null);
    }

    // Image du jeu avec une croix sur chaque point (la fenêtre des points n'est jamais dans les captures).
    private async Task KeepSightCaptureAsync(IReadOnlyList<TreePoint> points)
    {
        if (CaptureGameNow() is not { } frame)
        {
            return;
        }
        var pixels = (byte[])frame.Pixels.Clone();
        void Paint(int x, int y)
        {
            if (x >= 0 && y >= 0 && x < frame.Width && y < frame.Height)
            {
                var i = (y * frame.Width + x) * 4;
                (pixels[i], pixels[i + 1], pixels[i + 2]) = (220, 70, 255);
            }
        }
        foreach (var p in points)
        {
            int x = (int)p.X, y = (int)p.Y;
            for (var d = -(int)p.HalfWidth; d <= (int)p.HalfWidth; d++)
            {
                Paint(x + d, y);
                Paint(x + d, y + 1);
            }
            for (var d = -12; d <= 12; d++)
            {
                Paint(x, y + d);
                Paint(x + 1, y + d);
            }
        }
        await SaveAnalysisAsync(new Frame { Pixels = pixels, Width = frame.Width, Height = frame.Height, CapturedAt = frame.CapturedAt, Source = frame.Source }, "points-arbres");
    }
}

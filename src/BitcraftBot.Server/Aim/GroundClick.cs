using BitcraftBot.Server.World;

namespace BitcraftBot.Server.Aim;

// Libre : rien autour. Encombree : une ressource tout près à l'écran, mais pas sur la case visée. Occupee : case prise.
public enum GroundSpot { Libre, Encombree, Occupee }

// Une place où cliquer au sol.
public readonly record struct GroundPlace(int X, int Y, ServerPosition Target, GroundSpot Spot);

// Choix des places d'un clic au sol (22/12). Fonctions pures.
// Règle du jeu (MoveRecognizer.cs, PlayerActionController.cs, AbilityMove.cs) : « Move To Cursor » ne vise que le sol. Un arbre, un
// bâtiment ou un animal sous la souris n'arrête pas le clic et n'est jamais utilisé ; l'interface le bloque, et un personnage (contour
// bleu) attire le but sur sa case. Si la place est occupée, le jeu va à la case libre voisine.
public static class GroundClick
{
    public const double ClearOfResourcePx = 55;
    public const int EdgePx = 30;

    // Places survolées au plus, de chaque sorte, avant de cliquer (chaque survol coûte environ 0,3 s).
    public const int MaxPlaces = 4;

    // Une ressource à cette distance de la case visée (cases de l'écran) : la marche pourrait échouer (case pleine).
    public const double ClearCases = 1;

    // nearOnScreen : une ressource est tout près du pixel.
    public static GroundSpot Judge(ServerPosition target, bool nearOnScreen, IEnumerable<ServerPosition> resources) =>
        !nearOnScreen ? GroundSpot.Libre
        : resources.Any(r => r.ScreenDistanceTo(target) <= ClearCases) ? GroundSpot.Occupee
        : GroundSpot.Encombree;

    // Places à survoler, dans l'ordre : les libres d'abord, puis les encombrées ; « each » au plus de chaque.
    public static IReadOnlyList<T> Order<T>(IEnumerable<(T Place, GroundSpot Spot)> places, int each)
    {
        var all = places.ToList();
        return all.Where(p => p.Spot == GroundSpot.Libre).Take(each)
            .Concat(all.Where(p => p.Spot == GroundSpot.Encombree).Take(each)).Select(p => p.Place).ToList();
    }

    // Places de « targets », dans l'ordre : d'abord les libres, puis, si walkOnly (touches du jeu relues : le clic gauche ne fait que
    // marcher), celles qui touchent une ressource (jamais sa case même). Jamais sur l'interface, le personnage ou un véhicule (règle de Julien), ni en eau profonde.
    public static IReadOnlyList<GroundPlace> Places(GameCamera camera, GroundMap ground, IEnumerable<ServerPosition> vehicles,
        IEnumerable<ServerPosition> resources, IEnumerable<ServerPosition> targets, int width, int height,
        Func<double, double, bool> isInterface, bool walkOnly)
    {
        var forbidden = TrunkAim.Forbidden(camera, ground, vehicles, width, height);
        var spots = resources.ToList();
        var resourcePixels = spots
            .Select(r =>
            {
                var (x, z) = WorldGeometry.OfFixed(r);
                var y = ground.PlayerHeight(WorldGeometry.CellOfFixed(r)) ?? camera.Feet.Y;
                return camera.Project(new WorldPoint(x, y, z), width, height);
            })
            .Where(p => p is not null).Select(p => p!.Value).ToList();
        var places = new List<(GroundPlace Place, GroundSpot Spot)>();
        foreach (var target in targets)
        {
            var (x, z) = WorldGeometry.OfMoving(target);
            // Terrain inconnu ou eau où l'on nage (D-118) : pas de clic.
            if (ground.At(WorldGeometry.CellOfMoving(target)) is not { } level || level.Water - level.Ground >= WorldGeometry.SwimDepth
                || camera.Project(new WorldPoint(x, level.Ground, z), width, height) is not { } p
                || p.X < EdgePx || p.Y < EdgePx || p.X > width - EdgePx || p.Y > height - EdgePx
                || isInterface(p.X / width, p.Y / height)
                || forbidden.Any(zone => zone.Contains(p.X, p.Y)))
            {
                continue;
            }
            var spot = Judge(target, resourcePixels.Any(r => Math.Abs(r.X - p.X) + Math.Abs(r.Y - p.Y) < ClearOfResourcePx), spots);
            places.Add((new GroundPlace((int)Math.Round(p.X), (int)Math.Round(p.Y), target, spot), spot));
        }
        return Order(places.Where(p => walkOnly || p.Spot == GroundSpot.Libre), MaxPlaces);
    }

    // Marge ajoutée autour des véhicules quand la place choisie montre un contour : le chariot et la chèvre de Julien ont eux aussi un
    // contour vert, et une direction lue à 3° près décale leur image d'environ 30 pixels.
    public const double CoveredMargin = 40;

    // Juste avant le clic : ce pixel est-il maintenant sur un véhicule ou le personnage ? La caméra suit le personnage (aimedFrom → now).
    public static bool OnVehicle(GameCamera camera, GroundMap ground, ServerPosition aimedFrom, ServerPosition now,
        IEnumerable<ServerPosition> vehicles, int width, int height, double x, double y, double margin = 0)
    {
        var (x0, z0) = WorldGeometry.OfMoving(aimedFrom);
        var (x1, z1) = WorldGeometry.OfMoving(now);
        var feetY = ground.PlayerHeight(WorldGeometry.CellOfMoving(now)) ?? camera.Feet.Y;
        var moved = camera with { Feet = new WorldPoint(camera.Feet.X + x1 - x0, feetY, camera.Feet.Z + z1 - z0) };
        return TrunkAim.Forbidden(moved, ground, vehicles, width, height).Any(zone =>
            x >= zone.Left - margin && x <= zone.Right + margin && y >= zone.Top - margin && y <= zone.Bottom + margin);
    }

    // But derrière la caméra (elle est dans le dos du personnage : au-delà de 1,5 case, rien de ce qui est derrière lui ne se voit
    // hors de la barre du bas) : petit pas vers le but, d'abord tout droit, puis de biais. Le personnage se tourne, la caméra aussi.
    public static IReadOnlyList<ServerPosition> TurnTargets(ServerPosition me, ServerPosition goal)
    {
        var angle = Math.Atan2(goal.Z - me.Z, goal.X - me.X);
        return new[] { (0.6, 0), (0.8, 0), (0.6, 30), (0.6, -30), (1, 45), (1, -45) }
            .Select(s => (Reach: s.Item1 * 3, Angle: angle + s.Item2 * Math.PI / 180))
            .Select(s => new ServerPosition(me.X + s.Reach * Math.Cos(s.Angle), me.Z + s.Reach * Math.Sin(s.Angle))).ToList();
    }
}

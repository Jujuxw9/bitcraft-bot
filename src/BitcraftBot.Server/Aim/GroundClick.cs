using BitcraftBot.Server.World;

namespace BitcraftBot.Server.Aim;

// Une place où cliquer au sol. Free : rien autour ; sinon une ressource est à moins de GroundClick.ClearOfResourcePx pixels.
public readonly record struct GroundPlace(int X, int Y, ServerPosition Target, bool Free);

// Choix des places d'un clic au sol (22/12). Fonctions pures.
// Règle du jeu (MoveRecognizer.cs, PlayerActionController.cs, AbilityMove.cs) : « Move To Cursor » ne vise que le sol. Un arbre, un
// bâtiment ou un animal sous la souris n'arrête pas le clic et n'est jamais utilisé ; seule l'interface le bloque. Si la place est
// occupée, le jeu va à la case libre voisine.
public static class GroundClick
{
    public const double ClearOfResourcePx = 55;
    public const int EdgePx = 30;

    // Places survolées au plus avant de cliquer (chaque survol coûte environ 0,3 s).
    public const int MaxPlaces = 4;

    // Places de « targets », dans l'ordre : d'abord les libres, puis, si walkOnly (touches du jeu relues : le clic gauche ne fait que
    // marcher), celles qui touchent une ressource. Jamais sur l'interface, le personnage ou un véhicule (règle de Julien), ni en eau profonde.
    public static IReadOnlyList<GroundPlace> Places(GameCamera camera, GroundMap ground, IEnumerable<ServerPosition> vehicles,
        IEnumerable<ServerPosition> resources, IEnumerable<ServerPosition> targets, int width, int height,
        Func<double, double, bool> isInterface, bool walkOnly)
    {
        var forbidden = TrunkAim.Forbidden(camera, ground, vehicles, width, height);
        var resourcePixels = resources
            .Select(r =>
            {
                var (x, z) = WorldGeometry.OfFixed(r);
                var y = ground.PlayerHeight(WorldGeometry.CellOfFixed(r)) ?? camera.Feet.Y;
                return camera.Project(new WorldPoint(x, y, z), width, height);
            })
            .Where(p => p is not null).Select(p => p!.Value).ToList();
        var places = new List<GroundPlace>();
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
            var free = !resourcePixels.Any(r => Math.Abs(r.X - p.X) + Math.Abs(r.Y - p.Y) < ClearOfResourcePx);
            places.Add(new GroundPlace((int)Math.Round(p.X), (int)Math.Round(p.Y), target, free));
        }
        return places.Where(p => p.Free).Concat(places.Where(p => !p.Free && walkOnly)).Take(MaxPlaces).ToList();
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

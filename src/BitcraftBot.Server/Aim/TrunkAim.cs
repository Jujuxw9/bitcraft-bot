using BitcraftBot.Server.World;

namespace BitcraftBot.Server.Aim;

// Rectangle de l'écran, en pixels.
public readonly record struct ScreenZone(double Left, double Top, double Right, double Bottom)
{
    public bool Contains(double x, double y) => x >= Left && x <= Right && y >= Top && y <= Bottom;
}

// Arbre choisi et points du tronc à essayer, du plus sûr au moins sûr.
public sealed record TrunkChoice(NearbyResource Tree, IReadOnlyList<(int X, int Y)> Points);

// v0.5.5 (D-124) : où poser la souris pour le premier coup. Fonction pure : aucune image, aucune souris.
// Le chariot est toujours là (Julien, 13/12) : sa place à l'écran est calculée, et aucun point n'y tombe jamais.
public static class TrunkAim
{
    // Au-delà, 2° d'erreur suffisent à rater un tronc fin (essai du 13/12). En cases de l'écran (N, E).
    public const double MaxCases = 4;
    public const int MaxPoints = 8;

    // Chariot ou monture, en unités du jeu : 5 autour de son centre, 5 de haut ; le personnage est aux poignées, 5,42 devant.
    private const double VehicleRadius = 5.5;
    private const double VehicleHeight = 5;
    private const double HandlesAhead = 5.42;
    private const double BodyRadius = 1.5;
    private const double BodyHeight = 6;
    private const double Margin = 12;

    // 22/12 : le jeu donne M à la forme la plus proche de la caméra sur la ligne de la souris (MouseHover.cs, RaycastAll), quel que
    // soit l'arbre. Un arbre dont le modèle n'est pas mesuré (planté, fertile, érable, arbre mort…) n'était pas compté : il pouvait
    // cacher l'arbre visé et recevoir le coup. Il a maintenant une forme supposée, large.
    private static readonly Trunk UnknownTrunk = new(0, 0, 4, -3, 48);
    // Arbre interdit : aucun point sur sa silhouette, devant OU derrière l'arbre visé (la souris peut passer à côté du tronc et
    // toucher ce qui est derrière) ; marge en pixels pour environ 3° d'erreur de direction.
    private const double GuardMargin = 40;

    // 23/12 : petit objet apparu en frappant (géode, graine, réserve ; HarvestDrops) : M le ramasserait au lieu de frapper. Taille pas
    // mesurée : supposée, un peu plus large qu'une petite case. À vérifier en jeu.
    private static readonly Trunk DropShape = new(0, 0, 3, -1, 5);

    // Ressource basse sans modèle mesuré (roche hors liste, silex, buisson…) : tailles supposées, d'après celles qui sont mesurées.
    private static readonly Trunk UnknownRock = new(0, 0, 8, -3, 12);
    private static readonly Trunk UnknownPlant = new(0, 0, 3, -1, 6);

    private static Trunk LowShape(NearbyResource t) =>
        t.Tag is { } tag && (tag.StartsWith("Rock", StringComparison.Ordinal) || tag.Contains("Ore", StringComparison.Ordinal)) ? UnknownRock : UnknownPlant;

    // Hauteur sur le tronc et erreur de direction supposée (degrés) : le point calculé d'abord, puis juste à côté.
    private static readonly (double Height, double Turn)[] Tries =
        [(8, 0), (11, 0), (6, 0), (8, 1.5), (8, -1.5), (14, 0), (8, 3), (8, -3), (11, 2), (11, -2)];

    // Endroits interdits : véhicules de Julien et personnage. vehicles : positions lues sur le serveur.
    public static IReadOnlyList<ScreenZone> Forbidden(GameCamera camera, GroundMap ground, IEnumerable<ServerPosition> vehicles, int width, int height)
    {
        var zones = new List<ScreenZone>();
        void Add(double x, double y, double z, double radius, double tall)
        {
            if (Box(camera, new WorldPoint(x, y, z), radius, tall, width, height) is { } zone)
            {
                zones.Add(zone);
            }
        }
        var (feet, heading) = (camera.Feet, camera.Heading * Math.PI / 180);
        if (camera.Driving)
        {
            Add(feet.X, feet.Y, feet.Z, VehicleRadius, VehicleHeight);
            Add(feet.X + HandlesAhead * Math.Sin(heading), feet.Y, feet.Z + HandlesAhead * Math.Cos(heading), BodyRadius, BodyHeight);
        }
        else
        {
            Add(feet.X, feet.Y, feet.Z, BodyRadius, BodyHeight);
        }
        foreach (var v in vehicles)
        {
            var (x, z) = WorldGeometry.OfMoving(v);
            Add(x, ground.PlayerHeight(WorldGeometry.CellOfMoving(v)) ?? feet.Y, z, VehicleRadius, VehicleHeight);
        }
        return zones;
    }

    // Arbre demandé s'il est assez près et visible ; sinon le plus proche que l'on accepte. null = rien de sûr à viser.
    public static TrunkChoice? Choose(GameCamera camera, GroundMap ground, IReadOnlyList<NearbyResource> trees, ulong wanted,
        Func<NearbyResource, bool> accept, IReadOnlyList<ScreenZone> forbidden, int width, int height, Func<double, double, bool> isInterface,
        IReadOnlyList<ServerPosition>? placed = null, IReadOnlyList<ServerPosition>? dropped = null)
    {
        foreach (var tree in trees.Where(t => t.ScreenDistance <= MaxCases && t.Health is not <= 0 && (t.EntityId == wanted || accept(t)))
                     .OrderBy(t => t.EntityId == wanted ? 0 : 1).ThenBy(t => t.ScreenDistance))
        {
            if (Points(camera, ground, trees, tree, forbidden, width, height, isInterface, placed, dropped) is { Count: > 0 } points)
            {
                return new TrunkChoice(tree, points);
            }
        }
        return null;
    }

    // Points du tronc visibles : dans l'écran, hors de l'interface, hors du chariot, pas derrière un autre tronc.
    public static IReadOnlyList<(int X, int Y)> Points(GameCamera camera, GroundMap ground, IReadOnlyList<NearbyResource> trees, NearbyResource tree,
        IReadOnlyList<ScreenZone> forbidden, int width, int height, Func<double, double, bool> isInterface,
        IReadOnlyList<ServerPosition>? placed = null, IReadOnlyList<ServerPosition>? dropped = null)
    {
        if (Place(ground, tree) is not { } target)
        {
            return [];
        }
        // 23/12 : une roche ou une plante visée est basse : toute autre ressource peut passer devant, même sans modèle mesuré.
        var low = RockSight.ShapeOf(tree.Name) is not null;
        var others = trees.Where(t => t.EntityId != tree.EntityId && t.Health is not <= 0).Select(t => Place(ground, t)
            ?? (t.IsTree || t.Tag is null ? Rough(camera, ground, t.Position) : low ? Rough(camera, ground, t.Position, LowShape(t)) : null)).OfType<Placed>().ToList();
        // Jamais M sur un arbre planté, fertile ou inconnu, ni sur un objet posé : leur silhouette entière est interdite.
        var guarded = trees.Where(t => t.EntityId != tree.EntityId && IsGuarded(t)).Select(t => t.Position).Concat(placed ?? [])
            .Select(p => Rough(camera, ground, p)).ToList();
        // E-011 : une roche est basse : hauteurs calculées d'après sa forme. Arbres : inchangé.
        var tries = RockSight.ShapeOf(tree.Name) is { } rock ? RockSight.Tries(rock) : Tries;
        var points = new List<(int X, int Y)>();
        foreach (var (h, turn) in tries)
        {
            var view = camera with { Heading = camera.Heading + turn };
            if (h > target.Trunk.Top || view.Project(target.Up(h), width, height) is not { } at
                || at.X < 10 || at.X > width - 10 || at.Y < 10 || at.Y > height - 10
                || isInterface(at.X, at.Y) || forbidden.Any(z => z.Contains(at.X, at.Y))
                || others.Any(o => Hides(view, o, at, width, height))
                || guarded.Any(g => Covers(camera, g, at, width, height, GuardMargin))
                || DropOver(camera, ground, dropped ?? [], at, width, height))
            {
                continue;
            }
            var point = ((int)Math.Round(at.X), (int)Math.Round(at.Y));
            if (!points.Contains(point))
            {
                points.Add(point);
            }
            if (points.Count == MaxPoints)
            {
                break;
            }
        }
        // Le centre calculé lui-même doit être visible : sinon on ne vise que des bords, trop risqué.
        return points.Count > 0 && tries.Where(t => t.Turn == 0).Any(t => camera.Project(target.Up(t.Height), width, height) is { } c
            && points.Contains(((int)Math.Round(c.X), (int)Math.Round(c.Y)))) ? points : [];
    }

    // Arbre que le bot n'a pas le droit de toucher : ni sauvage de la liste, ni sauvage connu hors liste. Une ressource sans
    // étiquette (données du jeu périmées) compte comme un arbre inconnu. Une pousse plantée (« Planted Pine Sapling », étiquette
    // Sapling, pas Tree) est gardée aussi : elle n'a que quelques points de vie.
    public static bool IsGuarded(NearbyResource t) => (t.IsTree || t.Tag is null || HarvestTargets.LooksPlanted(t)) && t.Health is not <= 0 && !WildTrees.IsKnownWild(t);

    // Forme supposée, au centre de la case ; sol pas lu : hauteur des pieds du personnage (jamais ignoré faute de relief).
    private static Placed Rough(GameCamera camera, GroundMap ground, ServerPosition at, Trunk? shape = null)
    {
        var (x, z) = WorldGeometry.OfFixed(at);
        return new Placed(shape ?? UnknownTrunk, x, ground.At(WorldGeometry.CellOfFixed(at))?.Ground ?? camera.Feet.Y, z);
    }

    private sealed record Placed(Trunk Trunk, double X, double Ground, double Z)
    {
        public WorldPoint Up(double h) => new(X, Ground + h, Z);
    }

    private static Placed? Place(GroundMap ground, NearbyResource tree)
    {
        if (TreeSight.TrunkOf(tree.Name) is not { } trunk || ground.At(WorldGeometry.CellOfFixed(tree.Position)) is not { } cell)
        {
            return null;
        }
        var (x, z) = TreeSight.Axis(tree, trunk);
        return new Placed(trunk, x, cell.Ground, z);
    }

    // Un tronc plus proche de la caméra passe-t-il devant ce point ? Les troncs penchent à l'écran : place prise à la même hauteur.
    private static bool Hides(GameCamera camera, Placed o, (double X, double Y, double Depth) at, int width, int height)
    {
        for (var h = o.Trunk.Bottom; h <= o.Trunk.Top; h += 0.5)
        {
            if (camera.Project(o.Up(h), width, height) is { } p && p.Depth < at.Depth - 1 && Math.Abs(p.Y - at.Y) <= 8
                && Math.Abs(p.X - at.X) <= GameCamera.Focal(height) * o.Trunk.Radius / p.Depth + Margin)
            {
                return true;
            }
        }
        return false;
    }

    // Un petit objet apparu en frappant passe-t-il devant ce point (Depth : profondeur de la ressource visée) ?
    public static bool DropOver(GameCamera camera, GroundMap ground, IReadOnlyList<ServerPosition> dropped, (double X, double Y, double Depth) at, int width, int height) =>
        dropped.Any(p => Covers(camera, Rough(camera, ground, p, DropShape), at, width, height, Margin, inFront: true));

    // Profondeur d'une ressource à l'écran (null : pas à l'écran).
    public static double? DepthOf(GameCamera camera, GroundMap ground, NearbyResource tree, int width, int height) =>
        Place(ground, tree) is { } o ? camera.Project(o.Up(Math.Max(0, (o.Trunk.Bottom + Math.Min(o.Trunk.Top, 16)) / 2)), width, height)?.Depth : null;

    // Le point tombe-t-il sur la silhouette de cette chose, devant ou derrière (inFront : devant seulement) ?
    private static bool Covers(GameCamera camera, Placed o, (double X, double Y, double Depth) at, int width, int height, double margin, bool inFront = false)
    {
        for (var h = o.Trunk.Bottom; h <= o.Trunk.Top; h += 0.5)
        {
            if (camera.Project(o.Up(h), width, height) is { } p && (!inFront || p.Depth < at.Depth) && Math.Abs(p.Y - at.Y) <= margin
                && Math.Abs(p.X - at.X) <= GameCamera.Focal(height) * o.Trunk.Radius / p.Depth + margin)
            {
                return true;
            }
        }
        return false;
    }

    private static ScreenZone? Box(GameCamera camera, WorldPoint foot, double radius, double tall, int width, int height)
    {
        double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
        for (var a = 0; a < 360; a += 30)
        {
            foreach (var h in new[] { -1, tall })
            {
                var (dx, dz) = (radius * Math.Sin(a * Math.PI / 180), radius * Math.Cos(a * Math.PI / 180));
                if (camera.Project(new WorldPoint(foot.X + dx, foot.Y + h, foot.Z + dz), width, height) is not { } p)
                {
                    return null;
                }
                (left, right) = (Math.Min(left, p.X), Math.Max(right, p.X));
                (top, bottom) = (Math.Min(top, p.Y), Math.Max(bottom, p.Y));
            }
        }
        return new ScreenZone(left - Margin, top - Margin, right + Margin, bottom + Margin);
    }
}

using BitcraftBot.Server.World;

namespace BitcraftBot.Server.Aim;

// Cylindre invisible du tronc : c'est lui, et lui seul, que la souris touche dans le jeu (pas le feuillage).
// X, Z : décalage de l'axe par rapport au centre de la case, avant rotation ; Radius : rayon ; en unités du jeu.
public sealed record Trunk(double X, double Z, double Radius, double Bottom, double Top);

// Un arbre placé à l'écran. Reason : pourquoi on ne peut pas le viser là (null = visable).
public sealed record TreePoint(NearbyResource Tree, double X, double Y, double HalfWidth, double Depth, string? Reason)
{
    public bool CanAim => Reason is null;
}

// v0.5.0 (D-116, étape 2) : où sont les arbres à l'écran, par le calcul. Fonction pure : aucune image, aucune souris.
public static class TreeSight
{
    // Hauteur visée au-dessus du pied : plus haut que les fougères et les buissons, sous le haut de l'écran.
    public const double AimHeight = 8;

    // Mesures des modèles du jeu (fiche 4, 2.7).
    private static readonly Dictionary<string, Trunk> Trunks = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Young Oak Tree"] = new(-0.48, 0, 3.00, -1, 48),
        ["Mature Oak Tree"] = new(-4.35, 0, 7.25, -3, 55),
        ["Young Beech Tree"] = new(-1.2, -0.41, 1.67, -2, 31),
        ["Mature Beech Tree"] = new(0, 0, 1.24, -1, 26),
        ["Young Birch Tree"] = new(0, 0, 1.22, -2, 36),
        ["Mature Birch Tree"] = new(0, 0, 1.80, -1, 48),
        ["Young Spruce Tree"] = new(0, 0, 3.61, 2, 26),
        ["Mature Spruce Tree"] = new(0, 0, 1.62, -4, 49),
        ["Young Pine Tree"] = new(0, 0, 2.56, -5, 45),
        ["Mature Pine Tree"] = new(0, 0, 2.00, -5, 45),
        ["Ancient Pine Tree"] = new(0, 0, 2.40, -6, 54),
        ["Mature Cypress Tree"] = new(-0.62, 1.72, 8.85, -2, 43),
        ["Stunted Cypress Tree"] = new(-0.41, -0.68, 4.00, -5, 20),
    };

    // E-011 : une roche permise a aussi sa forme (RockSight) ; les noms des troncs et des roches ne se croisent pas.
    public static Trunk? TrunkOf(string name) => Trunks.GetValueOrDefault(name) ?? RockSight.ShapeOf(name)?.Body;

    // Centre de l'axe du tronc dans le monde : le modèle est tourné de 30 × direction + 30 degrés.
    public static (double X, double Z) Axis(NearbyResource tree, Trunk trunk)
    {
        var (x, z) = WorldGeometry.OfFixed(tree.Position);
        // Direction inconnue (−1) : angle tiré au hasard par le jeu, on vise le centre de la case.
        if (tree.Direction12 is not (>= 0 and var d))
        {
            return (x, z);
        }
        var a = (30 * d + 30) * Math.PI / 180;
        return (x + trunk.X * Math.Cos(a) + trunk.Z * Math.Sin(a), z - trunk.X * Math.Sin(a) + trunk.Z * Math.Cos(a));
    }

    // Arbres placés à l'écran, du plus proche au plus lointain. isInterface : zones du HUD, en pixels.
    public static IReadOnlyList<TreePoint> Locate(GameCamera camera, GroundMap ground, IEnumerable<NearbyResource> trees,
        int width, int height, Func<double, double, bool> isInterface)
    {
        var seen = new List<(NearbyResource Tree, Trunk Trunk, double X, double Y, double Half, double Depth, double TopY, double BottomY)>();
        foreach (var tree in trees.OrderBy(t => t.Distance))
        {
            if (TrunkOf(tree.Name) is not { } trunk || ground.At(WorldGeometry.CellOfFixed(tree.Position)) is not { } cell)
            {
                continue;
            }
            var (x, z) = Axis(tree, trunk);
            WorldPoint Up(double h) => new(x, cell.Ground + h, z);
            if (camera.Project(Up(AimHeight), width, height) is not { } at)
            {
                continue;
            }
            var half = GameCamera.Focal(height) * trunk.Radius / at.Depth;
            var top = camera.Project(Up(trunk.Top), width, height)?.Y ?? 0;
            var bottom = camera.Project(Up(trunk.Bottom), width, height)?.Y ?? height;
            seen.Add((tree, trunk, at.X, at.Y, half, at.Depth, top, bottom));
        }
        return seen.Select(s =>
        {
            var reason = s.X < 0 || s.X >= width || s.Y < 0 || s.Y >= height ? "hors de l'écran"
                : isInterface(s.X, s.Y) ? "sous l'interface"
                : seen.FirstOrDefault(o => o.Depth < s.Depth - 1 && Math.Abs(o.X - s.X) <= o.Half && s.Y >= o.TopY && s.Y <= o.BottomY) is { Tree: { } front }
                    ? $"caché par « {front.Name} »"
                : null;
            return new TreePoint(s.Tree, s.X, s.Y, s.Half, s.Depth, reason);
        }).ToList();
    }
}

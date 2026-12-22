using BitcraftBot.Server.World;

namespace BitcraftBot.Server.Aim;

// Forme cliquable d'une roche. Body : cylindre droit qui la remplace (Trunk, unités du jeu) ; Reach : demi-longueur la plus
// grande (les gros rochers sont des capsules couchées).
public sealed record RockShape(Trunk Body, double Reach);

// E-011 : où viser une roche. Mesures prises dans les modèles officiels du jeu 1.1 (capsules de la couche « ResourceColliders »,
// les seules que la souris touche), avec le même calcul que celui qui redonne la table des troncs (TreeSight).
// Une roche est basse : les hauteurs de visée des arbres (6 à 14) passeraient au-dessus. À vérifier en jeu.
public static class RockSight
{
    private static readonly Dictionary<string, RockShape> Shapes = new(StringComparer.Ordinal)
    {
        ["Limestone Boulder"] = new(new(0, -0.03, 2.50, -1.9, 3.1), 2.5),
        ["Limestone Outcrop"] = new(new(0.23, 0.07, 3.86, -4.4, 7.3), 9.2),
        ["Large Limestone Outcrop"] = new(new(2.17, 0, 5.86, -12, 17.4), 16.4),
        ["Large Limestone Rock"] = new(new(-1.22, 1.57, 12.25, -11, 13.5), 12.3),
        ["Large Limestone Boulder"] = new(new(0.15, 1.57, 12.25, -11, 13.5), 12.3),
        ["Limestone Rock Formation"] = new(new(1.09, -0.03, 13.29, -12.7, 13.9), 13.3),
        ["Shale Boulder"] = new(new(0.07, 0.69, 3.11, -3.0, 3.2), 3.1),
        ["Sandstone Boulder"] = new(new(0, -0.04, 4.80, -2.8, 6.8), 4.8),
        ["Granite Boulder"] = new(new(0.07, 0.69, 3.11, -3.0, 3.2), 3.1),
        ["Sodalite Outcrop"] = new(new(0.83, 0.65, 5.96, -7.5, 19.9), 13.7),
    };

    public static RockShape? ShapeOf(string name) => Shapes.GetValueOrDefault(name);

    // Hauteur du centre de la forme, sans descendre sous le tiers de ce qui dépasse du sol.
    public static double AimHeight(RockShape shape) => Math.Max((shape.Body.Bottom + shape.Body.Top) / 2, shape.Body.Top * 0.3);

    // Points à essayer : le centre, puis un peu plus haut, puis juste à côté (2° d'erreur de direction au plus : roche étroite).
    public static (double Height, double Turn)[] Tries(RockShape shape)
    {
        var h = AimHeight(shape);
        var up = Math.Min(h + shape.Body.Radius * 0.4, shape.Body.Top * 0.8);
        return [(h, 0), (up, 0), (h, 1), (h, -1), (up, 1), (up, -1), (h, 2), (h, -2)];
    }

    // Rayon et plus grande demi-longueur attendus à l'écran, en pixels (null : roche inconnue ou pas à l'écran).
    public static (double Radius, double Reach)? SizeOnScreen(GameCamera camera, GroundMap ground, NearbyResource rock, int width, int height)
    {
        if (ShapeOf(rock.Name) is not { } shape || ground.At(WorldGeometry.CellOfFixed(rock.Position)) is not { } cell)
        {
            return null;
        }
        var (x, z) = TreeSight.Axis(rock, shape.Body);
        return camera.Project(new WorldPoint(x, cell.Ground + AimHeight(shape), z), width, height) is { } at
            ? (GameCamera.Focal(height) * shape.Body.Radius / at.Depth, GameCamera.Focal(height) * shape.Reach / at.Depth)
            : null;
    }

    // 1 case de l'écran, en unités du jeu (3 petites cases : 17,3 vers l'est, 15 vers le nord ; la plus petite, par prudence).
    private const double CaseUnits = 15;
    private const double ClearMargin = 0.35;

    // Une autre ressource ou un véhicule collé à la roche : le contour pourrait être le sien. null = rien à côté.
    public static string? WhyCrowded(PlayerSnapshot s, NearbyResource rock)
    {
        if (ShapeOf(rock.Name) is not { } shape)
        {
            return "forme de la roche inconnue";
        }
        if (s.Resources.FirstOrDefault(r => r.EntityId == rock.EntityId) is not { } live || live.Health is <= 0)
        {
            return "roche plus là sur le serveur";
        }
        var clear = shape.Reach / CaseUnits + ClearMargin;
        // Une roche permise du même palier serait acceptée à sa place : elle ne gêne pas.
        if (s.Resources.FirstOrDefault(r => r.EntityId != rock.EntityId && r.Health is not <= 0 && !(WildRocks.IsWild(r) && r.Tier == rock.Tier)
            && r.Position.ScreenDistanceTo(rock.Position) <= clear) is { } other)
        {
            return $"« {other.Name} » collé à la roche";
        }
        return s.Vehicles.Any(v => v.ScreenDistanceTo(rock.Position) <= clear) ? "chariot collé à la roche" : null;
    }
}

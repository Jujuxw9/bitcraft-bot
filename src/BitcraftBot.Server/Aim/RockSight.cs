using BitcraftBot.Server.World;

namespace BitcraftBot.Server.Aim;

// Forme cliquable d'une roche ou d'une plante. Body : cylindre droit qui la remplace (Trunk, unités du jeu) ; Reach : demi-longueur la plus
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

        // E-012 : plantes sauvages, même mesure. Reach : moitié de la plus grande dimension du modèle (groupe LOD, touffe d'herbe
        // comprise) quand elle est connue, 3,5 sinon (les petites plantes mesurées font 5,7 à 7,2) ; jamais moins que la capsule.
        ["Bush"] = new(new(0, 0, 3.24, -0.8, 9.6), 5.2),
        ["Ferns"] = new(new(-0.02, -0.22, 2.13, -0.2, 4.1), 3.5),
        ["Pine Weed"] = new(new(-0.12, 0.09, 2.00, -1.0, 3.0), 3.6),
        ["Ghost Succulent"] = new(new(0, 0, 1.06, -1.6, 15.2), 8.4),
        ["Jute"] = new(new(0.03, -0.03, 2.60, -6.3, 8.5), 7.4),
        ["Daisies"] = new(new(0, 0, 2.72, -3.5, 1.9), 3.5),
        ["Daisy"] = new(new(0, 0, 2.72, -3.5, 1.9), 3.5),
        ["Lavender"] = new(new(0, 0, 3.73, -4.5, 3.0), 3.7),
        ["Dandelions"] = new(new(0.12, 0.12, 1.96, -1.3, 2.6), 3.5),
        ["Peppermint"] = new(new(0, 0, 2.43, -1.1, 3.8), 3.5),
        ["Aloe"] = new(new(0, 0, 3.73, -4.5, 3.0), 3.7),
        ["Snowdrop Flowers"] = new(new(0, 0, 3.20, -1.8, 4.6), 3.5),
        ["Marigold"] = new(new(0, 0, 3.73, -4.5, 3.0), 3.7),
        ["Thyme"] = new(new(0, 0, 3.73, -4.5, 3.0), 3.7),
        ["Bluebell"] = new(new(0, 0, 3.73, -4.5, 3.0), 3.7),
        ["Rosemary"] = new(new(0, 0, 3.73, -4.5, 3.0), 3.7),
        ["Strawberry Bush"] = new(new(0, 0, 1.88, -1.4, 3.3), 3.5),
        ["Honeyberry Bush"] = new(new(0, 0, 1.88, -1.4, 3.3), 3.5),
        ["Juniper Berry Bush"] = new(new(0, 0, 1.88, -1.4, 3.3), 3.5),
        ["Button Mushrooms"] = new(new(0, 0, 2.08, -3.0, 1.2), 3.5),
        ["Chanterelles"] = new(new(0, 0, 2.08, -3.0, 1.2), 3.5),
        ["Russala"] = new(new(0, 0, 2.08, -1.7, 2.5), 3.5),
        ["Indigo Milk Cap"] = new(new(-0.35, 0.64, 2.08, -1.3, 2.9), 3.5),
    };

    public static RockShape? ShapeOf(string name) => Shapes.GetValueOrDefault(name);

    // Hauteur du centre de la forme, sans descendre sous le tiers de ce qui dépasse du sol.
    public static double AimHeight(RockShape shape) => Math.Max((shape.Body.Bottom + shape.Body.Top) / 2, shape.Body.Top * 0.3);

    // Points à essayer : le centre, puis un peu plus haut, puis juste à côté (2° d'erreur de direction au plus : roche étroite).
    // Forme plus étroite que la plus petite roche (2,5) : 1° au plus, sinon le point tombe à côté.
    public static (double Height, double Turn)[] Tries(RockShape shape)
    {
        var h = AimHeight(shape);
        var up = Math.Min(h + shape.Body.Radius * 0.4, shape.Body.Top * 0.8);
        var turn = shape.Body.Radius < 2.5 ? 0.5 : 1;
        return [(h, 0), (up, 0), (h, turn), (h, -turn), (up, turn), (up, -turn), (h, 2 * turn), (h, -2 * turn)];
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
        var kind = HarvestTargets.KindOf(rock);
        var what = kind == HarvestKind.Cueillette ? "plante" : "roche";
        if (ShapeOf(rock.Name) is not { } shape)
        {
            return $"forme de la {what} inconnue";
        }
        if (s.Resources.FirstOrDefault(r => r.EntityId == rock.EntityId) is not { } live || live.Health is <= 0)
        {
            return $"{what} plus là sur le serveur";
        }
        var clear = shape.Reach / CaseUnits + ClearMargin;
        // Une roche (ou une plante) permise du même palier serait acceptée à sa place : elle ne gêne pas.
        if (s.Resources.FirstOrDefault(r => r.EntityId != rock.EntityId && r.Health is not <= 0 && !((kind == HarvestKind.Cueillette ? WildPlants.IsWild(r) : WildRocks.IsWild(r)) && r.Tier == rock.Tier)
            && r.Position.ScreenDistanceTo(rock.Position) <= clear) is { } other)
        {
            return $"« {other.Name} » collé à la {what}";
        }
        return s.Vehicles.Any(v => v.ScreenDistanceTo(rock.Position) <= clear) ? $"chariot collé à la {what}" : null;
    }
}

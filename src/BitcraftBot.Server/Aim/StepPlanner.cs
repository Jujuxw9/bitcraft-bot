using BitcraftBot.Server.World;

namespace BitcraftBot.Server.Aim;

// v0.5.8 (E-001) : se placer face à un arbre. Fonctions pures, distances en cases de l'écran (ScreenDistanceTo),
// directions en degrés (0 = nord, 90 = est, WorldGeometry.Bearing).
// Essai du 18/12 : un arbre collé (0,5 case) montre seulement le bas du tronc, et un arbre derrière le personnage ou
// sous la barre d'action n'est pas visé. La bonne place : à IdealGap cases de l'arbre, face à lui (tronc entier visible,
// comme les arbres à 2 à 3,5 cases réussis le 18/12).
// Chez Julien, Z Q S D tournent la caméra (réglages lus le 18/12) : le personnage se déplace par clic gauche au sol
// (« Move To Cursor »). L'application projette donc ces places à l'écran (GameCamera) et clique dessus.
public static class StepPlanner
{
    // 3,1 cases : le clic pour se tourner vers l'arbre rapproche ensuite de 0,6 case environ (2e relecture) : on finit
    // vers 2,5 cases, comme les arbres réussis le 18/12.
    public const double IdealGap = 3.1;
    // Place acceptée : entre ces deux distances de l'arbre.
    public const double MinGap = 2.2;
    public const double MaxGap = 3.8;
    // Chariot lâché (pas tiré) : le personnage reste à cette distance de lui au plus (le butin n'y va qu'à 5 cases).
    public const double CartLimit = 4.5;
    // Arrivé : à cette distance du but au plus.
    public const double Arrived = 0.7;
    // Pas plus loin que ça du point de départ, quoi qu'il arrive.
    public const double MaxTravel = 6;
    // Pas pour se tourner vers l'arbre : distances essayées, en cases, dans sa direction.
    // 1,3 et 1,5 : en tirant le chariot, tout ce qui est à moins de 1,25 case devant est caché par lui (22/12).
    public static readonly double[] FaceSteps = [0.6, 0.8, 0.5, 1.3, 1.5];

    // Places possibles, de la meilleure à la moins bonne : à IdealGap (puis 2,8, puis 2,4) cases de l'arbre, à CartLimit
    // cases au plus du chariot quand il est lâché ; à distance égale de l'arbre, la plus proche du personnage d'abord.
    public static IReadOnlyList<ServerPosition> Goals(ServerPosition me, ServerPosition tree, ServerPosition? cart, bool towing)
    {
        var goals = new List<ServerPosition>();
        foreach (var gap in new[] { IdealGap, 2.8, 2.4 })
        {
            var ring = new List<ServerPosition>();
            for (var i = 0; i < 24; i++)
            {
                var a = i * Math.PI / 12;
                var candidate = Screen(tree.ScreenEast + gap * Math.Sin(a), tree.ScreenNorth + gap * Math.Cos(a));
                if (!towing && cart is { } c && candidate.ScreenDistanceTo(c) > CartLimit)
                {
                    continue;
                }
                if (candidate.ScreenDistanceTo(me) > MaxTravel)
                {
                    continue;
                }
                ring.Add(candidate);
            }
            goals.AddRange(ring.OrderBy(g => g.ScreenDistanceTo(me)));
        }
        return goals;
    }

    // Meilleure place, ou null.
    public static ServerPosition? Goal(ServerPosition me, ServerPosition tree, ServerPosition? cart, bool towing) =>
        Goals(me, tree, cart, towing) is { Count: > 0 } g ? g[0] : null;

    // Vrai si le personnage est déjà à une bonne distance de l'arbre (et assez près du chariot lâché).
    public static bool Placed(ServerPosition me, ServerPosition tree, ServerPosition? cart, bool towing)
    {
        var d = me.ScreenDistanceTo(tree);
        return d >= MinGap && d <= MaxGap && (towing || cart is not { } c || me.ScreenDistanceTo(c) <= CartLimit);
    }

    // Point à « cases » cases du personnage, dans la direction de l'arbre (pour se tourner vers lui).
    public static ServerPosition Toward(ServerPosition me, ServerPosition tree, double cases)
    {
        var de = tree.ScreenEast - me.ScreenEast;
        var dn = tree.ScreenNorth - me.ScreenNorth;
        var d = Math.Sqrt(de * de + dn * dn);
        return d < 1e-9 ? me : Screen(me.ScreenEast + de / d * cases, me.ScreenNorth + dn / d * cases);
    }

    // Direction du monde pour aller de « from » (qui bouge) vers « to » (qui bouge : un but).
    public static double BearingTo(ServerPosition from, ServerPosition to) =>
        WorldGeometry.Bearing(WorldGeometry.OfMoving(from), WorldGeometry.OfMoving(to));

    // Écart entre deux caps, entre -180 et 180.
    public static double Gap(double a, double b)
    {
        var r = (a - b) % 360;
        if (r > 180)
        {
            r -= 360;
        }
        else if (r <= -180)
        {
            r += 360;
        }
        return r;
    }

    private static ServerPosition Screen(double east, double north) => new(east * 3.0, north * 3.0);
}

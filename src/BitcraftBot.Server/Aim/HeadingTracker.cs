using BitcraftBot.Server.World;

namespace BitcraftBot.Server.Aim;

// v0.5.0 (D-116) : direction du personnage, avec les vraies longueurs du jeu (l'ancien calcul se trompait de 4° au plus).
// - en marche : direction du segment en cours (le personnage se tourne vers le bout du segment en 0,4 s) ;
// - en récolte : direction de la ressource frappée (à 5,7° près) ;
// - toute autre action qui le fait tourner, ou une téléportation : inconnue.
// Après W, la caméra regarde dans cette direction.
public sealed class HeadingTracker
{
    // Au-delà (unités du jeu entre deux lectures), ce n'est pas une marche.
    private const double MaxStep = 350;

    private static readonly HashSet<string> NeutralActions = new(StringComparer.Ordinal)
        { "None", "PlayerMove", "DeployableMove", "AbilityCustom", "UseItem", "MobileEmote" };

    private ServerPosition? _last;

    public double? Heading { get; private set; }

    public string Why { get; private set; } = "aucun déplacement vu";

    public void Update(PlayerSnapshot s)
    {
        if (s.Position is not { } p)
        {
            return;
        }
        var previous = _last;
        _last = p;
        var here = WorldGeometry.OfMoving(p);
        if (previous is { } q && Length(WorldGeometry.OfMoving(q), here) > MaxStep)
        {
            Forget("téléportation");
            return;
        }
        if (s.Destination is { } d && s.Walking == true)
        {
            Set(WorldGeometry.Bearing(here, WorldGeometry.OfMoving(d)));
            return;
        }
        if (s.Action is { Type: "Extract" } extract)
        {
            var target = extract.Target ?? s.LastExtract?.Target;
            if (s.Resources.FirstOrDefault(r => r.EntityId == target) is { } resource)
            {
                Set(WorldGeometry.Bearing(here, WorldGeometry.OfFixed(resource.Position)));
            }
            else
            {
                Forget("ressource frappée pas lue");
            }
            return;
        }
        if (s.Action is { } a && !NeutralActions.Contains(a.Type))
        {
            Forget($"action « {a.French} » (le personnage s'est tourné)");
            return;
        }
        // Segment court, commencé et fini entre deux lectures.
        if (previous is { } r0 && Length(WorldGeometry.OfMoving(r0), here) is var step && step > 1 && Heading is null)
        {
            Set(WorldGeometry.Bearing(WorldGeometry.OfMoving(r0), here));
        }
    }

    public void Reset()
    {
        _last = null;
        Forget("aucun déplacement vu");
    }

    private void Set(double heading)
    {
        Heading = heading;
        Why = "";
    }

    private void Forget(string why)
    {
        Heading = null;
        Why = why;
    }

    private static double Length((double X, double Z) a, (double X, double Z) b) =>
        Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
}

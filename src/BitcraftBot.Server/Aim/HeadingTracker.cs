using BitcraftBot.Server.World;

namespace BitcraftBot.Server.Aim;

// v0.5.0 (D-116) : direction du personnage, avec les vraies longueurs du jeu (l'ancien calcul se trompait de 4° au plus).
// - en marche : direction du segment en cours (le personnage se tourne vers le bout du segment en 0,4 s) ;
// - en récolte : direction de la ressource frappée (à 5,7° près) ;
// - toute autre action qui le fait tourner, ou une téléportation : inconnue.
// Après W, la caméra regarde dans cette direction.
// v0.5.1 : avec un chariot, le personnage est aux poignées, 5,42 unités devant le point lu sur le serveur (Cart.prefab).
// En récolte il se tourne vers l'arbre depuis les poignées (souvent 20 à 30° d'écart) ; le chariot ne tourne que si l'arbre
// est à plus de 1,6 petite case (ExtractAnimator.cs). Action finie : il se remet dans l'axe du chariot (PlayerAnimationUtil.cs).
public sealed class HeadingTracker
{
    // Au-delà (unités du jeu entre deux lectures), ce n'est pas une marche.
    private const double MaxStep = 350;

    private const double HandlesAhead = 5.42;
    // En petites cases hexagonales, comme le jeu (FloatHexTile.DistanceTo).
    private const double CartTurnsBeyond = 1.6;

    // Le jeu arrête de tourner le personnage à 0,1 radian de la cible (AnimationUtil.TurnToFace).
    private const double TurnStop = 5.73;

    // Direction du chariot (celle du dernier pas).
    private double? _cart;
    private MoveSegment? _lastMove;

    private static readonly HashSet<string> NeutralActions = new(StringComparer.Ordinal)
        { "None", "PlayerMove", "DeployableMove", "AbilityCustom", "UseItem", "MobileEmote" };

    private ServerPosition? _last;

    public double? Heading { get; private set; }

    // v0.5.4 : direction venue d'une marche. Le calcul s'y trompe de 5 à 20° (dernier pas trop court pour se tourner) :
    // l'application lit alors la goutte de la mini-carte (MinimapDrop).
    public bool FromWalk { get; private set; }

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
            _cart = null;
            Forget("téléportation");
            return;
        }
        if (s.LastMove is { } move && !ReferenceEquals(move, _lastMove))
        {
            _lastMove = move;
            Walked(WorldGeometry.Bearing(WorldGeometry.OfMoving(move.From), WorldGeometry.OfMoving(move.To)));
        }
        if (s.Destination is { } d && s.Walking == true)
        {
            Walked(WorldGeometry.Bearing(here, WorldGeometry.OfMoving(d)));
            return;
        }
        if (s.Action is { Type: "Extract" } extract)
        {
            var target = extract.Target ?? s.LastExtract?.Target;
            if (s.Resources.FirstOrDefault(r => r.EntityId == target) is { } resource)
            {
                FaceTree(here, WorldGeometry.OfFixed(resource.Position), s.MountedOn is not null);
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
        // Action finie avec le chariot : le personnage revient dans l'axe du chariot.
        if (s.MountedOn is not null && _cart is { } axis)
        {
            Set(Heading is { } h ? Turned(h, axis) : axis);
        }
        // Segment court, commencé et fini entre deux lectures.
        if (previous is { } r0 && Length(WorldGeometry.OfMoving(r0), here) is var step && step > 1 && Heading is null)
        {
            Walked(WorldGeometry.Bearing(WorldGeometry.OfMoving(r0), here));
        }
    }

    public void Reset()
    {
        _last = null;
        _lastMove = null;
        _cart = null;
        Forget("aucun déplacement vu");
    }

    private void Walked(double heading)
    {
        _cart = heading;
        Set(heading);
        FromWalk = true;
    }

    private void FaceTree((double X, double Z) here, (double X, double Z) tree, bool mounted)
    {
        if (!mounted)
        {
            var target = WorldGeometry.Bearing(here, tree);
            Set(Heading is { } h ? Turned(h, target) : target);
            return;
        }
        if (_cart is not { } cart)
        {
            Forget("direction du chariot inconnue");
            return;
        }
        var handles = Handles(here, cart);
        if (HexDistance(handles, tree) > CartTurnsBeyond)
        {
            // Le personnage est porté par le chariot : il tourne du même angle.
            var turned = Turned(cart, WorldGeometry.Bearing(here, tree));
            Set(((Heading ?? cart) + turned - cart + 720) % 360);
            _cart = cart = turned;
            handles = Handles(here, cart);
        }
        // Sur le pied de l'arbre, la direction ne veut plus rien dire.
        if (Length(handles, tree) < 1)
        {
            Forget("personnage collé au tronc");
            return;
        }
        Set(Turned(Heading ?? cart, WorldGeometry.Bearing(handles, tree)));
    }

    private static (double X, double Z) Handles((double X, double Z) cart, double heading)
    {
        var a = heading * Math.PI / 180;
        return (cart.X + HandlesAhead * Math.Sin(a), cart.Z + HandlesAhead * Math.Cos(a));
    }

    // Direction après un demi-tour du jeu : il s'arrête juste avant la cible, du côté d'où il vient.
    private static double Turned(double from, double target)
    {
        var gap = ((target - from + 540) % 360) - 180;
        return Math.Abs(gap) <= TurnStop ? from : (target - Math.Sign(gap) * TurnStop + 360) % 360;
    }

    // Distance du jeu entre deux points, en petites cases : le plus grand écart sur les trois axes d'un hexagone.
    // v0.5.3 : jusqu'à 15 % de plus qu'en ligne droite. L'ancien calcul oubliait alors que le chariot tourne vers l'arbre (12/12, 19:23).
    public static double HexDistance((double X, double Z) a, (double X, double Z) b)
    {
        var z = (b.Z - a.Z) / WorldGeometry.CellZ;
        var x = (b.X - a.X) / WorldGeometry.CellX - z / 2;
        return Math.Max(Math.Abs(x), Math.Max(Math.Abs(z), Math.Abs(x + z)));
    }

    private void Set(double heading)
    {
        // Même direction répétée (personnage immobile) : elle vient toujours de la marche.
        FromWalk = FromWalk && Heading is { } h && Math.Abs(h - heading) < 0.01;
        Heading = heading;
        Why = "";
    }

    private void Forget(string why)
    {
        FromWalk = false;
        Heading = null;
        Why = why;
    }

    private static double Length((double X, double Z) a, (double X, double Z) b) =>
        Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
}

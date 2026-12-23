using BitcraftBot.Server.World;

namespace BitcraftBot.Server.Aim;

// Essai du 23/12 : endroits où la caméra a fini dans le feuillage d'un arbre (vue bouchée, ViewBlock). Le bot les retient pour ne pas
// se replacer là où il ne verra rien : le 23/12, il a visé deux arbres de suite depuis la même place aveugle.
// Les tailles des feuillages ne sont pas connues : seuls les endroits vraiment vus bouchés comptent, rien n'est deviné.
public sealed class BlockedViews
{
    // Un arbre reste debout longtemps ; après ce délai, l'endroit est réessayé.
    public static readonly TimeSpan Keep = TimeSpan.FromMinutes(30);
    // Autour d'une caméra bouchée, en unités du jeu (une grande case = 17). Même place, 24° plus loin (20 unités) : vue libre le 23/12.
    public const double Radius = 10;
    // Cases parcourues ensuite pour se tourner vers l'arbre (StepPlanner.FaceSteps) : la caméra avance d'autant.
    private static readonly double[] TurnSteps = [0, 0.6, 1.3];

    private readonly List<(double X, double Z, DateTimeOffset At)> _spots = [];

    public int Count => _spots.Count;

    public void Remember(GameCamera camera, DateTimeOffset now)
    {
        _spots.RemoveAll(s => now - s.At > Keep);
        var (x, z) = camera.GroundSpot;
        _spots.Add((x, z, now));
    }

    // Placé en « from » et tourné vers l'arbre, le personnage aurait-il la caméra à un endroit bouché ?
    public bool Blocks(ServerPosition from, ServerPosition tree, bool towing, DateTimeOffset now)
    {
        var heading = WorldGeometry.Bearing(WorldGeometry.OfMoving(from), WorldGeometry.OfFixed(tree));
        return TurnSteps.Any(step =>
        {
            var (x, z) = WorldGeometry.OfMoving(StepPlanner.Toward(from, tree, step));
            var (cx, cz) = new GameCamera(new WorldPoint(x, 0, z), heading, towing).GroundSpot;
            return _spots.Any(s => now - s.At <= Keep && Math.Sqrt((s.X - cx) * (s.X - cx) + (s.Z - cz) * (s.Z - cz)) <= Radius);
        });
    }
}

using BitcraftBot.Server.World;

namespace BitcraftBot.Engine.Deposit;

// Attente de la fenêtre du stash après M. Le client (AbilityBuildingUse) fait d'abord marcher le personnage jusqu'à une case voisine du
// bâtiment, puis ouvre : 4 s ne suffisaient pas depuis 12 petites cases. On attend donc 4 s après le DERNIER pas, 15 s au plus.
public sealed class StashOpenWait(DateTimeOffset start, ServerPosition? from)
{
    public static readonly TimeSpan Still = TimeSpan.FromSeconds(4);
    public static readonly TimeSpan Max = TimeSpan.FromSeconds(15);

    private ServerPosition? _at = from;
    private readonly DateTimeOffset _start = start;
    private DateTimeOffset _moved = start;

    // Encore attendre ? À appeler à chaque lecture de la position.
    public bool Go(ServerPosition? at, DateTimeOffset now)
    {
        if (at is { } p && (_at is not { } was || p.DistanceTo(was) > 0.2))
        {
            _at = p;
            _moved = now;
        }
        return now - _start < Max && now - _moved < Still;
    }
}

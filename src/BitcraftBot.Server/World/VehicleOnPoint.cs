namespace BitcraftBot.Server.World;

public enum VehicleOnPointStep { Annoncer, Attendre, Relancer, Abandonner }

// Reprise après un repos : un véhicule (la chèvre suit) est venu sur le point retenu, où M le monterait. On attend qu'il parte ; s'il
// reste, un nouveau premier coup choisit un autre point du tronc, MaxRetries fois au plus pour la même ressource.
public sealed class VehicleOnPoint
{
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);
    // Rien vu depuis ce temps : c'est une nouvelle attente (la reprise a été annulée ou a réussi entre-temps).
    public static readonly TimeSpan Forget = TimeSpan.FromSeconds(10);
    public const int MaxRetries = 3;

    private ulong _resource;
    private DateTimeOffset? _since;
    private DateTimeOffset _last;
    private int _retries;

    public VehicleOnPointStep See(ulong resource, DateTimeOffset now)
    {
        if (resource != _resource)
        {
            (_resource, _since, _retries) = (resource, null, 0);
        }
        if (_since is null || now - _last > Forget)
        {
            (_since, _last) = (now, now);
            return VehicleOnPointStep.Annoncer;
        }
        _last = now;
        if (now - _since < Limit || _retries > MaxRetries)
        {
            return VehicleOnPointStep.Attendre;
        }
        _since = now;
        return _retries++ < MaxRetries ? VehicleOnPointStep.Relancer : VehicleOnPointStep.Abandonner;
    }

    // Point libre : M part, tout repart de zéro.
    public void Clear() => (_since, _retries) = (null, 0);
}

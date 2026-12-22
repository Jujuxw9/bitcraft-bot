using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// v0.5.9 (E-004) : « plein » lu sur le serveur. Code officiel (extract.rs, drop_overflow = true) : pendant la coupe, ce qui ne
// rentre ni dans le sac ni dans le chariot tombe au sol dans un tas à ton nom (dropped_inventory_state, propriétaire = toi
// pendant 300 s), sans aucun message. Les tas déjà là au lancement sont notés et ne comptent pas. Relecture du 19/12 : un
// tas d'avant le lancement peut n'arriver qu'après (zone qui bouge, lecture lente) ; il ne compte que si sa minuterie de
// propriété (remise à zéro à chaque ajout, fin = PublicAt) a démarré après le lancement.
public sealed class OverflowWatch
{
    public static readonly TimeSpan Ownership = TimeSpan.FromSeconds(300);
    // Marge de lecture (since est l'heure du serveur au lancement, relecture croisée du 19/12).
    public static readonly TimeSpan ClockSlack = TimeSpan.FromSeconds(5);

    private DateTimeOffset _since;
    // Tas à ton nom au lancement : identité → quantités (troncs, objets).
    private readonly Dictionary<ulong, (int Cargo, int Items)> _known = [];
    private ulong? _me;

    public void Baseline(PlayerSnapshot? s, DateTimeOffset since)
    {
        _since = since;
        _known.Clear();
        _cargoAtStart.Clear();
        foreach (var bag in s?.GroundBags.Where(b => b.Owner == BagOwner.AMoi) ?? [])
        {
            _cargoAtStart[bag.EntityId] = Amounts(bag).Cargo;
        }
        _me = s?.EntityId;
        foreach (var bag in Mine(s))
        {
            _known[bag.EntityId] = Amounts(bag);
        }
    }

    // Troncs (cargaison) ou objets tombés au sol depuis le lancement : nouveau tas à ton nom, ou tas qui grossit.
    public (bool Cargo, bool Items) Seen(PlayerSnapshot? s)
    {
        var cargo = false;
        var items = false;
        foreach (var bag in Mine(s))
        {
            if (!_known.ContainsKey(bag.EntityId) && (bag.PublicAt is not { } end || end - Ownership < _since - ClockSlack))
            {
                // Tas d'avant le lancement reçu en retard, ou minuterie illisible : pas un débordement prouvé de cette tâche.
                continue;
            }
            var now = Amounts(bag);
            var before = _known.GetValueOrDefault(bag.EntityId);
            cargo |= now.Cargo > before.Cargo;
            items |= now.Items > before.Items;
        }
        return (cargo, items);
    }

    // Troncs à toi au sol qui n'y étaient pas au lancement (nouveau tas, ou tas qui a grossi), sans filtre de minuterie : sert à
    // conclure « bois pas entré, troncs perdus ». Simulateur 22/12 (cueillette, graine 1039) : un tas laissé au tour d'avant, encore
    // à ton nom (300 s), faisait arrêter pour de bon une coupe dont le bois n'était simplement plus là (plante déjà entamée).
    public bool CargoAddedSinceBaseline(PlayerSnapshot? s) =>
        s?.GroundBags.Any(bag => bag.Owner == BagOwner.AMoi && Amounts(bag).Cargo > _cargoAtStart.GetValueOrDefault(bag.EntityId)) == true;

    // Troncs des tas « à moi » (Owner, comme l'arrêt « troncs perdus ») au lancement.
    private readonly Dictionary<ulong, int> _cargoAtStart = [];

    private IEnumerable<GroundBag> Mine(PlayerSnapshot? s)
    {
        var me = _me ?? s?.EntityId;
        return s is null || me is not { } id ? [] : s.GroundBags.Where(b => b.OwnerEntityId == id);
    }

    private static (int Cargo, int Items) Amounts(GroundBag bag) =>
        (bag.Stacks.Where(x => x.IsCargo).Sum(x => x.Quantity), bag.Stacks.Where(x => !x.IsCargo).Sum(x => x.Quantity));
}

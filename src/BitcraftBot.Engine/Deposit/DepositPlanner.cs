using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine.Deposit;

// Ce qu'il faut ranger, sans écran ni réseau : toutes les piles du sac et des véhicules, sauf la nourriture et les outils
// (Julien, 21/12 : toujours gardés dans le sac). Le cargo (troncs) n'est jamais gardé. La ceinture d'outils n'est pas une source.
// keepOf (E-012) : aliment que la tâche cueille aussi : quantité à garder dans le sac (celle du départ), le surplus est rangé.
// Null (la fonction ou sa réponse) = règle ordinaire.
public sealed class DepositPlanner(Func<int, bool> isFood, Func<int, bool> isTool, Func<int, int?>? keepOf = null)
{
    public IReadOnlyList<DepositMove> Plan(IReadOnlyList<DepositSource> sources)
    {
        var moves = new List<DepositMove>();
        // Assemblage du 21/12 : véhicules d'abord (un TRANSFER vide tout le véhicule), le sac ensuite (pile par pile) :
        // un sac pas encore rangeable ne doit pas bloquer le chariot (trois refus de suite arrêtent le rangement).
        foreach (var source in sources.OrderBy(s => s.Kind == SourceKind.Sac ? 1 : 0).ThenBy(s => s.Kind))
        {
            // Une ligne par objet et par source (le geste range une pile ; deux piles du même objet = deux gestes, même ligne).
            foreach (var group in source.Inventory.Stacks.Where(s => s.Quantity > 0).GroupBy(s => (s.ItemId, s.IsCargo)))
            {
                if (Keep(source.Kind, group.Key.ItemId, group.Key.IsCargo))
                {
                    if (Surplus(source.Kind, group.Key.ItemId, group.Key.IsCargo) is { } keep && Spare(group.Select(s => s.Quantity), keep) is var spare and > 0)
                    {
                        moves.Add(new DepositMove(source, group.Key.ItemId, group.Key.IsCargo, spare, keep, Edible: true));
                    }
                    continue;
                }
                moves.Add(new DepositMove(source, group.Key.ItemId, group.Key.IsCargo, group.Sum(s => s.Quantity)));
            }
        }
        return moves;
    }

    // Nourriture et outils restent dans le sac. Dans un véhicule, on les range aussi (le sac reste la réserve du bot).
    public bool Keep(SourceKind kind, int itemId, bool isCargo) =>
        !isCargo && kind == SourceKind.Sac && (isFood(itemId) || isTool(itemId));

    // Quantité à garder d'un aliment cueilli par la tâche (null : l'objet reste en entier, ou part en entier).
    private int? Surplus(SourceKind kind, int itemId, bool isCargo) =>
        !isCargo && kind == SourceKind.Sac && isFood(itemId) && !isTool(itemId) ? keepOf?.Invoke(itemId) : null;

    // Un geste range une pile ENTIÈRE : une pile ne part que si le reste couvre encore « keep ». Plus grosses piles d'abord.
    // Le jeu complète la pile de Julien avec la cueillette : il peut donc rester un peu plus que « keep », jamais moins.
    public static int Spare(IEnumerable<int> piles, int keep)
    {
        var list = piles.Where(q => q > 0).OrderDescending().ToList();
        var left = list.Sum();
        var spare = 0;
        foreach (var q in list.Where(q => left - q >= keep))
        {
            left -= q;
            spare += q;
        }
        return spare;
    }

    // Quantité d'un objet dans un inventaire (toutes ses piles).
    public static int Count(InventoryInfo? inventory, int itemId, bool isCargo) =>
        inventory?.Stacks.Where(s => s.ItemId == itemId && s.IsCargo == isCargo).Sum(s => s.Quantity) ?? 0;
}

// Trouver le Settlement Stash : un bâtiment de banque (bank_state, déjà lu par le bot) où Julien a son inventaire personnel
// (owner = bâtiment, player_owner = Julien). Plusieurs : le plus proche. Les banques régionales (owner = 0) ne comptent pas.
public static class SettlementStash
{
    public static StashSite? Pick(IEnumerable<InventoryInfo> myInventories, IReadOnlyDictionary<ulong, ServerPosition> banks,
        ulong me, ServerPosition? from)
    {
        var mine = myInventories.Where(i => i.PlayerOwner == me && i.Owner != 0 && i.Owner != me)
            .Select(i => i.Owner).ToHashSet();
        var candidates = banks.Where(b => mine.Contains(b.Key)).ToList();
        if (candidates.Count == 0)
        {
            return null;
        }
        var best = from is { } p ? candidates.MinBy(b => b.Value.DistanceTo(p)) : candidates[0];
        return new StashSite(best.Key, best.Value);
    }

    public static InventoryInfo? InventoryOf(IEnumerable<InventoryInfo> myInventories, StashSite? site, ulong me) =>
        site is null ? null : myInventories.FirstOrDefault(i => i.Owner == site.BuildingId && i.PlayerOwner == me);

    // Sources du dépôt : le sac (inventaire 0 du personnage) et les stockages des véhicules à soi SORTIS et à portée.
    // cartEntityId : le chariot (Carts.Read) ; les autres véhicules sont comptés comme la chèvre.
    // vehicleSpots : position des véhicules sortis (VehicleSpots) ; un véhicule caché, sans position ou à plus de
    // vehicleReach cases du personnage (un bateau ailleurs, un chariot resté en forêt) n'est pas une source.
    public static IReadOnlyList<DepositSource> Sources(IEnumerable<InventoryInfo> myInventories, IEnumerable<InventoryInfo> vehicles,
        ulong me, ulong? cartEntityId, IReadOnlyDictionary<ulong, ServerPosition>? vehicleSpots = null, ServerPosition? from = null,
        double vehicleReach = VehicleReach)
    {
        var list = new List<DepositSource>();
        if (myInventories.FirstOrDefault(i => i.Owner == me && i.Index == 0) is { } bag)
        {
            list.Add(new DepositSource(SourceKind.Sac, bag));
        }
        foreach (var v in vehicles)
        {
            if (vehicleSpots is not null && (!vehicleSpots.TryGetValue(v.Owner, out var at) || (from is { } p && GameDistance(at, p) > vehicleReach)))
            {
                continue;
            }
            list.Add(new DepositSource(v.Owner == cartEntityId ? SourceKind.Chariot : SourceKind.Chevre, v));
        }
        return list;
    }

    // Distance du jeu entre deux points, en petites cases (hexagonale : jusqu'à 15 % de plus qu'en ligne droite).
    public static double GameDistance(ServerPosition a, ServerPosition b) =>
        HeadingTracker.HexDistance(WorldGeometry.OfMoving(a), WorldGeometry.OfMoving(b));

    // Serveur (inventory_helper.rs) : 10 cases pour déplacer des objets d'un véhicule à soi.
    public const double VehicleReach = 10.0;

    // Au-delà (cases de l'écran), le chariot n'est pas « à côté » : laissé en route, le dépôt ne va pas le chercher.
    public const double CartFetchCases = 20;

    // Chariot (ou chèvre) sorti, chargé, hors de portée du dépôt mais à côté.
    public static bool LoadedCartOutOfReach(IEnumerable<InventoryInfo> vehicles, ulong? cartEntityId,
        IReadOnlyDictionary<ulong, ServerPosition> vehicleSpots, ServerPosition? from) =>
        cartEntityId is { } id && from is { } me && vehicleSpots.TryGetValue(id, out var at)
        && GameDistance(at, me) > VehicleReach && at.ScreenDistanceTo(me) <= CartFetchCases
        && vehicles.Any(v => v.Owner == id && v.Stacks.Any(s => s.Quantity > 0));
}

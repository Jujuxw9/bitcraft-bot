using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Place dans le chariot pour les troncs de la tâche.
public enum CartRoom
{
    // Une case vide, ou une case d'une cargaison apprise pas à son maximum.
    Room,
    // Rien d'appris encore, aucune case vide, mais des cases pas pleines : on ne sait pas si elles prennent ce bois.
    // La tâche coupe un arbre pour voir.
    Unsure,
    // Aucune place sûre.
    Full,
}

// Chariot plein (moteur.md, 4). Fonctions pures.
//
// Code serveur officiel (references/BitCraftPublic/BitCraftServer/packages/game/src) :
// - reducer_helpers/deployable_helpers.rs : cases de cargaison à partir de cargo_index ;
// - entities/inventory_state.rs (add_partial) : une pile de MÊME cargaison est complétée d'abord, puis une case vide ;
// - handlers/player/extract.rs : le surplus qui ne rentre nulle part est posé au sol, sans message.
// Dit par le propriétaire (joueur du jeu, 14/12) : une case tient 250 troncs ; une case ne se complète qu'avec ce
// qu'elle contient déjà ; option « Fill deployables first » cochée (le chariot passe avant le sac).
//
// Règle, sans table de données : pendant la tâche, le moteur APPREND quelles cargaisons le chariot reçoit quand il
// coupe (identifiants dont la quantité augmente). Place = une case vide, ou une case d'une cargaison apprise pas à son
// maximum (volume du serveur, sinon 250). Le message « inventory is full » du jeu reste un filet de secours.
public static class CartRule
{
    // Places qui restent pour ce bois quand le bot part déjà (voir Room).
    public const int NearlyFullLogs = 3;

    public static CartRoom Room(CartInfo? cart, IReadOnlySet<int> learned)
    {
        // Pas de chariot lu, ou aucune case de cargaison : on ne conclut pas (les contrôles s'en chargent).
        if (cart is null || cart.Slots.Count == 0)
        {
            return CartRoom.Room;
        }
        if (cart.Slots.Any(s => s.IsEmpty))
        {
            return CartRoom.Room;
        }
        // 24/12 (tests corsés, réaliste 73016) : chariot et chèvre se remplissaient au milieu d'un arbre ; le dernier tronc
        // remplissait la dernière case et le suivant tombait au sol avant que la lecture du serveur montre le plein. Plein
        // dès qu'il ne reste plus que NearlyFullLogs places pour ce bois (quelques troncs de moins par voyage, aucun au sol).
        var left = cart.Slots.Where(s => s.ItemId is { } id && learned.Contains(id) && s.Quantity < s.Capacity).Sum(s => s.Capacity - s.Quantity);
        if (left > NearlyFullLogs)
        {
            return CartRoom.Room;
        }
        if (left > 0)
        {
            return CartRoom.Full;
        }
        if (learned.Count == 0 && cart.Slots.Any(s => s.Quantity < s.Capacity))
        {
            return CartRoom.Unsure;
        }
        return CartRoom.Full;
    }

    public static bool IsFull(CartInfo? cart, IReadOnlySet<int> learned, bool inventoryFullSeen) =>
        inventoryFullSeen || Room(cart, learned) == CartRoom.Full;

    // Chariot et chèvre qui suit, comptés ensemble (D-139). Le jeu remplit le plus proche de l'arbre d'abord, puis l'autre
    // (inventory_state.rs) : plein seulement quand les deux le sont. Sans chèvre : le chariot tel quel.
    public static CartInfo? Together(CartInfo? cart, CartInfo? goat) => cart is null || goat is null || cart.Slots.Count == 0 ? cart
        : cart with
        {
            CargoUsed = cart.CargoUsed + goat.CargoUsed,
            CargoTotal = cart.CargoTotal + goat.CargoTotal,
            CargoFree = cart.CargoFree + goat.CargoFree,
            Slots = [.. cart.Slots, .. goat.Slots],
            ProvenEmpty = cart.ProvenEmpty && goat.ProvenEmpty,
        };

    public static CartInfo? Together(IWorldView world) => Together(world.Cart, world.Goat);

    // Raison affichée. withGoat : cart réunit le chariot et la chèvre.
    public static string Reason(CartInfo? cart, IReadOnlySet<int> learned, bool inventoryFullSeen, bool withGoat = false)
    {
        var what = withGoat ? "chariot plein, chèvre aussi" : "chariot plein";
        return inventoryFullSeen && Room(cart, learned) != CartRoom.Full
            ? $"{what} (le jeu a dit « inventory is full »)"
            : $"{what} ({cart?.CargoText} cases de cargaison occupées, {NearlyFullLogs} places au plus pour ce bois)";
    }

    // Cargaisons dont la quantité totale a augmenté dans le chariot entre deux lectures.
    public static IReadOnlySet<int> Gained(CartInfo? before, CartInfo? after)
    {
        var gained = new HashSet<int>();
        if (before is null || after is null || before.EntityId != after.EntityId)
        {
            return gained;
        }
        var was = Totals(before);
        foreach (var (id, quantity) in Totals(after))
        {
            if (quantity > (was.TryGetValue(id, out var q) ? q : 0))
            {
                gained.Add(id);
            }
        }
        return gained;
    }

    private static Dictionary<int, int> Totals(CartInfo cart) =>
        cart.Slots.Where(s => !s.IsEmpty).GroupBy(s => s.ItemId!.Value).ToDictionary(g => g.Key, g => g.Sum(s => s.Quantity));
}

using BitcraftBot.Server.World;

namespace BitcraftBot.Engine.Deposit;

// Résultat d'un Maj + clic sur une case du sac, lu sur le serveur.
public enum BagClickOutcome
{
    // La pile visée a quitté sa poche (vidée, ou quantité en baisse).
    Moved,
    // Rien n'a bougé : la pile est restée (stash plein, clic pas pris…).
    Unchanged,
    // La pile visée est restée mais une AUTRE poche s'est vidée : la case cliquée n'était pas la bonne poche.
    OtherChanged,
}

// Cycle (21/12) : choix de la poche du sac à vider, sans écran ni réseau. Une poche = une case de la fenêtre INVENTORY
// (BagGrid) ; seules les poches qui contiennent l'objet du geste (déjà filtré par DepositPlanner : ni nourriture ni outil, sauf le surplus cueilli)
// peuvent être visées. Les poches déjà refusées pendant ce dépôt (pile pas partie) sont sautées : pas de clic en boucle.
public static class BagPick
{
    // Rang de la première poche qui contient l'objet, hors poches refusées et verrouillées ; null : aucune.
    // keep (E-012) : quantité à laisser : la plus grosse poche qui part sans descendre dessous ; 0 = première poche, comme avant.
    public static int? Pocket(BagLayout bag, int itemId, bool isCargo, IReadOnlySet<int> refused, int keep = 0)
    {
        var (from, to) = isCargo ? (bag.ItemPockets, bag.Pockets.Count) : (0, bag.ItemPockets);
        if (keep > 0)
        {
            var mine = Enumerable.Range(from, to - from).Where(i => bag.Pockets[i].Contents is { Quantity: > 0 } s && s.ItemId == itemId && s.IsCargo == isCargo).ToList();
            var total = mine.Sum(i => bag.Pockets[i].Contents!.Quantity);
            return mine.Where(i => !bag.Pockets[i].Locked && !refused.Contains(i) && total - bag.Pockets[i].Contents!.Quantity >= keep)
                .OrderByDescending(i => bag.Pockets[i].Contents!.Quantity).Select(i => (int?)i).FirstOrDefault();
        }
        for (var i = from; i < to; i++)
        {
            var p = bag.Pockets[i];
            if (!p.Locked && !refused.Contains(i) && p.Contents is { Quantity: > 0 } s && s.ItemId == itemId && s.IsCargo == isCargo)
            {
                return i;
            }
        }
        return null;
    }

    // Maj + clic range TOUTES les piles du même numéro (item_stack_move_all.rs compare le numéro seul, pas objet ou cargo). Vrai : il
    // faut un clic simple, qui ne range que la pile cliquée : une quantité est à garder (cueillette), ou un objet et un cargo du sac
    // portent le même numéro (la nourriture ou un outil partirait avec le tronc).
    public static bool OnlyThisPile(BagLayout bag, int itemId, bool isCargo, int keep) =>
        keep > 0 || bag.Pockets.Any(p => p.Contents is { Quantity: > 0 } c && c.ItemId == itemId && c.IsCargo != isCargo);

    // Cases d'objets pleines d'après le serveur, dans l'ordre des poches ; null = poche verrouillée (pas comparée à l'écran).
    public static IReadOnlyList<bool?> ItemOccupancy(BagLayout bag) =>
        bag.Pockets.Take(bag.ItemPockets).Select(p => p.Locked ? (bool?)null : p.Contents is { Quantity: > 0 }).ToList();

    // Ce que le clic sur la poche « pocket » a fait, d'après deux lectures du serveur (avant, après).
    public static BagClickOutcome Compare(BagLayout before, BagLayout after, int pocket)
    {
        if (pocket < 0 || pocket >= before.Pockets.Count || before.Pockets[pocket].Contents is not { } was)
        {
            return BagClickOutcome.Unchanged;
        }
        if (pocket >= after.Pockets.Count || after.Pockets[pocket].Contents is not { } now
            || now.ItemId != was.ItemId || now.IsCargo != was.IsCargo || now.Quantity < was.Quantity)
        {
            return BagClickOutcome.Moved;
        }
        // Visée restée en place : une autre poche vidée = mauvaise case (ou objet mangé : dans le doute, on s'arrête).
        for (var i = 0; i < Math.Min(before.Pockets.Count, after.Pockets.Count); i++)
        {
            if (i != pocket && before.Pockets[i].Contents is { Quantity: > 0 } && after.Pockets[i].Contents is null)
            {
                return BagClickOutcome.OtherChanged;
            }
        }
        return BagClickOutcome.Unchanged;
    }
}

using BitcraftBot.GameData;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine.Deposit;

// Un clic simple sur une pile du stash : le jeu en met au plus UNE case du sac (client officiel, AbilityTransfer.cs : « the amount
// that 1 stack in the target pocket can hold »). Jamais Maj + clic : il remplirait tout le sac.
public sealed record MealTake(FoodInfo Food, int StashPocket);

// Repas au stash (22/12, ticket #16) : pendant un dépôt, le stash encore ouvert, reprendre des plats cuisinés si ceux du sac ne
// tiennent plus assez longtemps. Règle pure. Dans le doute (faim, sac ou stash pas lus) : rien.
public static class MealRestock
{
    // Un tour de cycle dure 1 à 2 h : dessous, le prochain dépôt arriverait trop tard. Au-dessus de Target, on s'arrête.
    public static readonly TimeSpan Low = TimeSpan.FromHours(3);
    public static readonly TimeSpan Target = TimeSpan.FromHours(6);
    // Cases d'objets libres exigées avant chaque clic : la récolte a besoin du sac, et un sac presque plein arrête le cycle.
    public const int MinFreePockets = 6;
    public const int MaxTakes = 4;

    // Plat cuisiné : repas qui donne le bonus de nourriture. Ni potion, ni thé, ni baie ou champignon cru (récolte à ranger).
    public static bool IsDish(FoodInfo f) => f is { IsMeal: true, GivesFoodRegen: true, Hunger: > 0 } && !WildPlants.IsRawFood(f.ItemId);

    // Temps tenu par la faim actuelle et tous les repas du sac (null : pas lu).
    public static TimeSpan? Reserve(double? satiation, BagLayout? bag, IReadOnlyDictionary<int, FoodInfo> foods) =>
        satiation is { } s && bag is not null
            ? TimeSpan.FromMinutes((s + Items(bag).Sum(x => foods.TryGetValue(x.ItemId, out var f) && f.IsMeal ? f.Hunger * x.Quantity : 0))
                / HungerRule.DefaultDropPerMinute)
            : null;

    public static int FreePockets(BagLayout bag) =>
        bag.Pockets.Take(bag.ItemPockets).Count(p => !p.Locked && p.Contents is not { Quantity: > 0 });

    // Prochain clic, ou la raison de ne pas en faire. start : premier clic de ce dépôt (seuil bas) ; ensuite on va jusqu'à Target.
    public static (MealTake? Take, string Why) Next(double? satiation, BagLayout? bag, BagLayout? stash, IReadOnlyDictionary<int, FoodInfo> foods, bool start)
    {
        if (Reserve(satiation, bag, foods) is not { } reserve || bag is null || stash is null)
        {
            return (null, "faim, sac ou stash pas lus");
        }
        if (reserve >= (start ? Low : Target))
        {
            return (null, $"repas pour ~{reserve.TotalHours:0.#} h dans le sac : assez");
        }
        if (FreePockets(bag) < MinFreePockets)
        {
            return (null, $"moins de {MinFreePockets} cases libres dans le sac");
        }
        // Le plat déjà dans le sac de Julien d'abord, puis le plus nourrissant, puis la plus grosse pile.
        var mine = Items(bag).Select(x => x.ItemId).ToHashSet();
        var best = stash.Pockets.Take(stash.ItemPockets).Select((p, i) => (Pocket: p, Index: i))
            .Where(x => !x.Pocket.Locked && x.Pocket.Contents is { Quantity: > 0, IsCargo: false } s && foods.TryGetValue(s.ItemId, out var f) && IsDish(f))
            .Select(x => (x.Index, x.Pocket.Contents!.Quantity, Food: foods[x.Pocket.Contents!.ItemId]))
            .OrderByDescending(x => mine.Contains(x.Food.ItemId)).ThenByDescending(x => x.Food.Hunger).ThenByDescending(x => x.Quantity)
            .Select(x => new MealTake(x.Food, x.Index)).FirstOrDefault();
        return best is null ? (null, "aucun plat cuisiné dans le stash") : (best, $"repas pour ~{reserve.TotalHours:0.#} h dans le sac");
    }

    public static int Count(BagLayout? layout, int itemId) =>
        layout is null ? 0 : Items(layout).Where(s => s.ItemId == itemId).Sum(s => s.Quantity);

    // Objets du stash dont la quantité a baissé, sauf « expected » : le clic a pris autre chose que le plat visé.
    public static bool TookSomethingElse(BagLayout before, BagLayout after, int expected) =>
        Items(before).Select(s => s.ItemId).Distinct().Any(id => id != expected && Count(after, id) < Count(before, id));

    private static IEnumerable<ItemStackInfo> Items(BagLayout layout) =>
        layout.Pockets.Select(p => p.Contents).OfType<ItemStackInfo>().Where(s => s is { IsCargo: false, Quantity: > 0 });
}

// Mémoire d'une session du bot : un geste qui a mal tourné n'est pas retenté toute la nuit.
public sealed class MealRestockState
{
    public const int MaxFailures = 2;

    public int Failures { get; set; }

    public string? Off { get; set; }
}

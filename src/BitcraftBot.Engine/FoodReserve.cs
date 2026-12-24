using BitcraftBot.GameData;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Nourriture pour la nuit (Julien, 24/12) : au lancement, la nourriture du sac doit tenir 8 heures complètes, sinon le départ est annulé
// en disant ce qu'il y a et ce qu'il manque. Jamais de repas au stash.
// Calcul : la nuit est rejouée minute par minute avec les VRAIES règles du repas automatique (MealPlanner.Decide), donc aussi le repas
// pris quand le bonus « Food Regen » s'arrête, même ventre plein : avec des plats de palier 1 (25 de faim, bonus 15 min), c'est lui
// qui vide le sac, pas la faim. Données : faim −1 par minute connecté (SatiationRegenRate, vu 100 → 40 en 60 min) ; faim et durée
// du bonus de chaque aliment lues dans food_desc ; le repas remplace le bonus (buff::activate). Règle pure.
public sealed record FoodReserveResult(
    // Temps tenu avant la famine (au plus l'horizon).
    TimeSpan Lasts,
    bool Enough,
    // Aliments mangés pendant ce temps, et ce qu'il y a dans le sac au départ.
    int Eaten,
    int MealsInBag,
    double HungerInBag,
    // Il en manque : nombre d'aliments du type de référence à ajouter pour tenir l'horizon (null : assez, ou plus de 200).
    int? MissingCount,
    string? MissingName,
    // Une potion, un thé… est avant la nourriture : Maj+E le mangerait, le bot ne mange donc rien.
    bool Blocked)
{
    public string Text
    {
        get
        {
            var have = $"faim actuelle + {MealsInBag} aliment(s) dans le sac ({HungerInBag:0} de faim)";
            if (Enough)
            {
                return $"nourriture pour la nuit : OK, {have}, au moins {Lasts.TotalHours:0.#} h ({Eaten} repas prévus)";
            }
            var missing = Blocked ? "ranger la nourriture avant la potion (Maj+E mangerait la potion)"
                : MissingCount is { } n ? $"il manque environ {n} × « {MissingName} »"
                : "il manque beaucoup de nourriture";
            return $"nourriture pour ~{Lasts.TotalHours:0.#} h seulement, il en faut {FoodReserve.Night.TotalHours:0} : {have} ; {missing}";
        }
    }
}

public static class FoodReserve
{
    public static readonly TimeSpan Night = TimeSpan.FromHours(8);

    // Bonus de nourriture de durée inconnue : la plus courte vue dans les données (900 s, plats de palier 1 à 5).
    public const int UnknownRegenSeconds = 900;

    // Aliment ajouté pour compter ce qui manque quand le sac n'a aucun repas : plat de palier 1 type « Plain Roasted Fish ».
    public static readonly FoodInfo Reference = new(0, "Plain Roasted Fish (ou plat de 25 de faim)", 25, 0, 0, [], true, UnknownRegenSeconds);

    private const int MaxMissing = 200;
    private const int StepSeconds = 60;

    // satiation / max : faim lue sur le serveur ; regenSeconds : bonus restant (null : pas lu, compté comme fini) ; sac : piles dans
    // l'ordre des poches (comme Maj+E). null : rien de sûr à dire (faim ou sac pas lus).
    public static FoodReserveResult? Check(double? satiation, double? max, int? regenSeconds, IEnumerable<ItemStackInfo>? sac,
        IReadOnlyDictionary<int, FoodInfo>? foods, double dropPerMinute = HungerRule.DefaultDropPerMinute, TimeSpan? horizon = null)
    {
        if (satiation is not { } sat || sac is null || foods is null)
        {
            return null;
        }
        var stacks = sac.ToList();
        var (_, blocker) = MealPlanner.FirstFood(stacks, foods);
        // Maj+E mange le premier aliment du sac : une fois les repas d'avant mangés, une potion rangée plus loin bloque à son tour.
        // La file s'arrête donc au premier aliment qui n'est pas un repas.
        List<(FoodInfo Food, int Quantity)> queue = blocker is not null ? [] : stacks
            .Where(st => !st.IsCargo && st.Quantity > 0 && foods.ContainsKey(st.ItemId))
            .Select(st => (Food: foods[st.ItemId], st.Quantity))
            .TakeWhile(q => q.Food.IsMeal).ToList();
        var length = horizon ?? Night;
        var maxSat = max is > 0 ? max.Value : MealPlanner.DefaultMaxSatiation;
        var (lasts, eaten) = Play(sat, maxSat, regenSeconds ?? 0, queue, dropPerMinute, length);
        var enough = lasts >= length;
        int? missing = null;
        var reference = queue.LastOrDefault(q => q.Food.Hunger > 0).Food ?? Reference;
        if (!enough && blocker is null)
        {
            for (var n = 1; n <= MaxMissing; n++)
            {
                var more = queue.Append((reference, n)).ToList();
                if (Play(sat, maxSat, regenSeconds ?? 0, more, dropPerMinute, length).Lasts >= length)
                {
                    missing = n;
                    break;
                }
            }
        }
        return new(lasts, enough, eaten, queue.Sum(q => q.Quantity), queue.Sum(q => q.Food.Hunger * q.Quantity),
            missing, missing is null ? null : reference.Name, blocker is not null);
    }

    // Une nuit rejouée : à chaque minute, le repas automatique décide (série de repas comprise), puis la faim baisse.
    private static (TimeSpan Lasts, int Eaten) Play(double sat, double max, int regen, List<(FoodInfo Food, int Quantity)> queue,
        double dropPerMinute, TimeSpan horizon)
    {
        var left = queue.Select(q => q.Quantity).ToArray();
        var drop = Math.Max(0.01, dropPerMinute) * StepSeconds / 60;
        var eaten = 0;
        for (var t = 0; t < horizon.TotalSeconds; t += StepSeconds)
        {
            var series = false;
            for (var guard = 0; guard < 20; guard++)
            {
                var i = Array.FindIndex(left, q => q > 0);
                var next = i < 0 ? null : queue[i].Food;
                var decision = MealPlanner.Decide(new MealSituation(sat, max, regen, true, next, null, series));
                if (decision.Action != MealAction.Manger || next is null)
                {
                    break;
                }
                left[i]--;
                eaten++;
                sat = Math.Min(max, sat + next.Hunger);
                if (next.GivesFoodRegen)
                {
                    regen = next.RegenSeconds is > 0 ? next.RegenSeconds.Value : UnknownRegenSeconds;
                }
                series = decision.ContinuesSeries;
            }
            sat -= drop;
            regen = Math.Max(0, regen - StepSeconds);
            if (sat <= 0)
            {
                return (TimeSpan.FromSeconds(t + StepSeconds), eaten);
            }
        }
        return (horizon, eaten);
    }
}

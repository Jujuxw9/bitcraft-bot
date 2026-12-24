namespace BitcraftBot.Engine;

// v0.5.9 (E-007) : contrôle avant départ (F3). Ce que la fenêtre sait au moment du F3, et la liste de ce qui manque.
// Bloquant = pas de départ ; avertissement = départ quand même, écrit au journal et dans une bulle. Règle pure.
public sealed record PreflightInput(
    bool CartOut,
    double? Satiation,
    double? MaxSatiation,
    // Faim rendue par toute la nourriture du sac (null : sac ou aliments pas lus).
    double? FoodInBag,
    bool PotionBeforeFood,
    bool AutoEatOn,
    bool AutoResumeOn,
    double HungerDropPerMinute = HungerRule.DefaultDropPerMinute,
    // Réglages de neige du jeu encore allumés (null ou vide : aucun, ou pas lus).
    IReadOnlyList<string>? SnowOn = null,
    // Réglages et touches du jeu à corriger (GameSettingsNeeds.Problems ; null ou vide : aucun, ou pas lus).
    IReadOnlyList<string>? GameSettings = null,
    // 24/12 (Julien) : nourriture pour la nuit (FoodReserve ; null : faim ou sac pas lus).
    FoodReserveResult? Food = null,
    // Tâche relancée seule (gardien, reprise) : la règle des 8 h ne compte qu'au vrai lancement (F3).
    bool Relaunch = false,
    // 24/12 : hache de la ceinture (AxeWear ; null : pas lue). Avertissement seulement, jamais bloquant.
    AxeWearResult? Axe = null,
    // 24/12 : essai court d'un tour (moins d'une heure) : la règle des 8 h ne bloque pas, l'avertissement sous 2 h reste.
    bool ShortTrial = false);

public sealed record PreflightResult(IReadOnlyList<string> Blocking, IReadOnlyList<string> Warnings)
{
    public bool CanStart => Blocking.Count == 0;
}

public static class Preflight
{
    public static readonly TimeSpan MinFoodReserve = TimeSpan.FromHours(2);
    public const double LowHunger = 0.30;

    public static PreflightResult Check(PreflightInput i)
    {
        var blocking = new List<string>();
        var warnings = new List<string>();
        if (!i.CartOut)
        {
            blocking.Add("aucun chariot sorti : sors le chariot près des arbres");
        }
        // 24/12 (Julien) : au lancement, pas assez de nourriture pour 8 h complètes = départ annulé. Jamais de repas au stash.
        var foodBlocks = !i.Relaunch && !i.ShortTrial && i.Food is { Enough: false };
        if (foodBlocks)
        {
            blocking.Add(i.Food!.Text);
        }
        if (!foodBlocks && Reserve(i) is { } reserve && reserve < MinFoodReserve)
        {
            warnings.Add($"réserve de repas pour ~{reserve.TotalHours:0.#} h seulement (faim + nourriture du sac) : en remettre dans le sac");
        }
        if (!i.Relaunch && i.Axe is { Warn: true } axe)
        {
            warnings.Add(axe.Text);
        }
        if (i.PotionBeforeFood)
        {
            warnings.Add("une potion est avant la nourriture dans le sac : Maj+E la mangerait (ranger la nourriture en premier)");
        }
        if (!i.AutoEatOn)
        {
            warnings.Add("repas automatique coupé (OPTIONS)");
        }
        if (!i.AutoResumeOn)
        {
            warnings.Add("reprise des récoltes coupée (OPTIONS) : la coupe ne repartira pas après le repos d'endurance");
        }
        if (i.Satiation is { } s && s < (i.MaxSatiation is > 0 ? i.MaxSatiation.Value : 100) * LowHunger)
        {
            warnings.Add($"faim basse ({s:0})");
        }
        if (i.SnowOn is { Count: > 0 } snow)
        {
            warnings.Add($"neige allumée dans le jeu ({string.Join(", ", snow)}) : mettre « Seasonal weather effects » sur Disabled (Settings > Graphics), elle peut gêner la visée des arbres");
        }
        if (i.GameSettings is { Count: > 0 } wrong)
        {
            warnings.Add($"réglages du jeu à corriger : {string.Join(", ", wrong)}");
        }
        return new(blocking, warnings);
    }

    // Temps avant la famine avec la faim actuelle et toute la nourriture du sac, à la baisse donnée (null : inconnu).
    public static TimeSpan? Reserve(PreflightInput i) =>
        i.Satiation is { } s && i.FoodInBag is { } food
            ? TimeSpan.FromMinutes((s + food) / Math.Max(0.01, i.HungerDropPerMinute))
            : null;
}

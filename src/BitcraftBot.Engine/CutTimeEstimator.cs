using System.Globalization;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// v0.5.9 (E-008) : temps estimé pour abattre les arbres repérés, repos d'endurance et repas compris (demande de Julien, 19/12).
// Measured : rythme mesuré sur les arbres déjà abattus (repos et repas compris dedans) ; sinon valeurs de départ (Rough si
// le palier n'est pas celui de l'essai du 19/12, T4).
public sealed record CutEstimate(int Trees, int Mature, TimeSpan Cut, TimeSpan Rest, TimeSpan Meals, TimeSpan Walk, bool Measured, bool Rough)
{
    public TimeSpan Total => Cut + Rest + Meals + Walk;

    public string Text(int tier, HarvestKind kind = HarvestKind.Bois) => Trees == 0
        ? kind == HarvestKind.Pierre ? $"aucune roche T{tier} à portée du chariot" : $"aucun arbre T{tier} à portée du chariot"
        : (kind == HarvestKind.Pierre ? $"{Trees} roche{(Trees > 1 ? "s" : "")} T{tier} "
            : $"{Trees} arbre{(Trees > 1 ? "s" : "")} T{tier} ({Mature} mûr{(Mature > 1 ? "s" : "")}, {Trees - Mature} jeune{(Trees - Mature > 1 ? "s" : "")}) ")
            + $"≈ {CutTimeEstimator.Format(Total)} : coupe {CutTimeEstimator.Format(Cut)}, repos d'endurance {CutTimeEstimator.Format(Rest)}, "
            + (Measured ? "repas compris" : $"repas {CutTimeEstimator.Format(Meals)}") + $", marches {CutTimeEstimator.Format(Walk)}"
            + (Measured ? " (rythme mesuré)" : Rough ? " (estimation grossière : rythme de départ mesuré en T4, corrigé après le premier arbre)" : " (rythme de départ, corrigé après le premier arbre)");
}

// Règle pure. Valeurs de départ venues de l'essai du 19/12 (Mature T4, 80 000 points, ~75 min ; cycles de ~6 min de coupe et
// ~35 s de repos d'endurance) : à vérifier sur d'autres paliers ; le rythme mesuré les remplace dès le premier arbre abattu.
public static class CutTimeEstimator
{
    // Points par minute de coupe pure (hors repos) : ~1 050 par minute repos compris le 19/12 × (6 min + 35 s) / 6 min.
    public const double DefaultPurePointsPerMinute = 1150;
    public static readonly TimeSpan CycleCut = TimeSpan.FromMinutes(6);
    // Repos avec le bonus de repas actif (essai du 19/12) ; sans lui, la barre met ~18 min 20 à remonter (fiche 06 §2.4).
    public static readonly TimeSpan CycleRest = TimeSpan.FromSeconds(35);
    public static readonly TimeSpan CycleRestNoFoodBonus = TimeSpan.FromSeconds(1100);
    public const int MeasuredTier = 4;
    public const double FirstMealBelow = 0.30;
    // Un repas : Maj + E, confirmation, puis reprise de la coupe (à vérifier en jeu).
    public static readonly TimeSpan MealPause = TimeSpan.FromSeconds(15);
    public const double DefaultFoodHunger = MealPlanner.UnknownFoodHunger;
    public static readonly TimeSpan WalkPerCase = TimeSpan.FromSeconds(3); // à vérifier en jeu
    public static readonly TimeSpan FirstHit = TimeSpan.FromSeconds(10);

    // measuredOverallRate : points par minute mesurés sur les arbres abattus, repos et repas compris (null = pas encore mesuré).
    // foodBonus : bonus de repas actif (repos court) ; satiation / maxSatiation : faim lue (premier repas sous 30 %).
    public static CutEstimate Estimate(IReadOnlyList<NearbyResource> trees, ServerPosition player, double? measuredOverallRate,
        double hungerDropPerMinute = HungerRule.DefaultDropPerMinute, double foodHunger = DefaultFoodHunger, int tier = MeasuredTier,
        bool foodBonus = true, double? satiation = null, double? maxSatiation = null)
    {
        var mature = trees.Count(t => t.Age == "Mûr");
        if (trees.Count == 0)
        {
            return new(0, 0, TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero, false, false);
        }
        var restShare = (foodBonus ? CycleRest : CycleRestNoFoodBonus) / CycleCut;
        var points = trees.Sum(t => (double)(t.Health ?? t.MaxHealth ?? 0));
        TimeSpan cut, rest, meals;
        var measured = measuredOverallRate is > 0;
        if (measured)
        {
            // Rythme mesuré : repos et repas déjà dedans (pas de double compte) ; partagé entre coupe et repos pour l'affichage.
            var all = TimeSpan.FromMinutes(points / measuredOverallRate!.Value);
            cut = all / (1 + restShare);
            rest = all - cut;
            meals = TimeSpan.Zero;
        }
        else
        {
            cut = TimeSpan.FromMinutes(points / DefaultPurePointsPerMinute);
            var shortShare = CycleRest / CycleCut;
            if (foodBonus)
            {
                rest = cut * shortShare;
            }
            else
            {
                // Sans bonus : repos longs seulement jusqu'au premier repas (il redonne le bonus), puis repos courts.
                var max = maxSatiation is > 0 ? maxSatiation.Value : 100;
                var untilMeal = TimeSpan.FromMinutes(Math.Max(0, (satiation ?? 0) - max * FirstMealBelow) / Math.Max(0.01, hungerDropPerMinute));
                var cutBeforeMeal = TimeSpan.FromTicks(Math.Min(cut.Ticks, (untilMeal / (1 + restShare)).Ticks));
                rest = cutBeforeMeal * restShare + (cut - cutBeforeMeal) * shortShare;
            }
            meals = MealPause * Meals((cut + rest).TotalMinutes * Math.Max(0, hungerDropPerMinute), foodHunger, satiation, maxSatiation);
        }
        var cases = 0.0;
        var at = player;
        foreach (var t in trees)
        {
            cases += at.ScreenDistanceTo(t.Position);
            at = t.Position;
        }
        var walk = WalkPerCase * cases + FirstHit * trees.Count;
        return new(trees.Count, mature, cut, rest, meals, walk, measured, !measured && tier != MeasuredTier);
    }

    // Nombre de repas pour « consumed » de faim : le premier quand la faim passe sous 30 % (repas automatique), puis un par aliment.
    public static int Meals(double consumed, double foodHunger, double? satiation, double? maxSatiation)
    {
        var max = maxSatiation is > 0 ? maxSatiation.Value : 100;
        var before = Math.Max(0, (satiation ?? max) - max * FirstMealBelow);
        return consumed <= before ? 0 : 1 + (int)Math.Floor((consumed - before) / Math.Max(1, foodHunger));
    }

    public static string Format(TimeSpan t) => t.TotalMinutes < 1
        ? $"{t.TotalSeconds:0} s"
        : Math.Round(t.TotalMinutes) < 60 ? $"{Math.Round(t.TotalMinutes):0} min"
        : string.Create(CultureInfo.InvariantCulture, $"{(int)Math.Round(t.TotalMinutes) / 60} h {(int)Math.Round(t.TotalMinutes) % 60:00}");
}

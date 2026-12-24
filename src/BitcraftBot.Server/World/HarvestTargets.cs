namespace BitcraftBot.Server.World;

// E-011, E-012 : ce que la tâche récolte. Bois par défaut ; pierre ou cueillette seulement si Julien l'allume.
public enum HarvestKind
{
    Bois,
    Pierre,
    Cueillette,
}

// Même question pour les trois récoltes. Le bois répond exactement comme avant (ResourceNames, WildTrees).
public static class HarvestTargets
{
    public static bool IsTarget(HarvestKind kind, NearbyResource r) => kind switch
    {
        HarvestKind.Pierre => WildRocks.IsWild(r),
        HarvestKind.Cueillette => WildPlants.IsWild(r),
        _ => ResourceNames.IsTreeTarget(r),
    };

    public static string? Refusal(HarvestKind kind, NearbyResource? r) => kind switch
    {
        HarvestKind.Pierre => WildRocks.Refusal(r),
        HarvestKind.Cueillette => WildPlants.Refusal(r),
        _ => WildTrees.Refusal(r),
    };

    // Genre d'une ressource déjà choisie : pierre ou cueillette seulement si son identifiant est dans la liste.
    public static HarvestKind KindOf(NearbyResource r) =>
        r.IsTree ? HarvestKind.Bois
        : WildRocks.Allowed.ContainsKey(r.ResourceId) ? HarvestKind.Pierre
        : WildPlants.Allowed.ContainsKey(r.ResourceId) ? HarvestKind.Cueillette
        : HarvestKind.Bois;

    // Genre retenu pour viser (tâche ou clic droit « Récolter ») : pierre ou cueillette seulement si c'est la récolte choisie dans
    // OPTIONS ou celle de la tâche en cours. Sinon tout se passe exactement comme avant, même un clic droit sur une roche.
    public static HarvestKind AimedKind(NearbyResource target, HarvestKind chosen, HarvestKind? running)
    {
        var kind = KindOf(target);
        return kind == chosen || kind == running ? kind : HarvestKind.Bois;
    }

    // Repousse sur place prévue par les données du jeu pour tout le palier. Faux pour les plantes T4 : seule la Bluebell repousse
    // (30 min) ; le cycle l'attend si une Bluebell cueillie est connue, et finit sinon.
    public static bool Regrows(HarvestKind kind, int tier) => kind == HarvestKind.Bois || WildRocks.Regrows(tier);

    // Plantation, d'après le nom : « Planted Pine Sapling », « Growing Oak Sapling », « Fully Grown Birch Tree »… (mêmes familles que
    // WildTrees). Les pousses sauvages (« Oak Sapling », identifiants 5 à 10) n'en sont pas.
    private static readonly string[] PlantedWords = ["Planted", "Fertil", "Growing", "Withering", "Fully Grown"];

    public static bool LooksPlanted(NearbyResource r) =>
        PlantedWords.Any(w => r.Name.Contains(w, StringComparison.OrdinalIgnoreCase));

    // Touchée par erreur, elle arrête le bot pour de bon (Julien, 21/12) : pousse plantée, arbre planté, fertile ou pas reconnu sauvage.
    public static bool IsForbiddenTouch(NearbyResource r) =>
        LooksPlanted(r) || (r.Tag is null || r.IsTree) && !WildTrees.IsKnownWild(r) && WildTrees.Refusal(r) is not null;

    // --- Mots, pour les textes ---

    // Genre d'une tâche d'après son nom (« Cycle complet : pierre T2… », « Récolter des plantes T1 ») ; null : une autre tâche.
    public static HarvestKind? KindOfTask(string name) => Enum.GetValues<HarvestKind>()
        .Where(k => name.StartsWith($"Cycle complet : {Word(k)} ", StringComparison.Ordinal) || name.StartsWith($"Récolter {Some(k)} ", StringComparison.Ordinal))
        .Select(k => (HarvestKind?)k).FirstOrDefault();

    // « arbre T2 », « roche T2 », « plante T2 ».
    public static string Noun(HarvestKind kind) => kind switch
    {
        HarvestKind.Pierre => "roche",
        HarvestKind.Cueillette => "plante",
        _ => "arbre",
    };

    // « une roche », « un arbre ».
    public static string One(HarvestKind kind) => $"{(kind == HarvestKind.Bois ? "un" : "une")} {Noun(kind)}";

    // « aucune roche », « aucun arbre ».
    public static string None(HarvestKind kind) => $"aucun{(kind == HarvestKind.Bois ? "" : "e")} {Noun(kind)}";

    // « plus de roche », « plus d'arbre ».
    public static string Of(HarvestKind kind) => kind == HarvestKind.Bois ? "d'arbre" : $"de {Noun(kind)}";

    // « coupé », « cassée », « cueillie ».
    public static string Done(HarvestKind kind) => kind switch
    {
        HarvestKind.Pierre => "cassée",
        HarvestKind.Cueillette => "cueillie",
        _ => "coupé",
    };

    // « bois », « pierre », « cueillette » : nom du cycle et du point de reprise.
    public static string Word(HarvestKind kind) => kind switch
    {
        HarvestKind.Pierre => "pierre",
        HarvestKind.Cueillette => "cueillette",
        _ => "bois",
    };

    // « Récolter du bois », « Récolter de la pierre », « Récolter des plantes ».
    public static string Some(HarvestKind kind) => kind switch
    {
        HarvestKind.Pierre => "de la pierre",
        HarvestKind.Cueillette => "des plantes",
        _ => "du bois",
    };

    // Ce qui remplit le chariot : « troncs », « pierres », « racines ».
    public static string Cargo(HarvestKind kind) => kind switch
    {
        HarvestKind.Pierre => "pierres",
        HarvestKind.Cueillette => "racines",
        _ => "troncs",
    };
}

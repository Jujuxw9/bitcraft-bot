namespace BitcraftBot.Server.World;

// E-011 : ce que la tâche récolte. Bois par défaut ; pierre seulement si Julien l'allume.
public enum HarvestKind
{
    Bois,
    Pierre,
}

// E-011 : SEULE porte pour décider qu'une roche peut être cassée. Liste blanche, comme WildTrees : identifiant, nom, étiquette et
// palier exacts. Source : données du jeu 1.1 (BitCraftToolBox/BitCraft_GameData, branche cereal/cs, resource_desc.json, lu le 22/12).
// Sont dans la liste les seules roches dont la forme cliquable a été mesurée dans les modèles officiels (RockSight).
// Tout le reste est refusé : roches jamais mesurées, « Quarry Rock » (carrières de prospection), silex, roche volcanique, inconnu.
public static class WildRocks
{
    public sealed record Rock(string Name, string Tag, int Tier);

    public static readonly IReadOnlyDictionary<int, Rock> Allowed = new Dictionary<int, Rock>
    {
        [40] = new("Limestone Boulder", "Rock", 1),
        [41] = new("Limestone Outcrop", "Rock", 1),
        [42] = new("Large Limestone Outcrop", "Rock", 1),
        [43] = new("Large Limestone Rock", "Rock", 1),
        [44] = new("Large Limestone Boulder", "Rock", 1),
        [45] = new("Limestone Rock Formation", "Rock", 1),
        [46] = new("Shale Boulder", "Rock Boulder", 2),
        [48] = new("Sandstone Boulder", "Rock Boulder", 2),
        [50] = new("Granite Boulder", "Rock Boulder", 3),
        [52] = new("Sodalite Outcrop", "Rock Outcrop", 4),
    };

    // Paliers que le bot sait récolter en pierre (les autres sont refusés dès le F3).
    public static bool HasTier(int tier) => Allowed.Values.Any(r => r.Tier == tier);

    // Repousse sur place prévue par les données du jeu : T1 10 min, T2 30 min, T3 3 h ; T4 : 0, rien de prévu.
    public static bool Regrows(int tier) => tier <= 3;

    // Vrai seulement pour une roche de la liste, sans objet posé à côté (ou, objets posés pas lus, pas près de la base :
    // mêmes gardes que les arbres).
    public static bool IsWild(NearbyResource? r) =>
        r is not null
        && r.Planting != PlantingCheck.Near
        && !NearUnreadBase(r)
        && Allowed.TryGetValue(r.ResourceId, out var rock)
        && string.Equals(r.Name, rock.Name, StringComparison.Ordinal)
        && string.Equals(r.Tag, rock.Tag, StringComparison.Ordinal)
        && r.Tier == rock.Tier;

    // Raison du refus, en français, pour le journal (null = permis).
    public static string? Refusal(NearbyResource? r) =>
        r is null ? "aucune roche"
        : IsWild(r) ? null
        : r.Planting == PlantingCheck.Near ? $"roche refusée (objet posé à {WildTrees.PlantingClearCases:0} cases ou moins) : {r.Name}"
        : NearUnreadBase(r) ? $"roche refusée (près de la base et objets posés pas lus : on ne devine pas) : {r.Name}"
        : !Allowed.ContainsKey(r.ResourceId) ? $"roche refusée (identifiant {r.ResourceId} hors liste des roches sauvages) : {r.Name}"
        : $"roche refusée (nom, étiquette ou palier différents des données du jeu) : {r.Name}";

    private static bool NearUnreadBase(NearbyResource r) =>
        r.Planting == PlantingCheck.Unknown && r.Position.ScreenDistanceTo(WildTrees.BaseGuardCenter) <= WildTrees.BaseGuardCases;
}

// E-011 : même question pour les deux récoltes. Le bois répond exactement comme avant (ResourceNames, WildTrees).
public static class HarvestTargets
{
    public static bool IsTarget(HarvestKind kind, NearbyResource r) =>
        kind == HarvestKind.Pierre ? WildRocks.IsWild(r) : ResourceNames.IsTreeTarget(r);

    public static string? Refusal(HarvestKind kind, NearbyResource? r) =>
        kind == HarvestKind.Pierre ? WildRocks.Refusal(r) : WildTrees.Refusal(r);

    // Genre d'une ressource déjà choisie : pierre seulement si son identifiant est une roche de la liste.
    public static HarvestKind KindOf(NearbyResource r) =>
        !r.IsTree && WildRocks.Allowed.ContainsKey(r.ResourceId) ? HarvestKind.Pierre : HarvestKind.Bois;

    // « arbre T2 » / « roche T2 », pour les textes.
    public static string Noun(HarvestKind kind) => kind == HarvestKind.Pierre ? "roche" : "arbre";
}

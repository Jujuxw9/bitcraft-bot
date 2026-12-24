using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Hache avant la nuit (24/12) : au F3 et dans l'onglet Nuit, dire si la hache de la ceinture risque de casser avant 8 h.
// Seulement un avertissement : le départ n'est jamais annulé pour la hache (Julien n'a demandé l'annulation que pour la nourriture).
// Règles du serveur (inventory_state.rs, reduce_tool_durability ; extract.rs) :
// - la hache est dans la ceinture (inventaire d'indice 1 du personnage), poche « type d'outil − 1 » : poche 0 pour la hache (type 1) ;
// - chaque coup de récolte validé ôte tool_durability_lost (recette d'extraction) à l'usure de la pile, SI elle en a une ;
//   un coup bonus de métier n'use rien ; à 0, l'outil disparaît ou devient un autre objet (convert_to_on_durability_zero) ;
// - une pile sans usure (durability absente) n'est jamais usée : objet créé avec item_desc.durability ≤ 0.
// Données du jeu 1.1 (BitCraft_GameData, lues le 24/12) : aucune des 816 recettes n'use l'outil, aucun objet n'a d'usure.
// La vraie preuve reste la ceinture lue sur le serveur. Règle pure.
public enum AxeWearState
{
    // Ceinture pas lue (bot pas connecté, inventaires refusés).
    Unknown,
    // Pas de hache dans la poche de la hache.
    NoAxe,
    // La hache n'a pas d'usure : le serveur ne l'use jamais.
    NoWear,
    // Usure lue, mais la recette n'use rien d'après les données du jeu : vitesse pas prouvée.
    WearNoSpeed,
    // Usure lue et vitesse connue : tient au moins 8 h de coups sans arrêt.
    Enough,
    // Usure lue et vitesse connue : peut casser avant 8 h.
    Risk,
}

public sealed record AxeWearResult(AxeWearState State, string Text, string? AxeName = null, int? Durability = null, int? MaxDurability = null,
    int? HitsLeft = null, int? HitsIn8h = null)
{
    // Avertissement au F3 (jamais bloquant).
    public bool Warn => State is AxeWearState.NoAxe or AxeWearState.Risk;
}

public static class AxeWear
{
    public const int AxeToolType = 1;
    // Poche de la ceinture d'un type d'outil (ToolTypeDesc::get_slot_from_tool_type_id : id − 1).
    public static int BeltPocket(int toolType) => toolType - 1;

    // belt : poches de la ceinture dans l'ordre du serveur (null : pas lue).
    // wearPerHit : usure par coup sur le bois visé (null ou 0 : la recette n'use rien d'après les données du jeu).
    // secondsPerHit : temps le plus court d'un coup sur ce bois (null : inconnu) ; 8 h de coups SANS ARRÊT = borne haute.
    public static AxeWearResult Check(IReadOnlyList<PocketInfo>? belt, Func<int, string>? name = null, IReadOnlyDictionary<int, int>? maxDurability = null,
        int? wearPerHit = null, double? secondsPerHit = null)
    {
        if (belt is null)
        {
            return new(AxeWearState.Unknown, "Hache : ceinture pas encore lue (bot connecté, jeu lancé).");
        }
        var pocket = BeltPocket(AxeToolType);
        var axe = pocket < belt.Count ? belt[pocket].Contents : null;
        if (axe is null)
        {
            return new(AxeWearState.NoAxe, "pas de hache dans la ceinture : aucun arbre ne pourra être coupé");
        }
        var axeName = name?.Invoke(axe.ItemId) ?? $"objet {axe.ItemId}";
        int? max = maxDurability is not null && maxDurability.TryGetValue(axe.ItemId, out var m) ? m : null;
        if (axe.Durability is not { } left)
        {
            return new(AxeWearState.NoWear, $"Hache : {axeName}, sans usure (le serveur ne l'use pas) : elle ne cassera pas.", axeName);
        }
        var wear = max is > 0 ? $"usure {left} / {max}" : $"usure {left}";
        if (wearPerHit is not > 0)
        {
            return new(AxeWearState.WearNoSpeed, $"Hache : {axeName}, {wear} ; ce bois ne l'use pas d'après les données du jeu (vitesse pas prouvée, à surveiller).",
                axeName, left, max);
        }
        var hitsLeft = (int)Math.Ceiling(Math.Max(0, left) / (double)wearPerHit.Value);
        if (secondsPerHit is not > 0)
        {
            return new(AxeWearState.WearNoSpeed, $"Hache : {axeName}, {wear}, encore ~{hitsLeft} coups (durée d'un coup inconnue).",
                axeName, left, max, hitsLeft);
        }
        var hits8h = (int)Math.Floor(FoodReserve.Night.TotalSeconds / secondsPerHit.Value);
        return hitsLeft < hits8h
            ? new(AxeWearState.Risk, $"la hache ({axeName}, {wear}) peut casser avant 8 h : encore ~{hitsLeft} coups, jusqu'à {hits8h} en 8 h de coupe sans arrêt ; en prendre une neuve ou une de rechange",
                axeName, left, max, hitsLeft, hits8h)
            : new(AxeWearState.Enough, $"Hache : {axeName}, {wear}, encore ~{hitsLeft} coups : tient 8 h ({hits8h} coups au plus).",
                axeName, left, max, hitsLeft, hits8h);
    }
}

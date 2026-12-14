using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Chariot plein (moteur.md, 4). Fonction pure.
//
// Ce que dit le code serveur officiel (references/BitCraftPublic/BitCraftServer/packages/game/src) :
// - reducer_helpers/deployable_helpers.rs : poches du chariot = storage (objets) + stockpile (cargaison),
//   cases de cargaison à partir de cargo_index, chacune de volume cargo_slot_size ;
// - entities/inventory_state.rs (add_partial) : une pile de même cargaison est complétée d'abord, puis une case vide ;
// - entities/pocket.rs : place libre = volume − quantité × 6000 (volume de toute cargaison, cargo_desc.json) ;
// - handlers/player/extract.rs puis inventory_state.rs (deposit_to_player_inventory_and_nearby_deployables) :
//   le tronc va d'abord au sac du personnage (une case de cargaison), puis aux déployables proches de l'arbre
//   (deposit_to_deployables_range) ; ce qui ne rentre pas est posé AU SOL (drop_overflow = vrai), sans message.
// Donc : plein = aucune case de cargaison ne peut prendre un tronc de plus (Carts.HasRoom, CartInfo.CargoFree = 0).
//
// À vérifier en jeu :
// - nombre de troncs par case du chariot (cargo_slot_size / 6000, valeur des données du jeu non copiée ici) ;
// - une case avec une pile d'une autre cargaison a de la place mais ne prend pas ce tronc : le chariot est alors
//   jugé « pas plein » à tort ;
// - le message « inventory is full » vient-il vraiment pendant une coupe ? D'après extract.rs, le surplus tombe au sol
//   sans message. Il reste le filet de secours demandé par la spécification.
public static class CartRule
{
    public static bool IsFull(CartInfo? cart, bool inventoryFullSeen)
    {
        if (inventoryFullSeen)
        {
            return true;
        }
        return cart is { CargoTotal: > 0, CargoFree: <= 0 };
    }

    // Raison affichée.
    public static string Reason(CartInfo? cart, bool inventoryFullSeen) =>
        inventoryFullSeen && cart is not { CargoTotal: > 0, CargoFree: <= 0 }
            ? "chariot plein (le jeu a dit « inventory is full »)"
            : $"chariot plein ({cart?.CargoText} cases de cargaison occupées)";
}

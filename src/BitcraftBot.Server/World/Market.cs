using System.Globalization;
using BitcraftBot.Server.Protocol;

namespace BitcraftBot.Server.World;

// v0.4.45 (Julien, 02/12 : « une page qui récupère le market ») : ordres de vente et d'achat des marchés de la région
// (tables publiques sell_order_state et buy_order_state, lecture seule ; code serveur : AuctionListingState).
// Le bot lit le serveur de la région de Julien (R18) : seuls les marchés de cette région sont vus.
// Price : price_threshold, en pièces par unité (À vérifier en jeu : prix à l'unité ou pour le lot ?).
// IsCargo : item_type 1 = cargaison, 0 = objet (À vérifier).
public sealed record MarketOrder(ulong EntityId, bool IsSell, int ItemId, bool IsCargo, int Price, int Quantity, ulong ClaimId, ulong OwnerId);

public static class Market
{
    public static IReadOnlyList<string> Queries() =>
    [
        "SELECT * FROM sell_order_state",
        "SELECT * FROM buy_order_state",
    ];

    public static IReadOnlyList<MarketOrder> Read(TableCache cache) =>
        Orders(cache, "sell_order_state", sell: true).Concat(Orders(cache, "buy_order_state", sell: false)).ToList();

    private static IEnumerable<MarketOrder> Orders(TableCache cache, string table, bool sell) =>
        cache.Rows(table)
            .Where(r => r.U64("entity_id") is not null && (r.I32("quantity") ?? 0) > 0)
            .Select(r => new MarketOrder(r.U64("entity_id")!.Value, sell, r.I32("item_id") ?? 0, (r.I32("item_type") ?? 0) == 1,
                r.I32("price_threshold") ?? 0, r.I32("quantity") ?? 0, r.U64("claim_entity_id") ?? 0, r.U64("owner_entity_id") ?? 0));

    // Prix lisible : « 12 », « 1 250 ».
    public static string Coins(int price) => price.ToString("N0", CultureInfo.GetCultureInfo("fr-FR"));
}

using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Media;
using BitcraftBot.Server;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// v0.4.45 (Julien, 02/12) : onglet MARCHÉ. Ordres de vente (le moins cher en haut) et d'achat (le mieux payé en haut)
// des marchés de la région, lus sur le serveur ; barre de recherche par nom d'objet. Lecture seule : le bot n'achète
// ni ne vend rien.
public partial class MainWindow
{
    private const int MarketMaxRows = 400;

    private long _marketVersion = -1;
    private DateTime _marketFilledAt = DateTime.MinValue;
    private string _marketSearch = "";
    private IReadOnlyList<MarketOrder> _marketOrders = [];
    private IReadOnlyDictionary<ulong, string> _marketClaims = new Dictionary<ulong, string>();

    private sealed class MarketRow(string name, int tier, int quantity, int price, string claim, string key) : INotifyPropertyChanged
    {
        private ImageSource? _icon;

        public string Name { get; } = name;
        public int Tier { get; } = tier;
        public string TierText => Tier >= 0 ? $"T{Tier}" : "?";
        public Brush TierBrush => TierColors.Of(Tier);
        public int Quantity { get; } = quantity;
        public string QuantityText => Quantity.ToString("N0");
        public int Price { get; } = price;
        public string PriceText => Market.Coins(Price);
        public string Claim { get; } = claim;
        public string Key { get; } = key;

        public ImageSource? Icon
        {
            get => _icon;
            set
            {
                _icon = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Icon)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    // Appelé à chaque lecture du serveur quand l'onglet est affiché ; refait les listes seulement si quelque chose a changé.
    private void ShowMarket(ServerReader reader)
    {
        if (reader.MarketRefused)
        {
            MarketSummary.Text = "Le serveur a refusé la lecture du marché.";
            return;
        }
        // Le serveur envoie des messages sans cesse : liste refaite au plus toutes les 5 s.
        if (reader.MessageCount == _marketVersion || DateTime.Now - _marketFilledAt < TimeSpan.FromSeconds(5))
        {
            return;
        }
        _marketFilledAt = DateTime.Now;
        _marketVersion = reader.MessageCount;
        _marketOrders = reader.MarketOrders();
        _marketClaims = reader.Claims().GroupBy(c => c.EntityId).ToDictionary(g => g.Key, g => g.First().Name);
        FillMarket();
    }

    private void MarketSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _marketSearch = MarketSearchBox.Text.Trim();
        FillMarket();
    }

    private void FillMarket()
    {
        var rows = _marketOrders.Select(o =>
        {
            var key = (o.IsCargo ? "C" : "I") + o.ItemId;
            var tier = _recipes?.Entries.TryGetValue(key, out var e) == true ? e.Tier : -1;
            var claim = _marketClaims.TryGetValue(o.ClaimId, out var n) && n.Length > 0 ? n : "?";
            return (o.IsSell, Row: new MarketRow(ItemName(o.ItemId, o.IsCargo), tier, o.Quantity, o.Price, claim, key));
        })
        .Where(x => _marketSearch.Length == 0 || x.Row.Name.Contains(_marketSearch, StringComparison.OrdinalIgnoreCase))
        .ToList();
        var sells = rows.Where(x => x.IsSell).Select(x => x.Row).OrderBy(r => r.Price).ThenBy(r => r.Name).ToList();
        var buys = rows.Where(x => !x.IsSell).Select(x => x.Row).OrderByDescending(r => r.Price).ThenBy(r => r.Name).ToList();
        MarketSellTitle.Text = $"À VENDRE  ·  {sells.Count:N0} offre{(sells.Count > 1 ? "s" : "")}";
        MarketBuyTitle.Text = $"DEMANDÉ (ACHAT)  ·  {buys.Count:N0} offre{(buys.Count > 1 ? "s" : "")}";
        MarketSellList.ItemsSource = sells.Take(MarketMaxRows).ToList();
        MarketBuyList.ItemsSource = buys.Take(MarketMaxRows).ToList();
        foreach (var row in sells.Take(MarketMaxRows).Concat(buys.Take(MarketMaxRows)))
        {
            FireAndLog(SetMarketIconAsync(row), "Icône du marché");
        }
        var total = _marketOrders.Count;
        MarketSummary.Text = total == 0
            ? "Aucun ordre reçu pour l'instant (marché de la région en cours de lecture)."
            : $"{total:N0} ordres dans la région · prix en pièces (à l'unité, à vérifier) · mis à jour à {DateTime.Now:HH:mm:ss}"
              + (sells.Count > MarketMaxRows || buys.Count > MarketMaxRows ? $" · {MarketMaxRows} premières lignes montrées, affinez la recherche" : "");
    }

    private async Task SetMarketIconAsync(MarketRow row)
    {
        if (_recipes?.Entries.TryGetValue(row.Key, out var entry) == true && entry.Icon.Length > 0)
        {
            row.Icon = await _icons.GetAsync(entry.Icon);
        }
    }
}

using BitcraftBot.Core.Monitoring;
using BitcraftBot.GameData;
using BitcraftBot.Server;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// v0.4.44 (Julien, 02/12 : « tout part de l'inventaire ») : les outils de la ceinture décident de ce que le bot vise
// et de ce que la carte montre. Hache de niveau 3 : bois T1 à T3 ; pioche de niveau 3 : pierre T1 à T3.
public partial class MainWindow
{
    private HarvestReach _harvestReach = HarvestReach.Unknown;
    private string? _harvestReachLogged;

    private void UpdateHarvestReach(PlayerSnapshot s, IReadOnlyList<InventoryInfo> inventories)
    {
        if (s.EntityId is not { } me || _gameData.Current is not { } data || inventories.Count == 0)
        {
            return;
        }
        var belt = inventories.Where(i => i.Owner == me && i.Index == 1).SelectMany(i => i.Stacks).Select(st => st.ItemId);
        var reach = HarvestReach.From(belt, data.Tools);
        if (!reach.Known)
        {
            return;
        }
        _harvestReach = reach;
        var text = string.Join(" ; ", reach.Describe());
        if (text != _harvestReachLogged)
        {
            _harvestReachLogged = text;
            _log.Info("Outils", $"Ceinture : {text}. Le bot ne vise et la carte ne montre que ce que ces outils récoltent.");
        }
    }

    // Vrai si la ceinture permet de récolter cette ressource.
    private bool Harvestable(NearbyResource r) =>
        _gameData.Current is not { } data || _harvestReach.CanHarvest(r.ResourceId, data.Extractions, r.Tier);

    // Page Système de l'overlay.
    private IReadOnlyList<string> OverlaySystemLines()
    {
        var lines = new List<string>
        {
            $"Version {typeof(MainWindow).Assembly.GetName().Version?.ToString(3)}",
            _serverReader?.State == ReaderState.Connecte ? "Serveur : connecté (lecture seule)" : "Serveur : pas connecté",
            $"Rayon lu : {ServerReader.ResourceRadius / 3} cases",
            $"Ressources gardées sur le disque : {_resourceMemory.Count:N0}",
        };
        lines.AddRange(_harvestReach.Describe());
        if (_lastResourceSample is { } sample)
        {
            lines.Add(SystemSummary.Overlay(sample));
        }
        return lines;
    }
}

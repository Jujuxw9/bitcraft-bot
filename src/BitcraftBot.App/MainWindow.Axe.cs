using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// Hache avant la nuit (24/12) : usure de la hache lue dans la ceinture (serveur, lecture seule), comparée à 8 h de coupe.
// Avertit au F3 et dans l'onglet Nuit, n'annule jamais le départ, ne change ni ne répare aucun outil.
public partial class MainWindow
{
    private AxeWearResult AxeForNight()
    {
        var belt = _lastSnapshot?.EntityId is { } me && _serverReader is { InventoryRefused: false }
            ? _lastInventories.FirstOrDefault(i => i.Owner == me && i.Index == 1)
            : null;
        var pockets = belt is null ? null : _serverReader!.PocketsOf(belt.EntityId)?.Pockets;
        var data = _gameData.Current;
        // Recettes du bois au palier choisi (hache) : usure la plus forte par coup, coup le plus court (borne haute du nombre de coups).
        var tier = CurrentTier(HarvestKind.Bois);
        var recipes = data is null ? [] : data.Resources.Where(r => r.Tier == tier)
            .Select(r => data.Extractions.GetValueOrDefault(r.Id)).OfType<GameData.ExtractionInfo>()
            .Where(e => e.ToolType == AxeWear.AxeToolType).ToList();
        int? wear = recipes.Count > 0 ? recipes.Max(e => e.ToolDurabilityLost) : null;
        double? seconds = recipes.Where(e => e.SecondsPerAction > 0).Select(e => (double?)e.SecondsPerAction).Min();
        return AxeWear.Check(pockets, id => data?.Items.GetValueOrDefault(id) ?? $"objet {id}", data?.ItemDurability, wear, seconds);
    }
}

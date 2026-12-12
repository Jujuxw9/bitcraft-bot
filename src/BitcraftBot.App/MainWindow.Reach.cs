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
    // Métier Foresterie (skill_desc, id 2) : exigé à 20 pour le bois T2, 30 pour T3…
    private const int ForestrySkill = 2;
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
        // v0.4.54 (P6) : niveau des métiers et bonus actifs, lus sur le serveur (null = pas encore lus : pas de filtre).
        var skills = s.Skills?.GroupBy(k => k.SkillId).ToDictionary(g => g.Key, g => g.Max(k => k.Level));
        var buffs = s.Buffs?.Select(b => b.BuffId).ToHashSet();
        reach = reach.WithPlayer(skills, buffs);
        _harvestReach = reach;
        var forestry = skills is null ? "métiers pas encore lus" : $"Foresterie niv. {skills.GetValueOrDefault(ForestrySkill, 1)}";
        var text = string.Join(" ; ", reach.Describe()) + $" ; {forestry}";
        if (text != _harvestReachLogged)
        {
            _harvestReachLogged = text;
            _log.Info("Outils", $"Ceinture : {text}. Le bot ne vise et la carte ne montre que ce que ces outils et ces métiers récoltent.");
        }
    }

    // Vrai si la ceinture permet de récolter cette ressource.
    private bool Harvestable(NearbyResource r) =>
        _gameData.Current is not { } data || _harvestReach.CanHarvest(r.ResourceId, data.Extractions, r.Tier);

    // v0.4.54 (P10) : endurance d'un coup sur la dernière ressource frappée (recette d'extraction), null = inconnue.
    private double? ResumeStaminaPerHit(PlayerSnapshot s)
    {
        var target = s.Action?.Target ?? s.LastExtract?.Target;
        if (target is not { } t || _gameData.Current is not { } data
            || s.Resources.FirstOrDefault(r => r.EntityId == t) is not { } res
            || !data.Extractions.TryGetValue(res.ResourceId, out var e) || e.StaminaPerAction <= 0)
        {
            return null;
        }
        return e.StaminaPerAction;
    }

    // Page Système de l'overlay.
    private IReadOnlyList<string> OverlaySystemLines()
    {
        var lines = new List<string>
        {
            $"Version {typeof(MainWindow).Assembly.GetName().Version?.ToString(3)}",
            _serverReader?.State == ReaderState.Connecte ? "Serveur : connecté (lecture seule)" : "Serveur : pas connecté",
            OnlineTimeLine(),
            $"Rayon lu : {ServerReader.ResourceRadius / 3} cases",
            $"Ressources gardées sur le disque : {_resourceMemory.Count:N0}",
        };
        lines.AddRange(_harvestReach.Describe());
        // v0.4.54 (P14) : arbres abattus qui vont repousser (v0.5.0 : ailleurs dans le morceau de carte).
        if (_resourceMemory.Regrowing is { Count: > 0 } regrowing)
        {
            lines.Add($"Arbres abattus en attente de repousse : {regrowing.Count} (prochaine vers {regrowing.Min(g => g.ReturnsAt).ToLocalTime():HH:mm})");
        }
        if (_lastResourceSample is { } sample)
        {
            lines.Add(SystemSummary.Overlay(sample));
        }
        return lines;
    }
}

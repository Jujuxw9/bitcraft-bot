using System.IO;
using System.Windows;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// 27/12 (Julien) : « cet arbre-là, puis celui-là » : arbres choisis un par un sur la carte Nuit, dans l'ordre des clics. Le bouton
// « Couper ces arbres » lance WoodCycleLoop.Picks. Un arbre coupé sort de la liste. Gardée dans arbres-choisis.json.
public partial class MainWindow
{
    private const string PicksFile = "arbres-choisis.json";
    private readonly PickedTrees _picks = new();
    private string? _picksNote;
    // Liste de la tâche en cours : une relance automatique après une panne la reprend.
    private IReadOnlyList<TreePick>? _taskPicks;
    // Cases où le chariot va depuis le stash, refaites quand le relief lu change.
    private (int Version, HashSet<(int E, int N)> Cells)? _pickReach;

    private static string PicksPath => Path.Combine(AppContext.BaseDirectory, PicksFile);

    private void InitPicks()
    {
        try
        {
            if (File.Exists(PicksPath) && !_picks.Load(File.ReadAllText(PicksPath)))
            {
                _log.Alerte("Nuit", $"{PicksFile} illisible : aucun arbre choisi.");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Alerte("Nuit", $"{PicksFile} pas lu : {ex.Message}");
        }
        NightMapView.CellPicked += PickCell;
        ShowPicks();
    }

    private void SavePicks()
    {
        try
        {
            var tmp = PicksPath + ".tmp";
            File.WriteAllText(tmp, _picks.Save());
            File.Move(tmp, PicksPath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Alerte("Nuit", $"{PicksFile} pas écrit : {ex.Message}");
        }
    }

    // Un clic : l'arbre suivant de la case, ou la case retirée ; un refus dit tout de suite pourquoi.
    private void PickCell((int E, int N) cell)
    {
        if (EngineBusy)
        {
            _picksNote = "Le bot travaille : la liste ne change pas (F8 pour l'arrêter).";
            ShowPicks();
            return;
        }
        var tier = CurrentTier(HarvestKind.Bois);
        var trees = _nightResources.Where(r => CutArea.CellOf(r.Position) == cell).ToList();
        var guard = new PlantedGuard();
        var zones = NightZones();
        var judged = trees.Where(r => r.Tier == tier)
            .Select(r => (Tree: r, Why: PickRule.WhyNot(CutArea.Judge(r, _nightAll, tier, zones, guard, DateTime.UtcNow)) ?? WhyNoCart(r))).ToList();
        // Un arbre déjà choisi reste retirable, même devenu interdit.
        var picks = judged.Where(j => j.Why is null || _picks.Contains(j.Tree.EntityId)).Select(j => TreePick.Of(j.Tree))
            .Concat(_picks.List.Where(p => CutArea.CellOf(p.At) == cell)).DistinctBy(p => p.EntityId).ToList();
        if (picks.Count == 0)
        {
            _picksNote = "Pas ajouté : " + (judged.Count > 0 ? judged[0].Why
                : trees.Count > 0 ? $"arbre T{trees[0].Tier}, alors que le palier choisi est T{tier} (F6 dans le jeu pour changer)"
                : "aucun arbre connu sur cette case") + ".";
        }
        else
        {
            var added = _picks.Click(picks);
            _picksNote = added is null ? "Arbre(s) de cette case retiré(s)." : $"{_picks.Count}. {added.Name}, {added.At.ScreenText}.";
            SavePicks();
        }
        ShowPicks();
    }

    private string? WhyNoCart(NearbyResource r)
    {
        if (_nightTerrain(CutArea.CellOf(r.Position).E, CutArea.CellOf(r.Position).N) is null)
        {
            return null;
        }
        if (_pickReach is not { } reach || reach.Version != _nightTerrainVersion)
        {
            var stash = ZoneSettings.RiverwoodStash;
            _pickReach = reach = (_nightTerrainVersion, CutArea.CartReachable(stash, stash, NightMap.Radius + 20, _nightTerrain));
        }
        return PickRule.Stop(r.Position, reach.Cells, _nightTerrain) is null ? "le chariot ne peut pas y aller depuis le stash (falaise ou eau)" : null;
    }

    private void ShowPicks()
    {
        NightMapView.SetPicks(_picks.List);
        NightPicksText.Text = (_picks.Count == 0
            ? "Clique « Choisir mes arbres », puis tes arbres sur la carte dans l'ordre voulu. Le bot fait le premier jusqu'au bout, puis le suivant."
            : string.Join("\n", _picks.List.Take(12).Select((p, i) => $"{i + 1}. {p.Name}, {p.At.ScreenText}")) + (_picks.Count > 12 ? $"\net {_picks.Count - 12} autre(s)" : ""))
            + (_picksNote is { } note ? $"\n\n{note}" : "");
        NightPicksGoButton.IsEnabled = !EngineBusy && _picks.Count > 0;
        NightPicksGoButton.Content = EngineBusy ? "LE BOT TRAVAILLE (F8 : ARRÊTER)" : _nightGo is not null ? "ANNULER LE LANCEMENT"
            : _picks.Count > 0 ? $"COUPER CES {_picks.Count} ARBRE(S)" : "COUPER CES ARBRES";
    }

    private string PickHover((int E, int N) c)
    {
        var numbers = _picks.List.Select((p, i) => (p, i)).Where(x => CutArea.CellOf(x.p.At) == c).Select(x => $"n° {x.i + 1}").ToList();
        return numbers.Count == 0 ? "" : $" Dans ta liste : {string.Join(", ", numbers)}.";
    }

    // F3 : une liste d'arbres passe avant les cases de la nuit (l'onglet Nuit le dit) ; liste vide : nuit comme avant.
    private IReadOnlyList<TreePick>? PicksForF3() => ChosenKind == HarvestKind.Bois && _picks.Count > 0 ? _picks.List : null;

    private string? WhyNoPicks(int tier) => ChosenKind != HarvestKind.Bois ? "la liste ne sert qu'au bois : choisis « Bois » dans l'onglet Bot"
        : _picks.Count == 0 ? "aucun arbre choisi"
        : _picks.List.FirstOrDefault(p => p.Tier != tier) is { } other ? $"« {other.Name} » est un T{other.Tier}, le palier choisi est T{tier} (F6 dans le jeu, ou retire-le)"
        : null;

    // Appelé par le moteur (autre fil) : l'arbre coupé, ou plus là, sort de la liste.
    private void PickFinished(TreePick p) => Dispatcher.BeginInvoke(() =>
    {
        if (_picks.Remove(p.EntityId))
        {
            _picksNote = $"Fait : {p.Name}, {p.At.ScreenText}.";
            SavePicks();
            ShowPicks();
        }
    });

    private void NightPicksGoButton_Click(object sender, RoutedEventArgs e) => FireAndLog(LaunchFromNightAsync(picks: true), "Lancement des arbres choisis");

    private void NightPicksClearButton_Click(object sender, RoutedEventArgs e)
    {
        if (EngineBusy)
        {
            return;
        }
        _picks.Clear();
        _picksNote = null;
        SavePicks();
        ShowPicks();
    }
}

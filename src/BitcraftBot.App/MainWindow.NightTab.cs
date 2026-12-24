using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using BitcraftBot.Engine;
using BitcraftBot.Server;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// 24/12 (Julien) : onglet Nuit. Carte des grandes cases autour du stash de Riverwood ; le bot propose les cases à couper,
// Julien les retouche ; F3 dans le jeu lance la nuit dans ces cases (WoodCycleLoop, ZoneSettings.Cells). Aucune case : choix
// automatique comme avant. Sélection gardée dans cases-de-coupe.json, à côté de config.local.json.
public partial class MainWindow
{
    private const string CutAreaFile = "cases-de-coupe.json";
    private static readonly TimeSpan NightRefreshEvery = TimeSpan.FromSeconds(3);

    private readonly CutArea _cutArea = new();
    private IReadOnlyList<NearbyResource> _lastRemembered = [];
    private DateTime _nightShownAt;
    private int _nightTerrainVersion = -1;
    private Func<int, int, (short Elevation, short Water)?> _nightTerrain = (_, _) => null;
    private List<NearbyResource> _nightResources = [];
    // Toutes les ressources autour (arbres plantés, objets posés…) : pour la règle « jamais près d'un planté ».
    private List<NearbyResource> _nightAll = [];
    private List<ServerPosition> _nightEnemies = [];
    private ServerPosition? _nightPlayer;
    private int _nightTier;

    private int NightTab => Tabs.Items.IndexOf(NightTabItem);

    private static string CutAreaPath => System.IO.Path.Combine(AppContext.BaseDirectory, CutAreaFile);

    private void InitNight()
    {
        try
        {
            if (File.Exists(CutAreaPath) && !_cutArea.Load(File.ReadAllText(CutAreaPath)))
            {
                _log.Alerte("Nuit", $"{CutAreaFile} illisible : aucune case de coupe choisie.");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Alerte("Nuit", $"{CutAreaFile} pas lu : {ex.Message}");
        }
        NightMapView.Painted += (cells, add) =>
        {
            foreach (var c in cells)
            {
                _ = add ? _cutArea.Add(c) : _cutArea.Remove(c);
            }
            NightMapView.SetSelection(_cutArea.Cells);
        };
        NightMapView.PaintEnded += () =>
        {
            SaveCutArea();
            ShowNightContent();
        };
        NightMapView.HoverChanged += c => NightHoverText.Text = c is { } cell ? HoverText(cell) : "Survole une case pour voir son relief et son arbre.";
        Legend(NightMap.CuttableColor, "arbre du palier que le bot peut couper");
        Legend(NightMap.CheckColor, "arbre du palier près de la base, à vérifier sur place (objets posés pas encore lus)");
        Legend(NightMap.RefusedColor, "arbre du palier écarté (pente, planté proche, eau, danger)");
        Legend(NightMap.SelectedColor, "case choisie pour la coupe");
        Legend(NightMap.LandColor, "sol (plus clair = plus haut que le stash)");
        Legend(NightMap.ShallowColor, "eau peu profonde (le chariot passe jusqu'à 4)");
        Legend(NightMap.DeepWaterColor, "eau profonde");
        Legend(NightMap.UnknownColor, "relief pas encore lu : jamais compté comme passable");
        Legend(Color.FromRgb(235, 64, 52), "trait rouge : le chariot ne passe pas (marche de plus de 5) ; point rouge : ennemi vu");
        Legend(Color.FromRgb(210, 182, 93), "stash de Riverwood");
    }

    private void Legend(Color color, string text)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
        row.Children.Add(new Rectangle { Width = 14, Height = 14, Fill = new SolidColorBrush(color), Margin = new Thickness(0, 0, 8, 0) });
        row.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Width = 270 });
        NightLegend.Children.Add(row);
    }

    private void SaveCutArea()
    {
        try
        {
            // Écrit à côté puis remplacé : une coupure en pleine écriture ne perd pas la sélection.
            var tmp = CutAreaPath + ".tmp";
            File.WriteAllText(tmp, _cutArea.Save());
            File.Move(tmp, CutAreaPath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Alerte("Nuit", $"{CutAreaFile} pas écrit : {ex.Message}");
        }
    }

    // Appelé à chaque passage quand l'onglet Nuit est affiché ; le calcul n'est refait que toutes les 3 s.
    private void ShowNightTab(ServerReader reader, PlayerSnapshot s)
    {
        if (DateTime.Now - _nightShownAt < NightRefreshEvery)
        {
            return;
        }
        _nightShownAt = DateTime.Now;
        var stash = ZoneSettings.RiverwoodStash;
        if (_terrainStore is { } store)
        {
            foreach (var chunk in reader.TerrainChunks())
            {
                store.Put(chunk);
            }
            if (store.Version != _nightTerrainVersion)
            {
                _nightTerrainVersion = store.Version;
                _nightTerrain = PathCheck.FromChunks(store.Around(stash.ScreenEast, stash.ScreenNorth, NightMap.Radius + 40));
                NightMapView.SetGround(stash, _nightTerrain);
            }
        }
        _nightAll = s.Resources.Concat(_lastRemembered)
            .Where(r => r.Position.ScreenDistanceTo(stash) <= NightMap.Radius + 10).DistinctBy(r => r.EntityId).ToList();
        _nightResources = _nightAll.Where(r => r.IsTree && r.Position.ScreenDistanceTo(stash) <= NightMap.Radius + 5).ToList();
        _nightEnemies = (s.NearbyEnemies ?? []).Where(e => e.Aggressive).Select(e => e.Position).ToList();
        _nightPlayer = s.Position;
        ShowNightContent();
    }

    private ZoneCircuit NightZones() => new(ZoneSettings.AroundRiverwood) { Terrain = _nightTerrain };

    private void ShowNightContent()
    {
        _nightTier = CurrentTier(HarvestKind.Bois);
        var zones = NightZones();
        var now = DateTime.UtcNow;
        var guard = new PlantedGuard();
        var trees = new Dictionary<(int E, int N), NightTree>();
        foreach (var r in _nightResources)
        {
            var cell = CutArea.CellOf(r.Position);
            var tree = new NightTree(r.Tier ?? 0, r.Name, r.Tier == _nightTier ? CutArea.Judge(r, _nightAll, _nightTier, zones, guard, now) : null);
            // Une case, un arbre montré : le palier choisi d'abord (coupable avant écarté), sinon le plus haut palier.
            if (!trees.TryGetValue(cell, out var shown) || Better(tree, shown))
            {
                trees[cell] = tree;
            }
        }
        NightMapView.SetContent(_nightTier, trees, _cutArea.Cells, _nightEnemies, _nightPlayer, zones.Settings.DangerRadius);
        NightTierText.Text = $"Palier : T{_nightTier} (F6 dans le jeu pour changer)";
        NightCountText.Text = CutAreaCount.Of(_cutArea, _nightAll, _nightTier, zones, now).Text;
        NightLaunchText.Text = _cutArea.Count > 0
            ? $"Dans le jeu : F3 lance la nuit. Le bot coupe seulement dans les {_cutArea.Count} cases choisies ; quand elles sont vides, il attend la repousse. Une sélection changée pendant une nuit compte au prochain F3."
            : "Dans le jeu : F3 lance la nuit. Aucune case choisie : le bot choisit ses coins tout seul autour du stash.";

        static bool Better(NightTree a, NightTree b) =>
            (a.Verdict is not null) != (b.Verdict is not null) ? a.Verdict is not null
            : a.Verdict is { } va && b.Verdict is { } vb ? Cuttable(va) && !Cuttable(vb)
            : a.Tier > b.Tier;
        static bool Cuttable(TreeVerdict v) => v is TreeVerdict.Kept or TreeVerdict.KeptUnread;
    }

    private string HoverText((int E, int N) c)
    {
        var where = $"Case N {c.N}, E {c.E}";
        if (!NightMapView.CanPaint(c))
        {
            return $"{where} : trop loin du stash (plus de {NightMap.Radius} cases).";
        }
        var ground = NightMapView.GroundAt(c) is { } g
            ? $"sol {g.Elevation}{(g.Water > g.Elevation ? $", eau {g.Water - g.Elevation}" : "")}"
            : "relief pas lu";
        var tree = NightMapView.TreeAt(c) is { } t
            ? $" ; {t.Name} T{t.Tier}{(t.Verdict is { } v ? $" : {VerdictText(v)}" : "")}"
            : " ; pas d'arbre connu";
        return $"{where} : {ground}{tree}{(_cutArea.Cells.Contains(c) ? " ; CHOISIE" : "")}.";
    }

    private static string VerdictText(TreeVerdict v) => v switch
    {
        TreeVerdict.Kept => "coupable",
        TreeVerdict.KeptUnread => "coupable (relief autour pas lu)",
        TreeVerdict.CheckOnSite => "près de la base : vérifié sur place avant d'être coupé",
        TreeVerdict.NotWild => "planté ou pas sauvage, jamais touché",
        TreeVerdict.NearPlanted => "trop près d'un arbre planté",
        TreeVerdict.Dangerous => "coin dangereux",
        TreeVerdict.DeepWater => "près d'une eau profonde",
        TreeVerdict.Steep => "pente trop forte",
        _ => v.ToString(),
    };

    private void NightProposeButton_Click(object sender, RoutedEventArgs e)
    {
        var stash = ZoneSettings.RiverwoodStash;
        var zones = NightZones();
        var reach = CutArea.CartReachable(stash, stash, NightMap.Radius, _nightTerrain);
        var cells = CutArea.Propose(_nightAll, CurrentTier(HarvestKind.Bois), zones, reach, _nightEnemies, DateTime.UtcNow)
            .Where(NightMapView.CanPaint).ToList();
        _cutArea.Set(cells);
        SaveCutArea();
        ShowNightContent();
        _log.Info("Nuit", $"Sélection proposée : {cells.Count} case(s) ; {reach.Count} case(s) où le chariot arrive depuis le stash.");
    }

    private void NightClearButton_Click(object sender, RoutedEventArgs e)
    {
        _cutArea.Clear();
        SaveCutArea();
        ShowNightContent();
    }

    private void NightCenterButton_Click(object sender, RoutedEventArgs e) => NightMapView.Recenter();

    private void NightBrush_Click(object sender, RoutedEventArgs e) =>
        NightMapView.BrushSize = NightBrush0.IsChecked == true ? 0 : NightBrush2.IsChecked == true ? 2 : 1;

    // Pour le moteur : cases choisies (bois seulement), sinon null (choix automatique).
    private ZoneSettings? NightZoneSettings(HarvestKind kind) =>
        kind == HarvestKind.Bois && _cutArea.Count > 0 ? ZoneSettings.AroundRiverwood with { Cells = _cutArea.Cells.ToHashSet() } : null;
}

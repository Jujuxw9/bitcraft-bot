using System.Runtime.CompilerServices;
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
    private NightGround _nightGround = NightGround.Empty;
    private Func<int, int, (short Elevation, short Water)?> _nightTerrain = (_, _) => null;
    private List<(string Name, ServerPosition At)> _nightClaims = [];
    private List<ServerPosition> _nightPlaced = [];
    private int? _nightExplored;
    private int? _nightBaseSignature;
    private DateTime _nightBaseAt = DateTime.MinValue;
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
        Legend(Color.FromRgb(0x3D, 0x46, 0x2F), "sol : couleurs des biomes de la carte du jeu, ombre du relief ; plus sombre = zone pas découverte");
        Legend(Color.FromRgb(0x2F, 0x37, 0x4D), "eau (le chariot passe jusqu'à 4 de profondeur)");
        Legend(NightMap.UnknownColor, "relief pas encore lu : jamais compté comme passable");
        Legend(Color.FromRgb(236, 200, 90), "colonie (trait doré : son bord) ; carré doré : sa tour");
        Legend(Color.FromRgb(190, 168, 122), "chemin pavé");
        Legend(Color.FromRgb(245, 238, 220), "bâtiment ou station d'artisanat (nom au zoom fort) ; petits carrés gris : objets posés");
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
            // Fond refait seulement si les morceaux autour du stash ou leurs zones découvertes changent (pas pour un morceau lu
            // ailleurs dans le monde).
            var explored = reader.Explored();
            var around = store.Around(stash.ScreenEast, stash.ScreenNorth, NightMap.Radius + 40);
            var signature = around.Aggregate(around.Count, (h, c) => HashCode.Combine(h, RuntimeHelpers.GetHashCode(c)));
            var seen = explored is null ? (int?)null : around.Count(c => explored.IsExplored(c.ChunkX, c.ChunkZ));
            if (signature != _nightTerrainVersion || seen != _nightExplored)
            {
                _nightTerrainVersion = signature;
                _nightExplored = seen;
                SetNightGround(new NightGround(around, explored));
            }
        }
        ReadNightTrees(s);
        _nightEnemies = (s.NearbyEnemies ?? []).Where(e => e.Aggressive).Select(e => e.Position).ToList();
        _nightPlayer = s.Position;
        _nightClaims = reader.Claims().Where(c => c.Position is { } p && p.ScreenDistanceTo(stash) <= NightMap.Radius + 20)
            .Select(c => (c.Name, c.Position!.Value)).ToList();
        _nightPlaced = [.. s.Placed];
        ShowNightBase(reader, stash);
        ShowNightContent();
    }

    // 24/12 : colonie, chemins et bâtiments autour du stash (affichage seulement). Lus au prochain abonnement après le premier
    // affichage de l'onglet ; refait seulement quand les lignes reçues changent.
    private void ShowNightBase(ServerReader reader, ServerPosition stash)
    {
        reader.BaseCenter ??= stash;
        // Toutes les 15 s au plus : la copie des lignes de la colonie se fait sur le fil de l'interface.
        if (DateTime.Now - _nightBaseAt < TimeSpan.FromSeconds(15))
        {
            return;
        }
        _nightBaseAt = DateTime.Now;
        var b = reader.BaseMapNow();
        var signature = b.ClaimTiles.Aggregate(0, (h, t) => h ^ HashCode.Combine(t.At)) * 31 + b.Paved.Aggregate(0, (h, t) => h ^ HashCode.Combine(t.At, t.Name)) * 17
            + b.Buildings.Aggregate(0, (h, x) => h ^ HashCode.Combine(x.At, x.Name)) + b.ClaimTiles.Count + b.Paved.Count + b.Buildings.Count;
        if (signature == _nightBaseSignature)
        {
            return;
        }
        _nightBaseSignature = signature;
        NightMapView.SetBase(
            b.ClaimTiles.Select(t => CutArea.CellOf(t.At)).ToHashSet(),
            b.Paved.Select(t => CutArea.CellOf(t.At)).ToHashSet(),
            b.Buildings.Select(x => (x.Name, x.At)).ToList());
        _log.Info("Nuit", $"Carte de la base : {b.ClaimTiles.Count} petites cases de colonie, {b.Paved.Count} cases pavées, {b.Buildings.Count} bâtiments lus.");
    }

    // Arbres et objets autour du stash : direct + ressources gardées en mémoire.
    private void ReadNightTrees(PlayerSnapshot s)
    {
        var stash = ZoneSettings.RiverwoodStash;
        _nightAll = s.Resources.Concat(_lastRemembered)
            .Where(r => r.Position.ScreenDistanceTo(stash) <= NightMap.Radius + 10).DistinctBy(r => r.EntityId).ToList();
        _nightResources = _nightAll.Where(r => r.IsTree && r.Position.ScreenDistanceTo(stash) <= NightMap.Radius + 5).ToList();
    }

    // Au F3 : estimation recalculée avec la dernière lecture du serveur (l'onglet a pu être ouvert des heures avant).
    private NightEstimate? NightEstimateAtStart()
    {
        if (_lastSnapshot is { } s)
        {
            ReadNightTrees(s);
        }
        return NightEstimateNow();
    }

    private void SetNightGround(NightGround ground)
    {
        _nightGround = ground;
        _nightTerrain = ground.Terrain;
        NightMapView.SetGround(ZoneSettings.RiverwoodStash, ground);
    }

    private ZoneCircuit NightZones() => new(ZoneSettings.AroundRiverwood) { Terrain = _nightTerrain };

    private void ShowNightContent()
    {
        _nightTier = CurrentTier(HarvestKind.Bois);
        var zones = NightZones();
        var now = DateTime.UtcNow;
        var guard = new PlantedGuard();
        // Tous les arbres de chaque grande case (souvent 1, jusqu'à 4 vus près du stash), le palier choisi d'abord.
        var trees = _nightResources
            .Select(r => (Cell: CutArea.CellOf(r.Position), Tree: new NightTree(r.Tier ?? 0, r.Name, r.Tier == _nightTier ? CutArea.Judge(r, _nightAll, _nightTier, zones, guard, now) : null)))
            .GroupBy(x => x.Cell)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<NightTree>)g.Select(x => x.Tree).OrderByDescending(t => t.Tier == _nightTier).ThenByDescending(t => t.Tier).ToList());
        NightMapView.SetContent(_nightTier, trees, _cutArea.Cells, _nightEnemies, _nightClaims, _nightPlaced, _nightPlayer, zones.Settings.DangerRadius);
        NightTierText.Text = $"Palier : T{_nightTier} (F6 dans le jeu pour changer)";
        NightCountText.Text = CutAreaCount.Of(_cutArea, _nightAll, _nightTier, zones, now).Text;
        var estimate = NightEstimateNow();
        NightEstimateText.Text = estimate?.Text ?? "Estimation : ouvre cet onglet bot connecté et jeu lancé, les arbres autour du stash sont lus en quelques secondes.";
        var food = FoodForNight();
        NightFoodText.Text = food is null ? "Nourriture pour 8 h : pas encore lue (bot connecté, jeu lancé). F3 la vérifie de toute façon."
            : food.Enough ? $"Nourriture pour 8 h : OK (au moins 8 h, {food.Eaten} repas prévus)."
            : $"Nourriture : PAS ASSEZ, F3 sera refusé. {char.ToUpper(food.Text[0])}{food.Text[1..]}.";
        NightFoodText.Foreground = (Brush)FindResource(food is null ? "Muted" : food.Enough ? "Good" : "Bad");
        var axe = AxeForNight();
        NightAxeText.Text = axe.Warn ? $"Hache : ATTENTION, {axe.Text}. F3 part quand même." : axe.Text;
        NightAxeText.Foreground = (Brush)FindResource(axe.State switch
        {
            AxeWearState.Unknown => "Muted",
            AxeWearState.NoWear or AxeWearState.Enough => "Good",
            AxeWearState.WearNoSpeed => "Muted",
            _ => "Bad",
        });
        NightLaunchText.Text = (NightOneTourCheck.IsChecked == true
            ? $"ESSAI COURT coché : F3 fait un seul tour ({WoodCycleLoop.OneTourTrees} arbres, dépôt, retour à la coupe) puis s'arrête ; la règle des 8 h de nourriture ne bloque pas. "
            : "") + (_cutArea.Count > 0
            ? $"Dans le jeu : F3 lance la nuit. Le bot coupe seulement dans les {_cutArea.Count} cases choisies ; quand elles sont vides, il attend la repousse. Une sélection changée pendant une nuit compte au prochain F3."
            : "Dans le jeu : F3 lance la nuit. Aucune case choisie : le bot choisit ses coins tout seul autour du stash.");
    }

    // 24/12 : essai court d'un tour (bois seulement). Case jamais sauvée : éteinte à chaque lancement du bot, la nuit normale ne change pas.
    private bool OneTourWanted(HarvestKind kind) => kind == HarvestKind.Bois && NightOneTourCheck.IsChecked == true;

    private void NightOneTourCheck_Click(object sender, RoutedEventArgs e)
    {
        _log.Info("Nuit", NightOneTourCheck.IsChecked == true
            ? $"Essai court coché : le prochain F3 fait un seul tour ({WoodCycleLoop.OneTourTrees} arbres, dépôt à Riverwood, retour à la coupe), puis s'arrête avec le bilan des gestes."
            : "Essai court décoché : F3 lance la nuit normale.");
        ShowLaunch();
        ShowNightContent();
    }

    private string HoverText((int E, int N) c)
    {
        var where = $"Case N {c.N}, E {c.E}";
        if (!NightMapView.CanPaint(c))
        {
            return $"{where} : trop loin du stash (plus de {NightMap.Radius} cases).";
        }
        var g = _nightGround;
        var ground = g.Terrain(c.E, c.N) is { } t
            ? $"{g.BiomeName(c.E, c.N)}, sol {t.Elevation}{(t.Water > t.Elevation ? $", eau {t.Water - t.Elevation}" : "")}{(g.Explored(c.E, c.N) == false ? ", pas découverte" : "")}"
            : "relief pas lu";
        var trees = NightMapView.TreesAt(c);
        var list = trees.Count == 0 ? "pas d'arbre connu"
            : $"{trees.Count} arbre(s) : " + string.Join(" ; ", trees.Select(x => $"{x.Name} T{x.Tier}{(x.Verdict is { } v ? $" ({VerdictText(v)})" : "")}"));
        var places = string.Join(", ", NightMapView.BuildingsAt(c).Distinct());
        var extra = (NightMapView.IsClaimed(c) ? " Colonie." : "") + (NightMapView.IsPaved(c) ? " Chemin pavé." : "") + (places.Length > 0 ? $" Bâtiment : {places}." : "");
        return $"{where} : {ground}.{extra} {list}.{(_cutArea.Cells.Contains(c) ? " CHOISIE." : "")}";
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

    private void NightMode_Click(object sender, RoutedEventArgs e) =>
        NightMapView.Mode = NightModeAdd.IsChecked == true ? NightMapMode.Add : NightModeRemove.IsChecked == true ? NightMapMode.Remove : NightMapMode.Move;

    // Estimation du bois des cases choisies (null : arbres pas encore lus, onglet jamais affiché bot connecté).
    private NightEstimate? NightEstimateNow() =>
        _nightAll.Count == 0 ? null : NightEstimate.Of(_cutArea, _nightAll, CurrentTier(HarvestKind.Bois), NightZones(), DateTime.UtcNow);

    // Pour le moteur : cases choisies (bois seulement), sinon null (choix automatique).
    private ZoneSettings? NightZoneSettings(HarvestKind kind) =>
        kind == HarvestKind.Bois && _cutArea.Count > 0 ? ZoneSettings.AroundRiverwood with { Cells = _cutArea.Cells.ToHashSet() } : null;
}

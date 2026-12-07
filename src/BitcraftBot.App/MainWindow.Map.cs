using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BitcraftBot.Core.Overlay;
using BitcraftBot.Perception.Hud;
using BitcraftBot.Server;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// Onglet « Carte » : fond de carte (terrain lu sur le serveur, v0.4.18), filtres en pastilles et tableau des ressources proches.
public partial class MainWindow
{
    private const int MaxRowsShown = 80;

    private readonly ObservableCollection<ResourceRow> _resourceRows = [];
    // v0.4.18 (D-070) : filtres en pastilles cliquables, retenus dans les réglages (catégories et paliers).
    private MapFilter _mapFilter = new();
    private readonly Dictionary<string, MapPill> _categoryPills = [];
    private readonly Dictionary<int, MapPill> _tierPills = [];
    private readonly ScreenTargetMatcher _targetMatcher = new();
    private TargetReading? _lastHudTarget;
    private DateTime _lastHudTargetAt;
    private ulong? _selectedResource;
    private ulong? _loggedScreenTarget;
    private bool _loggedScreenTargetSure;
    private ulong? _loggedBest;
    private bool _updatingRows;
    private bool _terrainShownLogged;

    private void InitResourceMap()
    {
        SrvResourceList.ItemsSource = _resourceRows;
        SrvMap.ResourceClicked += id =>
        {
            _selectedResource = id;
            var row = _resourceRows.FirstOrDefault(r => r.EntityId == id);
            SrvResourceList.SelectedItem = row;
            if (row is not null)
            {
                SrvResourceList.ScrollIntoView(row);
            }
        };
        _mapFilter = new MapFilter(_settings.MapShownCategories, _settings.MapHiddenTiers);

        // Une pastille par catégorie (couleur des points de la carte) ; le nombre lu s'ajoute à la connexion.
        foreach (var category in MapCategories.All)
        {
            var pill = new MapPill(FamilyColors.Of(category.Families[0]), $"{category.Name} : {category.Hint}. Clic : afficher ou masquer.");
            pill.Clicked += right =>
            {
                _mapFilter.ToggleCategory(category.Name);
                MapFilterChanged();
            };
            _categoryPills[category.Name] = pill;
            FamilyChecks.Children.Add(pill);
        }
        // Une pastille par palier, T1 à T10. v0.4.44 (Julien, 02/12) : une couleur par palier (celles du site des recettes).
        // Clic : allumer ou éteindre ; clic droit : ce palier seul.
        foreach (var tier in MapFilter.TierPills)
        {

            var pill = new MapPill(TierColors.Of(tier), $"Tier {tier}. Clic : afficher ou masquer. Clic droit : ce tier seul (ou tout).");
            pill.Clicked += right =>
            {
                if (right) _mapFilter.OnlyTier(tier);
                else _mapFilter.ToggleTier(tier);
                MapFilterChanged();
            };
            _tierPills[tier] = pill;
            TierChecks.Children.Add(pill);
        }
        ShowPills([]);
        InitMapMemory();
        InitSought();
    }

    private void MapFilterChanged()
    {
        _settings.MapShownCategories = [.. _mapFilter.ShownCategories];
        _settings.MapHiddenTiers = [.. _mapFilter.HiddenTiers];
        _settings.Save(LocalSettings.DefaultPath);
        _resourceRows.Clear();
        ShowPills(_lastMapResources);
    }


    private IReadOnlyList<NearbyResource> _lastMapResources = [];

    // Pastilles : allumées ou éteintes selon le filtre, avec le nombre de ressources de la zone lue.
    private void ShowPills(IReadOnlyList<NearbyResource> resources)
    {
        _lastMapResources = resources;
        var byCategory = _mapFilter.CategoryCounts(resources);
        foreach (var (name, pill) in _categoryPills)
        {
            pill.Set(name, byCategory.GetValueOrDefault(name), _mapFilter.IsShown(name));
        }
        var byTier = _mapFilter.TierCounts(resources);
        foreach (var (tier, pill) in _tierPills)
        {
            pill.Set($"T{tier}", byTier.GetValueOrDefault(tier), _mapFilter.IsShown(tier));
        }
    }

    private void SrvResourceList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_updatingRows)
        {
            _selectedResource = (SrvResourceList.SelectedItem as ResourceRow)?.EntityId;
        }
    }

    // visible : l'onglet Carte est affiché. Sinon, seul le journal (cible à l'écran, meilleur arbre) est tenu à jour.
    private void ShowResources(ServerReader reader, PlayerSnapshot s, bool visible)
    {
        if (!visible)
        {
            // v0.4.27 : la mémoire des ressources suit aussi quand l'onglet Carte est caché.
            if (_resourcesLoaded)
            {
                _resourceMemory.Update(s.Resources, reader.ResourceArea);
            }
            var bestHidden = NearestSought(s, []);
            _nearestSought = bestHidden;
            var targetHidden = CurrentHudTarget();
            LogMatches(bestHidden, _targetMatcher.Match(targetHidden?.Name, targetHidden?.Health, s.Resources), targetHidden);
            return;
        }
        MapPlayerText.Text = s.Position is { } me
            ? $"Vous : {me.ScreenText} (±1){(s.Walking == true ? ", en marche" : "")} — vie {s.Health:0}, endurance {s.Stamina:0}, satiété {s.Satiation:0} — {s.RegionName ?? "région ?"}"
            : "En attente de la position du personnage…";

        // v0.4.44 (Julien, 02/12) : seulement ce que les outils de la ceinture permettent de récolter.
        ShowPills(s.Resources.Where(Harvestable).ToList());
        var filter = _mapFilter;
        bool Shown(NearbyResource r) => filter.Shows(r) && Harvestable(r);
        var shown = s.Resources.Where(Shown).ToList();
        ShowTerrain(reader, s.Position);
        SrvResourceCount.Text = $"{shown.Count} / {s.Resources.Count} ressources · {s.Resources.Count(ResourceNames.IsHarvestTarget)} arbres mûrs";

        // v0.4.23 : la ressource recherchée par Julien (la plus proche), à la place du « meilleur arbre ».
        var remembered = _resourcesLoaded ? _resourceMemory.Update(s.Resources, reader.ResourceArea) : [];
        var best = NearestSought(s, remembered);
        _nearestSought = best;
        NearestGoButton.IsEnabled = best is not null;
        var target = CurrentHudTarget();
        var match = _targetMatcher.Match(target?.Name, target?.Health, s.Resources);

        SrvBestTree.Text = _sought is null
            ? "choisissez une ressource ci-dessus"
            : best is null || s.Position is not { } here
                ? $"aucune « {_sought} » dans la zone lue ni dans la mémoire de la carte"
                : Describe(best, here);
        SrvScreenTarget.Text = target is not { Name: { } targetName }
            ? "aucune cible lue à l'écran"
            : match is null
                ? $"« {targetName} » {ResourceRow.FormatHealth(target.Health, target.MaxHealth)} : introuvable à moins de {ScreenTargetMatcher.MaxDistance:0} cases"
                : $"{Describe(match.Resource)}{(match.Sure ? " — c'est bien elle (même santé)" : " — probable (même nom)")}";
        // La zone est relue quand le personnage s'éloigne de la moitié du rayon (20 petites cases ≈ 7 cases du jeu).
        // v0.4.28 : texte court ; le détail (centre, fond de carte) au survol.
        SrvArea.Text = reader.ResourceArea is { } a && reader.ResourceAreaUpdated is { } at
            ? $"rayon ≈ {ServerReader.ResourceRadius / 3} cases, relue à {at:HH:mm:ss}"
              + (reader.HealthRefused ? " — santé refusée" : "")
              + (reader.TerrainRefused ? " — fond refusé" : "")
            : "—";
        SrvArea.ToolTip = reader.ResourceArea is { } a2
            ? $"Centre {new ServerPosition(a2.CenterX, a2.CenterZ).ScreenText} ; relue dès que vous vous éloignez d’environ 15 cases."
              + (reader.HealthRefused ? " Santé refusée par le serveur." : "")
              + (reader.TerrainRefused ? " Fond de carte refusé par le serveur." : SrvMap.TerrainText is { } t ? $" {t}." : "")
            : null;

        UpdateRows(shown.Take(MaxRowsShown).ToList(), best?.EntityId, match?.Resource.EntityId);
        SrvMap.Update(s.Position, s.Walking == true ? s.Destination : null, s.Resources, Shown, best?.EntityId, match?.Resource.EntityId, _selectedResource,
            // v0.4.54 (P14) : les arbres abattus qui repoussent sur place restent dessinés (pâles, « revient vers HH:MM » au survol).
            [.. remembered, .. _resourceMemory.Regrowing.Select(g => g.Resource)]);
        LogMatches(best, match, target);
    }

    // Cible lue sur l'écran, oubliée si la lecture de l'écran s'est arrêtée.
    private TargetReading? CurrentHudTarget() =>
        DateTime.Now - _lastHudTargetAt > TimeSpan.FromSeconds(5) ? null : _lastHudTarget;

    private static string Describe(NearbyResource r) =>
        $"{r.Name}, {r.Position.ScreenText}, à {r.ScreenDistance:0.0} cases ({r.Direction}), santé {ResourceRow.FormatHealth(r.Health, r.MaxHealth)}";

    // Distance et direction recalculées (une ressource gardée en mémoire a une distance ancienne).
    private static string Describe(NearbyResource r, ServerPosition from) =>
        $"{r.Name}, {r.Position.ScreenText}, à {r.Position.ScreenDistanceTo(from):0.0} cases " +
        $"({ResourceNames.Direction(r.Position.ScreenEast - from.ScreenEast, r.Position.ScreenNorth - from.ScreenNorth)}), santé {ResourceRow.FormatHealth(r.Health, r.MaxHealth)}";

    // Met à jour le tableau sur place quand l'ordre ne change pas (la sélection et le défilement restent).
    private void UpdateRows(IReadOnlyList<NearbyResource> shown, ulong? best, ulong? screenTarget)
    {
        static string Mark(ulong id, ulong? best, ulong? target) =>
            (id == best ? "★" : "") + (id == target ? "◎" : "");

        _updatingRows = true;
        try
        {
            var sameOrder = shown.Count == _resourceRows.Count && shown.Select(r => r.EntityId).SequenceEqual(_resourceRows.Select(r => r.EntityId));
            if (sameOrder)
            {
                for (var i = 0; i < shown.Count; i++)
                {
                    _resourceRows[i].Refresh(shown[i], Mark(shown[i].EntityId, best, screenTarget));
                }
                return;
            }
            _resourceRows.Clear();
            foreach (var r in shown)
            {
                var row = new ResourceRow(r);
                row.Refresh(r, Mark(r.EntityId, best, screenTarget));
                _resourceRows.Add(row);
            }
            SrvResourceList.SelectedItem = _resourceRows.FirstOrDefault(r => r.EntityId == _selectedResource);
        }
        finally
        {
            _updatingRows = false;
        }
    }

    // Journal : quand la cible à l'écran change (ou devient sûre), et quand le meilleur arbre change.
    private void LogMatches(NearbyResource? best, ScreenTargetMatch? match, TargetReading? target)
    {
        if (match is not null && target is not null
            && (match.Resource.EntityId != _loggedScreenTarget || match.Sure != _loggedScreenTargetSure))
        {
            _log.Info("Serveur", $"Cible à l'écran « {target.Name} » {ResourceRow.FormatHealth(target.Health, target.MaxHealth)} = {Describe(match.Resource)} " +
                                 $"({(match.Sure ? "sûr : seule ressource proche avec cette santé" : "probable : même nom")}).");
        }
        _loggedScreenTarget = match?.Resource.EntityId;
        _loggedScreenTargetSure = match?.Sure ?? false;
        if (best?.EntityId != _loggedBest && best is not null)
        {
            _log.Detail("Serveur", $"Ressource recherchée la plus proche : {Describe(best)}.");
        }
        _loggedBest = best?.EntityId;
    }
}

// Fond de carte et pastilles des filtres (v0.4.18, D-070).
public partial class MainWindow
{
    // v0.4.22 : mémoire du fond de carte (sur le disque, à côté du .exe) et des ressources déjà vues.
    private TerrainStore? _terrainStore;
    private readonly ResourceMemory _resourceMemory = new();

    private void InitMapMemory()
    {
        var store = new TerrainStore(System.IO.Path.Combine(AppContext.BaseDirectory, TerrainStore.FolderName));
        _ = Task.Run(() =>
        {
            var read = store.LoadAll();
            _terrainStore = store;
            if (_serverReader is { } reader)
            {
                reader.TerrainMemory = store;
            }
            _log.Info("Carte", $"Mémoire de la carte : {read} morceaux de terrain gardés (dossier « {TerrainStore.FolderName} » à côté du .exe).");
        });
        // v0.4.27 (D-084) : ressources vues, gardées sur le disque 72 h, 30 jours depuis la v0.4.44 (lecture en arrière-plan, puis nettoyage).
        _ = Task.Run(() =>
        {
            var read = 0;
            try
            {
                read = _resourceMemory.Load(ResourceMemoryPath);
            }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
            {
                _log.Alerte("Carte", $"Mémoire des ressources illisible : {ex.Message}");
            }
            _resourcesLoaded = true;
            _log.Info("Carte", $"Mémoire des ressources : {read} lues sur le disque.");
            CleanupResourceMemory();
        });
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        timer.Tick += (_, _) => MaintainResourceMemory();
        timer.Start();
        SrvMap.SeenText = _resourceMemory.SeenText;
        // v0.4.54 (P14) : délai de repousse sur place lu dans les données du jeu (resource_desc.scheduled_respawn_time).
        _resourceMemory.RespawnSeconds = id => _gameData.Current?.RespawnSeconds(id) ?? 0;
        SrvMap.TerrainReady += OnTerrainReady;
        // v0.4.28 : clic droit = case visée, notée au journal (le menu « Se déplacer ici » viendra avec T-10).
        SrvMap.CellRightClicked += OnMapRightClick;
        if (IsTestRun && IsMapTestRun)
        {
            Tabs.SelectedItem = MapTabItem;
            // Premier vrai fond reçu, puis 25 s pour laisser arriver les ressources.
            SrvMap.TerrainReady += build =>
            {
                if (build.Chunks > 0 && !_mapTestStarted)
                {
                    _mapTestStarted = true;
                    var wait = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(25) };
                    wait.Tick += (_, _) => { wait.Stop(); RunMapTest(); };
                    wait.Start();
                }
            };
        }
        SrvMap.ZoomChanged += () =>
        {
            MapZoomText.Text = $"vue : {SrvMap.ViewCases:0} cases";
            _terrainArea = null;
        };
    }

    private volatile bool _resourcesLoaded;
    private DateTime _lastResourceCleanup = DateTime.Now;
    private DateTime _lastResourceSave = DateTime.Now;
    private static readonly TimeSpan ResourceCleanupEvery = TimeSpan.FromHours(1);
    private static readonly TimeSpan ResourceSaveEvery = TimeSpan.FromMinutes(2);

    private static string ResourceMemoryPath =>
        System.IO.Path.Combine(AppContext.BaseDirectory, TerrainStore.FolderName, ResourceMemory.FolderName, ResourceMemory.FileName);

    // Nettoyage (plus de 30 jours sans être revue, v0.4.44) : une ligne de journal à chaque fois.
    private void CleanupResourceMemory()
    {
        _lastResourceCleanup = DateTime.Now;
        var (removed, kept) = _resourceMemory.Cleanup();
        var rejected = _resourceMemory.RejectedPosition + _resourceMemory.Duplicates > 0
            ? $" ; rejetées depuis le démarrage : {_resourceMemory.RejectedPosition} sans position valable, {_resourceMemory.Duplicates} doublons"
            : "";
        _log.Info("Carte", $"Mémoire des ressources : {kept} gardées, {removed} retirées (plus de 30 jours){rejected}.");
    }

    // Toutes les minutes : nettoyage si une heure est passée, écriture sur le disque toutes les 2 min si quelque chose a changé.
    private void MaintainResourceMemory()
    {
        if (!_resourcesLoaded)
        {
            return;
        }
        if (DateTime.Now - _lastResourceCleanup >= ResourceCleanupEvery)
        {
            CleanupResourceMemory();
        }
        if (DateTime.Now - _lastResourceSave >= ResourceSaveEvery && _resourceMemory.Dirty)
        {
            _lastResourceSave = DateTime.Now;
            _ = Task.Run(SaveResourceMemory);
        }
    }

    private void SaveResourceMemory()
    {
        if (!_resourcesLoaded)
        {
            return;
        }
        try
        {
            var written = _resourceMemory.Save(ResourceMemoryPath);
            _log.Detail("Carte", $"Mémoire des ressources écrite : {written} ressources.");
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            _log.Alerte("Carte", $"Mémoire des ressources pas écrite : {ex.Message}");
        }
    }

    private void MapZoomIn_Click(object sender, RoutedEventArgs e) => SrvMap.ZoomBy(-1);

    private void MapZoomOut_Click(object sender, RoutedEventArgs e) => SrvMap.ZoomBy(1);

    // Morceau de carte et vue du dernier fond dessiné : on ne recalcule que si l'un change.
    private (int X, int Z, double View, int Version)? _terrainArea;

    // Fond de carte : refait seulement quand les morceaux à montrer (ou les zones découvertes) changent.
    // Les morceaux reçus en direct vont dans la mémoire ; on dessine ceux de la mémoire autour du personnage.
    private void ShowTerrain(ServerReader reader, ServerPosition? position)
    {
        var live = reader.TerrainChunks();
        var explored = reader.Explored();
        IReadOnlyCollection<TerrainChunk> chunks = live;
        if (_terrainStore is { } store && position is { } p)
        {
            foreach (var chunk in live)
            {
                store.Put(chunk);
            }
            // v0.4.23 : la mémoire reçoit aussi les zones découvertes lues par le lecteur du serveur : on redessine
            // dès qu'elle change (numéro de version), pas seulement quand un morceau lu en direct change.
            var area = (TerrainChunk.ChunkOf(p.ScreenEast, p.ScreenNorth).X, TerrainChunk.ChunkOf(p.ScreenEast, p.ScreenNorth).Z, SrvMap.ViewRadius, store.Version);
            if (_terrainArea == area)
            {
                return;
            }
            _terrainArea = area;
            // Les lignes (N) sont plus courtes que les colonnes (E) : la carte montre plus de lignes que de colonnes.
            chunks = store.Around(p.ScreenEast, p.ScreenNorth, SrvMap.ViewRadius / ResourceMap.RowFactor + 4);
        }
        _lastExploredCount = explored?.Count;
        SrvMap.SetTerrain(chunks, explored);
    }

    private int? _lastExploredCount;

    // v0.4.28 : le fond est calculé en arrière-plan ; quand il est prêt, une ligne de journal (la première fois,
    // puis à chaque changement, en détail) avec la durée du calcul.
    private void OnTerrainReady(TerrainBuild build)
    {
        if (build.Chunks == 0)
        {
            return;
        }
        if (!_terrainShownLogged)
        {
            _terrainShownLogged = true;
            _log.Info("Carte", $"Fond de carte dessiné : {build.Chunks} morceaux de terrain, zones découvertes {(_lastExploredCount is { } n ? $"lues ({n} morceaux découverts)" : "pas lues")}.");
            if (IsTestRun && !IsMapTestRun)
            {
                // Essai de Claude (jeu jamais lancé) : image de la fenêtre enregistrée par le bot lui-même,
                // car la capture de l'écran sort blanche quand la session Windows est verrouillée.
                Dispatcher.BeginInvoke(() => SaveTestCapture(), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            }
        }
        _log.Detail("Carte", $"Fond de carte prêt : vue {build.ViewCases:0} cases, {build.Chunks} morceaux, image {build.Width}×{build.Height} points, calculée en {build.Milliseconds} ms (hors interface).");
        _terrainWaiter?.TrySetResult(build);
    }

    private static bool IsTestRun => Environment.GetCommandLineArgs().Any(a => a.Equals("--sans-lancer-jeu", StringComparison.OrdinalIgnoreCase));

    private static bool IsMapTestRun => Environment.GetCommandLineArgs().Any(a => a.Equals("--essai-carte", StringComparison.OrdinalIgnoreCase));

    private TaskCompletionSource<TerrainBuild>? _terrainWaiter;
    private bool _mapTestStarted;

    // v0.4.28, essai de Claude (« --sans-lancer-jeu --essai-carte ») : onglet Carte ouvert, puis vues 30, 100 et 200 cases,
    // et 100 cases dans une fenêtre de 1280 × 800 ; pour chacune : durée du calcul du fond, durée du dessin, plus long
    // blocage de l'interface, et image de la fenêtre. La taille de la fenêtre est remise comme avant à la fin.
    private async void RunMapTest()
    {
        _log.Info("Carte", "Essai de la carte : vues 30, 100 et 200 cases, puis 1280 × 800.");
        var (oldWidth, oldHeight, oldState) = (Width, Height, WindowState);
        var steps = new (double Cases, double? Width, double? Height)[] { (30, null, null), (100, null, null), (200, null, null), (100, 1280, 800) };
        foreach (var (cases, width, height) in steps)
        {
            if (width is { } w && height is { } h)
            {
                WindowState = WindowState.Normal;
                Width = w;
                Height = h;
            }
            var maxBlock = 0.0;
            var last = DateTime.Now;
            var probe = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(20) };
            probe.Tick += (_, _) =>
            {
                var now = DateTime.Now;
                maxBlock = Math.Max(maxBlock, (now - last).TotalMilliseconds);
                last = now;
            };
            probe.Start();
            _terrainWaiter = new TaskCompletionSource<TerrainBuild>(TaskCreationOptions.RunContinuationsAsynchronously);
            var before = SrvMap.ViewCases;
            SrvMap.ZoomTo(cases);
            TerrainBuild? build = null;
            if (SrvMap.ViewCases != before)
            {
                var done = await Task.WhenAny(_terrainWaiter.Task, Task.Delay(15000));
                build = done == _terrainWaiter.Task ? _terrainWaiter.Task.Result : null;
            }
            await Task.Delay(1500);
            probe.Stop();
            var file = SaveTestCapture($"vue{cases:0}{(width is null ? "" : "-1280x800")}");
            _log.Info("Carte", $"Essai de la carte, vue {cases:0} cases{(width is null ? "" : " (fenêtre 1280 × 800)")} : "
                + (build is null ? "fond inchangé" : $"fond {build.Chunks} morceaux, image {build.Width}×{build.Height}, calculé en {build.Milliseconds} ms hors interface")
                + $" ; dessin de la carte {SrvMap.LastRenderMs:0.0} ms ; carte {SrvMap.ActualWidth:0}×{SrvMap.ActualHeight:0} dans une fenêtre {ActualWidth:0}×{ActualHeight:0}"
                + $" ; interface bloquée au plus {Math.Max(0, maxBlock - 20):0} ms ; image {(file is null ? "pas enregistrée" : System.IO.Path.GetFileName(file))}.");
        }
        WindowState = oldState;
        Width = oldWidth;
        Height = oldHeight;
        SrvMap.ZoomTo(30);
        _log.Info("Carte", "Essai de la carte fini (taille de la fenêtre remise).");
    }

    private string? SaveTestCapture(string name = "carte")
    {
        try
        {
            if (Content is not FrameworkElement root || root.ActualWidth < 10)
            {
                return null;
            }
            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(new VisualBrush(root), null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
            }
            bitmap.Render(visual);
            var folder = System.IO.Path.Combine(AppContext.BaseDirectory, "captures-essai");
            System.IO.Directory.CreateDirectory(folder);
            var file = System.IO.Path.Combine(folder, $"{name}-{DateTime.Now:HHmmss}.png");
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using var stream = System.IO.File.Create(file);
            encoder.Save(stream);
            _log.Info("Carte", $"Essai : image de la fenêtre enregistrée ({file}).");
            return file;
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            _log.Info("Carte", $"Essai : image de la fenêtre impossible ({ex.Message}).");
            return null;
        }
    }
}

// Couleur des pastilles de tier (v0.4.20) : une seule couleur pour tous, plus simple à lire que 10 couleurs.
public static class TierColors
{
    public static Brush Pill { get; } = Make(Color.FromRgb(138, 180, 248));

    // v0.4.44 : une couleur par palier, la même que sur le site des recettes et dans l'overlay (OverlayTheme.TierRgb).
    private static readonly Brush[] ByTier = Enumerable.Range(1, 10)
        .Select(t => Make(Color.FromRgb(OverlayTheme.TierRgb(t).R, OverlayTheme.TierRgb(t).G, OverlayTheme.TierRgb(t).B))).ToArray();

    public static Brush Of(int tier) => tier is >= 1 and <= 10 ? ByTier[tier - 1] : Pill;

    private static Brush Make(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}

// Pastille cliquable (filtre de la carte) : allumée = fond coloré ; éteinte = contour seul, texte pâle.
public sealed class MapPill : Border
{
    private readonly Brush _color;
    private readonly TextBlock _dot = new() { Text = "●", Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _label = new() { VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _count = new() { Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Opacity = 0.85 };
    private static readonly Brush OffBackground = Frozen(Color.FromArgb(40, 255, 255, 255));
    private static readonly Brush DarkText = Frozen(Color.FromRgb(16, 24, 36));
    private static readonly Brush OffText = Frozen(Color.FromRgb(120, 136, 156));

    // true = clic droit.
    public event Action<bool>? Clicked;

    public MapPill(Brush color, string tip)
    {
        _color = color;
        CornerRadius = new CornerRadius(12);
        BorderThickness = new Thickness(1.5);
        Padding = new Thickness(10, 3, 10, 3);
        Margin = new Thickness(0, 3, 6, 3);
        Cursor = Cursors.Hand;
        ToolTip = tip;
        Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { _dot, _label, _count } };
        MouseLeftButtonUp += (_, e) => { Clicked?.Invoke(false); e.Handled = true; };
        MouseRightButtonUp += (_, e) => { Clicked?.Invoke(true); e.Handled = true; };
    }

    public bool On { get; private set; }

    public void Set(string label, int count, bool on)
    {
        On = on;
        _label.Text = label;
        _count.Text = count.ToString(System.Globalization.CultureInfo.CurrentCulture);
        BorderBrush = _color;
        Background = on ? _color : OffBackground;
        _label.Foreground = on ? DarkText : OffText;
        _count.Foreground = on ? DarkText : OffText;
        _dot.Foreground = on ? DarkText : _color;
        Opacity = count == 0 && on ? 0.55 : 1;
    }

    private static Brush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}

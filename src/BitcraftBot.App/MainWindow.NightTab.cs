using System.Runtime.CompilerServices;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using BitcraftBot.Core.Overlay;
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
    private static readonly TimeSpan NightRefreshWorking = TimeSpan.FromMinutes(1);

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
    private List<EnemyInfo> _nightEnemies = [];
    private readonly EnemyReach _nightReach = new();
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
        NightMapView.Failed += ex => WriteThrottled("Nuit", "image de la carte", ex, "Carte de la nuit pas dessinée (nouvel essai au prochain changement)");
        NightMapView.HoverChanged += c => NightHoverText.Text = c is { } cell ? HoverText(cell) : "Survole une case pour voir son relief et son arbre.";
        InitPicks();
        BuildNightLegend();
    }

    // Légende courte (26/12) : la couleur dit le palier, la forme dit ce que le bot fera de l'arbre.
    private void BuildNightLegend()
    {
        var tiers = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
        for (var t = OverlayKeys.MinTier; t <= 10; t++)
        {
            tiers.Children.Add(new TextBlock { Text = $"T{t}", Foreground = TierColors.Of(t), FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 9, 0) });
        }
        NightLegend.Children.Add(tiers);
        var tree = TierColors.Of(4);
        Legend(Dot(tree, Brushes.White), "cerclé de blanc : le bot le coupera");
        Legend(Dot(null, tree), "anneau vide : écarté (survole pour savoir pourquoi)");
        Legend(Dot(tree, null), "plein : à vérifier sur place ; petit : autre palier");
        Legend(new Rectangle { Width = 14, Height = 14, Stroke = Brushes.White, StrokeThickness = 2, Fill = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)) }, "case choisie");
        Legend(new Rectangle { Width = 14, Height = 3, Fill = new SolidColorBrush(Color.FromRgb(240, 60, 50)) }, "trait : le chariot ne passe pas");
        Legend(Dot(new SolidColorBrush(Color.FromRgb(240, 60, 50)), null), "ennemi vu ; cases rouges : où il peut venir");
        Legend(new Rectangle { Width = 14, Height = 3, Fill = new SolidColorBrush(Color.FromRgb(236, 200, 90)) }, "bord de la colonie");
        Legend(Dot(new SolidColorBrush(NightMap.PlayerColor), null), "toi");
    }

    private static Ellipse Dot(Brush? fill, Brush? ring) => new() { Width = 14, Height = 14, Fill = fill, Stroke = ring, StrokeThickness = 2.5 };

    private void Legend(Shape mark, string text)
    {
        mark.Margin = new Thickness(0, 0, 8, 0);
        mark.VerticalAlignment = VerticalAlignment.Center;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 0) };
        row.Children.Add(mark);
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
        // 26/12 : jeu devant ou bot au travail : les gestes passent d'abord, la carte n'est relue qu'une fois par minute.
        if ((EngineBusy || GameIsForeground()) && DateTime.Now - _nightShownAt < NightRefreshWorking)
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
        if (!BotWorking && DateTime.Now - _sweepStartedAt > SweepEvery && reader.StartSweep(stash, NightMap.Radius + 10))
        {
            _sweepStartedAt = DateTime.Now;
            (_sweepAdded, _sweepGone) = (0, 0);
        }
        ReadNightTrees(s);
        _nightEnemies = (s.NearbyEnemies ?? []).Where(e => e.Aggressive).ToList();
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

    // 27/12 (Julien : « que ça reflète bien le monde réel ») : onglet ouvert et bot au repos, tous les arbres de la carte sont relus sur
    // le serveur, puis de nouveau tous les quarts d'heure.
    private static readonly TimeSpan SweepEvery = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan OldTree = TimeSpan.FromHours(24);
    private DateTime _sweepStartedAt = DateTime.MinValue;
    private DateTime? _sweepDoneAt;
    private int _sweepAdded;
    private int _sweepGone;
    private ServerReader? _sweepReader;

    // Appelé à chaque passage, onglet affiché ou non : le bot au travail met la relecture en pause.
    private void TakeSweptTrees(ServerReader reader)
    {
        if (!ReferenceEquals(reader, _sweepReader))
        {
            // Nouvelle liaison : une relecture coupée repart de zéro.
            (_sweepReader, _sweepStartedAt) = (reader, DateTime.MinValue);
        }
        reader.SweepPaused = BotWorking;
        // Avant la lecture du fichier, un arbre disparu serait remis par lui.
        if (!_resourcesLoaded)
        {
            return;
        }
        foreach (var swept in reader.TakeSwept())
        {
            var (added, gone) = _resourceMemory.Survey(swept);
            (_sweepAdded, _sweepGone) = (_sweepAdded + added, _sweepGone + gone);
            if (reader.SweepLeft == 0)
            {
                _sweepDoneAt = DateTime.Now;
                _log.Info("Nuit", $"Carte relue en direct sur le serveur : {_sweepAdded} ressource(s) apparue(s), {_sweepGone} disparue(s) retirée(s) de la carte.");
            }
        }
    }

    // De quand datent les arbres du palier montrés (dans les cases choisies s'il y en a).
    private string NightFreshText(IReadOnlyList<NearbyResource> wood, int tier, CutArea area)
    {
        if (_serverReader is { SweepLeft: > 0 and var left })
        {
            return $"Relecture des arbres en direct{(BotWorking ? " en pause (le bot travaille)" : "")} : encore {left} morceau(x) de carte.";
        }
        var limit = DateTime.UtcNow - OldTree;
        var old = wood.Count(r => r.Tier == tier && (area.Count == 0 || area.Contains(r.Position)) && _resourceMemory.LastSeen(r.EntityId) is { } seen && seen < limit);
        return old > 0 ? $"ATTENTION : {old} arbre(s) pas relu(s) depuis plus de 24 h."
            : _sweepDoneAt is { } at ? $"Arbres relus en direct à {at:HH:mm}." : "";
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

    // Tri des arbres, décompte et estimation : hors du fil de l'interface (26/12 : refait toutes les 3 s dessus, il figeait la fenêtre
    // et ralentissait la lecture de l'écran, donc aussi les gestes). Un seul à la fois ; demandé pendant un calcul : refait à la fin.
    private bool _nightCounting;
    private bool _nightCountAgain;

    private void ShowNightContent()
    {
        ShowNightTexts();
        _ = CountNightAsync();
    }

    // Jamais d'exception dehors : une erreur d'affichage ne doit pas arrêter le bot.
    private async Task CountNightAsync()
    {
        if (_nightCounting)
        {
            _nightCountAgain = true;
            return;
        }
        _nightCounting = true;
        try
        {
            do
            {
                _nightCountAgain = false;
                var tier = CurrentTier(HarvestKind.Bois);
                var zones = NightZones();
                var (all, wood, now) = (_nightAll, _nightResources, DateTime.UtcNow);
                var (enemies, terrain) = (_nightEnemies, _nightTerrain);
                var area = new CutArea();
                area.Set(_cutArea.Cells);
                var (trees, count, estimate, threatened) = await Task.Run(() =>
                {
                    var guard = new PlantedGuard();
                    // Tous les arbres de chaque grande case (souvent 1, jusqu'à 4 vus près du stash), le palier choisi d'abord.
                    var map = wood
                        .Select(r => (Cell: CutArea.CellOf(r.Position), Tree: new NightTree(r.Tier ?? 0, r.Name, r.Tier == tier ? CutArea.Judge(r, all, tier, zones, guard, now) : null,
                            r.EntityId, r.Position)))
                        .GroupBy(x => x.Cell)
                        .ToDictionary(g => g.Key, g => (IReadOnlyList<NightTree>)g.Select(x => x.Tree).OrderByDescending(t => t.Tier == tier).ThenByDescending(t => t.Tier).ToList());
                    return (map, CutAreaCount.Of(area, all, tier, zones, now), all.Count == 0 ? null : NightEstimate.Of(area, all, tier, zones, now),
                        // Cases où un ennemi vu peut vraiment venir : le relief l'arrête ailleurs.
                        enemies.SelectMany(e => _nightReach.Threatened(e, zones.Settings.DangerRadius, terrain, now)).ToHashSet());
                });
                _nightTier = tier;
                NightMapView.SetContent(tier, trees, _cutArea.Cells, enemies.Select(e => e.Position).ToList(), threatened, _nightClaims, _nightPlaced, _nightPlayer);
                NightCountText.Text = $"{count.Text} {NightFreshText(wood, tier, area)}";
                NightEstimateText.Text = estimate?.Text ?? "Estimation : ouvre cet onglet bot connecté et jeu lancé, les arbres autour du stash sont lus en quelques secondes.";
            }
            while (_nightCountAgain);
        }
        catch (Exception ex)
        {
            WriteThrottled("Nuit", "décompte", ex, "Décompte des arbres de la carte impossible (nouvel essai au prochain passage)");
        }
        finally
        {
            _nightCounting = false;
        }
    }

    // Textes sans calcul : palier, nourriture, hache, lancement.
    private void ShowNightTexts()
    {
        NightTierText.Text = $"Palier : T{CurrentTier(HarvestKind.Bois)} (F6 dans le jeu pour changer)";
        NightTierText.Foreground = TierColors.Of(CurrentTier(HarvestKind.Bois));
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
        NightLaunchText.Text = PicksForF3() is { } list
            ? $"Dans le jeu : F3 coupe d'abord tes {list.Count} arbre(s) choisi(s) un par un. Vide cette liste pour lancer la nuit dans les cases."
            : (NightOneTourCheck.IsChecked == true
            ? $"ESSAI COURT coché : F3 fait un seul tour ({WoodCycleLoop.OneTourTrees} arbres, dépôt, retour à la coupe) puis s'arrête ; la règle des 8 h de nourriture ne bloque pas. "
            : "") + (_cutArea.Count > 0
            ? $"Dans le jeu : F3 lance la nuit. Le bot coupe seulement dans les {_cutArea.Count} cases choisies ; quand elles sont vides, il attend la repousse. Une sélection changée pendant une nuit compte au prochain F3."
            : "Dans le jeu : F3 lance la nuit. Aucune case choisie : le bot choisit ses coins tout seul autour du stash.");
        ShowPicks();
        NightGoButton.IsEnabled = !EngineBusy;
        NightGoButton.Content = EngineBusy ? "LE BOT TRAVAILLE (F8 : ARRÊTER)" : _nightGo is not null ? "ANNULER LE LANCEMENT" : "LANCER DANS CES CASES";
    }

    // 26/12 (Julien) : « je fais une sélection, lancer, et ça fonctionne ». Mêmes contrôles et même départ que F3 ; le jeu est remis
    // devant d'abord, le bot n'agit que là. F3, F7 ou F8 pendant l'attente : Julien reprend la main.
    private static readonly TimeSpan GameFrontTimeout = TimeSpan.FromSeconds(5);
    private CancellationTokenSource? _nightGo;
    private bool _nightGoPicks;

    private void NightGoButton_Click(object sender, RoutedEventArgs e) => FireAndLog(LaunchFromNightAsync(), "Lancement depuis la carte");

    // picks : arbres choisis un par un (sans contrôle des cases).
    private async Task LaunchFromNightAsync(bool picks = false)
    {
        // Second clic pendant l'attente : annuler (les touches F ne sont prises que si le jeu est devant).
        if (_nightGo is { } running)
        {
            running.Cancel();
            return;
        }
        _nightGoPicks = picks;
        SaveCutArea();
        if (_lastSnapshot is { } s)
        {
            ReadNightTrees(s);
        }
        var tier = CurrentTier(ChosenKind);
        var count = _nightAll.Count == 0 ? null : CutAreaCount.Of(_cutArea, _nightAll, tier, NightZones(), DateTime.UtcNow);
        var why = (picks ? WhyNoPicks(tier) : NightLaunch.WhyNot(count, ChosenKind)) ?? WhyNoEngineStart() ?? WhyNoKind(ChosenKind, tier)
            ?? (_actions.IsHalted && !IsOverlayHalt() ? $"bloqué : {_actions.HaltReason} (F7 pour débloquer)" : null)
            ?? (CurrentGame() is null ? "le jeu n'est pas lancé" : null);
        if (why is not null)
        {
            TellNightGo($"Pas lancé : {why}.", false);
            return;
        }
        CancelRestart("F3");
        _autoStart?.Cancel("bouton Lancer de l'onglet Nuit");
        using var go = _nightGo = new CancellationTokenSource();
        try
        {
            ShowNightTexts();
            TellNightGo("Le jeu passe devant, puis le bot part.", true);
            GameFront.Bring(CurrentGame()!.Handle);
            var until = DateTime.Now + GameFrontTimeout;
            while (!GameIsForeground() && DateTime.Now < until && !go.IsCancellationRequested)
            {
                await Task.Delay(100);
            }
            if (!go.IsCancellationRequested && !GameIsForeground())
            {
                TellNightGo("Pas lancé : le jeu n'est pas passé devant. Clique dans le jeu, puis F3 : les mêmes cases servent.", false);
                return;
            }
            // Le temps qu'une image du jeu sans la fenêtre du bot soit lue.
            await Task.Delay(1000);
            if (go.IsCancellationRequested)
            {
                TellNightGo("Lancement annulé.", false);
                return;
            }
            if (!GameIsForeground())
            {
                TellNightGo("Pas lancé : le jeu n'est plus devant. Clique dans le jeu, puis F3 : les mêmes cases servent.", false);
                return;
            }
            StartEngineHarvest(picks: picks ? _picks.List : null);
            UpdateOverlay();
            TellNightGo(EngineBusy ? picks ? $"Lancé : {_picks.Count} arbre(s), l'un après l'autre." : $"Lancé dans {_cutArea.Count} case(s)." : _panelNote?.Text ?? "Pas lancé : raison au journal.", EngineBusy);
        }
        finally
        {
            _nightGo = null;
            ShowNightTexts();
        }
    }

    private void TellNightGo(string text, bool good)
    {
        foreach (var t in new[] { NightGoText, NightPicksGoText })
        {
            // Sous le bouton cliqué seulement.
            t.Text = text;
            t.Foreground = Theme(good ? "Good" : "Bad");
            t.Visibility = (t == NightPicksGoText) == _nightGoPicks ? Visibility.Visible : Visibility.Collapsed;
        }
        _log.Info("Nuit", $"Bouton Lancer : {text}");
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
            : $"{trees.Count} arbre(s) : " + string.Join(" ; ", trees.Select(x => $"{x.Name} T{x.Tier} à {x.At.ScreenText} dans le jeu{(x.Verdict is { } v ? $" ({VerdictText(v)})" : "")}{(_resourceMemory.SeenText(x.EntityId) is { } seen ? $", {seen}" : "")}"));
        var places = string.Join(", ", NightMapView.BuildingsAt(c).Distinct());
        var extra = (NightMapView.IsClaimed(c) ? " Colonie." : "") + (NightMapView.IsPaved(c) ? " Chemin pavé." : "") + (places.Length > 0 ? $" Bâtiment : {places}." : "");
        return $"{where} : {ground}.{extra} {list}.{(_cutArea.Cells.Contains(c) ? " CHOISIE." : "")}{PickHover(c)}";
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
        var cells = CutArea.Propose(_nightAll, CurrentTier(HarvestKind.Bois), zones, reach, _nightEnemies, _nightReach, _nightTerrain, DateTimeOffset.UtcNow)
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
        NightMapView.Mode = NightModeAdd.IsChecked == true ? NightMapMode.Add : NightModeRemove.IsChecked == true ? NightMapMode.Remove
            : NightModePick.IsChecked == true ? NightMapMode.Pick : NightMapMode.Move;

    // Estimation du bois des cases choisies (null : arbres pas encore lus, onglet jamais affiché bot connecté).
    private NightEstimate? NightEstimateNow() =>
        _nightAll.Count == 0 ? null : NightEstimate.Of(_cutArea, _nightAll, CurrentTier(HarvestKind.Bois), NightZones(), DateTime.UtcNow);

    // Pour le moteur : cases choisies (bois seulement), sinon null (choix automatique).
    private ZoneSettings? NightZoneSettings(HarvestKind kind) =>
        kind == HarvestKind.Bois && _cutArea.Count > 0 ? ZoneSettings.AroundRiverwood with { Cells = _cutArea.Cells.ToHashSet() } : null;
}

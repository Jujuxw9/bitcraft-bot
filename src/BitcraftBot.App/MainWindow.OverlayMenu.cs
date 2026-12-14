using System.Windows;
using System.Windows.Interop;
using BitcraftBot.Core.Overlay;
using BitcraftBot.Input.Actions;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// v0.4.37 (D-091) : tâches commandées depuis le jeu, par les touches F1 à F8 et le menu de l'overlay.
// La fenêtre du bot sert seulement à regarder ; le jeu reste la fenêtre active.
// Tâches : « Récolter du bois · palier » (arbre mûr le plus proche du palier, y aller, récolter jusqu'à épuisement, message
// de fin, pas d'enchaînement) et « Aller à l'arbre le plus proche » (sans récolter).
// F7 = pause / reprise des actions du bot. F8 = arrêt propre : trajet arrêté, carte refermée, touches relâchées, journal clair.
public partial class MainWindow
{
    private const string OverlayTaskLog = "Tâches";
    private const string OverlayPauseReason = "pause demandée (F7 pour reprendre)";
    private const string OverlayStopReason = "arrêt demandé par F8 (F7 ou une nouvelle tâche pour reprendre)";

    private OverlayMenu? _menuModel;
    private GameHotkeys? _hotkeys;
    private string? _taskStatus;
    private bool _stopping;

    private OverlayMenu MenuModel => _menuModel ??= new OverlayMenu(_settings.OverlayTier);

    // Appelé par UpdateOverlay (toutes les 500 ms) : touches F1 à F8 prises seulement quand le jeu est la fenêtre active.
    private void UpdateHotkeys(bool gameActive)
    {
        if (_hotkeys is null)
        {
            var handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero)
            {
                return;
            }
            _hotkeys = new GameHotkeys(handle);
            _hotkeys.Pressed += OnOverlayKey;
        }
        var was = _hotkeys.IsActive;
        _hotkeys.SetActive(gameActive);
        if (!was && _hotkeys.IsActive && _hotkeys.RegisteredCount < 8)
        {
            _log.Alerte(OverlayTaskLog, $"Touches de l'overlay : {_hotkeys.RegisteredCount} sur 8 prises (une autre application tient les autres).");
        }
    }

    private void OnOverlayKey(OverlayKey key)
    {
        var menu = MenuModel;
        menu.AutoEat = _settings.AutoEatEnabled;
        menu.AutoResume = _settings.AutoResumeEnabled;
        menu.Travel = _settings.TravelEnabled;
        menu.Abilities = _settings.AutoAbilitiesEnabled;
        menu.ScaleText = OverlayTheme.ParseScale(_settings.OverlayScale).ToString();
        menu.PositionText = OverlayTheme.PositionText(OverlayTheme.ParsePosition(_settings.OverlayPosition));
        menu.OpacityText = OverlayTheme.OpacityText(_settings.OverlayOpacity);
        FillOverlayInfoPages(menu);
        var tierBefore = menu.Tier;
        var command = menu.Press(key);
        if (menu.Tier != tierBefore)
        {
            _settings.OverlayTier = menu.Tier;
            _settings.Save(LocalSettings.DefaultPath);
            _log.Info(OverlayTaskLog, $"Palier des tâches de bois : T{menu.Tier} (F6).");
        }
        if (command != OverlayCommand.None)
        {
            _log.Detail(OverlayTaskLog, $"Touche {key} : {command}.");
        }
        switch (command)
        {
            case OverlayCommand.HarvestWood:
                menu.Close();
                StartTreeTask(menu.Tier, harvest: true);
                break;
            case OverlayCommand.GoToTree:
                menu.Close();
                StartTreeTask(menu.Tier, harvest: false);
                break;
            case OverlayCommand.ToggleAutoEat:
                SetAutoEat(!_settings.AutoEatEnabled, "touche F3 de l'overlay");
                break;
            case OverlayCommand.ToggleAutoResume:
                ResumeCheck.IsChecked = !_settings.AutoResumeEnabled;
                ResumeCheck_Click(ResumeCheck, new RoutedEventArgs());
                break;
            case OverlayCommand.ToggleTravel:
                TravelCheck.IsChecked = !_settings.TravelEnabled;
                TravelCheck_Click(TravelCheck, new RoutedEventArgs());
                break;
            case OverlayCommand.ToggleAbilities:
                AbilitiesCheck.IsChecked = !_settings.AutoAbilitiesEnabled;
                AbilitiesCheck_Click(AbilitiesCheck, new RoutedEventArgs());
                break;
            case OverlayCommand.CycleScale:
                _settings.OverlayScale = OverlayTheme.NextScale(OverlayTheme.ParseScale(_settings.OverlayScale)).ToString();
                _settings.Save(LocalSettings.DefaultPath);
                ShowOverlaySettingsInOptions();
                break;
            case OverlayCommand.CyclePosition:
                _settings.OverlayPosition = OverlayTheme.NextPosition(OverlayTheme.ParsePosition(_settings.OverlayPosition)).ToString();
                _settings.Save(LocalSettings.DefaultPath);
                ShowOverlaySettingsInOptions();
                break;
            case OverlayCommand.CycleOpacity:
                _settings.OverlayOpacity = OverlayTheme.NextOpacity(_settings.OverlayOpacity);
                _settings.Save(LocalSettings.DefaultPath);
                ShowOverlaySettingsInOptions();
                break;
            case OverlayCommand.Pause:
                // F7 = geste explicite de reprise : lève la pause, et aussi tout autre arrêt (mort, voile, premier coup…)
                // quand aucune tâche ne tourne. Les interrupteurs (repas, reprise, capacités) ne lèvent plus d'arrêt.
                if (IsOverlayHalt() || (_actions.IsHalted && !_stopping && !BotWorking))
                {
                    var before = _actions.HaltReason;
                    _actions.Resume($"reprise demandée (F7), arrêt levé : {before}");
                    _taskStatus = "Reprise : le bot peut de nouveau agir.";
                    _log.Info(OverlayTaskLog, "Reprise demandée (F7) : actions du bot de nouveau permises.");
                }
                else
                {
                    FireAndLog(StopCurrentAsync("F7", OverlayPauseReason), "Pause (F7)");
                }
                break;
            case OverlayCommand.Stop:
                FireAndLog(StopCurrentAsync("F8", OverlayStopReason), "Arrêt (F8)");
                break;
        }
        UpdateOverlay();
    }

    // Réglages de l'overlay dans l'onglet OPTIONS (mêmes valeurs que F6 dans le menu, gardées dans config.local.json).
    private bool _optionsSyncing;

    private void InitOverlayOptions()
    {
        _optionsSyncing = true;
        OverlayScaleCombo.ItemsSource = OverlayTheme.ScaleNames;
        OverlayPositionCombo.ItemsSource = OverlayTheme.PositionNames;
        OverlayOpacityCombo.ItemsSource = OverlayTheme.OpacityChoices;
        _optionsSyncing = false;
        ShowOverlaySettingsInOptions();
    }

    private void ShowOverlaySettingsInOptions()
    {
        _optionsSyncing = true;
        OverlayScaleCombo.SelectedItem = OverlayTheme.ParseScale(_settings.OverlayScale).ToString();
        OverlayPositionCombo.SelectedItem = OverlayTheme.PositionText(OverlayTheme.ParsePosition(_settings.OverlayPosition));
        OverlayOpacityCombo.SelectedItem = OverlayTheme.OpacityText(OverlayTheme.NearestOpacity(_settings.OverlayOpacity));
        _optionsSyncing = false;
    }

    private void OverlayOption_Changed(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_optionsSyncing || OverlayScaleCombo.SelectedItem is not string scale
            || OverlayPositionCombo.SelectedItem is not string position || OverlayOpacityCombo.SelectedItem is not string opacity)
        {
            return;
        }
        _settings.OverlayScale = scale;
        _settings.OverlayPosition = OverlayTheme.PositionFromText(position).ToString();
        _settings.OverlayOpacity = OverlayTheme.OpacityFromText(opacity);
        _settings.Save(LocalSettings.DefaultPath);
        UpdateOverlay();
    }

    private bool IsOverlayHalt() => _actions.IsHalted && _actions.HaltReason is OverlayPauseReason or OverlayStopReason;

    // Cherche l'arbre mûr du palier le plus proche (lu sur le serveur) et lance le trajet (et la récolte).
    private void StartTreeTask(int tier, bool harvest)
    {
        var name = harvest ? $"Récolter du bois T{tier}" : $"Aller à l'arbre T{tier} le plus proche";
        if (_travelBusy || _harvestWatch is { Over: false })
        {
            Report($"{name} : refusé, une tâche est déjà en cours (F8 pour l'arrêter).");
            return;
        }
        if (IsOverlayHalt())
        {
            _actions.Resume($"nouvelle tâche lancée ({name})");
        }
        if (_lastSnapshot is not { Position: { } } s)
        {
            Report($"{name} : refusé, position du personnage inconnue (serveur pas encore lu).");
            return;
        }
        // v0.4.38 : distance en cases de l'écran (Distance du serveur = petites cases, 3 fois plus : « 75,8 cases » pour 25).
        var me = s.Position.Value;
        double Cases(NearbyResource r) => r.Position.ScreenDistanceTo(me);
        // v0.4.41 (Julien, 29/11) : jeunes et mûrs visés, les mûrs préférés (ResourceNames.TreeScore).
        var trees = s.Resources.Where(r => ResourceNames.IsTreeTarget(r) && r.Tier == tier)
            .OrderBy(r => ResourceNames.TreeScore(r, Cases(r))).ToList();
        if (trees.Count == 0)
        {
            Report($"{name} : aucun arbre T{tier} (jeune ou mûr) dans la zone lue.");
            return;
        }
        // v0.4.41 (essai du 29/11 à 21:42) : Julien coupait déjà un arbre du palier : le bot suit celui-là.
        if (harvest && s.Action?.Type == "Extract" && (s.Action.Target ?? s.LastExtract?.Target) is { } current
            && trees.FirstOrDefault(t => t.EntityId == current) is { } cutting)
        {
            _harvestWatch = new HarvestWatch(cutting.EntityId, cutting.Name, DateTimeOffset.UtcNow) { AcceptOther = TreeAccept(tier) };
            _harvestLastHealth = s.Health;
            _taskStatus = $"{name} : vous coupez déjà « {cutting.Name} », le bot continue jusqu'à épuisement.";
            _log.Info(OverlayTaskLog, $"Tâche « {name} » : « {cutting.Name} » ({cutting.Position.ScreenText}) déjà en cours de coupe : le bot le suit, pas de recherche.");
            UpdateOverlay();
            return;
        }
        string? lastWhy = null;
        foreach (var tree in trees)
        {
            // v0.4.41 : un arbre proche ne demande pas de trajet (le personnage marche seul vers l'arbre visé).
            var direct = harvest && Cases(tree) <= DirectHitRange;
            if (!direct && WhyNoResourceTrip(tree, out _) is { } why)
            {
                lastWhy ??= $"« {tree.Name} » à {Cases(tree):0} cases : {why}";
                continue;
            }
            _taskStatus = $"{name} : « {tree.Name} » à {Cases(tree):0} cases…";
            NotifyOverlay(OverlayEventKind.Info, $"{name} : « {tree.Name} » à {Cases(tree):0} cases", toast: false);
            _log.Info(OverlayTaskLog, $"Tâche « {name} » lancée depuis l'overlay : « {tree.Name} » ({tree.Position.ScreenText}), à {Cases(tree):0.0} cases "
                               + $"({trees.Count} arbre(s) T{tier} lu(s), {trees.Count(t => t.Age == "Mûr")} mûr(s)){(direct ? ", sans trajet" : "")}.");
            FireAndLog(RunTreeTaskAsync(tree, harvest, name), name, () =>
            {
                _taskStatus = $"✖ {name} : arrêtée par une erreur inattendue (voir le journal).";
                UpdateOverlay();
            });
            return;
        }
        Report($"{name} : aucun arbre T{tier} atteignable ({lastWhy}).");
    }

    // v0.4.41 : sous cette distance (cases de l'écran), pas de trajet par la carte : l'arbre est cherché à l'écran,
    // et le personnage marche seul jusqu'à lui (Julien, 29/11 : marche même à 20 ou 30 cases si le chemin est libre).
    private const double DirectHitRange = 10;

    // Arbre voisin accepté à la place de celui visé : jeune ou mûr, même palier.
    private static Func<NearbyResource, bool> TreeAccept(int? tier) => r => ResourceNames.IsTreeTarget(r) && r.Tier == tier;

    private async Task RunTreeTaskAsync(NearbyResource tree, bool harvest, string name)
    {
        await GoToResourceAsync(tree, harvest, direct: harvest && _lastSnapshot?.Position is { } me && tree.Position.ScreenDistanceTo(me) <= DirectHitRange);
        if (_stopping)
        {
            return;
        }
        if (!harvest)
        {
            _taskStatus = TravelStatusText.Text.StartsWith("Arrivé", StringComparison.Ordinal)
                ? $"✔ Terminé : arrivé près de « {tree.Name} »."
                : $"✖ {name} : pas arrivé (voir le journal).";
            _log.Info(OverlayTaskLog, $"Tâche « {name} » finie : {_taskStatus}");
            NotifyOverlay(_taskStatus.StartsWith("✔", StringComparison.Ordinal) ? OverlayEventKind.Success : OverlayEventKind.Alert, _taskStatus.TrimStart('✔', '✖', ' '));
        }
        else if (_harvestWatch is null)
        {
            _taskStatus = $"✖ {name} : pas arrivé près de l'arbre (voir le journal).";
            _log.Info(OverlayTaskLog, $"Tâche « {name} » finie : {_taskStatus}");
            NotifyOverlay(_taskStatus.StartsWith("✔", StringComparison.Ordinal) ? OverlayEventKind.Success : OverlayEventKind.Alert, _taskStatus.TrimStart('✔', '✖', ' '));
        }
        else
        {
            // v0.4.37 : Julien donne toujours le premier coup (D-089) ; le bot relance ensuite jusqu'à épuisement.
            _taskStatus = TravelStatusText.Text;
        }
        UpdateOverlay();
    }

    // Appelé par le suivi de récolte à chaque nouvelle ligne : message de fin de la tâche.
    private void NoteHarvestEnd(HarvestWatch w, string line)
    {
        if (!w.Over)
        {
            _taskStatus = line;
            return;
        }
        if (w.State == HarvestWatchState.Finie)
        {
            _treesCut.Add(w.EntityId);
        }
        _taskStatus = w.State == HarvestWatchState.Finie ? $"✔ Terminé : « {w.Name} » épuisé." : $"✖ Récolte arrêtée : {line}";
        _log.Info(OverlayTaskLog, $"Tâche de récolte finie : {_taskStatus}");
        NotifyOverlay(w.State == HarvestWatchState.Finie ? OverlayEventKind.Success : OverlayEventKind.Alert, _taskStatus.TrimStart('✔', '✖', ' '));
    }

    // F7 (pause) et F8 (arrêt) : arrête proprement ce qui est en cours, puis bloque les actions du bot.
    private async Task StopCurrentAsync(string key, string reason)
    {
        if (_stopping)
        {
            return;
        }
        _stopping = true;
        try
        {
            var travel = _travelBusy;
            var harvest = _harvestWatch is { Over: false } w ? w.Name : null;
            _log.Info(OverlayTaskLog, $"{key} : arrêt propre demandé ({(travel ? "déplacement en cours" : "pas de déplacement")}"
                               + $"{(harvest is null ? "" : $", récolte de « {harvest} »")}).");
            _taskStatus = key == "F8" ? "■ Arrêt en cours…" : "⏸ Pause en cours…";
            UpdateOverlay();
            StopTravel($"touche {key}");
            _harvestWatch = null;
            // Le trajet referme lui-même la grande carte : on attend qu'il ait fini (8 s au plus).
            var deadline = DateTime.Now.AddSeconds(8);
            while (_travelBusy && DateTime.Now < deadline)
            {
                await Task.Delay(200);
            }
            var frame = await Task.Run(CaptureGameNow);
            var mapOpen = frame is not null && GameWindows.IsWorldMap(frame);
            if (mapOpen && !_actions.IsHalted)
            {
                _log.Info(OverlayTaskLog, $"{key} : grande carte encore ouverte, le bot la referme.");
                await CloseMapAsync(GameKeys.MapKey, afterClick: false);
            }
            // Halt annule le geste en cours : ActionController relâche toujours les touches et la souris (finally).
            // F8 = arrêt demandé : arrêt de sécurité (capacités arrêtées aussi) ; F7 = pause : simple blocage (D-099).
            _actions.Halt(reason, reason == OverlayStopReason ? HaltKind.Securite : HaltKind.Blocage);
            var still = _travelBusy ? " Le déplacement n'a pas fini de s'arrêter : vérifier le jeu." : "";
            var map = mapOpen ? " La grande carte était ouverte : vérifier qu'elle est fermée." : "";
            _taskStatus = key == "F8" ? "■ Arrêté (F8). F7 ou une nouvelle tâche pour reprendre." : "⏸ En pause (F7 pour reprendre).";
            NotifyOverlay(OverlayEventKind.Pause, key == "F8" ? "Arrêté (F8)" : "En pause (F7 pour reprendre)");
            _log.Info(OverlayTaskLog, $"{key} : {(key == "F8" ? "arrêt" : "pause")} fait. Déplacement arrêté, suivi de récolte arrêté, touches relâchées, "
                               + $"actions du bot bloquées jusqu'à F7.{still}{map}");
        }
        finally
        {
            _stopping = false;
            UpdateOverlay();
        }
    }

    private void Report(string text)
    {
        _taskStatus = text;
        NotifyOverlay(OverlayEventKind.Alert, text);
        _log.Info(OverlayTaskLog, text);
        TravelStatusText.Text = text;
    }

    // Ligne d'état de l'overlay : pause, tâche en cours, ou rappel de F1.
    private string OverlayStatus()
    {
        if (_actions.IsHalted && !IsOverlayHalt())
        {
            return $"⚠ Bot bloqué : {_actions.HaltReason}";
        }
        if (_stopping || IsOverlayHalt())
        {
            return _taskStatus ?? "⏸ En pause (F7 pour reprendre).";
        }
        if (_travelBusy && !string.IsNullOrEmpty(TravelStatusText.Text))
        {
            return TravelStatusText.Text;
        }
        return _taskStatus ?? "Prêt · F1 : menu des tâches";
    }

    private void UpdateOverlayMenu()
    {
        if (_overlay is null)
        {
            return;
        }
        var menu = MenuModel;
        menu.AutoEat = _settings.AutoEatEnabled;
        menu.AutoResume = _settings.AutoResumeEnabled;
        menu.Travel = _settings.TravelEnabled;
        menu.Abilities = _settings.AutoAbilitiesEnabled;
        menu.ScaleText = OverlayTheme.ParseScale(_settings.OverlayScale).ToString();
        menu.PositionText = OverlayTheme.PositionText(OverlayTheme.ParsePosition(_settings.OverlayPosition));
        menu.OpacityText = OverlayTheme.OpacityText(_settings.OverlayOpacity);
        if (menu.Open)
        {
            FillOverlayInfoPages(menu);
            _overlayMenu ??= new OverlayMenuWindow();
            _overlayMenu.ShowMenu("BitCraft Bot", menu.Breadcrumb, menu.Rows, menu.KeyHints,
                OverlayTheme.ParseScale(_settings.OverlayScale), OverlayTheme.ParsePosition(_settings.OverlayPosition),
                _settings.OverlayOpacity);
            OverlayNative.FadeIn(_overlayMenu);
        }
        else if (_overlayMenu is not null)
        {
            OverlayNative.FadeOut(_overlayMenu);
        }
        _overlay.ShowStatus(OverlayStatus());
    }

    // Pages d'information : Journal (événements) et Système (v0.4.44).
    private void FillOverlayInfoPages(OverlayMenu menu)
    {
        // Le journal des événements ne dépend pas du serveur.
        menu.JournalLines = _overlayJournal.Lines();
        // v0.4.44 (Julien, 02/12 : pages État et Inventaire retirées, Système toujours vide) : page Système remplie.
        menu.SystemLines = OverlaySystemLines();
        menu.MaxAllowedTier = _gameData.Current is { } reachData
            ? _harvestReach.MaxTier(GameData.HarvestReach.Axe, reachData.Extractions, reachData.Resources)
            : _harvestReach.MaxTier(GameData.HarvestReach.Axe);
    }

    private void DisposeHotkeys()
    {
        _hotkeys?.Dispose();
        _hotkeys = null;
    }
}

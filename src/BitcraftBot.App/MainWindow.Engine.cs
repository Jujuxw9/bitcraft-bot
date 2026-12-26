using BitcraftBot.Core.Logging;
using BitcraftBot.Core.Overlay;
using BitcraftBot.Engine;
using BitcraftBot.Input.Actions;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// v0.5.7 (moteur, chantier 3, memory/technique/moteur.md 5) : le moteur de tâches est le seul endroit qui décide.
// La fenêtre lui donne trois adaptateurs (ce qu'il voit, ce qu'il sait faire faire, l'arrêt de sécurité des gestes),
// transmet les touches F1 à F8 et affiche son état. Les gestes existants (trajet, premier coup) ne changent pas :
// ils sont appelés sur le fil de l'interface, et un Stop du moteur les interrompt par leurs propres mécanismes
// (StopTravel pour le trajet ; blocage du contrôleur d'actions pour le premier coup).
public partial class MainWindow
{
    private const string EngineLog = "Moteur";
    private const string OverlayPauseReason = "pause demandée (F7 pour reprendre)";
    private const string OverlayStopReason = "arrêt demandé par F8 (F7 ou une nouvelle tâche pour reprendre)";
    // Blocage posé par le moteur pour interrompre un premier coup en cours ; levé dès que le geste a fini.
    private const string EngineInterruptReason = "arrêt du moteur : premier coup en cours interrompu";

    private TaskRunner? _runner;
    private AppWorldView? _engineWorld;
    private readonly InventoryFullClock _inventoryFull = new();
    // Dernier état affiché (fil de l'interface) et dernier arrêt montré en bulle.
    private EngineStatus _shownStatus = EngineStatus.Idle;
    private StopInfo? _toastedStop;
    // F7 et F8 : arrêt propre des gestes en cours (trajet, carte, suivi de récolte).
    private bool _stopping;

    private bool EngineBusy => _runner?.IsBusy == true;

    // Créé au chargement de la fenêtre ; vit le temps de l'application.
    // v0.5.9 (E-005) : interrupteur « Arrêter si le sac déborde » (OPTIONS), lu au lancement de chaque tâche (F3).
    private void BagFullStopCheck_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        _settings.StopOnBagFullEnabled = BagFullStopCheck.IsChecked == true;
        _settings.Save(LocalSettings.DefaultPath);
        _log.Info(EngineLog, _settings.StopOnBagFullEnabled
            ? "Sac qui déborde : la récolte s'arrêtera (pris en compte au prochain F3)."
            : "Sac qui déborde : simple alerte, la coupe continue (pris en compte au prochain F3).");
    }

    // v0.5.11 : interrupteur « Cycle complet » (OPTIONS), lu au lancement de chaque tâche (F3).
    private void FullCycleCheck_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        _settings.FullCycleEnabled = FullCycleCheck.IsChecked == true;
        _settings.Save(LocalSettings.DefaultPath);
        _log.Info(EngineLog, _settings.FullCycleEnabled
            ? "Cycle complet allumé : F3 coupe, dépose à Riverwood et revient, sans fin dans la limite de 8 h par jour."
            : "Cycle complet éteint : F3 lance la récolte seule.");
    }

    // E-011 : interrupteur « Pierre au lieu du bois » (OPTIONS), lu au lancement de chaque tâche (F3).
    private void StoneCheck_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        _settings.StoneEnabled = StoneCheck.IsChecked == true;
        // Une seule récolte à la fois.
        _settings.ForageEnabled &= !_settings.StoneEnabled;
        KindChosen();
    }

    // E-012 : interrupteur « Cueillette au lieu du bois » (OPTIONS), lu au lancement de chaque tâche (F3).
    private void ForageCheck_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        _settings.ForageEnabled = ForageCheck.IsChecked == true;
        _settings.StoneEnabled &= !_settings.ForageEnabled;
        KindChosen();
    }

    private void KindChosen()
    {
        StoneCheck.IsChecked = _settings.StoneEnabled;
        ForageCheck.IsChecked = _settings.ForageEnabled;
        _settings.Save(LocalSettings.DefaultPath);
        _log.Info(EngineLog, ChosenKind switch
        {
            HarvestKind.Pierre => $"Pierre choisie : F3 casse les roches sauvages T{CurrentTier(ChosenKind)} (pris en compte au prochain F3).",
            HarvestKind.Cueillette => $"Cueillette choisie : F3 cueille les plantes sauvages T{CurrentTier(ChosenKind)} (pris en compte au prochain F3).",
            _ => $"Bois choisi : F3 coupe les arbres T{CurrentTier(ChosenKind)} (pris en compte au prochain F3).",
        });
        UpdateOverlay();
    }

    // Ce que le prochain F3 récoltera.
    private HarvestKind ChosenKind => _settings.StoneEnabled ? HarvestKind.Pierre
        : _settings.ForageEnabled ? HarvestKind.Cueillette : HarvestKind.Bois;

    // Genre de la tâche en cours (ou de la dernière), pour l'affichage : changer l'interrupteur ne renomme pas une tâche lancée.
    private HarvestKind _taskKind = HarvestKind.Bois;
    private bool _taskOneTour;

    // Cycle lancé en dernier : il sait ce que Julien avait dans son sac au départ (dépôt de la cueillette).
    private WoodCycleLoop? _cycleTask;

    // Aliments crus du sac au moment de la pause F7.
    private IReadOnlyDictionary<int, int>? _pauseRawFood;

    private HarvestKind ShownKind() => EngineBusy ? _taskKind : ChosenKind;

    private void InitEngine()
    {
        // Réglages enregistrés à la main avec les deux allumés : la pierre seule.
        _settings.ForageEnabled &= !_settings.StoneEnabled;
        StoneCheck.IsChecked = _settings.StoneEnabled;
        ForageCheck.IsChecked = _settings.ForageEnabled;
        StashMealsCheck.IsChecked = _settings.StashMealsEnabled;
        GoatCheck.IsChecked = _settings.GoatOut;
        BagFullStopCheck.IsChecked = _settings.StopOnBagFullEnabled;
        FullCycleCheck.IsChecked = _settings.FullCycleEnabled;
        PlanBCheck.IsChecked = _settings.PlanBEnabled;
        TargetTreesBox.Text = _settings.TargetTrees?.ToString() ?? "";
        StopAtBox.Text = _settings.StopAtTime ?? "";
        if (_settings.RecommendedJustApplied)
        {
            _log.Info(EngineLog, "Options recommandées appliquées une fois (cycle complet du bois allumé ; pierre, cueillette, plan B, repas au stash et objectifs éteints ; capacités, reprise, déplacements et entrée dans le jeu allumés ; pas de durée max). Ce que tu changes ensuite reste.");
            _settings.Save(LocalSettings.DefaultPath);
        }
        _log.Info(EngineLog, $"F3 lancera : {OverlayPanel.Mode(_settings.FullCycleEnabled, ChosenKind, _settings.OverlayTier)} (palier limité par l'outil).");
        InitGuard();
        _engineWorld = new AppWorldView(() => _serverReader, _inventoryFull);
        // v0.5.11 (cycle) : le vrai chariot lu par le module chariot et chèvre (sinon Carts.Read peut prendre la chèvre).
        // Modules du cycle créés ici, sur le fil de l'interface, une seule fois (LongTrip garde ses cases bloquées).
        var cycle = Cycle;
        _engineWorld.Deployables = () => cycle.View.Vehicles;
        _engineWorld.Relief = () => _terrainStore;
        _runner = new TaskRunner(_engineWorld, new AppSkills(this), new AppActionGate(_actions), new SessionEngineLog(_log));
        _runner.StatusChanged += OnEngineStatus;
        _runner.StepFailed += OnStepFailed;
        _runner.ReportSink = new TrialReportFile(_log);
        InitNightReport(_runner);
        // v0.5.9 (E-003) : point de reprise, repris au F3 si le serveur confirme que rien n'a changé.
        var checkpoints = new CheckpointFile(CheckpointFile.DefaultPath);
        _runner.Checkpoints = checkpoints;
        try
        {
            if (checkpoints.Load() is { } cp)
            {
                _log.Info(EngineLog, $"Point de reprise de {cp.SavedAt.ToLocalTime():dd/MM HH:mm}, T{cp.Tier}, "
                    + $"{cp.Counters?.GetValueOrDefault(HarvestWoodLoop.TreesCut) ?? 0} arbre(s) coupé(s) : F3 le reprend s'il a moins de "
                    + $"{CheckpointRule.MaxAge.TotalHours:0} h et si le chariot n'a pas bougé.");
            }
        }
        catch (Exception ex)
        {
            _log.Alerte(EngineLog, $"Point de reprise illisible ({ex.Message}) : il sera ignoré.");
        }
        _log.Info(EngineLog, "Moteur de tâches prêt : F3 lance « Récolter du bois », F7 pause / reprise, F8 arrêt.");
    }

    // Appelé à chaque passage du serveur : l'instantané tenu par la fenêtre devient celui du moteur.
    private void FeedEngine(PlayerSnapshot? snapshot)
    {
        _engineWorld?.Publish(snapshot);
        WatchGroundTrunks(snapshot);
    }

    // N'importe quel fil : relayé au fil de l'interface.
    private void OnEngineStatus(EngineStatus status)
    {
        try
        {
            Dispatcher.BeginInvoke(() => Step("état du moteur", () => ShowEngineStatus(status)));
        }
        catch (Exception)
        {
            // Fenêtre fermée : plus rien à afficher.
        }
    }

    // Un état plus ancien que le dernier affiché est ignoré (les publications peuvent arriver dans le désordre).
    private void ShowEngineStatus(EngineStatus status)
    {
        if (status.Version <= _shownStatus.Version)
        {
            return;
        }
        // v0.5.9 (E-005) : arbre cédé à un autre joueur : la reprise automatique oublie cet arbre (sinon elle appuierait sur M
        // dessus au retour de l'endurance).
        var ceded = status.Counters.GetValueOrDefault(HarvestWoodLoop.Ceded);
        if (ceded > _shownStatus.Counters.GetValueOrDefault(HarvestWoodLoop.Ceded) && status.Busy)
        {
            _resume = new HarvestResume();
            _harvestWatch = null;
            _log.Info("Reprise", "Arbre laissé à un autre joueur : la reprise automatique l'oublie.");
        }
        // v0.5.9 (E-006) : la reprise du gardien a fini (tâche terminée ou refusée) : plus « relancé par le gardien ».
        if (_guardResumeDone && !status.Busy && _shownStatus.Busy)
        {
            _guardResumeEnded = true;
        }
        _shownStatus = status;
        if (status.State == EngineState.Libre && status.LastStop is { } stop && !ReferenceEquals(stop, _toastedStop))
        {
            _toastedStop = stop;
            // v0.5.10 (E-009) : arrêt « sac plein » = notification d'alerte (bulle rouge + son Windows), pas un succès.
            var bagFull = stop.Kind == StopKind.Fin && stop.Reason.StartsWith("sac plein", StringComparison.Ordinal);
            if (bagFull)
            {
                System.Media.SystemSounds.Exclamation.Play();
                _log.Alerte(EngineLog, "Notification : sac plein, récolte arrêtée. Vider le sac puis F3.");
            }
            var kind = stop.Kind switch
            {
                StopKind.Fin when bagFull => OverlayEventKind.Alert,
                StopKind.Fin => OverlayEventKind.Success,
                StopKind.ArretDemande => OverlayEventKind.Pause,
                _ => OverlayEventKind.Alert,
            };
            _toasts.Add(kind, $"{stop.TaskName} : {stop.Reason}", DateTimeOffset.Now);
            // v0.5.13 : cycle complet arrêté par une panne passagère : relance automatique (MainWindow.Restart.cs).
            ConsiderRestart(stop);
        }
        UpdateOverlay();
    }

    // Raison de retenir la reprise des récoltes, ou null. Lu sur le fil de l'interface.
    // Pause du moteur : plus aucun geste. Dernière tâche finie sur le chariot : couper encore jetterait le bois au sol.
    private string? EngineResumeHold()
    {
        var status = _runner?.Status;
        if (status is null)
        {
            return null;
        }
        if (status.State == EngineState.EnPause)
        {
            return "moteur en pause (F7)";
        }
        if (!status.Busy && status.LastStop is { Kind: StopKind.Fin or StopKind.Echec } stop
            && stop.Reason.Contains("chariot", StringComparison.OrdinalIgnoreCase))
        {
            return "chariot plein : reprise retenue jusqu'au prochain F3";
        }
        // v0.5.9 (E-005) : arrêt « sac plein » (interrupteur allumé) : ne pas relancer la coupe, l'écorce tomberait encore.
        if (!status.Busy && status.LastStop is { Kind: StopKind.Fin } bag && bag.Reason.StartsWith("sac plein", StringComparison.Ordinal))
        {
            return "sac plein : reprise retenue jusqu'au prochain F3";
        }
        return null;
    }

    // --- Touches de l'overlay (D-133). ---

    private void OnOverlayKey(OverlayKey key)
    {
        // v0.5.13 : F3, F7, F8 = Julien reprend la main : une relance automatique en attente est annulée.
        if (key is OverlayKey.F3 or OverlayKey.F7 or OverlayKey.F8)
        {
            CancelRestart(key.ToString());
            _nightGo?.Cancel();
            if (AutoStartTakenBy(key))
            {
                UpdateOverlay();
                return;
            }
        }
        switch (key)
        {
            case OverlayKey.F1:
                _settings.OverlayEnabled = !_settings.OverlayEnabled;
                OverlayCheck.IsChecked = _settings.OverlayEnabled;
                _log.Info(OverlayTaskLog, $"F1 : panneau de l'overlay {(_settings.OverlayEnabled ? "affiché" : "masqué")}.");
                break;
            case OverlayKey.F3:
                StartEngineHarvest(picks: PicksForF3());
                break;
            case OverlayKey.F6:
                var tier = OverlayKeys.NextTier(_settings.OverlayTier, ToolMaxTier(ChosenKind));
                _settings.OverlayTier = tier;
                _settings.Save(LocalSettings.DefaultPath);
                _log.Info(OverlayTaskLog, $"F6 : palier des récoltes T{tier}{(EngineBusy ? " (pour la prochaine tâche)" : "")}.");
                break;
            case OverlayKey.F7:
                OnPauseKey();
                break;
            case OverlayKey.F8:
                if (EngineBusy)
                {
                    _runner!.Stop("arrêt demandé (F8)");
                }
                FireAndLog(StopCurrentAsync("F8", OverlayStopReason), "Arrêt (F8)");
                break;
            default:
                // F2, F4, F5 : plus de menu, rien à faire.
                return;
        }
        UpdateOverlay();
    }

    // F7 : pause / reprise du moteur. Moteur libre : comme en v0.5.6 (lève un arrêt, ou met en pause un geste manuel).
    private void OnPauseKey()
    {
        if (_runner is { IsBusy: true } runner)
        {
            if (runner.PauseRequested)
            {
                _cycleTask?.NotePause(_pauseRawFood, WildPlants.RawFoodIn(_serverReader?.BagPockets()));
                runner.Resume();
                if (IsOverlayHalt())
                {
                    _actions.Resume("reprise demandée (F7)");
                }
                _log.Info(OverlayTaskLog, "F7 : reprise de la tâche du moteur.");
            }
            else
            {
                _pauseRawFood = WildPlants.RawFoodIn(_serverReader?.BagPockets());
                runner.Pause();
                _log.Info(OverlayTaskLog, "F7 : pause de la tâche du moteur (après le geste en cours).");
            }
            return;
        }
        // F7 = geste explicite de reprise : lève la pause, et aussi tout autre arrêt (mort, voile, premier coup…)
        // quand rien ne tourne.
        if (IsOverlayHalt() || (_actions.IsHalted && !_stopping && !BotWorking))
        {
            var before = _actions.HaltReason;
            _actions.Resume($"reprise demandée (F7), arrêt levé : {before}");
            _log.Info(OverlayTaskLog, "Reprise demandée (F7) : actions du bot de nouveau permises.");
        }
        else
        {
            FireAndLog(StopCurrentAsync("F7", OverlayPauseReason), "Pause (F7)");
        }
    }

    // F3 : « Récolter du bois » au palier choisi, lancé par le moteur. Refus affiché avec sa raison.
    // fromGuardian (E-006) : lancé seul après une relance du gardien, seulement depuis un point de reprise valable.
    // resumeKind (E-011) : genre d'une tâche relancée : l'interrupteur changé entre-temps ne compte qu'au prochain F3.
    // picks (27/12) : arbres choisis un par un (bouton de l'onglet Nuit) ; une relance après panne garde ceux de la tâche.
    private void StartEngineHarvest(bool fromGuardian = false, HarvestKind? resumeKind = null, IReadOnlyList<TreePick>? picks = null)
    {
        if (resumeKind is not null && !fromGuardian)
        {
            // Ceux déjà coupés sont sortis de la liste.
            picks = _taskPicks?.Where(p => _picks.Contains(p.EntityId)).ToList();
        }
        // 24/12 (journal de Julien : l'interrupteur était resté éteint depuis 1 h du matin sans qu'il le voie) : F3 lance la nuit,
        // donc TOUJOURS le cycle complet avec dépôt. Un interrupteur éteint est rallumé, et le journal le dit.
        // Une tâche reprise (gardien, E-011) garde son mode : seul un vrai F3 compte.
        if (!_settings.FullCycleEnabled && !fromGuardian && resumeKind is null)
        {
            _settings.FullCycleEnabled = true;
            FullCycleCheck.IsChecked = true;
            HarvestOnlyRadio.IsChecked = false;
            _settings.Save(LocalSettings.DefaultPath);
            _log.Alerte(EngineLog, "« Cycle complet » était éteint : rallumé, F3 lance toujours la nuit complète (coupe, dépôt à Riverwood, retour).");
        }
        var kind = resumeKind ?? ChosenKind;
        var tier = CurrentTier(kind);
        // 24/12 (relecture PR 106) : essai court lu au vrai F3 seulement ; une relance après panne garde celui de la tâche,
        // le gardien jamais (le cycle refuse aussi de reprendre un essai court).
        var oneTour = fromGuardian ? false : resumeKind is not null ? _taskOneTour : picks is null && OneTourWanted(kind);
        var name = picks is not null ? $"Couper {picks.Count} arbre(s) choisi(s), T{tier}" : _settings.FullCycleEnabled ? $"Cycle complet : {HarvestTargets.Word(kind)} T{tier}, dépôt à Riverwood"
            : $"Récolter {HarvestTargets.Some(kind)} T{tier}";
        var why = (picks is not null && resumeKind is null ? WhyNoPicks(tier) : null) ?? WhyNoEngineStart() ?? WhyNoKind(kind, tier);
        if (why is null)
        {
            // Une pause ou un arrêt demandés par F7 / F8 sont levés par une nouvelle tâche (comme en v0.5.6).
            if (IsOverlayHalt())
            {
                _actions.Resume($"nouvelle tâche lancée ({name})");
            }
            // v0.5.9 (E-007) : contrôle avant départ : bloquant = refus ; avertissements = journal et bulle, départ quand même.
            var check = Preflight.Check(new PreflightInput(
                // v0.5.11 : en cycle complet, le chariot rangé est sorti par le cycle lui-même.
                CartOut: _settings.FullCycleEnabled || _engineWorld?.Cart is not null,
                Satiation: _lastSnapshot?.Satiation,
                MaxSatiation: _lastSnapshot?.MaxSatiation,
                FoodInBag: _foodInBag,
                PotionBeforeFood: _mealView.Blocker is not null,
                AutoEatOn: _settings.AutoEatEnabled,
                AutoResumeOn: _settings.AutoResumeEnabled,
                SnowOn: ReadSnowSettings(out var badSettings),
                GameSettings: badSettings,
                Food: FoodForNight(),
                Relaunch: fromGuardian || resumeKind is not null,
                Axe: kind == HarvestKind.Bois ? AxeForNight() : null,
                ShortTrial: (oneTour || picks is not null) && !fromGuardian && resumeKind is null));
            if (check.CanStart && !fromGuardian && resumeKind is null)
            {
                // Sac ou faim pas lus : départ quand même (rien de prouvé), mais le journal le dit.
                if (FoodForNight() is { } food)
                {
                    _log.Info(OverlayTaskLog, $"Contrôle avant départ : {food.Text}.");
                }
                else
                {
                    _log.Alerte(OverlayTaskLog, "Contrôle avant départ : nourriture pour la nuit pas vérifiée (faim, sac ou aliments pas lus).");
                }
                // 24/12 : hache (avertissement seulement, déjà dans la liste si elle manque ou peut casser).
                if (kind == HarvestKind.Bois && AxeForNight() is { Warn: false } axe)
                {
                    _log.Info(OverlayTaskLog, $"Contrôle avant départ : {axe.Text}");
                }
            }
            if (check.Warnings.Count > 0)
            {
                var warn = string.Join(" ; ", check.Warnings);
                _log.Alerte(OverlayTaskLog, $"Contrôle avant départ : {warn}.");
                // Bulle seulement si la tâche part (sinon la bulle du refus suffit).
                if (check.CanStart && check.Warnings.Count > (badSettings.Count > 0 ? 1 : 0))
                {
                    NotifyOverlay(OverlayEventKind.Alert, $"Avant départ : {warn}");
                }
                // Bulle à part : à la fin de l'autre, le texte serait coupé.
                if (check.CanStart && badSettings.Count > 0)
                {
                    NotifyOverlay(OverlayEventKind.Alert, $"Réglage du jeu à corriger : {badSettings[0]}");
                }
            }
            var options = new HarvestOptions(StopOnBagFull: _settings.StopOnBagFullEnabled, RequireCheckpoint: fromGuardian,
                TargetTrees: _settings.TargetTrees is > 0 ? _settings.TargetTrees : null, StopAt: NextStopAt(_settings.StopAtTime), PlanB: _settings.PlanBEnabled, FoodBonus: _foodRegenActive,
                // E-012 : la cueillette remplit surtout le sac : même seule, elle finit avant que des objets tombent au sol.
                BagLowSlots: kind == HarvestKind.Cueillette ? WoodCycleLoop.BagLowSlots : null,
                Kind: kind,
                RawFood: kind == HarvestKind.Cueillette ? WildPlants.RawFoodIn(_serverReader?.BagPockets()) : null,
                Relaunched: fromGuardian || resumeKind is not null,
                // 24/12 : essai court (case de l'onglet Nuit, jamais sauvée), cycle de bois ; gardé à une relance après panne (même essai).
                OneTour: oneTour && _settings.FullCycleEnabled);
            // 24/12 : cases de coupe choisies dans l'onglet Nuit (bois seulement) ; aucune : choix automatique.
            var cutZones = picks is null ? NightZoneSettings(kind) : null;
            if (_settings.FullCycleEnabled && cutZones is not null)
            {
                _log.Info("Nuit", $"Cases de coupe choisies : {cutZones.Cells.Count} ; le bot ne coupe que dedans.");
            }
            // Récolte seule : mêmes cases (le cycle, lui, les reçoit par ses zones).
            if (!_settings.FullCycleEnabled && cutZones is { } cz)
            {
                var before = options.TreeAllowed;
                options = options with { TreeAllowed = r => before?.Invoke(r) != false && cz.Cells.Contains(CutArea.CellOf(r.Position)) };
                _log.Info("Nuit", $"Cases de coupe choisies : {cz.Cells.Count} ; la récolte ne coupe que dedans.");
            }
            var cycle = _settings.FullCycleEnabled ? new WoodCycleLoop(tier, options, cutZones) { Picks = picks, OnPickDone = PickFinished } : null;
            // 24/12 : estimation de l'onglet Nuit gardée dans le bilan (vrai F3 seulement, bois, cases choisies et lues).
            var estimate = kind == HarvestKind.Bois && cutZones is not null && !fromGuardian && resumeKind is null && !options.OneTour ? NightEstimateAtStart() : null;
            if (_night is { } tracker)
            {
                tracker.NextEstimate = check.CanStart && !_actions.IsHalted && estimate is { Trunks: > 0 } ? estimate.Expected : null;
            }
            if (estimate is not null && check.CanStart)
            {
                _log.Info("Nuit", estimate.Text);
            }
            if (!fromGuardian && resumeKind is null)
            {
                _runner?.ForgetTour();
            }
            why = !check.CanStart ? string.Join(" ; ", check.Blocking)
                : _actions.IsHalted ? $"actions bloquées ({_actions.HaltReason}) : F7 pour lever l'arrêt"
                : _runner!.Start(cycle is not null ? cycle : new HarvestWoodLoop(tier, options));
            if (why is null)
            {
                _lastTaskCycle = _settings.FullCycleEnabled;
                _taskKind = kind;
                _taskOneTour = options.OneTour;
                _taskPicks = picks;
                if (!fromGuardian && resumeKind is null)
                {
                    // La case ne sert qu'une fois : le F3 suivant lance la vraie nuit.
                    if (options.OneTour)
                    {
                        NightOneTourCheck.IsChecked = false;
                        _log.Info("Nuit", "Essai court lancé : case décochée, le prochain F3 lancera la nuit normale.");
                    }
                }
                _cycleTask = cycle;
            }
        }
        if (why is not null)
        {
            var text = $"{name} : refusé, {why}.";
            _log.Info(OverlayTaskLog, $"F3 : {text}");
            _panelNote = ($"Refusé : {why}", DateTime.Now + PanelNoteFor);
            NotifyOverlay(OverlayEventKind.Alert, text);
            return;
        }
        _panelNote = null;
        _log.Info(OverlayTaskLog, $"F3 : tâche « {name} » confiée au moteur.");
        // 23/12 : le mode lancé, en clair sur le jeu (vert : cycle ; orange : récolte seule, rien ne sera déposé).
        NotifyOverlay(_lastTaskCycle ? OverlayEventKind.Success : OverlayEventKind.Pause,
            $"Lancé : {OverlayPanel.Mode(_lastTaskCycle, kind, tier)}", always: true);
        // v0.5.9 (E-008) : estimation du temps pour les arbres repérés (bulle ; le moteur l'écrit aussi au journal).
        if (_engineWorld?.Snapshot is { Position: { } at } snap && _engineWorld.Cart is { } cart)
        {
            // Mêmes filtres que le choix de l'arbre (la pente, en cycle complet, n'est connue que de la tâche : voir son estimation au journal).
            var kept = TreeSift.Of(snap.Resources, tier, cart.Position, new HashSet<ulong>(), kind, null, null, new PlantedGuard()).Kept;
            var plan = TreePlan.Next(kept, tier, at, cart.Position, new HashSet<ulong>(), HarvestWoodLoop.EstimateTrees, kind);
            NotifyOverlay(OverlayEventKind.Info, $"Estimation : {CutTimeEstimator.Estimate(plan, at, null, tier: tier, foodBonus: _foodRegenActive ?? true,
                satiation: snap.Satiation, maxSatiation: snap.MaxSatiation).Text(tier, kind)}");
        }
    }

    internal static DateTimeOffset? NextStopAt(string? text, DateTimeOffset? now = null) => StopTime.Next(text, now ?? DateTimeOffset.Now);

    // v0.5.9 (E-007) : réglages « objectif » et « plan B » (OPTIONS), lus au prochain F3.
    private void PlanBCheck_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        _settings.PlanBEnabled = PlanBCheck.IsChecked == true;
        _settings.Save(LocalSettings.DefaultPath);
        _log.Info(EngineLog, _settings.PlanBEnabled
            ? $"Plan B allumé : au lieu de s'arrêter (plus d'arbre, 3 échecs), le bot attend {HarvestWoodLoop.PlanBWait.TotalMinutes:0} min et réessaie ({HarvestWoodLoop.MaxPlanB} fois au plus)."
            : "Plan B éteint : arrêt normal.");
    }

    private void ObjectiveBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter)
        {
            ObjectiveBox_LostFocus(sender, e);
        }
    }

    private void ObjectiveBox_LostFocus(object sender, System.Windows.RoutedEventArgs e)
    {
        _settings.TargetTrees = int.TryParse(TargetTreesBox.Text.Trim(), out var n) && n > 0 ? n : null;
        _settings.StopAtTime = NextStopAt(StopAtBox.Text) is null ? null : StopAtBox.Text.Trim();
        if ((TargetTreesBox.Text.Trim().Length > 0 && _settings.TargetTrees is null) || (StopAtBox.Text.Trim().Length > 0 && _settings.StopAtTime is null))
        {
            _log.Alerte(EngineLog, $"Objectif : saisie pas comprise (« {TargetTreesBox.Text} » arbres, « {StopAtBox.Text} ») : un nombre, et une heure comme 07:00.");
        }
        TargetTreesBox.Text = _settings.TargetTrees?.ToString() ?? "";
        StopAtBox.Text = _settings.StopAtTime ?? "";
        _settings.Save(LocalSettings.DefaultPath);
        _log.Info(EngineLog, $"Objectif de la nuit : {(_settings.TargetTrees is { } t ? $"{t} arbres" : "pas de nombre d'arbres")}, "
            + $"{(_settings.StopAtTime is { } h ? $"fin à {h}" : "pas d'heure de fin")} (pris en compte au prochain F3).");
    }

    private string? WhyNoEngineStart()
    {
        if (_runner is null || _engineWorld is null)
        {
            return "moteur pas encore prêt";
        }
        if (_runner.IsBusy)
        {
            return $"une tâche tourne déjà (« {_runner.Status.TaskName} », F8 pour l'arrêter)";
        }
        if (_stopping)
        {
            return "arrêt en cours, attends sa fin";
        }
        // Session arrêtée : plus de lecture du serveur pour le moteur (instantané figé) et aucune action permise.
        if (!_safety.IsRunning)
        {
            return "bot arrêté (bouton « Démarrer » d'abord)";
        }
        if (_travelBusy || _firstHitBusy || _harvestFleeing)
        {
            return "un trajet ou un premier coup lancé à la main n'est pas fini (F8 pour l'arrêter)";
        }
        if (_engineWorld.Trouble is { } trouble)
        {
            return $"serveur : {trouble}";
        }
        if (_engineWorld.Snapshot?.Position is null)
        {
            return "position du personnage inconnue (serveur pas encore lu)";
        }
        return null;
    }

    // E-011, E-012 : raison de ne pas lancer la pierre ou la cueillette à ce palier (null = possible ; bois : jamais refusé ici).
    private string? WhyNoKind(HarvestKind kind, int tier) => kind switch
    {
        HarvestKind.Pierre => PickaxeMaxTier() is null && _harvestReach.Known ? "aucune pioche à la ceinture (ou métier Mining trop bas)"
            : !WildRocks.HasTier(tier) ? $"aucune roche T{tier} dans la liste des roches permises (F6 : choisir T1 à T4)"
            : null,
        HarvestKind.Cueillette => MacheteMaxTier() is null && _harvestReach.Known ? "aucune machette à la ceinture (ou métier Foraging trop bas)"
            : !WildPlants.HasTier(tier) ? $"aucune plante T{tier} dans la liste des plantes permises (F6 : choisir T1 à T4)"
            : null,
        _ => null,
    };

    // Palier choisi, jamais au-dessus de ce que l'outil (hache, pioche pour la pierre, machette pour la cueillette) permet.
    private int CurrentTier(HarvestKind? kind = null) => OverlayKeys.ClampTier(_settings.OverlayTier, ToolMaxTier(kind ?? ShownKind()));

    private int? ToolMaxTier(HarvestKind kind) => kind switch
    {
        HarvestKind.Pierre => PickaxeMaxTier(),
        HarvestKind.Cueillette => MacheteMaxTier(),
        _ => AxeMaxTier(),
    };

    private int? MacheteMaxTier() => _gameData.Current is { } data
        ? _harvestReach.MaxTier(GameData.HarvestReach.Machete, data.Extractions, data.Resources)
        : _harvestReach.MaxTier(GameData.HarvestReach.Machete);

    private int? PickaxeMaxTier() => _gameData.Current is { } data
        ? _harvestReach.MaxTier(GameData.HarvestReach.Pickaxe, data.Extractions, data.Resources)
        : _harvestReach.MaxTier(GameData.HarvestReach.Pickaxe);

    // v0.4.44 : palier le plus haut que la hache de la ceinture permet (null = outils pas encore lus).
    private int? AxeMaxTier() => _gameData.Current is { } data
        ? _harvestReach.MaxTier(GameData.HarvestReach.Axe, data.Extractions, data.Resources)
        : _harvestReach.MaxTier(GameData.HarvestReach.Axe);

    // Clic droit sur la carte : refusé pendant une tâche du moteur (un seul pilote à la fois).
    private string? ManualTripRefusal() => EngineBusy ? "une tâche du moteur tourne (F8 pour l'arrêter)" : null;

    private bool IsOverlayHalt() => _actions.IsHalted && _actions.HaltReason is OverlayPauseReason or OverlayStopReason;

    // Arbre voisin accepté à la place de celui visé : jeune ou mûr, même palier.
    // IsTreeTarget n'accepte que les arbres sauvages permis (WildTrees) ; sinon (v0.5.13, D1b) clic au sol, blocage et alerte.
    private static Func<NearbyResource, bool> TreeAccept(int? tier, HarvestKind kind = HarvestKind.Bois) =>
        r => HarvestTargets.IsTarget(kind, r) && r.Tier == tier;

    // E-011 : même règle, selon ce qui est visé (roche ou plante de la liste : la même chose ; sinon : un arbre, comme avant).
    private Func<NearbyResource, bool> SameAccept(NearbyResource target) => TreeAccept(target.Tier, AimedKind(target));

    private HarvestKind AimedKind(NearbyResource target) =>
        HarvestTargets.AimedKind(target, ChosenKind, EngineBusy ? _taskKind : null);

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
            // Trajet encore en train de se fermer : c'est lui qui referme (deux touches rouvriraient la carte).
            if (mapOpen && !_travelBusy && !_actions.IsHalted)
            {
                _log.Info(OverlayTaskLog, $"{key} : grande carte encore ouverte, le bot la referme.");
                await CloseMapAsync(GameKeys.MapKey, afterClick: false);
            }
            // Halt annule le geste en cours : ActionController relâche toujours les touches et la souris (finally).
            // F8 = arrêt demandé : arrêt de sécurité (capacités arrêtées aussi) ; F7 = pause : simple blocage (D-099).
            _actions.Halt(reason, reason == OverlayStopReason ? HaltKind.Securite : HaltKind.Blocage);
            var still = _travelBusy ? " Le déplacement n'a pas fini de s'arrêter : vérifier le jeu." : "";
            var map = mapOpen ? " La grande carte était ouverte : vérifier qu'elle est fermée." : "";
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

    // --- Savoir-faire, côté fenêtre (fil de l'interface). Le passage de fil est fait par AppSkills. ---

    // Raison de l'arrêt du contrôleur d'actions (sécurité ou blocage), sinon null.
    private string? HaltNow()
    {
        var reason = _actions.HaltReason;
        return _actions.IsHalted ? reason ?? "actions bloquées" : null;
    }

    // Pose une action sur le fil de l'interface depuis n'importe quel fil (rappel d'un jeton annulé).
    private void OnUi(Action action)
    {
        try
        {
            Dispatcher.BeginInvoke(() => Step("arrêt d'un geste du moteur", action));
        }
        catch (Exception)
        {
            // Fenêtre fermée.
        }
    }

    // Trajet existant jusqu'à une case voisine de la ressource (comme « Aller à cette ressource »).
    private async Task<SkillResult> EngineWalkNearAsync(NearbyResource r, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (WhyNoResourceTrip(r, out var cell) is { } why)
        {
            // Déplacements coupés ou position inconnue : aucun autre arbre n'ira mieux.
            var durable = !_settings.TravelEnabled || _lastSnapshot?.Position is null;
            return SkillTranslation.FromGesture(false, HaltNow(), $"trajet refusé : {why}", durable);
        }
        if (cell is not { } target)
        {
            return SkillTranslation.FromGesture(true, HaltNow(), "", durable: false);
        }
        // Le suivi d'un arbre d'avant (coupe bloquée) n'a plus de sens pendant la marche : sans cela, une baisse de vie
        // lancerait une fuite (second trajet) par-dessus ce trajet, et la reprise relancerait le premier coup sur lui.
        _harvestWatch = null;
        var live = true;
        using var stop = token.Register(() => OnUi(() =>
        {
            if (live)
            {
                StopTravel("arrêt du moteur");
            }
        }));
        bool arrived;
        try
        {
            _log.Info(EngineLog, $"Trajet vers « {r.Name} » ({r.Position.ScreenText}) : case voisine N {target.North:0}, E {target.East:0}.");
            arrived = await TravelToAsync(target.East, target.North, flee: false);
            // Comme « Aller à cette ressource » (v0.4.38) : trajet arrêté « bloqué » tout près : un deuxième, une seule fois.
            if (!arrived && !token.IsCancellationRequested && !_travelStop && !_stopping && !_actions.IsHalted
                && WhyNoResourceTrip(r, out var again) is null)
            {
                _log.Info(EngineLog, $"Pas arrivé près de « {r.Name} » : nouvel essai de trajet (une fois).");
                arrived = again is not { } t2 || await TravelToAsync(t2.East, t2.North, flee: false);
            }
        }
        finally
        {
            live = false;
        }
        token.ThrowIfCancellationRequested();
        return SkillTranslation.FromGesture(arrived, HaltNow(), "trajet raté (voir le journal, catégorie « Déplacement »)", durable: false);
    }

    // Premier coup calculé existant. Le suivi de récolte (fuite si attaqué, reprise bloquée) est posé comme pour
    // « Récolter jusqu'à épuisement ».
    private async Task<SkillResult> EngineFirstHitAsync(NearbyResource r, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var reader = _serverReader;
        var snap = reader?.Snapshot();
        if (CurrentGame() is null)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), "jeu introuvable", durable: true);
        }
        if (reader is null || snap?.Position is null)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), "position du personnage inconnue", durable: true);
        }
        if (_resumeBusy)
        {
            // v0.5.9 (E-002) : la reprise automatique appuie sur M en ce moment : pas de gestes mêlés.
            return SkillTranslation.FromGesture(false, HaltNow(), "une reprise automatique est en cours", durable: false);
        }
        if (_firstHitBusy)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), "un premier coup est déjà en cours", durable: false);
        }
        // v0.5.12 (Julien 21/12) : l'arbre relu sur le serveur à cet instant doit être un arbre sauvage, sinon pas de M.
        // E-011 : ou une roche, ou une plante, sauvage de la liste, si la tâche l'a choisie.
        if (HarvestTargets.Refusal(AimedKind(r), snap.Resources.FirstOrDefault(x => x.EntityId == r.EntityId)) is { } notWild)
        {
            _log.Alerte(EngineLog, $"Premier coup refusé sur « {r.Name} » : {notWild}.");
            return SkillTranslation.FromGesture(false, HaltNow(), $"« {r.Name} » {(AimedKind(r) is not HarvestKind.Bois and var k ? $"pas {HarvestTargets.One(k)} permise" : "pas un arbre sauvage")} ({notWild}) : pas de M", durable: false);
        }
        // Même contrôle que le premier coup, dit ici avec une raison claire.
        if (reader.MountingReadable && snap.MountedOn is null && !snap.Vehicles.Any(v => LootRange.Reaches(r.Position, v)))
        {
            return SkillTranslation.FromGesture(false, HaltNow(),
                $"chariot à plus de {LootRange.Tiles} petites cases de « {r.Name} » : les troncs n'iraient nulle part", durable: false);
        }
        var before = snap.LastExtract;
        _harvestWatch = new HarvestWatch(r.EntityId, r.Name, DateTimeOffset.UtcNow) { AcceptOther = SameAccept(r) };
        _harvestLastHealth = snap.Health;
        var live = true;
        using var stop = token.Register(() => OnUi(() =>
        {
            // Le premier coup ne connaît pas de jeton : un blocage du contrôleur annule son geste et refuse les suivants.
            if (live && !_actions.IsHalted)
            {
                _actions.Halt(EngineInterruptReason);
            }
        }));
        bool hit;
        try
        {
            hit = await FirstHitAsync(r);
        }
        finally
        {
            live = false;
            if (_actions.IsHalted && !_actions.IsSafetyHalt && _actions.HaltReason == EngineInterruptReason)
            {
                _actions.Resume("premier coup interrompu par le moteur : geste fini");
            }
        }
        if (!hit)
        {
            _harvestWatch = null;
        }
        token.ThrowIfCancellationRequested();
        var hitEntity = hit ? SkillTranslation.StruckEntity(_serverReader?.Snapshot(), before) : null;
        return SkillTranslation.FromGesture(hit, HaltNow(), "premier coup pas donné (voir le journal, catégorie « Premier coup »)",
            durable: false, hitEntity);
    }

    // Savoir-faire du moteur (appelés depuis un fil du pool) : chaque geste est passé au fil de l'interface.
    // Un jeton annulé rend la main tout de suite (OperationCanceledException) ; le geste, déjà interrompu par son
    // propre mécanisme, finit de se dérouler sur le fil de l'interface. F3 reste refusé tant qu'il n'a pas fini.
    // 24/12 : raison pour laquelle l'ÉCRAN refuse les gestes maintenant (ScreenGate : écran mal lu, carte, fenêtre), null = permis.
    // Ni l'activité du bot lui-même (clic en cours), ni un arrêt, ni le clavier de Julien : ceux-là gardent les délais d'avant
    // (relecture du 24/12). Lu depuis le fil du moteur : passe par le fil de l'interface.
    private string? ScreenRefusalNow()
    {
        string? Read() => _actions.IsBusy || _actions.IsHalted ? null : ScreenNotReadyNow() ?? _mapKeyWait;
        return Dispatcher.CheckAccess() ? Read() : Dispatcher.Invoke(Read);
    }

    private sealed partial class AppSkills(MainWindow window) : ISkills
    {
        public Task<SkillResult> WalkNearAsync(NearbyResource resource, CancellationToken token) =>
            RunOnUiAsync(() => window.EngineWalkNearAsync(resource, token), "Moteur : trajet", token);

        public Task<SkillResult> FirstHitAsync(NearbyResource resource, CancellationToken token) =>
            RunOnUiAsync(() => window.EngineFirstHitAsync(resource, token), "Moteur : premier coup", token);

        public Task WaitAsync(TimeSpan duration, CancellationToken token) => Task.Delay(duration, token);

        public Task<SkillResult> RepositionAsync(NearbyResource resource, ServerPosition? cart, CancellationToken token) =>
            RunOnUiAsync(() => window.EngineRepositionAsync(resource, cart, token), "Moteur : replacement", token);

        // v0.5.9 (E-004) : demande de repas au repas automatique (passée au fil de l'interface).
        public Task<SkillResult> EatAsync(CancellationToken token) =>
            RunOnUiAsync(() => window.EngineEatAsync(token), "Moteur : repas", token);

        // v0.5.9 (E-002) : geste encore en cours côté fenêtre (lu après un geste coupé par son délai).
        // 24/12 : écran qui refuse les gestes : ce temps ne compte pas dans le délai d'un geste (TaskContext.GestureAsync).
        public string? ScreenRefusal => window.ScreenRefusalNow();

        public string? BusyGesture => Volatile.Read(ref window._firstHitBusy) ? "premier coup ou replacement"
            : Volatile.Read(ref window._travelBusy) ? "trajet" : null;

        private async Task<SkillResult> RunOnUiAsync(Func<Task<SkillResult>> gesture, string name, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var running = window.Dispatcher.InvokeAsync(gesture).Task.Unwrap();
            // L'erreur éventuelle du geste est toujours journalisée, même si le moteur a déjà rendu la main.
            window.FireAndLog(running, name);
            return await running.WaitAsync(token).ConfigureAwait(false);
        }
    }
}

// Ce que le moteur voit (IWorldView). Lu depuis le fil de la tâche : rien ici ne touche l'interface.
internal sealed class AppWorldView(Func<ServerReader?> reader, InventoryFullClock inventoryFull) : IWorldView
{
    private readonly object _lock = new();
    private PlayerSnapshot? _snapshot;
    private PlayerSnapshot? _cartFor;
    private CartInfo? _cart;

    // Dernier instantané tenu par la fenêtre (posé à chaque passage du serveur).
    public PlayerSnapshot? Snapshot => Volatile.Read(ref _snapshot);

    public void Publish(PlayerSnapshot? snapshot) => Volatile.Write(ref _snapshot, snapshot);

    public string? Trouble => reader() is { } r ? ReaderTrouble.Describe(r.State, r.Trouble) : ReaderTrouble.Describe(null, null);

    public DateTimeOffset Now => DateTimeOffset.Now;

    // Heure du serveur (horloge du lecteur, comme les repas) ; lecteur absent : heure du PC.
    public DateTimeOffset ServerNow => reader() is { } r ? r.Clock.ToServer(DateTimeOffset.UtcNow) : DateTimeOffset.UtcNow;

    // v0.5.11 (cycle) : déployables lus par le module chariot et chèvre (null : pas branché).
    public Func<IReadOnlyList<VehicleInfo>>? Deployables { get; set; }

    // Chariot : relu une fois par nouvel instantané (le cache du lecteur est verrouillé, lecture sûre entre fils).
    // v0.5.11 : le chariot du module chariot et chèvre d'abord (le vrai chariot, sorti) ; sinon l'ancienne lecture, sauf si
    // elle a pris la chèvre (Carts.Read prend le déployable à cargaison le plus proche).
    public CartInfo? Cart
    {
        get
        {
            var s = Snapshot;
            if (s is null || reader() is not { } r)
            {
                return null;
            }
            lock (_lock)
            {
                if (!ReferenceEquals(s, _cartFor))
                {
                    _cart = VehicleRule.WorldCart(Deployables?.Invoke() ?? [], r.Cart(s.MountedOn));
                    _cartFor = s;
                }
                return _cart;
            }
        }
    }

    // D-139 : la chèvre qui suit, comptée avec le chariot pour « plein ».
    public CartInfo? Goat => VehicleRule.WorldGoat(Deployables?.Invoke() ?? [], Snapshot?.Position);

    // v0.5.11 (cycle, changement de zone) : copies publiées par le fil de l'interface à chaque lecture de la mémoire des
    // ressources (MainWindow.Map.cs) ; jamais lues dans ResourceMemory depuis le fil de la tâche.
    private IReadOnlyList<NearbyResource> _remembered = [];
    private IReadOnlyList<(NearbyResource Resource, DateTime ReturnsAt)> _regrowing = [];

    public IReadOnlyList<NearbyResource> Remembered => Volatile.Read(ref _remembered);

    public IReadOnlyList<(NearbyResource Resource, DateTime ReturnsAt)> Regrowing => Volatile.Read(ref _regrowing);

    public void PublishMemory(IReadOnlyList<NearbyResource> remembered, IReadOnlyList<(NearbyResource Resource, DateTime ReturnsAt)> regrowing)
    {
        Volatile.Write(ref _remembered, remembered);
        Volatile.Write(ref _regrowing, regrowing);
    }

    // Relief gardé par la fenêtre, le même que pour les trajets (TerrainStore est verrouillé, lecture sûre entre fils).
    public Func<TerrainStore?>? Relief { get; set; }

    public Func<int, int, (short Elevation, short Water)?>? TerrainAround(double east, double north, double radius) =>
        Relief?.Invoke() is { } store ? PathCheck.FromChunks(store.Around(east, north, radius)) : null;

    public bool InventoryFullSeen(DateTimeOffset since) => inventoryFull.SeenSince(since);
}

// Arrêt de sécurité des gestes (IActionGate) : seulement un arrêt de SÉCURITÉ du contrôleur, pas un simple blocage.
internal sealed class AppActionGate(ActionController actions) : IActionGate
{
    public string? SafetyHalt
    {
        get
        {
            var reason = actions.HaltReason;
            return actions.IsSafetyHalt ? reason ?? "arrêt de sécurité" : null;
        }
    }
}

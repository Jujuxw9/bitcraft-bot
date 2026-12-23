using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using BitcraftBot.Core.Overlay;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// Écran principal simplifié (Julien, 23/12 : « il y a trop d'options à cocher, décocher »).
// Visible : ce que F3 va lancer, trois choix (mode, récolte, palier), la garde de nuit. Le reste est dans le volet OPTIONS, fermé à
// chaque démarrage ; s'il s'écarte des réglages recommandés, une ligne orange le dit et un bouton les remet.
public partial class MainWindow
{
    private DispatcherTimer? _simpleTimer;

    private void InitSimple()
    {
        ShowLaunch();
        // Même rythme que le reste de l'écran ; tourne aussi quand la lecture de l'écran est arrêtée.
        _simpleTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(500) };
        _simpleTimer.Tick += (_, _) =>
        {
            if (Tabs.SelectedIndex == BotTab && WindowState != WindowState.Minimized)
            {
                Step("carte F3", ShowLaunch);
            }
        };
        _simpleTimer.Start();
        if (Environment.GetEnvironmentVariable("IMAGE_INTERFACE") is { Length: > 0 } dir) _ = Shots(dir);
    }

    private void ShowLaunch()
    {
        // Les choix : toujours ceux du prochain F3, même pendant une tâche.
        HarvestOnlyRadio.IsChecked = !_settings.FullCycleEnabled;
        WoodRadio.IsChecked = ChosenKind == HarvestKind.Bois;
        var max = ToolMaxTier(ChosenKind);
        var tier = CurrentTier(ChosenKind);
        TierText.Text = $"T{tier}";
        TierDownButton.IsEnabled = tier > OverlayKeys.MinTier;
        TierUpButton.IsEnabled = tier < OverlayKeys.ClampTier(OverlayKeys.MaxTier, max);
        TierMaxText.Text = max is { } m ? $"T{m} au plus avec ton outil" : _harvestReach.Known ? "aucun outil pour ça" : "outil pas encore lu";

        // Mêmes refus que F3 (StartEngineHarvest) ; un arrêt par F7 ou F8 est levé par F3, il ne bloque pas.
        var blocked = _shownStatus.Busy ? null
            : WhyNoEngineStart() ?? WhyNoKind(ChosenKind, tier)
                ?? (_actions.IsHalted && !IsOverlayHalt() ? $"bloqué : {_actions.HaltReason} (F7 pour débloquer)" : null);
        if (_exemple) blocked = null;
        var view = LaunchCard.Of(_shownStatus, _settings.FullCycleEnabled, ChosenKind, tier, blocked);
        LaunchLabel.Text = view.Label;
        LaunchTitle.Text = view.Title;
        LaunchDetail.Text = view.Detail;
        LaunchBorder.Background = view.Tone switch
        {
            LaunchTone.SansDepot => LaunchWarnBack,
            LaunchTone.EnCours => LaunchBusyBack,
            LaunchTone.Bloque => LaunchBlockedBack,
            _ => LaunchCycleBack,
        };
        NextChoiceNote.Visibility = EngineBusy ? Visibility.Visible : Visibility.Collapsed;

        // Raison en cours, sinon dernier refus de F3 (celui du panneau du jeu).
        var note = blocked is not null ? $"Raison : {blocked}." : _panelNote is { } n && DateTime.Now < n.Until ? n.Text : null;
        LaunchNote.Text = note ?? "";
        LaunchNote.Visibility = note is null ? Visibility.Collapsed : Visibility.Visible;

        var changed = _settings.NotRecommended(_safety.Options.MaxDurationEnabled);
        OptionsStateText.Text = changed.Count == 0
            ? "✓ Tout est sur les réglages recommandés."
            : $"Changé : {string.Join(", ", changed)}.";
        OptionsStateText.Foreground = Theme(changed.Count == 0 ? "Good" : "Warn");
        RecommendedButton.Visibility = changed.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private static readonly Brush LaunchCycleBack = Frozen(0x1B, 0x4D, 0x33);
    private static readonly Brush LaunchWarnBack = Frozen(0x6E, 0x45, 0x12);
    private static readonly Brush LaunchBlockedBack = Frozen(0x2A, 0x36, 0x45);
    private static readonly Brush LaunchBusyBack = Frozen(0x15, 0x56, 0x7E);

    private static SolidColorBrush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private void WoodRadio_Click(object sender, RoutedEventArgs e)
    {
        _settings.StoneEnabled = false;
        _settings.ForageEnabled = false;
        KindChosen();
        ShowLaunch();
    }

    private void TierDownButton_Click(object sender, RoutedEventArgs e) => ChooseTier(-1);

    private void TierUpButton_Click(object sender, RoutedEventArgs e) => ChooseTier(1);

    // Comme F6 dans le jeu, sans jamais dépasser ce que l'outil permet.
    private void ChooseTier(int step)
    {
        _settings.OverlayTier = OverlayKeys.ClampTier(CurrentTier(ChosenKind) + step, ToolMaxTier(ChosenKind));
        _settings.Save(LocalSettings.DefaultPath);
        _log.Info(OverlayTaskLog, $"Palier des récoltes T{_settings.OverlayTier}{(EngineBusy ? " (pour la prochaine tâche)" : "")}.");
        UpdateOverlay();
        ShowLaunch();
    }

    private void OptionsToggle_Click(object sender, RoutedEventArgs e)
    {
        var show = OptionsPanel.Visibility != Visibility.Visible;
        OptionsPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        OptionsToggle.Content = show ? "CACHER LES OPTIONS" : "VOIR LES OPTIONS";
    }

    // Remet les réglages recommandés : sans durée max ni objectif. Pas touchés : palier, garde de nuit, affichage, arrêt si la souris bouge.
    private void RecommendedButton_Click(object sender, RoutedEventArgs e)
    {
        var before = _settings.NotRecommended(_safety.Options.MaxDurationEnabled);
        var mealsWereOff = !_settings.AutoEatEnabled;
        _settings.ApplyRecommended();
        _safety.Options.MaxDurationEnabled = false;
        MaxDurationCheck.IsChecked = false;
        if (mealsWereOff)
        {
            SetAutoEat(true, "réglages recommandés remis");
        }
        FullCycleCheck.IsChecked = _settings.FullCycleEnabled;
        StoneCheck.IsChecked = _settings.StoneEnabled;
        ForageCheck.IsChecked = _settings.ForageEnabled;
        GoatCheck.IsChecked = _settings.GoatOut;
        StashMealsCheck.IsChecked = _settings.StashMealsEnabled;
        BagFullStopCheck.IsChecked = _settings.StopOnBagFullEnabled;
        PlanBCheck.IsChecked = _settings.PlanBEnabled;
        AbilitiesCheck.IsChecked = _settings.AutoAbilitiesEnabled;
        AbilitiesStatusText.Text = "Activé.";
        ResumeCheck.IsChecked = _settings.AutoResumeEnabled;
        TravelCheck.IsChecked = _settings.TravelEnabled;
        TravelStatusText.Text = "Clic droit sur la carte du bot : « Se déplacer ici ».";
        StartupClicksCheck.IsChecked = _settings.StartupClicksEnabled;
        TargetTreesBox.Text = "";
        StopAtBox.Text = "";
        _settings.Save(LocalSettings.DefaultPath);
        _log.Info(EngineLog, $"Réglages recommandés remis (étaient changés : {string.Join(", ", before)}).");
        UpdateOverlay();
        ShowLaunch();
    }

    private bool _exemple;

    private async Task Shots(string dir)
    {
        try
        {
            await Task.Delay(3000);
            Content = null;
            var canvas = new System.Windows.Controls.Canvas();
            canvas.Children.Add(Tabs);
            Content = canvas;
            Tabs.Width = 1920; Tabs.Height = 1010; Tabs.Background = (Brush)FindResource("Bg");
            ShowLaunch();
            await Shot(dir, "0-bloque.png", Tabs);
            _exemple = true;
            ShowLaunch();
            StartButton.IsEnabled = false; StopButton.IsEnabled = true;
            SetStatus("BOT ALLUMÉ", "Il lit l'écran. Dans le jeu : F3 pour lancer.", "#1F2F45");
            await Shot(dir, "1-cycle.png", Tabs);
            _settings.FullCycleEnabled = false; _settings.PlanBEnabled = true; HarvestOnlyRadio.IsChecked = true; PlanBCheck.IsChecked = true;
            ShowLaunch();
            await Shot(dir, "2-recolte-seule.png", Tabs);
            RecommendedButton_Click(this, new RoutedEventArgs());
            _shownStatus = EngineStatus.Idle with { State = EngineState.EnMarche, TaskName = "Cycle complet : bois T4, dépôt à Riverwood", StepName = "Couper l'arbre" };
            ShowLaunch();
            await Shot(dir, "3-en-cours.png", Tabs);
            _shownStatus = EngineStatus.Idle;
            OptionsToggle_Click(this, new RoutedEventArgs());
            await Shot(dir, "4-options.png", (FrameworkElement)BotSide.Content);
        }
        catch (Exception ex) { System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "erreur.txt"), ex.ToString()); }
        Environment.Exit(0);
    }

    private async Task Shot(string dir, string name, FrameworkElement e)
    {
        ApplyLayout(1920);
        await Task.Delay(1200);
        ApplyLayout(1920);
        e.UpdateLayout();
        var (w, h) = ((int)e.ActualWidth, (int)e.ActualHeight);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle((Brush)FindResource("Bg"), null, new Rect(0, 0, w, h));
            dc.DrawRectangle(new VisualBrush(e) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, w, h));
        }
        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
        using var f = System.IO.File.Create(System.IO.Path.Combine(dir, name));
        enc.Save(f);
    }
}

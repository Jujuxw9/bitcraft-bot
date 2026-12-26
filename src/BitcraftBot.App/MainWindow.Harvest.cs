using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using BitcraftBot.Engine;
using BitcraftBot.Input.Actions;
using BitcraftBot.Server;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// v0.4.32 (T-14) : « Aller à cette ressource » et « Récolter jusqu'à épuisement » (D-089).
// v0.5.7 : refusés pendant une tâche du moteur (un seul pilote à la fois) ; le suivi de récolte (fuite, reprise bloquée)
// sert aussi aux tâches du moteur.
// Menu sur une ressource de la carte, sur une ligne du tableau, et bouton « Y aller » de la ressource recherchée
// la plus proche. Le bot va sur une case voisine (ResourceApproach) avec « Se déplacer ici ». Pour « Récolter »,
// il s'arrête à l'arrivée : Julien donne le premier coup (clic sur la ressource), la reprise des récoltes relance
// ensuite à chaque baisse d'endurance, et HarvestWatch dit quand la ressource est épuisée.
public partial class MainWindow
{
    private const string HarvestLog = "Récolte guidée";
    private HarvestWatch? _harvestWatch;
    private double? _harvestLastHealth;
    private readonly ClimateCredit _harvestClimate = new();
    private bool _harvestFleeing;
    private NearbyResource? _nearestSought;

    // Entrées de menu pour une ressource (rangées au début du menu donné).
    private void AddResourceItems(ContextMenu menu, NearbyResource r)
    {
        var label = $"{r.Name}{(r.Tier is { } t ? $" (T{t})" : "")}";
        var go = new MenuItem { Header = $"Aller à cette ressource : {label}" };
        var harvest = new MenuItem { Header = "Récolter jusqu'à épuisement" };
        var why = ManualTripRefusal() ?? WhyNoResourceTrip(r, out _);
        if (why is not null)
        {
            go.IsEnabled = false;
            harvest.IsEnabled = false;
            menu.Items.Insert(0, new MenuItem { Header = $"Refusé : {why}", IsEnabled = false });
        }
        else
        {
            go.Click += (_, _) => FireAndLog(GoToResourceAsync(r, harvest: false), $"Aller à « {r.Name} »");
            harvest.Click += (_, _) => FireAndLog(GoToResourceAsync(r, harvest: true), $"Récolter « {r.Name} »", () => _harvestWatch = null);
        }
        menu.Items.Insert(0, harvest);
        menu.Items.Insert(0, go);
        if (menu.Items.Count > 3)
        {
            menu.Items.Insert(why is null ? 2 : 3, new Separator());
        }
    }

    // null = trajet possible (cell = case voisine choisie).
    private string? WhyNoResourceTrip(NearbyResource r, out (double East, double North)? cell)
    {
        cell = null;
        // v0.5.12 (Julien 21/12) : jamais d'arbre planté ou fertile.
        if (r.IsTree && WildTrees.Refusal(r) is { } notWild)
        {
            return $"pas un arbre sauvage ({notWild})";
        }
        if (AimedKind(r) is not HarvestKind.Bois and var kind && HarvestTargets.Refusal(kind, r) is { } notAllowed)
        {
            return $"pas {HarvestTargets.One(kind)} permise ({notAllowed})";
        }
        if (!_settings.TravelEnabled)
        {
            return "déplacements coupés (OPTIONS)";
        }
        if (_travelBusy)
        {
            return "un déplacement est déjà en cours";
        }
        if (_lastSnapshot?.Position is not { } p)
        {
            return "position du personnage inconnue";
        }
        var choice = ResourceApproach.Choose(r.Position.ScreenEast, r.Position.ScreenNorth, p.ScreenEast, p.ScreenNorth, CheckTravel);
        if (choice.Cell is null && choice.Detail != "déjà à côté de la ressource")
        {
            return choice.Detail;
        }
        cell = choice.Cell;
        return null;
    }

    private ContextMenu BuildResourceMenu(NearbyResource r)
    {
        var menu = new ContextMenu();
        AddResourceItems(menu, r);
        return menu;
    }

    private async Task GoToResourceAsync(NearbyResource r, bool harvest)
    {
        var tripWhy = WhyNoResourceTrip(r, out var cell);
        if ((ManualTripRefusal() ?? tripWhy) is { } why)
        {
            _log.Info(HarvestLog, $"« {r.Name} » ({r.Position.ScreenText}) : refusé, {why}.");
            TravelStatusText.Text = $"Refusé : {why}.";
            return;
        }
        _harvestWatch = null;
        _log.Info(HarvestLog, $"{(harvest ? "Récolter jusqu'à épuisement" : "Aller à")} « {r.Name} » ({r.Position.ScreenText})"
                              + (cell is { } c ? $" : case voisine N {c.North:0}, E {c.East:0}." : " : déjà à côté, pas de trajet."));
        var arrived = cell is not { } target || await TravelToAsync(target.East, target.North, flee: false);
        // v0.4.38 (essai du 28/11 à 18:28) : trajet arrêté « bloqué » à 2,7 cases : un deuxième trajet, une seule fois.
        if (!arrived && !_travelStop && !_stopping && !_actions.IsHalted && WhyNoResourceTrip(r, out var again) is null)
        {
            _log.Info(HarvestLog, $"Pas arrivé près de « {r.Name} » : nouvel essai de trajet (une fois).");
            arrived = again is not { } t2 || await TravelToAsync(t2.East, t2.North, flee: false);
        }
        if (!arrived)
        {
            _log.Info(HarvestLog, $"Pas arrivé près de « {r.Name} » : rien d'autre n'est fait.");
            return;
        }
        if (!harvest)
        {
            TravelStatusText.Text = $"Arrivé près de « {r.Name} ».";
            return;
        }
        _harvestWatch = new HarvestWatch(r.EntityId, r.Name, DateTimeOffset.UtcNow)
        {
            AcceptOther = r.IsTree || AimedKind(r) != HarvestKind.Bois ? SameAccept(r) : null,
        };
        _harvestLastHealth = _lastSnapshot?.Health;
        // v0.4.38 : le bot donne lui-même le premier coup (Julien, 28/11). Sinon, Julien clique, comme avant.
        TravelStatusText.Text = $"Arrivé : le bot cherche « {r.Name} » à l'écran…";
        if (await FirstHitAsync(r))
        {
            TravelStatusText.Text = $"Premier coup donné sur « {r.Name} » : le bot continue jusqu'à épuisement.";
            _log.Info(HarvestLog, TravelStatusText.Text);
            return;
        }
        if (_stopping || _harvestWatch is null)
        {
            return;
        }
        var resumeNote = _settings.AutoResumeEnabled
            ? "le bot continuera jusqu'à épuisement (reprise des récoltes)."
            : "attention, la reprise des récoltes est coupée (OPTIONS) : le bot ne relancera pas.";
        TravelStatusText.Text = $"Premier coup pas donné par le bot : cliquez une fois sur « {r.Name} » ; {resumeNote}";
        _log.Info(HarvestLog, $"Arrivé près de « {r.Name} ». Cliquez une fois sur la ressource : {resumeNote}");
    }

    // Appelé toutes les 500 ms (après la reprise des récoltes).
    private void RunHarvestWatch(PlayerSnapshot s)
    {
        if (_harvestWatch is not { Over: false } w)
        {
            return;
        }
        var cold = s.Health is { } read
            && _harvestClimate.Explains(_harvestLastHealth, read, s.ClimateDamage, s.MaxHealth, DateTimeOffset.UtcNow);
        var attacked = s.Health is { } h && _harvestLastHealth is { } before && h < before - 0.01 && h > 0 && !cold;
        if (s.Health is not null)
        {
            _harvestLastHealth = s.Health;
        }
        var line = w.Update(new HarvestWatchInput
        {
            Now = DateTimeOffset.UtcNow,
            Position = s.Position,
            Resources = s.Resources,
            LastExtractTarget = s.LastExtract?.Target,
            ActionTarget = s.Action?.Target,
            UnderAttack = attacked,
        });
        if (line is null)
        {
            return;
        }
        if (w.State == HarvestWatchState.Abandon && attacked) _log.Alerte(HarvestLog, line);
        else _log.Info(HarvestLog, line);
        TravelStatusText.Text = line;
        // v0.5.0 : ventre vide = la vie baisse sans ennemi : arrêt comme avant, mais pas de fuite.
        if (attacked && s.Satiation is <= 0)
        {
            _log.Alerte(HarvestLog, "La vie baisse parce que le personnage a faim (satiété à 0) : arrêt, sans fuite.");
            return;
        }
        // Relecture du 22/12 : pendant le cycle complet, le moteur fuit lui-même (DangerRecovery) : deux fuites en même temps se
        // gênaient (carte ouverte pendant les clics au sol).
        if (WalkRule.WindowFlees(attacked, s.Satiation, EngineBusy && _lastTaskCycle) && w.LastKnown is { } at && s.Position is { } p && !_harvestFleeing)
        {
            FireAndLog(FleeFromHarvestAsync(p, at), "Fuite pendant la récolte");
        }
    }

    // v0.5.0 : Sprint à sa case actuelle (Julien peut la changer) ; pas sur la page affichée = fuite sans sprint.
    private async Task SprintToFleeAsync(string who)
    {
        // Déjà actif ou en recharge (120 s) : pas de touche, elle userait la limite d'actions par minute pendant la fuite.
        if (_serverReader?.Snapshot() is { } now && SprintStatus.Of(now.ActionBar, now.Abilities, now.Buffs, DateTimeOffset.Now, _barPage ?? 0) is { } sprint
            && (sprint.ActiveSeconds > 0 || sprint.CooldownSeconds > 0))
        {
            return;
        }
        if (ActionBars.Find(_serverReader?.Snapshot().ActionBar, _barPage ?? -1, ActionBars.SprintAbilityId) is { } slot
            && GameKeys.ForSlot(slot.Slot) is { } key)
        {
            await ActAsync(() => _actions.PressAsync($"{who} : Sprint (fuite)", key));
            return;
        }
        _log.Info(HarvestLog, "Fuite sans sprint : la capacité n'est pas sur la page affichée de la barre d'action.");
    }

    // §3 de la nuit (D-072) : vie qui baisse = Sprint (4) puis fuite 10 cases à l'opposé de la ressource, puis arrêt.
    private async Task FleeFromHarvestAsync(ServerPosition p, ServerPosition resource)
    {
        _harvestFleeing = true;
        using var rate = _actions.AllowFleeRate();
        try
        {
            await SprintToFleeAsync("Récolte guidée");
            var (fe, fn) = TravelGuard.FleePoint(p.ScreenEast, p.ScreenNorth, resource.ScreenEast, resource.ScreenNorth);
            await TravelToAsync(fe, fn, flee: true);
            _log.Info(HarvestLog, "Après la fuite : arrêt, rien n'est repris tout seul.");
        }
        finally
        {
            _harvestFleeing = false;
        }
    }

    // Clic droit sur une ligne du tableau : la ligne est choisie, puis le menu de la ressource.
    private void SrvResourceList_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        var item = FindParent<ListViewItem>(e.OriginalSource as DependencyObject);
        if (item?.DataContext is not ResourceRow row)
        {
            return;
        }
        SrvResourceList.SelectedItem = row;
        if (_lastSnapshot?.Resources.FirstOrDefault(r => r.EntityId == row.EntityId) is not { } res)
        {
            return;
        }
        var menu = BuildResourceMenu(res);
        menu.PlacementTarget = item;
        menu.Placement = PlacementMode.MousePoint;
        menu.IsOpen = true;
        e.Handled = true;
    }

    // Bouton « Y aller » de la ressource recherchée la plus proche.
    private void NearestGoButton_Click(object sender, RoutedEventArgs e)
    {
        if (_nearestSought is not { } r)
        {
            TravelStatusText.Text = "Aucune ressource recherchée dans la zone.";
            return;
        }
        var menu = BuildResourceMenu(r);
        menu.PlacementTarget = NearestGoButton;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private static T? FindParent<T>(DependencyObject? d) where T : DependencyObject
    {
        while (d is not null and not T)
        {
            d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        return d as T;
    }
}

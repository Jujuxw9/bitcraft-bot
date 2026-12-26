using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using BitcraftBot.Input.Actions;
using BitcraftBot.Input.Human;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Ocr;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.World;
using Frame = BitcraftBot.Perception.Capture.Frame;

namespace BitcraftBot.App;

// v0.4.29 (T-10) : « Se déplacer ici ». Clic droit sur la carte du bot → menu → le bot ouvre la grande carte du jeu,
// mesure son échelle (par les coordonnées sous la souris, barre du bas lue par OCR), pose la souris sur la case, clic gauche (« Set destination », D-074),
// referme la carte et suit la marche sur le serveur. Étude : memory/technique/deplacement-etude.md.
// Sécurités : petits trajets (≤ 30 cases), ligne droite sans escalade ni nage (relief gardé), une seule à la fois,
// touches interdites jamais envoyées (chariot, bateau), vie qui baisse = Sprint + fuite, vie à 0 = Get Up seulement.
public partial class MainWindow
{
    private const string TravelLog = "Déplacement";
    private readonly HumanMouse _travelMouse = new(new Random());
    private bool _travelBusy;
    private bool _travelStop;
    private DateTime _travelMapAllowedUntil = DateTime.MinValue;

    // Carte ouverte par le bot et pas encore refermée : chaque geste prolonge la permission (un réglage du zoom et l'attente de la
    // limite de gestes par minute peuvent dépasser 30 s ; la touche de fermeture serait alors refusée).
    private bool _mapOpenByBot;

    // Points de la souris pour la calibration (pixels à droite et en bas du centre).
    private const int CalibrationStep = 200;

    // v0.4.35 : 5 essais de visée (carte moins zoomée : 1 pixel peut valoir près d'une case).
    private const int AimTries = 5;

    // v0.4.36 : la mesure accepte une carte très dézoomée (le bot zoome ensuite) ; cible jamais à moins de 40 pixels du personnage.
    private const double ZoomableCellsPerPixel = 20;
    private double _zoomPerNotch = 0.82;
    private const double MinTargetPixelsToClick = 40;

    private void InitTravel()
    {
        TravelCheck.IsChecked = _settings.TravelEnabled;
        TravelStatusText.Text = _settings.TravelEnabled ? "Clic droit sur la carte du bot : « Se déplacer ici »." : "Coupé.";
        _log.Info(TravelLog, _settings.TravelEnabled
            ? $"Déplacements activés : clic droit sur la carte du bot, « Se déplacer ici » ({PathCheck.MaxDistance:0} cases au plus, sans escalade ni nage). Touche de la carte du jeu : 0x{GameKeys.MapKey:X2} (« , » AZERTY)."
            : "Déplacements coupés (interrupteur dans OPTIONS).");
    }

    private void TravelCheck_Click(object sender, RoutedEventArgs e)
    {
        _settings.TravelEnabled = TravelCheck.IsChecked == true;
        _settings.Save(LocalSettings.DefaultPath);
        TravelStatusText.Text = _settings.TravelEnabled ? "Clic droit sur la carte du bot : « Se déplacer ici »." : "Coupé.";
        _log.Info(TravelLog, _settings.TravelEnabled ? "Déplacements activés (case cochée)." : "Déplacements coupés (case décochée).");
        if (!_settings.TravelEnabled)
        {
            _travelStop = true;
        }
    }

    // Vérification avant le trajet : distance et relief en ligne droite. null = permis.
    private PathCheck.Result? CheckTravel(double east, double north) => CheckTravel(east, north, shortLeg: false);

    // shortLeg : tronçon du moteur marché par un clic au sol (3 cases au plus), permis aussi au bord d'un danger (CheckLeg).
    private PathCheck.Result? CheckTravel(double east, double north, bool shortLeg)
    {
        if (_lastSnapshot?.Position is not { } p)
        {
            return new PathCheck.Result(false, "position du personnage inconnue (serveur pas lu)");
        }
        if (_terrainStore is not { } store)
        {
            return new PathCheck.Result(false, "relief pas encore lu");
        }
        var chunks = store.Around(p.ScreenEast, p.ScreenNorth, PathCheck.MaxDistance + 4);
        return shortLeg
            ? PathCheck.CheckLeg(p.ScreenEast, p.ScreenNorth, east, north, PathCheck.FromChunks(chunks))
            : PathCheck.Check(p.ScreenEast, p.ScreenNorth, east, north, PathCheck.FromChunks(chunks)) is { Allowed: false } straight
                && GameRoute(east, north) is { } route
                ? new PathCheck.Result(true, $"permis, le jeu fait le détour en {route.Count} pas (tout droit : {straight.Detail})")
                : PathCheck.Check(p.ScreenEast, p.ScreenNorth, east, north, PathCheck.FromChunks(chunks));
    }

    // Tout droit, sans compter sur le détour du jeu (clic au sol).
    private bool StraightTravel(double east, double north) =>
        _lastSnapshot?.Position is { } p && _terrainStore is { } store
        && PathCheck.Check(p.ScreenEast, p.ScreenNorth, east, north, PathCheck.FromChunks(store.Around(p.ScreenEast, p.ScreenNorth, PathCheck.MaxDistance + 4))).Allowed;

    // 27/12 : chemin que le jeu prendra tout seul après un clic sur la grande carte (GameWalk), null : pas sûr.
    private IReadOnlyList<(int E, int N)>? GameRoute(double east, double north) =>
        _lastSnapshot?.Position is { } p && _terrainStore is { } store && Distance(p.ScreenEast, p.ScreenNorth, east, north) is >= Engine.GameWalk.MinLeg and <= PathCheck.MaxDistance
            ? Engine.GameWalk.Path(PathCheck.CellOf(p.ScreenEast, p.ScreenNorth), PathCheck.CellOf(east, north),
                PathCheck.FromChunks(store.Around(p.ScreenEast, p.ScreenNorth, PathCheck.MaxDistance * 1.6)), _engineWorld?.Cart?.Held == true)
            : null;

    // Menu du clic droit sur la carte du bot.
    private void OnMapRightClick(double east, double north)
    {
        _log.Detail("Carte", $"Clic droit sur la carte : case E {east:0}, N {north:0}.");
        var menu = BuildTravelMenu(east, north, out _);
        // v0.4.32 (T-14) : ressource sous le clic = « Aller à cette ressource » / « Récolter jusqu'à épuisement ».
        if (_lastSnapshot is { } snap && ResourceApproach.At(snap.Resources.Where(_mapFilter.Shows), east, north) is { } res)
        {
            AddResourceItems(menu, res);
        }
        menu.PlacementTarget = SrvMap;
        menu.Placement = PlacementMode.MousePoint;
        menu.IsOpen = true;
    }

    private ContextMenu BuildTravelMenu(double east, double north, out PathCheck.Result check)
    {
        var e = Math.Round(east);
        var n = Math.Round(north);
        check = CheckTravel(e, n)!;
        var menu = new ContextMenu();
        var item = new MenuItem { Header = $"Se déplacer ici (N {n:0}, E {e:0})" };
        if (!_settings.TravelEnabled)
        {
            item.IsEnabled = false;
            menu.Items.Add(item);
            menu.Items.Add(new MenuItem { Header = "Déplacements coupés (OPTIONS)", IsEnabled = false });
            return menu;
        }
        // v0.5.7 : un seul pilote à la fois. Le trajet d'une tâche du moteur s'arrête par F8, pas par ce menu.
        if (ManualTripRefusal() is { } busy)
        {
            item.IsEnabled = false;
            menu.Items.Add(item);
            menu.Items.Add(new MenuItem { Header = $"Refusé : {busy}", IsEnabled = false });
            return menu;
        }
        if (_travelBusy)
        {
            menu.Items.Add(new MenuItem { Header = "Arrêter le déplacement en cours" });
            ((MenuItem)menu.Items[0]).Click += (_, _) => StopTravel("bouton Arrêter du menu");
            return menu;
        }
        if (!check.Allowed)
        {
            item.IsEnabled = false;
            menu.Items.Add(item);
            menu.Items.Add(new MenuItem { Header = $"Refusé : {check.Detail}", IsEnabled = false });
            return menu;
        }
        item.Click += (_, _) =>
        {
            // Le menu a pu rester ouvert pendant qu'une tâche du moteur démarrait.
            if (ManualTripRefusal() is { } late)
            {
                _log.Info(TravelLog, $"Se déplacer ici : refusé, {late}.");
                TravelStatusText.Text = $"Refusé : {late}.";
                return;
            }
            FireAndLog(TravelToAsync(e, n, flee: false), "Se déplacer ici");
        };
        menu.Items.Add(item);
        return menu;
    }

    private void StopTravel(string why)
    {
        if (_travelBusy)
        {
            _travelStop = true;
            _log.Info(TravelLog, $"Arrêt du déplacement demandé ({why}).");
        }
    }

    // Trajet complet. Rend vrai si arrivé.
    private async Task<bool> TravelToAsync(double east, double north, bool flee)
    {
        if (_travelBusy && !flee)
        {
            _log.Info(TravelLog, "Déplacement refusé : un déplacement est déjà en cours.");
            return false;
        }
        if (!_settings.TravelEnabled)
        {
            _log.Info(TravelLog, "Déplacement refusé : déplacements coupés.");
            return false;
        }
        var check = CheckTravel(east, north);
        // Une fuite va tout droit : un détour pourrait passer près de l'ennemi.
        if (flee && check is { Allowed: true } && !StraightTravel(east, north))
        {
            check = new PathCheck.Result(false, "pas joignable tout droit (fuite)");
        }
        if (check is not { Allowed: true })
        {
            _log.Info(TravelLog, $"Déplacement vers N {north:0}, E {east:0} refusé : {check?.Detail}.");
            TravelStatusText.Text = $"Refusé : {check?.Detail}.";
            return false;
        }
        if (CurrentGame() is null)
        {
            _log.Info(TravelLog, $"Déplacement vers N {north:0}, E {east:0} refusé : jeu fermé.");
            TravelStatusText.Text = "Refusé : jeu fermé.";
            return false;
        }
        var wasBusy = _travelBusy;
        _travelBusy = true;
        if (!wasBusy)
        {
            _travelStop = false;
        }
        try
        {
            var start = _lastSnapshot!.Position!.Value;
            var detour = StraightTravel(east, north) ? null : GameRoute(east, north);
            _log.Info(TravelLog, $"{(flee ? "Fuite" : "Déplacement")} vers N {north:0}, E {east:0} depuis {start.ScreenText} ({check.Detail}).");
            await CloseStrayMapAsync();
            // v0.4.30 (T-12) : le clic du menu laisse le bot au premier plan ; attendre le retour sur le jeu (20 s au plus).
            // v0.5.27 : attendre aussi que la dernière touche de la carte ait montré son effet (MapKeyOwner), sinon la touche
            // d'ouverture pourrait refermer une carte ouverte en retard.
            string? Ready() => _actions.WhyNot() ?? (_mapKeyWait = MapKeyWait());
            if (Ready() is { } notYet)
            {
                _log.Info(TravelLog, $"En attente avant d'ouvrir la carte : {notYet}. Repassez sur le jeu (Alt + Tab, sans cliquer dedans) puis lâchez souris et clavier ; 20 s au plus.");
                TravelStatusText.Text = "Repassez sur le jeu (Alt + Tab), puis ne touchez plus à rien…";
                var since = DateTime.Now;
                string? ReadyOrTell()
                {
                    var wait = Ready();
                    if (wait is not null && _mapKeyWait != wait && DateTime.Now - since >= ScreenWaitNotice)
                    {
                        TellGestureWait(wait);
                    }
                    return wait;
                }
                if (await ActionReadiness.WaitAsync(ReadyOrTell, MapKeyOwner.KeyLostAfter + MapKeyOwner.Settle, TimeSpan.FromMilliseconds(500), () => _travelStop, null, BetweenWaitsAsync) is { } still)
                {
                    _log.Info(TravelLog, $"Déplacement abandonné avant tout geste : {still}.");
                    TravelStatusText.Text = $"Pas parti : {still}.";
                    _mapKeyWait = null;
                    return false;
                }
                _log.Detail(TravelLog, "Jeu prêt : début du geste.");
            }
            _mapKeyWait = null;
            TravelStatusText.Text = $"En route vers N {north:0}, E {east:0}…";
            for (var attempt = 1; attempt <= 2; attempt++)
            {
                if (!await SetDestinationAsync(east, north))
                {
                    TravelStatusText.Text = "Arrêté (voir le journal).";
                    return false;
                }
                var departed = await WaitDepartureAsync(east, north, start);
                if (departed)
                {
                    break;
                }
                if (attempt == 2)
                {
                    _log.Alerte(TravelLog, "Arrêt : le jeu n'a pas accepté la destination (2 essais).");
                    TravelStatusText.Text = "Arrêté : destination pas acceptée.";
                    return false;
                }
                _log.Info(TravelLog, "Pas de départ en 3 s : nouvel essai (une fois).");
            }
            // v0.5.0 : la destination lue sur le serveur n'est que la fin du segment en cours, pas le but (avant, le bot
            // changeait de but et se croyait bloqué). Un arrêt du jeu tout près du but est jugé dans FollowAsync.
            return await FollowAsync(east, north, start, flee, detour?.Count);
        }
        finally
        {
            if (!wasBusy)
            {
                _travelBusy = false;
            }
        }
    }

    // Ouvre la carte, calibre, vise, clique, referme. Faux = arrêt (déjà écrit au journal).
    private async Task<bool> SetDestinationAsync(double east, double north)
    {
        var key = GameKeys.MapKey;
        if (await OpenMapAsync(key) is not { } bar)
        {
            return false;
        }
        var ok = false;
        try
        {
            // v0.4.36 : mesure permise même très dézoomée : le bot règle ensuite le zoom à la molette.
            if (await CalibrateAsync(bar, ZoomableCellsPerPixel) is not { } first)
            {
                return false;
            }
            var game = CurrentGame()!;
            var c = GameWindowLocator.GetClientArea(game.Handle);
            var area = MapClickArea(c);
            var distance = _lastSnapshot?.Position is { } here ? Distance(here.ScreenEast, here.ScreenNorth, east, north) : 10;
            if (await ZoomForAsync(first, distance, c.X + c.Width / 2, c.Y + c.Height / 2, area) is not { } scale)
            {
                return false;
            }
            var point = scale.ToScreen(east, north);
            for (var aim = 0; aim < AimTries; aim++)
            {
                if (!area.Contains(point.X, point.Y))
                {
                    _log.Info(TravelLog, "Arrêt : cible hors de la carte affichée (trop loin pour le zoom actuel).");
                    return false;
                }
                if (!await MouseAsync("Déplacement : souris sur la cible", point.X, point.Y, area))
                {
                    return false;
                }
                await Task.Delay(200);
                if (await ReadMouseCoordinatesAsync() is not { } read)
                {
                    _log.Alerte(TravelLog, "Arrêt : barre de la carte illisible pendant la visée.");
                    return false;
                }
                var en = scale.ToEastNorth(read);
                _log.Detail(TravelLog, $"Visée {aim + 1} : souris en ({point.X}, {point.Y}), barre E {en.East}, N {en.North}, cible E {east:0}, N {north:0}.");
                if (MapScale.OnTarget(en, east, north))
                {
                    if (_travelStop)
                    {
                        _log.Info(TravelLog, "Arrêt demandé avant le clic : rien cliqué.");
                        return false;
                    }
                    var clicked = await ActAsync(() => _actions.ClickAsync("Déplacement : Set destination (clic gauche)", point.X, point.Y, area, _travelMouse));
                    _walkSent |= clicked.Outcome != ActionOutcome.Refuse;
                    if (!clicked.Done)
                    {
                        _log.Info(TravelLog, $"Arrêt : clic pas fait ({clicked.Detail}).");
                        return false;
                    }
                    ok = true;
                    await Task.Delay(300);
                    return true;
                }
                point = scale.Correct(point, en, east, north);
            }
            _log.Info(TravelLog, $"Arrêt : visée à plus d'une case après {AimTries} essais, rien cliqué.");
            return false;
        }
        finally
        {
            await CloseMapAsync(key, ok);
        }
    }

    // Zone où la souris peut aller sur la grande carte : hors du panneau « Map Options » et de la boussole (à droite),
    // hors de la barre du bas, à 40 px des bords.
    private static SafeArea MapClickArea(ScreenRect c) =>
        new(c.X + 40, c.Y + 40, c.X + (int)(c.Width * 0.80), c.Y + (int)(c.Height * 0.88));

    // Zone de la barre du bas de la carte, en pixels de l'image du jeu (mesurée sur la capture du 16/11 : x 30-69 %, y 91-97,5 %).
    private static ScreenRect MapBarZone(Frame f) => WorldMapZones.BarZone(f);

    private async Task<string?> ReadBarTextAsync()
    {
        if (_ocr is null)
        {
            return null;
        }
        var frame = await Task.Run(CaptureGameNow);
        if (frame is null)
        {
            return null;
        }
        foreach (var threshold in new[] { 140, 110, 170 })
        {
            var text = await _ocr.ReadAsync(frame, MapBarZone(frame), TextStyle.DarkText, threshold);
            if (MapScale.ParseMouseCoordinates(text) is not null || WorldMapZones.SaysSetDestination(text))
            {
                return text;
            }
        }
        return "";
    }

    // Barre pas encore redessinée, ou une lecture ratée : trois images avant d'abandonner le trajet.
    private async Task<(int A, int B)?> ReadMouseCoordinatesAsync()
    {
        for (var i = 0; ; i++)
        {
            if (MapScale.ParseMouseCoordinates(await ReadBarTextAsync()) is { } read)
            {
                return read;
            }
            if (i == 2)
            {
                return null;
            }
            await Task.Delay(300);
        }
    }

    // Ouvre la grande carte avec la touche ; vrai si « Set destination » est lu dans la barre du bas.
    private async Task<string?> OpenMapAsync(ushort key)
    {
        _mapOpenByBot = false;
        // v0.5.27 : la touche est un interrupteur. Pas de touche tant que la précédente n'a pas montré son effet, ni sans voir le jeu
        // (carte fermée) sur une image neuve : sinon elle pourrait refermer une carte ouverte en retard.
        // Image prise juste avant chaque contrôle, hors du fil de l'interface (relecture du 24/12).
        var fresh = MapCloser.See(await Task.Run(CaptureGameNow));
        var keyWait = await ActionReadiness.WaitAsync(() => _mapKeyWait = _mapKey.WhyNot(MapSight.Fermee, fresh, DateTime.Now),
            MapKeyOwner.KeyLostAfter + MapKeyOwner.Settle, TimeSpan.FromMilliseconds(500), () => _travelStop, null, async () =>
            {
                await CloseStrayMapAsync();
                fresh = MapCloser.See(await Task.Run(CaptureGameNow));
            });
        _mapKeyWait = null;
        if (keyWait is { } wait)
        {
            _log.Info(TravelLog, $"Carte pas ouverte pour l'instant : {wait}.");
            return null;
        }
        _travelMapAllowedUntil = DateTime.Now.AddSeconds(30);
        var pressed = await ActAsync(() => _actions.PressAsync("Déplacement : ouvrir la carte", key));
        if (pressed.Outcome != ActionOutcome.Refuse)
        {
            // Partie, ou peut-être partie (geste interrompu) : annoncée au responsable de la touche.
            _mapKey.Pressed(MapSight.Fermee, DateTime.Now);
        }
        if (!pressed.Done)
        {
            _travelMapAllowedUntil = DateTime.MinValue;
            _log.Info(TravelLog, $"Arrêt : carte pas ouverte ({pressed.Detail}).");
            return null;
        }
        var (outcome, text, sight) = await MapOpener.WaitAsync(async () =>
        {
            var bar = await ReadBarTextAsync();
            var seen = MapCloser.See(await Task.Run(CaptureGameNow));
            _mapKey.Saw(seen, DateTime.Now);
            return (bar, seen);
        });
        if (outcome == MapOpenOutcome.ARefermer)
        {
            _log.Alerte(TravelLog, $"Carte vue mais barre illisible (« {text} ») : même touche pour la refermer.");
            await SaveTravelCaptureAsync("carte-barre-illisible");
            await CloseMapAsync(key, false);
            return null;
        }
        if (outcome == MapOpenOutcome.RienOuvert)
        {
            // Rien d'ouvert : ne pas rappuyer (un second appui ouvrirait la carte pour rien). Écran incertain : si elle apparaît plus
            // tard, elle sera refermée avant le geste suivant.
            // Le responsable de la touche attend son effet : si la carte s'ouvre en retard, elle est vue puis refermée (CloseStrayMapAsync).
            _travelMapAllowedUntil = DateTime.MinValue;
            _log.Alerte(TravelLog, $"Carte non ouverte par la touche 0x{key:X2} (barre lue : « {text} », {(sight == MapSight.Fermee ? "jeu toujours affiché" : "écran pas reconnu")}) : rien rappuyé.");
            // v0.4.34 : image gardée pour comprendre (carte fermée ? autre écran ?).
            await SaveTravelCaptureAsync("carte-non-ouverte");
            return null;
        }
        _mapOpenByBot = true;
        _log.Detail(TravelLog, $"Carte ouverte, barre : « {text} ».");
        return text;
    }

    // v0.5.27 : le seul responsable de la touche de la carte (ouverture, fermeture, touche à l'aveugle, carte oubliée).
    private readonly MapKeyOwner _mapKey = new();

    private static MapSight SightOf(GameScreen? screen) => screen switch
    {
        GameScreen.Carte => MapSight.Ouverte,
        GameScreen.EnJeu => MapSight.Fermee,
        _ => MapSight.Incertaine,
    };

    // Referme la carte, preuve à l'écran (MapCloser). Jamais d'arrêt : sans preuve, ScreenGate refuse déjà tous les gestes, et la carte est
    // refermée plus tard (CloseStrayMapAsync), ou l'attente d'une relance prend la suite.
    private async Task CloseMapAsync(ushort key, bool afterClick)
    {
        // Une seule fermeture à la fois (F8, relance ou geste abandonné pendant une autre) : deux séries de touches la rouvriraient.
        if (_closingMap is not { IsCompleted: false })
        {
            _closingMap = CloseMapOnceAsync(key, afterClick);
        }
        await _closingMap;
    }

    private Task<MapCloseResult>? _closingMap;

    private async Task<MapCloseResult> CloseMapOnceAsync(ushort key, bool afterClick)
    {
        // Un peu plus que MapCloser.Max : la limite de gestes par minute peut faire attendre.
        _travelMapAllowedUntil = DateTime.Now.AddSeconds(60);
        var end = await MapCloser.CloseAsync(new MapCloseTools
        {
            Look = async () => MapCloser.See(await Task.Run(CaptureGameNow)),
            Owner = _mapKey,
            Now = () => DateTime.Now,
            WhyNot = _actions.WhyNot,
            Press = async () =>
            {
                var r = await _actions.PressAsync("Déplacement : fermer la carte", key);
                return (r.Outcome != ActionOutcome.Refuse, r.Detail);
            },
            Down = CharacterIsDown,
            Stopping = () => _stopping,
            IsFinal = ActionReadiness.IsFinal,
            // Toutes les fermetures suivent une carte vue ouverte (par le bot ou à l'écran) : touche à l'aveugle permise.
            PressBlind = async () =>
            {
                var r = await _actions.PressMapBlindAsync("Déplacement : fermer la carte à l'aveugle (écran lu « jeu sans ses barres »)", key);
                return (r.Outcome != ActionOutcome.Refuse, r.Detail);
            },
            HudHidden = () => DateTime.Now - _lastReadingAt <= ScreenGate.MaxAge && _lastReading?.Screen == GameScreen.InterfaceCachee,
        });
        _mapOpenByBot = false;
        // Pas prouvée fermée : plus aucun geste permis sur la carte, un clic au sol y donnerait une destination.
        _travelMapAllowedUntil = end.AllowedUntil(DateTime.Now);
        switch (end.End)
        {
            case MapCloseEnd.Fermee:
                _log.Detail(TravelLog, $"Carte refermée {(afterClick ? "après le clic" : "sans clic")} ({end.Detail}, {end.Keys} touche(s)).");
                break;
            case MapCloseEnd.ATerre:
                _log.Alerte(TravelLog, "Personnage à terre, carte peut-être restée ouverte : à refermer une fois relevé.");
                break;
            default:
                _log.Alerte(TravelLog, $"Carte peut-être restée ouverte ({end.Detail}, {end.Keys} touche(s)) : aucun geste tant que le jeu n'est pas revenu, nouvel essai plus tard.");
                await SaveTravelCaptureAsync("carte-pas-refermee");
                break;
        }
        return end;
    }

    // Attente de l'effet de la dernière touche de la carte : comme un écran qui refuse les gestes, ce temps ne compte pas dans le
    // délai d'un geste (ScreenRefusalNow).
    private volatile string? _mapKeyWait;

    // Raison d'attendre avant la touche d'ouverture, d'après la dernière lecture de l'écran (OpenMapAsync revérifie sur une image neuve).
    private string? MapKeyWait()
    {
        var readAt = _lastReadingAt;
        return DateTime.Now - readAt > ScreenGate.MaxAge ? null : _mapKey.WhyNot(MapSight.Fermee, SightOf(_lastReading?.Screen), readAt);
    }

    // Avant un geste, et pendant l'attente d'une relance : carte laissée ouverte par le bot, refermée si l'écran la montre vraiment.
    private async Task CloseStrayMapAsync()
    {
        if (_mapOpenByBot || _stopping || _actions.IsHalted || _closingMap is { IsCompleted: false })
        {
            return;
        }
        // Heure de la lecture, pas l'heure actuelle : une lecture d'avant la dernière touche ne doit pas passer pour une preuve.
        var readAt = _lastReadingAt;
        var sight = DateTime.Now - readAt > ScreenGate.MaxAge ? MapSight.Incertaine : SightOf(_lastReading?.Screen);
        if (_mapKey.ShouldCloseStray(readAt, LastJulienInput, sight, _mapOpenByBot))
        {
            _log.Info(TravelLog, "Grande carte ouverte par le bot et encore à l'écran : le bot la referme.");
            await CloseMapAsync(GameKeys.MapKey, afterClick: false);
        }
    }

    // Trois lectures : centre, 200 px à droite, 200 px en bas → échelle et ordre des nombres.
    private async Task<MapScale?> CalibrateAsync(string bar, double maxCellsPerPixel = MapScale.MaxCellsPerPixel)
    {
        if (CurrentGame() is not { } game)
        {
            return null;
        }
        var c = GameWindowLocator.GetClientArea(game.Handle);
        var area = MapClickArea(c);
        var cx = c.X + c.Width / 2;
        var cy = c.Y + c.Height / 2;
        var reads = new List<(int A, int B)>();
        foreach (var (x, y) in new[] { (cx, cy), (cx + CalibrationStep, cy), (cx, cy + CalibrationStep) })
        {
            if (!await MouseAsync("Déplacement : souris pour mesurer la carte", x, y, area))
            {
                return null;
            }
            await Task.Delay(150);
            if (await ReadMouseCoordinatesAsync() is not { } read)
            {
                _log.Alerte(TravelLog, "Arrêt : barre de la carte illisible (coordonnées sous la souris).");
                await SaveTravelCaptureAsync("barre-illisible");
                return null;
            }
            reads.Add(read);
        }
        var (scale, refusal) = MapScale.Calibrate(reads[0], reads[1], reads[2], cx, cy, CalibrationStep, CalibrationStep, _lastSnapshot?.Position, maxCellsPerPixel);
        // v0.4.55 (P18) : la barre donne aussi la région sous la souris ; notée seulement (bar = barre lue à l'ouverture).
        if (MapScale.ParseMouseRegion(bar) is { } region)
        {
            _log.Detail(TravelLog, $"Région sous la souris : {region.Name} (R{region.Number}).");
        }
        _log.Info(TravelLog, $"Mesure de la carte : centre ({reads[0].A}, {reads[0].B}), à droite ({reads[1].A}, {reads[1].B}), en bas ({reads[2].A}, {reads[2].B}) → "
            + (scale is { } s ? $"ordre {(s.FirstIsNorth ? "(N, E)" : "(E, N)")}, {s.CellsPerPixelX:0.000} case/pixel." : $"refus : {refusal}."));
        return scale;
    }

    // v0.4.36 : règle le zoom de la grande carte à la molette pour que la cible tombe à ~180 pixels du personnage
    // (assez loin de son icône, assez de pixels par case). Le sens de la molette est mesuré, pas supposé.
    private async Task<MapScale?> ZoomForAsync(MapScale scale, double distance, int cx, int cy, SafeArea area)
    {
        // Rapport d'un cran de molette : le dernier mesuré (≈ 0,82 dans les essais), corrigé à chaque tour (26/12 : un tour d'essai de moins).
        var factor = _zoomPerNotch;
        for (var round = 0; round < 4 && !MapScale.ScaleFits(scale.CellsPerPixel, distance); round++)
        {
            var wanted = MapScale.WantedScale(distance);
            var notches = MapScale.NotchesFor(scale.CellsPerPixel, wanted, factor);
            if (notches == 0)
            {
                break;
            }
            if (!await MouseAsync("Déplacement : souris au centre pour zoomer", cx, cy, area))
            {
                return null;
            }
            var scrolled = await ActAsync(() => _actions.ScrollAsync("Déplacement : zoom de la carte", notches));
            if (!scrolled.Done)
            {
                _log.Info(TravelLog, $"Arrêt : zoom pas fait ({scrolled.Detail}).");
                return null;
            }
            await Task.Delay(450);
            if (await CalibrateAsync("", ZoomableCellsPerPixel) is not { } next)
            {
                return null;
            }
            var perNotch = Math.Pow(next.CellsPerPixel / scale.CellsPerPixel, 1.0 / notches);
            _log.Detail(TravelLog, $"Zoom : {notches:+#;-#} cran(s), {scale.CellsPerPixel:0.000} → {next.CellsPerPixel:0.000} case/pixel (×{perNotch:0.00} par cran vers le haut).");
            scale = next;
            if (Math.Abs(perNotch - 1) < 0.02)
            {
                _log.Info(TravelLog, "Zoom de la carte au bout : il ne change plus.");
                break;
            }
            factor = perNotch;
            if (perNotch is > 0.5 and < 0.95)
            {
                _zoomPerNotch = perNotch;
            }
        }
        var pixels = distance / scale.CellsPerPixel;
        if (scale.CellsPerPixel > MapScale.MaxAimCellsPerPixel)
        {
            _log.Info(TravelLog, $"Arrêt : carte encore trop dézoomée ({scale.CellsPerPixel:0.00} case/pixel) : visée trop grossière, rien cliqué.");
            return null;
        }
        if (pixels < MinTargetPixelsToClick)
        {
            _log.Info(TravelLog, $"Arrêt : cible à {pixels:0} pixels du personnage seulement (trajet de {distance:0.0} case(s)) : trop près de son icône, rien cliqué.");
            return null;
        }
        _log.Info(TravelLog, $"Zoom retenu : {scale.CellsPerPixel:0.000} case/pixel, cible à {pixels:0} pixels du personnage.");
        return scale;
    }

    // v0.4.37 : les mouvements « pour mesurer » (sans clic) ne comptent pas dans la limite de 20 gestes par minute.
    private async Task<bool> MouseAsync(string label, int x, int y, SafeArea area)
    {
        var counted = !label.Contains("mesurer", StringComparison.Ordinal);
        var moved = await ActAsync(() => _actions.MoveAsync(label, x, y, area, _travelMouse, counted));
        if (!moved.Done)
        {
            _log.Info(TravelLog, $"Arrêt : souris pas déplacée ({moved.Detail}).");
        }
        return moved.Done;
    }

    // Une action du contrôleur ; si seule la limite par minute bloque, attend (60 s au plus : après une fuite, ses gestes comptent encore).
    private async Task<ActionResult> ActAsync(Func<Task<ActionResult>> act)
    {
        for (var i = 0; ; i++)
        {
            if (_mapOpenByBot)
            {
                _travelMapAllowedUntil = DateTime.Now.AddSeconds(30);
            }
            var result = await act();
            if (result.Done || i >= 60 || !result.Detail.Contains("actions dans la minute", StringComparison.Ordinal))
            {
                return result;
            }
            await Task.Delay(1000);
        }
    }

    // Départ confirmé dans les 3 s : position qui se rapproche de la cible ou destination du serveur plus proche.
    private async Task<bool> WaitDepartureAsync(double east, double north, Server.World.ServerPosition start)
    {
        var startLeft = Distance(start.ScreenEast, start.ScreenNorth, east, north);
        for (var i = 0; i < 6; i++)
        {
            await Task.Delay(500);
            var s = _serverReader?.Snapshot();
            if (s?.Position is not { } p)
            {
                continue;
            }
            var left = Distance(p.ScreenEast, p.ScreenNorth, east, north);
            var dest = s.Destination is { } d ? Distance(d.ScreenEast, d.ScreenNorth, east, north) : (double?)null;
            if (left < startLeft - 0.3 || (dest is { } dl && dl < startLeft - 0.5) || s.Walking == true)
            {
                _log.Info(TravelLog, $"Départ confirmé : destination du serveur {(s.Destination is { } dd ? dd.ScreenText : "—")} (écart avec la cible : {(dest is { } x ? $"{x:0.0}" : "—")} case), marche {(s.Walking == true ? "oui" : "non")}.");
                return true;
            }
        }
        return false;
    }

    private static double Distance(double e1, double n1, double e2, double n2) => Math.Sqrt((e1 - e2) * (e1 - e2) + (n1 - n2) * (n1 - n2));

    // Suivi de la marche (toutes les 500 ms) jusqu'à l'arrivée ou un arrêt.
    private async Task<bool> FollowAsync(double east, double north, Server.World.ServerPosition start, bool flee, int? detourSteps = null)
    {
        var distance = Distance(start.ScreenEast, start.ScreenNorth, east, north);
        var guard = new TravelGuard(east, north, Math.Max(distance, detourSteps ?? 0), DateTime.Now, winding: detourSteps is not null);
        var destinations = new HashSet<string>();
        var began = DateTime.Now;
        while (true)
        {
            await Task.Delay(500);
            if (_travelStop)
            {
                _log.Info(TravelLog, "Déplacement arrêté (demande). Le personnage peut finir son pas en cours.");
                TravelStatusText.Text = "Arrêté.";
                return false;
            }
            var s = _serverReader?.Snapshot();
            if (s?.Position is not { } p)
            {
                continue;
            }
            if (s.Destination is { } d)
            {
                destinations.Add(d.ScreenText);
            }
            var state = guard.Update(DateTime.Now, p.ScreenEast, p.ScreenNorth, s.Health, _serverReader?.LastUpdate ?? DateTime.MinValue,
                s.ClimateDamage, s.MaxHealth);
            switch (state)
            {
                case TravelState.EnRoute:
                    continue;
                case TravelState.Arrive:
                    var seconds = (DateTime.Now - began).TotalSeconds;
                    _log.Info(TravelLog, $"Arrivé : {guard.Detail}, {p.ScreenText}, en {seconds:0.0} s ({distance / Math.Max(0.1, seconds):0.00} case/s), {destinations.Count} destination(s) différente(s) vue(s) sur le serveur.");
                    TravelStatusText.Text = $"Arrivé ({p.ScreenText}).";
                    return true;
                // Le jeu s'arrête à la case accessible la plus proche du but : à 3 cases ou moins, c'est une arrivée.
                case TravelState.Bloque when s.Walking == false && Distance(p.ScreenEast, p.ScreenNorth, east, north) <= 3:
                    _log.Info(TravelLog, $"Arrivé au plus près : le jeu s'est arrêté à {Distance(p.ScreenEast, p.ScreenNorth, east, north):0.0} cases du but ({p.ScreenText}).");
                    TravelStatusText.Text = $"Arrivé au plus près ({p.ScreenText}).";
                    return true;
                // Pendant le cycle complet, le moteur fuit lui-même (DangerRecovery) : la carte ouverte ici le bloquerait.
                case TravelState.Danger when !flee && EngineBusy && _lastTaskCycle:
                    _log.Alerte(TravelLog, $"Danger : {guard.Detail}. Trajet arrêté, le moteur fuit.");
                    TravelStatusText.Text = "Arrêté : danger.";
                    return false;
                case TravelState.Danger when !flee:
                    _log.Alerte(TravelLog, $"Danger : {guard.Detail}. Sprint et fuite à l'opposé.");
                    using (_actions.AllowFleeRate())
                    {
                        await SprintToFleeAsync("Déplacement");
                        var (fe, fn) = TravelGuard.FleePoint(p.ScreenEast, p.ScreenNorth, east, north);
                        await TravelToAsync(fe, fn, flee: true);
                    }
                    _log.Info(TravelLog, "Après la fuite : arrêt, le bot ne reprend pas le trajet tout seul (v0.4.29).");
                    TravelStatusText.Text = "Arrêté après une fuite.";
                    return false;
                case TravelState.ATerre:
                    _log.Alerte(TravelLog, "À terre (vie à 0) : arrêt du trajet, recherche du bouton « Get Up » (jamais « Go Home »).");
                    // Pendant le cycle, le module danger s'en charge : deux recherches en même temps se gêneraient.
                    if (!CycleRunning)
                    {
                        await GetUpAsync();
                    }
                    TravelStatusText.Text = "Arrêté : personnage à terre.";
                    return false;
                default:
                    _log.Alerte(TravelLog, $"Arrêt : {guard.Detail}.");
                    TravelStatusText.Text = $"Arrêté : {guard.Detail}.";
                    return false;
            }
        }
    }

    // Fenêtre « à terre » : clic seulement sur « Get Up », et seulement si « Go Home » est lu ailleurs (GetUpChooser).
    // v0.5.11 (danger) : vrai = relevé sur place, prouvé sur le serveur (vie > 0, position qui n'a pas sauté).
    private async Task<bool> GetUpAsync()
    {
        var before = _serverReader?.Snapshot()?.Position;
        for (var i = 0; i < 20; i++)
        {
            await Task.Delay(1000);
            // Déjà debout (preuve arrivée en retard, ou relevé par Julien) : ne pas chercher un bouton qui n'est plus là.
            if (Upright(before) is { } upright)
            {
                return upright && await CloseMapLeftOpenAsync();
            }
            if (_ocr is null || CurrentGame() is not { } game)
            {
                break;
            }
            var frame = await Task.Run(CaptureGameNow);
            if (frame is null)
            {
                continue;
            }
            var zone = new ScreenRect(frame.Width / 4, frame.Height / 4, frame.Width / 2, frame.Height / 2);
            var lines = new List<GetUpChooser.Word>();
            foreach (var style in new[] { TextStyle.BrightText, TextStyle.DarkText })
            {
                foreach (var (text, box) in await _ocr.ReadLinesAsync(frame, zone, style, 140))
                {
                    lines.Add(new GetUpChooser.Word(text, box.X, box.Y, box.Width, box.Height));
                }
                if (GetUpChooser.Choose(lines) is not null)
                {
                    break;
                }
                lines.Clear();
            }
            if (GetUpChooser.Choose(lines) is not { } at)
            {
                continue;
            }
            await SaveTravelCaptureAsync("a-terre");
            var c = GameWindowLocator.GetClientArea(game.Handle);
            var x = frame.Source.X + at.X;
            var y = frame.Source.Y + at.Y;
            var area = new SafeArea(c.X + c.Width / 4, c.Y + c.Height / 4, c.X + c.Width * 3 / 4, c.Y + c.Height * 3 / 4);
            var clicked = await ActAsync(() => _actions.ClickGetUpAsync("Déplacement : Get Up", x, y, area, _travelMouse,
                () => CharacterIsDown() ? null : "le personnage n'est plus à terre"));
            _log.Info(TravelLog, $"Clic sur « Get Up » en ({x}, {y}) : {clicked.Detail}.");
            for (var wait = 0; wait < 10; wait++)
            {
                await Task.Delay(500);
                if (Upright(before) is { } up)
                {
                    return up && await CloseMapLeftOpenAsync();
                }
            }
        }
        _log.Alerte(TravelLog, "« Get Up » pas reconnu avec certitude : rien cliqué. Relevez le personnage vous-même (Get Up, pas Go Home).");
        await SaveTravelCaptureAsync("a-terre-non-reconnu");
        return false;
    }

    // Vrai = debout au même endroit (serveur) ; faux = position qui a sauté, tout est arrêté ; null = encore à terre ou pas lu.
    private bool? Upright(Server.World.ServerPosition? before)
    {
        if (_serverReader?.Snapshot() is not { Position: { } p } s || before is not { } b)
        {
            return null;
        }
        if (s.Health is not > 0 || Engine.DangerWatch.IsDown(s))
        {
            return null;
        }
        if (p.ScreenDistanceTo(b) >= 3)
        {
            _actions.Halt("position qui a sauté après Get Up : Go Home cliqué par erreur ?");
            _log.Alerte(TravelLog, "Alerte : la position a sauté pendant la mort (Go Home par erreur ?). Tout est arrêté.");
            return false;
        }
        _log.Info(TravelLog, "Relevé sur place (Get Up). Le cargo tombé reste au sol.");
        return true;
    }

    // Mort pendant que la grande carte était ouverte : elle est refermée maintenant, sinon tous les gestes seraient refusés.
    private async Task<bool> CloseMapLeftOpenAsync()
    {
        // D'abord voile parti et serveur à jour : avant, la touche serait refusée et la carte assombrie pas reconnue.
        _travelMapAllowedUntil = DateTime.Now.AddSeconds(25);
        var notReady = await ActionReadiness.WaitAsync(_actions.WhyNot, TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(500), CharacterIsDown);
        var frame = notReady is null ? await Task.Run(CaptureGameNow) : null;
        if (frame is not null && GameWindows.IsWorldMap(frame))
        {
            await CloseMapAsync(GameKeys.MapKey, afterClick: false);
            return true;
        }
        _travelMapAllowedUntil = DateTime.MinValue;
        if (notReady is not null)
        {
            _log.Info(TravelLog, $"Relevé, mais écran pas encore prêt ({notReady}) : grande carte pas contrôlée.");
        }
        return true;
    }

    // Capture de la fenêtre du jeu seulement (jamais l'écran entier), dans images/analyse/ si le dépôt est trouvé.
    private async Task<string?> SaveTravelCaptureAsync(string step)
    {
        var frame = await Task.Run(CaptureGameNow);
        if (frame is null)
        {
            return null;
        }
        var folder = TravelCaptureFolder();
        // Nom daté du jour (plus de date en dur), plafond commun : le dossier n'est plus relu à chaque image.
        var name = $"{DateTime.Now:yyyyMMdd}_essai-deplacement_{step}_{DateTime.Now:HHmmss-fff}.png";
        try
        {
            var path = await SaveCappedPngAsync(frame, folder, name, "*_essai-deplacement_*.png");
            _log.Detail(TravelLog, $"Capture : {Path.GetFileName(path)}.");
            return path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string TravelCaptureFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "images", "analyse");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }
        return Path.Combine(AppContext.BaseDirectory, "captures-essai", "deplacement");
    }
}

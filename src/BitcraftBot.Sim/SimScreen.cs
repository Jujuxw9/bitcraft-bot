using BitcraftBot.Engine;
using BitcraftBot.Input.Actions;
using BitcraftBot.Perception.Screen;

namespace BitcraftBot.Sim;

// 24/12 : l'écran du jeu dans les nuits simulées. Avant, l'écran était toujours bien lu et la grande carte toujours ouverte et
// refermée du premier coup : l'essai du 24/12 à 1 h s'est pourtant arrêté là (carte zoomée prise pour « jeu sans ses barres »).
// Ici, les VRAIES règles d'écran du bot sont jouées (ScreenGate, ActionReadiness, MapOpener, MapCloser, MapKeyOwner), dans l'ordre de
// la fenêtre (MainWindow.Travel.cs, MainWindow.FirstHit.cs) ; seul le jeu est simulé, avec des pannes tirées au hasard par la graine.
// Toutes les fréquences sont INVENTÉES (aucune mesurée) : SimConfig, « pannes d'écran ».
public sealed class SimScreen
{
    private readonly SimWorld _world;
    private readonly SimConfig _cfg;
    private readonly Func<TimeSpan, CancellationToken, Task> _wait;
    private readonly Random _rng;

    // Vrai état de la grande carte, et ses changements à venir (touche vue en retard).
    private bool _mapOpen;
    private readonly List<(DateTimeOffset At, bool Open)> _history = [];
    private readonly List<(DateTimeOffset At, bool Open)> _pending = [];

    // Carte ouverte par le bot pour un trajet (MapAllowed de ScreenGate), jusqu'à cette heure.
    private bool _mapByBot;
    private DateTimeOffset _mapAllowedUntil = DateTimeOffset.MinValue;
    // v0.5.27 : le seul responsable de la touche de la carte, comme dans la fenêtre (MapKeyOwner).
    private readonly MapKeyOwner _key = new();

    // Écran mal lu (pris pour un autre) jusqu'à cette heure.
    private DateTimeOffset _misreadUntil = DateTimeOffset.MinValue;
    private GameScreen _misreadAs = GameScreen.Inconnu;

    // Mal lu parce que la carte est zoomée : sans carte à l'écran, plus rien à mal lire (le jeu montre ses barres).
    private bool _zoomMisread;

    // Jeu ralenti : gestes et marche plus lents.
    private DateTimeOffset _slowUntil = DateTimeOffset.MinValue;
    private double _slowFactor = 1;

    public SimScreen(SimWorld world, SimConfig cfg, Func<TimeSpan, CancellationToken, Task> wait)
    {
        _world = world;
        _cfg = cfg;
        _wait = wait;
        _rng = new Random(unchecked(cfg.Seed * 977 + 3));
    }

    public bool On => _cfg.ScreenFaults;

    // Écran joué (pannes au hasard, ou panne forcée par un test).
    private bool Active => On || ForcedZoomMisreadSeconds is not null;

    public bool MapOpen => _mapOpen;

    // Pour les tests : touches de la carte annoncées au responsable.
    public int MapKeys => _key.Presses;

    // Ralentissement en cours (1 = normal).
    public double Slow => _world.Now < _slowUntil ? _slowFactor : 1;

    // Tests (rejeu de l'essai du 24/12) : forcer la panne voulue.
    public double? ForcedZoomMisreadSeconds { get; set; }

    // Nombre de tronçons touchés par la panne forcée (essai du 24/12 : le premier).
    public int ForcedZoomMisreadLegs { get; set; } = 1;

    private void Note(string kind, string what) => _world.Tally.Events.Add((_world.Now, kind, what));

    private bool Chance(double p) => p > 0 && _rng.NextDouble() < p;

    private TimeSpan Seconds(double min, double max) => TimeSpan.FromSeconds(min + _rng.NextDouble() * Math.Max(0, max - min));

    // Pannes tirées à chaque pas du monde (SimWorld.InjectFaults), seulement quand le bot tourne et le personnage en jeu.
    public void Tick(double sec)
    {
        ApplyPending();
        if (!On)
        {
            return;
        }
        if (_world.Now >= _misreadUntil && Roll(_cfg.ScreenMisreadPerHour, sec))
        {
            Misread(Seconds(1, _cfg.ScreenMisreadMaxSeconds), "écran mal lu");
        }
        if (_world.Now >= _slowUntil && Roll(_cfg.SlowGamePerHour, sec))
        {
            _slowUntil = _world.Now + Seconds(120, 600);
            _slowFactor = 1.5 + _rng.NextDouble() * 1.5;
            Note("écran : jeu ralenti", $"gestes et marche {_slowFactor:0.0} fois plus lents pendant {(_slowUntil - _world.Now).TotalMinutes:0} min");
        }
        if (_world.UnknownWindow is null && !_mapOpen && Roll(_cfg.SurpriseMapPerHour, sec))
        {
            // Carte ouverte sans le bot (touche perdue d'un geste d'avant, clic de trop) : ni le bot ni MapKeyOwner ne la ferment ; seule
            // l'Échap de l'attente d'une relance le peut, comme une fenêtre inconnue.
            _world.UnknownWindow = SurpriseMap;
            Note("écran : carte ouverte par surprise", "grande carte à l'écran sans que le bot l'ait ouverte");
        }
    }

    public const string SurpriseMap = "grande carte ouverte par surprise";

    private bool Roll(double perHour, double sec) => perHour > 0 && _rng.NextDouble() < perHour * sec / 3600;

    private void Misread(TimeSpan length, string kind)
    {
        GameScreen[] wrong = [GameScreen.InterfaceCachee, GameScreen.Inconnu, GameScreen.Couvert, GameScreen.Chargement];
        _misreadAs = wrong[_rng.Next(wrong.Length)];
        // Lecture fausse ordinaire : elle ne finit pas quand la carte se ferme (relecture du 24/12).
        _zoomMisread = false;
        _misreadUntil = _world.Now + length;
        Note($"écran : {kind}", $"lu « {GameScreens.French(_misreadAs)} » pendant {length.TotalSeconds:0} s");
    }

    private void ApplyPending()
    {
        foreach (var p in _pending.Where(p => p.At <= _world.Now).OrderBy(p => p.At).ToList())
        {
            SetMap(p.Open);
        }
        _pending.RemoveAll(p => p.At <= _world.Now);
    }

    private void SetMap(bool open)
    {
        if (_mapOpen == open)
        {
            return;
        }
        _mapOpen = open;
        if (!open && _zoomMisread)
        {
            _zoomMisread = false;
            _misreadUntil = DateTimeOffset.MinValue;
        }
        _history.Add((_world.Now, open));
        if (_history.Count > 20)
        {
            _history.RemoveAt(0);
        }
    }

    // Carte telle qu'une image prise maintenant la montre : l'image peut dater un peu (lecture en retard).
    private bool MapAsSeen()
    {
        ApplyPending();
        if (!On || _cfg.ScreenReadLagMax <= 0)
        {
            return _mapOpen;
        }
        var at = _world.Now - TimeSpan.FromSeconds(_rng.NextDouble() * _cfg.ScreenReadLagMax);
        var seen = _mapOpen;
        foreach (var (when, open) in Enumerable.Reverse(_history))
        {
            if (when <= at)
            {
                break;
            }
            seen = !open;
        }
        return seen;
    }

    private bool Misreading => Active && _world.Now < _misreadUntil;

    // Lecture de l'écran, comme GameScreenClassifier une fois par seconde. Les fenêtres inconnues restent au monde (SafetyHalt).
    public ScreenReading Reading()
    {
        if (Misreading)
        {
            return new ScreenReading(_misreadAs, "simulé : mal lu");
        }
        return MapAsSeen() ? new ScreenReading(GameScreen.Carte, "simulé : carte") : new ScreenReading(GameScreen.EnJeu, "simulé : en jeu");
    }

    // MapCloser.See sur une image neuve : mal lu = incertain (ni barres du jeu, ni carte reconnue).
    public MapSight See()
    {
        var seen = Misreading ? MapSight.Incertaine : MapAsSeen() ? MapSight.Ouverte : MapSight.Fermee;
        // Comme la fenêtre : toute lecture renseigne le responsable de la touche.
        _key.Saw(seen, Clock);
        return seen;
    }

    private DateTime Clock => _world.Now.UtcDateTime;

    private bool _announce;

    // Attente de l'effet de la dernière touche de la carte (MapKeyOwner) : comme un écran qui refuse les gestes, ce temps ne compte
    // pas dans le délai d'un geste (sinon « geste trop long », écran extrême 75010).
    public string? KeyWait { get; private set; }

    // La vraie règle (ScreenGate) : raison de refuser un geste maintenant, ou null.
    public string? WhyNot()
    {
        if (!Active && !_mapOpen)
        {
            return null;
        }
        return ScreenGate.WhyNot(new GateInput
        {
            Reading = Reading(),
            MapAllowed = _world.Now < _mapAllowedUntil,
        });
    }

    // Touche de la carte : perdue, ou vue en retard ; refusée par ScreenGate.
    // checkScreen faux : touche à l'aveugle de MapCloser (ActionController.PressMapBlindAsync), l'écran ne compte pas.
    // from : état que la touche doit quitter (annoncé au responsable de la touche, même si le jeu l'avale).
    private (bool Sent, string Detail) PressMapKey(string what, MapSight from, bool checkScreen = true, bool blind = false)
    {
        if (checkScreen && WhyNot() is { } why)
        {
            return (false, $"{what} refusé : {why}");
        }
        _world.Touch();
        // MapCloser annonce lui-même ses touches (fermeture) ; ici, seulement l'ouverture et l'attente d'une relance.
        if (from == MapSight.Fermee || _announce)
        {
            _key.Pressed(from, Clock, blind);
        }
        if (On && Chance(_cfg.KeyLostChance))
        {
            Note("écran : touche de la carte sans effet", what);
            return (true, "envoyée");
        }
        var want = !(_pending.Count > 0 ? _pending[^1].Open : _mapOpen);
        var delay = On && _cfg.KeyDelayMax > 0 ? Seconds(0.3, _cfg.KeyDelayMax) * Slow : TimeSpan.Zero;
        if (delay <= TimeSpan.Zero)
        {
            SetMap(want);
        }
        else
        {
            _pending.Add((_world.Now + delay, want));
        }
        return (true, "envoyée");
    }

    private Func<TimeSpan, Task> Delay(CancellationToken token) => d => _wait(d * Slow, token);

    // Avant un geste (WaitGestureAsync) : carte laissée ouverte par le bot refermée si l'écran la montre, puis attente que le jeu
    // permette d'agir (60 s au plus, comme GestureWait). Null = permis.
    public async Task<string?> ReadyAsync(CancellationToken token, TimeSpan? max = null)
    {
        if (!Active && !_mapOpen)
        {
            return null;
        }
        await CloseStrayAsync(token);
        return await ActionReadiness.WaitAsync(WhyNot, max ?? TimeSpan.FromSeconds(60), TimeSpan.FromMilliseconds(500), null, Delay(token), () => CloseStrayAsync(token));
    }

    // MainWindow.Travel.cs CloseStrayMapAsync.
    public async Task CloseStrayAsync(CancellationToken token)
    {
        if (_mapByBot)
        {
            return;
        }
        if (_key.ShouldCloseStray(Clock, DateTime.MinValue, See(), _mapByBot))
        {
            Note("écran : carte oubliée refermée", "grande carte ouverte par le bot et encore à l'écran : le bot la referme");
            await CloseMapAsync(token);
        }
    }

    // MainWindow.Travel.cs CloseMapAsync : vraie fermeture (MapCloser), jamais d'arrêt.
    private async Task<MapCloseResult> CloseMapAsync(CancellationToken token)
    {
        _mapAllowedUntil = _world.Now + TimeSpan.FromSeconds(60);
        var end = await MapCloser.CloseAsync(new MapCloseTools
        {
            Look = () => Task.FromResult(See()),
            Owner = _key,
            Now = () => Clock,
            WhyNot = WhyNot,
            Press = () => Task.FromResult(PressMapKey("fermer la carte", MapSight.Ouverte)),
            PressBlind = () =>
            {
                Note("écran : touche de la carte à l'aveugle", "écran lu « jeu sans ses barres » après la carte ouverte par le bot");
                return Task.FromResult(PressMapKey("fermer la carte à l'aveugle", MapSight.Ouverte, checkScreen: false));
            },
            HudHidden = () => Reading().Screen == GameScreen.InterfaceCachee,
            Down = () => _world.Down,
            IsFinal = ActionReadiness.IsFinal,
            // Comme la fenêtre (Task.Delay) : une fermeture commencée va au bout, même si le moteur arrête le geste.
            Delay = Delay(CancellationToken.None),
        });
        _mapByBot = false;
        var until = end.AllowedUntil(_world.Now.UtcDateTime);
        _mapAllowedUntil = until == DateTime.MinValue ? DateTimeOffset.MinValue : _world.Now + (until - _world.Now.UtcDateTime);
        if (end.End != MapCloseEnd.Fermee)
        {
            Note("écran : carte peut-être restée ouverte", $"{end.Detail}, {end.Keys} touche(s) : aucun geste tant que le jeu n'est pas revenu");
        }
        return end;
    }

    // Texte de la barre du bas de la carte (lecteur de texte) : illisible au hasard.
    private string? Bar(bool seenOpen)
    {
        if (!seenOpen || Misreading)
        {
            return null;
        }
        if (Chance(_cfg.BarUnreadableChance))
        {
            Note("écran : texte illisible", "barre de la grande carte mal lue");
            return "Ke|dan (R1B) | (95?5, 68l8) 8";
        }
        return "Keldan (R18) | (9392, 6803) 8 Set destination O Zoom Pan Toggle Empire Grid";
    }

    // Un tronçon par la grande carte, dans l'ordre de la fenêtre (TravelToAsync, OpenMapAsync, CalibrateAsync, SetDestinationAsync,
    // CloseMapAsync, WaitDepartureAsync). Ok = ordre de marche accepté par le jeu ; sinon la raison, et si un clic est parti.
    public async Task<(bool Ok, bool WalkSent, string? Why)> MapLegAsync(CancellationToken token)
    {
        if (!Active)
        {
            return (true, true, null);
        }
        await CloseStrayAsync(token);
        // Comme la fenêtre (TravelToAsync) : attendre aussi que la dernière touche de la carte ait montré son effet (MapKeyOwner).
        string? Ready() => WhyNot() ?? (KeyWait = _key.WhyNot(MapSight.Fermee, See(), Clock));
        var notReady = await ActionReadiness.WaitAsync(Ready, MapKeyOwner.KeyLostAfter + MapKeyOwner.Settle, TimeSpan.FromMilliseconds(500), null, Delay(token), () => CloseStrayAsync(token));
        KeyWait = null;
        if (notReady is { } still)
        {
            return (false, false, $"pas parti : {still}");
        }
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            string? failed;
            try
            {
                failed = await SetDestinationAsync(token);
            }
            catch (OperationCanceledException) when (_mapByBot)
            {
                // Geste arrêté par le moteur, carte ouverte : la fenêtre la referme quand même (StopTravel puis CloseMapAsync).
                await CloseMapAsync(CancellationToken.None);
                throw;
            }
            if (failed is not null)
            {
                return (false, attempt > 1, failed);
            }
            if (!Chance(_cfg.ClickIgnoredChance))
            {
                return (true, true, null);
            }
            Note("écran : clic sans effet", "destination posée sur la carte, le personnage ne part pas");
            // Pas de départ en 3 s : nouvel essai (une fois).
            await Delay(token)(TimeSpan.FromSeconds(3));
        }
        return (false, true, "le jeu n'a pas accepté la destination (2 essais)");
    }

    // Null = destination posée ; sinon la raison (carte refermée ou laissée à MapKeyOwner).
    private async Task<string?> SetDestinationAsync(CancellationToken token)
    {
        var delay = Delay(token);
        _mapByBot = false;
        // Comme la fenêtre (OpenMapAsync) : pas de touche tant que la précédente n'a pas montré son effet, ni sans voir le jeu.
        var keyWait = await ActionReadiness.WaitAsync(() => KeyWait = _key.WhyNot(MapSight.Fermee, See(), Clock), MapKeyOwner.KeyLostAfter + MapKeyOwner.Settle, TimeSpan.FromMilliseconds(500), null, delay, () => CloseStrayAsync(token));
        KeyWait = null;
        if (keyWait is { } wait)
        {
            return $"carte pas ouverte pour l'instant ({wait})";
        }
        _mapAllowedUntil = _world.Now + TimeSpan.FromSeconds(30);
        var (sent, said) = PressMapKey("ouvrir la carte", MapSight.Fermee);
        if (!sent)
        {
            _mapAllowedUntil = DateTimeOffset.MinValue;
            return $"carte pas ouverte ({said})";
        }
        // Comme la fenêtre (OpenMapAsync, Task.Delay sans jeton) : l'attente de la carte va au bout même si le moteur arrête le geste.
        // Avant, un arrêt pendant cette attente laissait la carte ouverte sans que le bot la sache (graine toutes dur 74001) : faute du
        // simulateur, pas du bot (la fenêtre la referme ensuite dans SetDestinationAsync).
        var (outcome, text, sight) = await MapOpener.WaitAsync(() =>
        {
            var seen = See();
            return Task.FromResult((Bar(seen == MapSight.Ouverte), seen));
        }, Delay(CancellationToken.None));
        if (outcome == MapOpenOutcome.ARefermer)
        {
            _mapByBot = true;
            await CloseMapAsync(token);
            return $"carte vue mais barre illisible (« {text} »)";
        }
        if (outcome == MapOpenOutcome.RienOuvert)
        {
            _mapAllowedUntil = DateTimeOffset.MinValue;
            return $"carte non ouverte par la touche ({(sight == MapSight.Fermee ? "jeu toujours affiché" : "écran pas reconnu")})";
        }
        _mapByBot = true;
        // Mesure de l'échelle (3 lectures), zoom, nouvelle mesure, clic : chaque geste de souris passe par ScreenGate.
        foreach (var step in new[] { "mesure", "zoom", "mesure", "clic" })
        {
            if (step == "zoom")
            {
                var forced = ForcedZoomMisreadLegs > 0 ? ForcedZoomMisreadSeconds : null;
                if (forced is not null)
                {
                    ForcedZoomMisreadLegs--;
                }
                if (forced is { } f || Chance(_cfg.ZoomMisreadChance))
                {
                    // Essai du 24/12 : la carte zoomée montre du terrain partout et n'est plus reconnue.
                    _misreadAs = GameScreen.InterfaceCachee;
                    var length = forced is { } s ? TimeSpan.FromSeconds(s) : Seconds(2, _cfg.ScreenMisreadMaxSeconds * 3);
                    _misreadUntil = _world.Now + length;
                    _zoomMisread = true;
                    Note("écran : carte zoomée mal lue", $"lue « jeu sans ses barres » pendant {length.TotalSeconds:0} s (essai du 24/12)");
                }
            }
            var moves = step == "mesure" ? 3 : 1;
            for (var m = 0; m < moves; m++)
            {
                if (WhyNot() is { } refused)
                {
                    await CloseMapAsync(token);
                    return $"souris pas déplacée ({refused})";
                }
                await delay(TimeSpan.FromMilliseconds(600));
                if (step == "mesure" && !await ReadCoordinatesAsync(delay))
                {
                    await CloseMapAsync(token);
                    return "coordonnées de la souris illisibles";
                }
            }
        }
        await CloseMapAsync(token);
        return null;
    }

    // ReadMouseCoordinatesAsync : trois images avant d'abandonner.
    private async Task<bool> ReadCoordinatesAsync(Func<TimeSpan, Task> delay)
    {
        for (var i = 0; i < 3; i++)
        {
            if (!Misreading && MapAsSeen() && !Chance(_cfg.BarUnreadableChance))
            {
                return true;
            }
            await delay(TimeSpan.FromMilliseconds(300));
        }
        Note("écran : texte illisible", "coordonnées de la souris pas lues (3 images)");
        return false;
    }

    // Premier coup : caméra bouchée (arbre derrière un autre, rocher) ou mal tournée après W.
    public bool CameraBlocked()
    {
        if (On && Chance(_cfg.CameraBlockedChance))
        {
            Note("écran : caméra bouchée ou mal tournée", "contour vert pas vu après W");
            return true;
        }
        return false;
    }

    // Attente d'une relance (MainWindow.Restart.cs) : la carte laissée ouverte par le bot est refermée si elle est vue. Vrai = encore ouverte.
    public bool CloseStrayDuringWait()
    {
        ApplyPending();
        if (!_mapOpen)
        {
            return false;
        }
        // La fenêtre appelle CloseStrayMapAsync (vraie fermeture, MapCloser) ; ici une seule touche, annoncée au responsable.
        if (!_mapByBot && _key.ShouldCloseStray(Clock, DateTime.MinValue, See(), _mapByBot))
        {
            Note("écran : carte oubliée refermée", "pendant l'attente d'une relance");
            _mapAllowedUntil = _world.Now + TimeSpan.FromSeconds(60);
            _announce = true;
            PressMapKey("fermer la carte", MapSight.Ouverte);
            _announce = false;
        }
        return _mapOpen;
    }

    // Après une Échap ou une reconnexion, le jeu ferme ses fenêtres : la carte aussi.
    public void GameReset()
    {
        _pending.Clear();
        SetMap(false);
        _mapByBot = false;
        _mapAllowedUntil = DateTimeOffset.MinValue;
        _misreadUntil = DateTimeOffset.MinValue;
    }
}

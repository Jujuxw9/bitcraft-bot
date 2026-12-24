using System.Reflection;
using System.Text.RegularExpressions;
using BitcraftBot.Engine;
using BitcraftBot.Input.Actions;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Hud;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests;

// 24/12 : un tour complet du point de vue de l'écran, sur des images dessinées (aucune capture de Julien, dépôt public). Les vraies règles
// sont jouées : GameScreenClassifier, GameWindows, HudMarks, ScreenGate, VeilWatch, MapOpener, MapCloser, StrayMap, CycleRestart et
// ActionController. Seuls le jeu et l'horloge sont simulés.
public class ScreenTourTests
{
    private enum Shown { EnJeu, Carte, CarteZoomee, Sac, SansBarres, Voile }

    private static readonly Dictionary<Shown, Frame> Drawn = Enum.GetValues<Shown>().ToDictionary(s => s, Draw);

    // Repères du HUD (points blancs) lus dans le code du bot : jamais recopiés ici.
    private static IEnumerable<int> HudPoints(string field) =>
        (((string Name, int[] Points)[])typeof(HudMarks).GetField(field, BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!).SelectMany(m => m.Points);

    private static Frame Draw(Shown what)
    {
        const int w = 1920, h = 1080;
        var pixels = new byte[w * h * 4];
        void Set(int i, (int R, int G, int B) c) => (pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2], pixels[i * 4 + 3]) = ((byte)c.B, (byte)c.G, (byte)c.R, 255);
        void Fill(int x0, int y0, int x1, int y1, (int R, int G, int B) c)
        {
            for (var y = y0; y < y1; y++)
            {
                for (var x = x0; x < x1; x++)
                {
                    Set(y * w + x, c);
                }
            }
        }
        // Prairie ; carte dézoomée : gris uni ; carte zoomée : terrain partout (plus de gris).
        Fill(0, 0, w, h, what == Shown.Carte ? (45, 45, 45) : (84, 120, 60));
        if (what is Shown.Carte or Shown.CarteZoomee)
        {
            Fill(1603, 396, 1904, 446, (21, 86, 126));
            Fill(593, 996, 1335, 1048, (34, 33, 37));
            for (var d = 0; d < 28; d++)
            {
                Fill(1874 - (28 - d), 46 - d, 1874 + (28 - d), 46 + d + 1, (212, 203, 178));
            }
        }
        if (what == Shown.Sac)
        {
            Fill(500, 250, 1100, 700, (233, 223, 196));
        }
        if (what is Shown.EnJeu or Shown.Sac or Shown.Voile)
        {
            foreach (var p in HudPoints("Center").Concat(HudPoints("Edges")))
            {
                Set(p, (255, 255, 255));
            }
        }
        // Voile du jeu ; ses blancs sont mesurés vers 125 sur les captures (HudMarks).
        if (what == Shown.Voile)
        {
            for (var i = 0; i < pixels.Length; i += 4)
            {
                (pixels[i], pixels[i + 1], pixels[i + 2]) = ((byte)(pixels[i] * 0.2 + 34 * 0.8), (byte)(pixels[i + 1] * 0.2 + 27 * 0.8), (byte)(pixels[i + 2] * 0.2 + 29 * 0.8));
            }
            foreach (var p in HudPoints("Center").Concat(HudPoints("Edges")))
            {
                Set(p, (125, 125, 125));
            }
        }
        return new Frame { Pixels = pixels, Width = w, Height = h, CapturedAt = DateTime.UnixEpoch, Source = new ScreenRect(0, 0, w, h) };
    }

    // Sans lecteur de texte : ces écrans se reconnaissent à l'image seule.
    private static ScreenReading Classify(Frame frame) => new GameScreenClassifier(null!).ClassifyAsync(frame).GetAwaiter().GetResult();

    private static string? Gate(ScreenReading reading, Frame? frame, bool mapAllowed = false, bool depositWindows = false) => ScreenGate.WhyNot(new GateInput
    {
        Reading = reading,
        Windows = frame is null ? [] : GameWindows.Detect(frame),
        MapAllowed = mapAllowed,
        WindowAllowed = _ => depositWindows,
    });

    // ----- Le jeu simulé -----

    private sealed class Game : IInputDevice
    {
        private readonly List<(TimeSpan At, bool Open)> _changes = [];
        private bool _mapWanted;

        public Game(bool mapOpen)
        {
            MapOpen = _mapWanted = mapOpen;
            Actions = new ActionController(this, new ActionContext
            {
                GameWindow = () => new IntPtr(42),
                GameVisible = () => true,
                Now = () => DateTime.UnixEpoch + Clock,
                LastPhysicalKey = () => DateTime.MinValue,
                ScreenNotReady = () => Gate(Reading(), Frame(), mapAllowed: MapAllowed),
            }, new ActionOptions { MaxActionsPerMinute = 20 }, new Random(1), (_, t) => { t.ThrowIfCancellationRequested(); return Task.CompletedTask; });
        }

        public ActionController Actions { get; }
        public TimeSpan Clock { get; private set; }
        public bool MapOpen { get; private set; }
        public int Keys { get; private set; }
        public int KeysOutsideMap { get; private set; }
        public Func<int, TimeSpan> Lag { get; init; } = _ => TimeSpan.Zero;
        public Func<int, bool> Lost { get; init; } = _ => false;
        // Écran montré à la place du vrai (dialogue, image manquée…) ; null = le vrai.
        public Func<TimeSpan, (bool Hidden, Shown? Shown)> Mask { get; init; } = _ => (false, null);
        public bool MapAllowed { get; set; } = true;
        public bool Down { get; set; }

        public Frame? Frame() => Mask(Clock) switch
        {
            (true, null) => null,
            (true, { } s) => Drawn[s],
            _ => Drawn[MapOpen ? Shown.CarteZoomee : Shown.EnJeu],
        };

        private ScreenReading Reading() => Frame() is not { } f ? new(GameScreen.Inconnu, "image manquée")
            : ReferenceEquals(f, Drawn[Shown.SansBarres]) ? new(GameScreen.InterfaceCachee, "barres cachées") : Classify(f);

        public Task Wait(TimeSpan t)
        {
            Clock += t;
            foreach (var (_, open) in _changes.Where(c => c.At <= Clock).OrderBy(c => c.At))
            {
                MapOpen = open;
            }
            _changes.RemoveAll(c => c.At <= Clock);
            return Task.CompletedTask;
        }

        // blind : comme la fenêtre, touche à l'aveugle permise (carte vue ouverte par le bot).
        public MapCloseTools Tools(bool stopping = false, bool blind = false) => new()
        {
            PressBlind = blind ? async () =>
            {
                var r = await Actions.PressMapBlindAsync("Essai : fermer la carte à l'aveugle");
                return (r.Outcome != ActionOutcome.Refuse, r.Detail);
            } : null,
            HudHidden = () => Reading().Screen == GameScreen.InterfaceCachee,
            Look = () => Task.FromResult(MapCloser.See(Frame())),
            WhyNot = Actions.WhyNot,
            Press = async () =>
            {
                var r = await Actions.PressAsync("Essai : fermer la carte", GameKeys.MapKey);
                return (r.Outcome != ActionOutcome.Refuse, r.Detail);
            },
            Down = () => Down,
            Stopping = () => stopping,
            IsFinal = ActionReadiness.IsFinal,
            Delay = Wait,
        };

        public TimeSpan? FirstKeyAt { get; private set; }

        public void KeyDown(ushort scanCode)
        {
            FirstKeyAt ??= Clock;
            Keys++;
            KeysOutsideMap += MapOpen ? 0 : 1;
            if (!Lost(Keys))
            {
                _mapWanted = !_mapWanted;
                _changes.Add((Clock + Lag(Keys), _mapWanted));
            }
        }

        public void KeyUp(ushort scanCode) { }
        public (int X, int Y) CursorPosition() => (100, 100);
        public bool IsForeground(IntPtr window) => true;
        public void MoveTo(int x, int y) { }
        public void LeftDown() { }
        public void LeftUp() { }
    }

    private static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);

    // ----- Les écrans du tour -----

    [Fact]
    public void ChaqueEcranDuTourEstReconnuEtFiltre()
    {
        // Départ, prise du chariot, petite carte : en jeu, gestes permis.
        Assert.Equal(GameScreen.EnJeu, Classify(Drawn[Shown.EnJeu]).Screen);
        Assert.Null(Gate(Classify(Drawn[Shown.EnJeu]), Drawn[Shown.EnJeu]));
        // Grande carte, ouverte puis zoomée : gestes permis seulement si le bot l'a ouverte.
        foreach (var map in new[] { Shown.Carte, Shown.CarteZoomee })
        {
            Assert.Equal(GameScreen.Carte, Classify(Drawn[map]).Screen);
            Assert.NotNull(Gate(Classify(Drawn[map]), Drawn[map]));
            Assert.Null(Gate(Classify(Drawn[map]), Drawn[map], mapAllowed: true));
        }
        // Fenêtre inattendue : refus ; fenêtre du dépôt pendant le dépôt : permis.
        Assert.NotNull(Gate(Classify(Drawn[Shown.Sac]), Drawn[Shown.Sac]));
        Assert.Null(Gate(Classify(Drawn[Shown.Sac]), Drawn[Shown.Sac], depositWindows: true));
        // Écran de mort (texte sous le voile) : aucun geste ordinaire, même pendant un trajet ou un dépôt.
        Assert.Equal(HudSight.Veiled, HudMarks.Read(Drawn[Shown.Voile]).State);
        var dead = GameScreenClassifier.ClassifyVeiled("KNOCKED OUT Go Home Get Up", "voile");
        Assert.NotNull(Gate(dead, Drawn[Shown.Voile], mapAllowed: true, depositWindows: true));
    }

    // À chaque étape du tour, un écran mal reconnu pendant 9 s : tous les gestes refusés, aucun arrêt, puis le tour continue.
    [Theory]
    [InlineData(GameScreen.Inconnu)]
    [InlineData(GameScreen.InterfaceCachee)]
    [InlineData(GameScreen.Couvert)]
    [InlineData(GameScreen.Voile)]
    [InlineData(GameScreen.Chargement)]
    public void UnEcranMalReconnuFaitAttendreSansArreter(GameScreen misread)
    {
        var veil = new VeilWatch();
        foreach (var step in new[] { Shown.EnJeu, Shown.Carte, Shown.CarteZoomee, Shown.EnJeu, Shown.Sac, Shown.EnJeu })
        {
            for (var second = 0; second < VeilWatch.UnreadLimit - 1; second++)
            {
                var wrong = new ScreenReading(misread, "mal lu");
                Assert.Null(veil.Update(wrong));
                Assert.NotNull(Gate(wrong, null, mapAllowed: true, depositWindows: true));
            }
            var right = Classify(Drawn[step]);
            Assert.Null(veil.Update(right));
            Assert.Null(Gate(right, Drawn[step], mapAllowed: true, depositWindows: true));
        }
    }

    [Fact]
    public void LaMortEtLeCompteAilleursArretentToujoursToutDeSuite()
    {
        Assert.NotNull(new VeilWatch().Update(GameScreenClassifier.ClassifyVeiled("KNOCKED OUT", "voile")));
        Assert.NotNull(new VeilWatch().Update(GameScreenClassifier.ClassifyVeiled("Logged in elsewhere", "voile"), deathHandled: true, signedOutKnown: true));
    }

    // ----- Fermer la carte -----

    [Fact]
    public async Task CarteFermeeParUneSeuleTouche()
    {
        var game = new Game(mapOpen: true) { Lag = _ => S(1) };
        var end = await MapCloser.CloseAsync(game.Tools());
        Assert.Equal((MapCloseEnd.Fermee, 1, false), (end.End, end.Keys, game.MapOpen));
    }

    // Rejeu du 24/12 à 00:59:55 : l'écran reste mal reconnu plus de 10 s. Avant : arrêt de la nuit.
    [Fact]
    public async Task EcranMalReconnuDouzeSecondesPuisCarteRefermee()
    {
        var game = new Game(mapOpen: true) { Mask = t => (t < S(12), Shown.SansBarres) };
        var end = await MapCloser.CloseAsync(game.Tools());
        Assert.Equal((MapCloseEnd.Fermee, 1), (end.End, end.Keys));
        Assert.False(game.Actions.IsHalted);
    }

    [Fact]
    public async Task ToucheAvaleeParLeJeuRenvoyee()
    {
        var game = new Game(mapOpen: true) { Lost = n => n == 1 };
        var end = await MapCloser.CloseAsync(game.Tools());
        Assert.Equal((MapCloseEnd.Fermee, 2, false), (end.End, end.Keys, game.MapOpen));
    }

    // Carte plus lente que l'attente : la seconde touche la rouvre, la troisième la referme. Jamais « fermée » sur une image de passage.
    [Fact]
    public async Task CarteTresLenteFinitFermee()
    {
        var game = new Game(mapOpen: true) { Lag = _ => S(2.4) };
        var end = await MapCloser.CloseAsync(game.Tools());
        await game.Wait(S(10));
        Assert.Equal((MapCloseEnd.Fermee, false), (end.End, game.MapOpen));
    }

    [Fact]
    public async Task CarteDejaFermeeAucuneTouche()
    {
        var game = new Game(mapOpen: false);
        Assert.Equal(MapCloseEnd.Fermee, (await MapCloser.CloseAsync(game.Tools())).End);
        Assert.Equal(0, game.Keys);
    }

    // Écran jamais reconnu, ou image impossible : ni touche, ni « fermée », ni arrêt.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SansPreuveNiToucheNiArret(bool noImage)
    {
        var game = new Game(mapOpen: true) { Mask = _ => (true, noImage ? null : Shown.SansBarres) };
        var end = await MapCloser.CloseAsync(game.Tools());
        Assert.Equal((MapCloseEnd.PasProuvee, 0), (end.End, game.Keys));
        Assert.False(game.Actions.IsHalted);
        // Et tout autre geste reste refusé tant que l'écran n'est pas revenu.
        Assert.NotNull(game.Actions.WhyNot());
    }

    // Nuit simulée dure 74019 (comme l'essai du 24/12 à 1 h) : la carte zoomée du bot est lue « jeu sans ses barres » tant qu'elle
    // est ouverte. Avant : aucune touche, bot figé carte ouverte 1 à 2 min. Maintenant : une touche à l'aveugle après 5 s.
    [Fact]
    public async Task CarteZoomeeLueSansBarresRefermeeALAveugle()
    {
        Game game = null!;
        game = new Game(mapOpen: true) { Mask = _ => (game.MapOpen, Shown.SansBarres) };
        var end = await MapCloser.CloseAsync(game.Tools(blind: true));
        Assert.Equal((MapCloseEnd.Fermee, 1, false), (end.End, end.Keys, game.MapOpen));
        Assert.Contains("aveugle", end.Detail);
        Assert.True(game.Clock >= MapCloser.BlindAfter && game.Clock < MapCloser.BlindAfter + S(3));
    }

    // Nuit simulée dure 74019 : la carte redevenait visible au début des 60 s d'attente avant de lâcher le chariot pour fuir ;
    // rien ne la refermait, le loup tuait le personnage. L'attente d'un geste referme maintenant la carte oubliée en chemin.
    [Fact]
    public async Task LAttenteDUnGesteRefermeLaCarteOubliee()
    {
        var clock = TimeSpan.Zero;
        var open = true;
        var closings = 0;
        var why = await ActionReadiness.WaitAsync(() => open ? "carte du monde ouverte" : null, S(60), S(0.5), null,
            d => { clock += d; return Task.CompletedTask; },
            () => { closings++; open = clock < S(10); return Task.CompletedTask; });
        Assert.Null(why);
        Assert.InRange(clock, S(10), S(10) + ActionReadiness.BetweenEvery);
        Assert.Equal(5, closings);
    }

    // Nuit extrême 75002 : la touche à l'aveugle avalée, carte ouverte jusqu'au bout. Une seconde 10 s après, jamais une troisième.
    [Fact]
    public async Task DeuxTouchesALAveugleAuPlus()
    {
        Game game = null!;
        game = new Game(mapOpen: true) { Lost = _ => true, Mask = _ => (game.MapOpen, Shown.SansBarres) };
        var end = await MapCloser.CloseAsync(game.Tools(blind: true));
        Assert.Equal((MapCloseEnd.PasProuvee, MapCloser.MaxBlindKeys, true), (end.End, game.Keys, game.MapOpen));
        Assert.NotNull(game.Actions.WhyNot());

        Game second = null!;
        second = new Game(mapOpen: true) { Lost = n => n == 1, Mask = _ => (second.MapOpen, Shown.SansBarres) };
        end = await MapCloser.CloseAsync(second.Tools(blind: true));
        Assert.Equal((MapCloseEnd.Fermee, 2, false), (end.End, second.Keys, second.MapOpen));
    }

    // Pire cas (relecture du 24/12) : carte déjà fermée, vrai écran « sans barres » (dialogue) pendant 7 s ; la touche à l'aveugle ouvre
    // la carte, qui est vue et refermée par une touche ordinaire. Jamais de seconde touche à l'aveugle, 3 touches au plus.
    [Fact]
    public async Task ToucheALAveugleQuiOuvreLaCarteEstRattrapee()
    {
        var game = new Game(mapOpen: false) { Mask = t => (t < S(7), Shown.SansBarres) };
        var end = await MapCloser.CloseAsync(game.Tools(blind: true));
        await game.Wait(S(5));
        Assert.Equal((MapCloseEnd.Fermee, false), (end.End, game.MapOpen));
        Assert.InRange(game.Keys, 2, MapCloser.MaxKeys);
    }

    // Touche ordinaire déjà partie (carte vue ouverte), puis écran « sans barres » : pas de touche à l'aveugle, elle pourrait la rouvrir.
    [Fact]
    public async Task PasDAveugleApresUneToucheOrdinaire()
    {
        Game game = null!;
        game = new Game(mapOpen: true) { Lost = _ => true, Mask = t => (t >= S(1), Shown.SansBarres) };
        await MapCloser.CloseAsync(game.Tools(blind: true));
        Assert.Equal(1, game.Keys);
    }

    // Image manquée ou écran inconnu (chargement, connexion…) : jamais de touche à l'aveugle, seulement sur « jeu sans ses barres ».
    // Arrêt demandé (F7, F8) : pas non plus, la fermeture n'attend que 5 s.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task PasDeToucheALAveugleSansLectureSansBarres(bool noImage, bool stopping)
    {
        var game = new Game(mapOpen: true) { Mask = _ => (true, noImage ? null : Shown.SansBarres) };
        var end = await MapCloser.CloseAsync(game.Tools(stopping, blind: true));
        Assert.Equal((MapCloseEnd.PasProuvee, 0), (end.End, game.Keys));
    }

    // Lecture « sans barres » coupée par une image manquée : le compte des 5 s repart de zéro.
    [Fact]
    public async Task ToucheALAveugleSeulementApresCinqSecondesDeSuite()
    {
        var game = new Game(mapOpen: true) { Lost = _ => true, Mask = t => (true, t < S(4) || t >= S(4.5) ? Shown.SansBarres : null) };
        await MapCloser.CloseAsync(game.Tools(blind: true));
        Assert.Equal(MapCloser.MaxBlindKeys, game.Keys);
        Assert.True(game.FirstKeyAt >= S(4) + MapCloser.BlindAfter, $"touche à {game.FirstKeyAt}");
    }

    // Trois touches avalées, carte toujours là : aucun clic ne doit partir dessus (il donnerait une destination).
    [Fact]
    public async Task CarteResteeOuverteAucunGesteDessus()
    {
        var game = new Game(mapOpen: true) { Lost = _ => true };
        var end = await MapCloser.CloseAsync(game.Tools());
        Assert.Equal((MapCloseEnd.PasProuvee, MapCloser.MaxKeys, true), (end.End, end.Keys, game.MapOpen));
        var now = DateTime.UnixEpoch + game.Clock;
        game.MapAllowed = now < end.AllowedUntil(now);
        Assert.Equal("carte du monde ouverte", game.Actions.WhyNot());
        Assert.False(game.Actions.IsHalted);
        // Refermée : la lecture de l'écran, une par seconde, peut encore la montrer un instant.
        Assert.True(now < new MapCloseResult(MapCloseEnd.Fermee, 1, "").AllowedUntil(now));
    }

    // Titre du voile jamais lu, puis le serveur dit la déconnexion, puis l'écran de connexion : peut-être « Logged in elsewhere ».
    [Fact]
    public void VoileJamaisLuPuisConnexionInterditDeRevenir()
    {
        var title = new ScreenReading(GameScreen.Connexion, "mot « enter bitcraft »");
        var unread = GameScreenClassifier.ClassifyVeil("", 0.99);
        var watch = new VeilWatch();
        watch.Update(unread);
        watch.Update(unread, signedOutKnown: true);
        watch.Update(title, signedOutKnown: true);
        Assert.True(watch.LeftUnread(title));
        // « Signed out » enfin lu, jeu revenu entre-temps, ou déconnexion déjà connue avant le voile : pas de doute.
        watch.Update(GameScreenClassifier.ClassifyVeil("Signed out", 0.99), signedOutKnown: true);
        watch.Update(title);
        Assert.False(watch.LeftUnread(title));
        watch.Update(unread);
        watch.Update(new ScreenReading(GameScreen.EnJeu, "repères"));
        watch.Update(title);
        Assert.False(watch.LeftUnread(title));
        watch.Update(unread, signedOutKnown: true);
        watch.Update(title);
        Assert.False(watch.LeftUnread(title));
    }

    [Fact]
    public async Task ATerreAucuneTouche()
    {
        var game = new Game(mapOpen: true) { Down = true };
        Assert.Equal(MapCloseEnd.ATerre, (await MapCloser.CloseAsync(game.Tools())).End);
        Assert.Equal(0, game.Keys);
    }

    [Fact]
    public async Task F8GardeLaMain()
    {
        var game = new Game(mapOpen: true);
        game.Actions.Halt("arrêt demandé (F8)", HaltKind.Securite);
        Assert.Equal(MapCloseEnd.PasProuvee, (await MapCloser.CloseAsync(game.Tools())).End);
        Assert.Equal(0, game.Keys);
        Assert.Equal(TimeSpan.Zero, game.Clock);
        var slow = new Game(mapOpen: true) { Mask = _ => (true, Shown.SansBarres) };
        await MapCloser.CloseAsync(slow.Tools(stopping: true));
        Assert.True(slow.Clock <= MapCloser.MaxWhenStopping);
    }

    // 400 fermetures au hasard : touches avalées, jeu lent, écrans mal reconnus. Jamais une touche hors de la carte vue, jamais « fermée » à
    // tort, jamais d'arrêt ; et la carte laissée ouverte est refermée plus tard.
    [Fact]
    public async Task AuHasardLaCarteFinitFermee()
    {
        for (var seed = 0; seed < 400; seed++)
        {
            var r = new Random(seed);
            var lags = Enumerable.Range(0, 40).Select(_ => S(r.NextDouble() * 1.4)).ToArray();
            var lost = Enumerable.Range(0, 40).Select(_ => r.NextDouble() < 0.35).ToArray();
            var masks = Enumerable.Range(0, 4000).Select(_ => r.NextDouble() < 0.3).ToArray();
            var hidden = S(r.NextDouble() < 0.2 ? 60 : r.Next(0, 15));
            var game = new Game(mapOpen: true)
            {
                Lag = n => lags[n % 40],
                Lost = n => lost[n % 40],
                Mask = t => (t < hidden || masks[(int)(t.TotalSeconds * 2) % 4000], Shown.SansBarres),
            };
            var stray = new StrayMap();
            var start = DateTime.UnixEpoch;
            stray.Suspect(start);
            var end = await MapCloser.CloseAsync(game.Tools());
            for (var i = 0; i < 300 && end.End != MapCloseEnd.Fermee; i++)
            {
                await game.Wait(S(1));
                if (stray.ShouldClose(start + game.Clock, DateTime.MinValue, MapCloser.See(game.Frame())))
                {
                    end = await MapCloser.CloseAsync(game.Tools());
                    stray.RoundDone(end.Keys);
                }
            }
            await game.Wait(S(5));
            Assert.True(end.End == MapCloseEnd.Fermee && !game.MapOpen, $"graine {seed} : {end}, carte ouverte = {game.MapOpen}");
            Assert.Equal(0, game.KeysOutsideMap);
            Assert.False(game.Actions.IsHalted);
        }
    }

    // ----- Ouvrir la carte -----

    private static async Task<(MapOpenOutcome Outcome, MapSight Sight, TimeSpan Took)> Open(double lag, bool lost = false, bool readable = true)
    {
        var game = new Game(mapOpen: false) { Lag = _ => S(lag), Lost = _ => lost };
        Assert.True((await game.Actions.PressAsync("Essai : ouvrir la carte", GameKeys.MapKey)).Done);
        var (outcome, _, sight) = await MapOpener.WaitAsync(
            () => Task.FromResult<(string?, MapSight)>((game.MapOpen && readable ? "(9525, 6818) Set destination" : "", MapCloser.See(game.Frame()))), game.Wait);
        Assert.Equal(1, game.Keys);
        return (outcome, sight, game.Clock);
    }

    [Fact]
    public async Task OuvertureLenteEtRates()
    {
        Assert.Equal(MapOpenOutcome.Ouverte, (await Open(0.2)).Outcome);
        // Avant : 1,4 s au plus, la carte arrivait ensuite et bloquait tout.
        Assert.Equal(MapOpenOutcome.Ouverte, (await Open(3)).Outcome);
        Assert.Equal(MapOpenOutcome.ARefermer, (await Open(0.2, readable: false)).Outcome);
        var nothing = await Open(0, lost: true);
        Assert.Equal((MapOpenOutcome.RienOuvert, MapSight.Fermee), (nothing.Outcome, nothing.Sight));
        Assert.True(nothing.Took <= S(4));
    }

    // ----- Carte oubliée -----

    [Fact]
    public void CarteOublieeRefermeeSaufSiJulienEstLa()
    {
        var t = new DateTime(2026, 12, 24, 1, 0, 0);
        var map = new StrayMap();
        // Jamais ouverte par le bot : c'est celle de Julien.
        Assert.False(map.ShouldClose(t, DateTime.MinValue, MapSight.Ouverte));
        map.Suspect(t);
        Assert.False(map.ShouldClose(t.AddSeconds(5), DateTime.MinValue, MapSight.Incertaine));
        Assert.True(map.ShouldClose(t.AddSeconds(6), DateTime.MinValue, MapSight.Ouverte));
        map.RoundDone(1);
        // Pas de touches en rafale, trois tours au plus.
        Assert.False(map.ShouldClose(t.AddSeconds(8), DateTime.MinValue, MapSight.Ouverte));
        Assert.True(map.ShouldClose(t.AddSeconds(17), DateTime.MinValue, MapSight.Ouverte));
        // Touche refusée : ce tour ne compte pas.
        map.RoundDone(0);
        Assert.True(map.ShouldClose(t.AddSeconds(28), DateTime.MinValue, MapSight.Ouverte));
        map.RoundDone(2);
        Assert.True(map.ShouldClose(t.AddSeconds(39), DateTime.MinValue, MapSight.Ouverte));
        map.RoundDone(1);
        Assert.False(map.ShouldClose(t.AddSeconds(60), DateTime.MinValue, MapSight.Ouverte));
        // Julien a touché à quelque chose : oubliée.
        map.Clear();
        map.Suspect(t);
        Assert.False(map.ShouldClose(t.AddSeconds(20), t.AddSeconds(10), MapSight.Ouverte));
        Assert.False(map.Suspected);
        // Jeu revu longtemps après la touche : rien n'est resté ouvert.
        map.Suspect(t);
        map.ShouldClose(t.AddSeconds(3), DateTime.MinValue, MapSight.Fermee);
        Assert.True(map.Suspected);
        map.ShouldClose(t.AddSeconds(11), DateTime.MinValue, MapSight.Fermee);
        Assert.False(map.Suspected);
    }

    // ----- Fenêtre inconnue après un coup raté -----

    [Theory]
    // cible d'avant, cible après, écran en jeu, « fenêtre » attendue
    [InlineData(null, null, false, true)]
    [InlineData(null, 7ul, false, true)]
    [InlineData(5ul, 5ul, false, true)]
    // Une autre cible apparue après M : arrêt, comme avant.
    [InlineData(5ul, 9ul, false, false)]
    [InlineData(null, 9ul, false, false)]
    // Écran en jeu : pas une histoire de fenêtre.
    [InlineData(null, 7ul, true, false)]
    public void FenetreApresUnCoupRate(ulong? before, ulong? now, bool clear, bool expected) =>
        Assert.Equal(expected, InteractCheck.WindowAfterMiss(InteractVerdict.Confirmed, 7, before, now, clear));

    [Fact]
    public void CibleIllisibleResteUnArret() =>
        Assert.False(InteractCheck.WindowAfterMiss(InteractVerdict.Unchecked, 7, null, null, screenClear: false));

    // La fenêtre reste : relance programmée, puis UNE Échap après 5 min, pas une de plus.
    [Fact]
    public void FenetreInconnueUneSeuleEchap()
    {
        var verdict = CycleRestart.Classify(new RestartInput
        {
            Stop = new StopInfo(StopKind.Echec, "gestes refusés", "Cycle complet", DateTimeOffset.UnixEpoch),
            CycleTask = true,
            ScreenBlocked = true,
        });
        Assert.Equal(RestartCause.FenetreInconnue, verdict.Cause);
        var now = DateTimeOffset.UnixEpoch.AddHours(1);
        EscapeInput Input(double minutes, bool sent) => new()
        {
            Now = now,
            BlockedSince = now - TimeSpan.FromMinutes(minutes),
            AlreadySent = sent,
            ReaderConnected = true,
            SignedIn = true,
            Screen = EscapeScreen.Bloque,
        };
        Assert.NotNull(CycleRestart.WhyNoEscape(Input(4, false)));
        Assert.Null(CycleRestart.WhyNoEscape(Input(5, false)));
        Assert.NotNull(CycleRestart.WhyNoEscape(Input(60, true)));
    }

    // ----- Arrêts définitifs de la fenêtre -----

    // Tout nouvel arrêt posé par la fenêtre doit être ajouté ici ET justifié dans memory/technique/arrets-definitifs.md.
    [Fact]
    public void AucunNouvelArretSansJustification()
    {
        var app = Path.Combine(HudReaderReferenceTests.FindRepoRoot(), "src", "BitcraftBot.App");
        var found = Directory.GetFiles(app, "MainWindow*.cs")
            .Select(f => (File: Path.GetFileName(f), Count: Regex.Count(File.ReadAllText(f), @"\b_?actions\.Halt\(")))
            .Where(f => f.Count > 0).ToDictionary(f => f.File, f => f.Count);
        Assert.Equal(new Dictionary<string, int>
        {
            ["MainWindow.Cycle.cs"] = 1,
            ["MainWindow.Engine.cs"] = 2,
            ["MainWindow.Events.cs"] = 1,
            ["MainWindow.FirstHit.cs"] = 5,
            ["MainWindow.Reposition.cs"] = 3,
            ["MainWindow.Restart.cs"] = 1,
            ["MainWindow.Safety.cs"] = 1,
            ["MainWindow.Screen.cs"] = 1,
            ["MainWindow.Travel.cs"] = 1,
            ["MainWindow.xaml.cs"] = 1,
        }, found);
    }
}

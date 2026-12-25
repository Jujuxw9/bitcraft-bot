using BitcraftBot.Engine;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server;
using BitcraftBot.Server.World;
using BitcraftBot.Sim;

namespace BitcraftBot.Tests.EngineTests;

// 24/12 (D-142) : pannes de serveur. Voile « Signed out », lecteur reconnecté avant le jeu, mort pendant l'attente d'une relance.
[Collection(DangerMemory.Name)]
public class ServerOutageTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 24, 3, 0, 0, TimeSpan.Zero);

    // Textes exacts du jeu (MainSceneController.cs, GameInitializer.cs, TransactionHandler.cs).
    private const string Inactive = "Signed out You have been signed out for being inactive for over 30 minutes. Logout";
    private const string Maintenance = "You were signed out You were signed out. The server may be undergoing maintenance. Please try reconnecting in a few minutes. Logout";
    private const string NoLink = "Failed to connect Failed to establish connection to the game server. The server may be down for maintenance. Please try again later. Ok";
    private const string Elsewhere = "Logged in elsewhere Your account signed in from another location, so this session was closed. Logout";

    // --- Voile du jeu ---

    [Theory]
    [InlineData(Inactive, "signed out")]
    [InlineData(Maintenance, "signed out")]
    [InlineData(NoLink, "failed to connect")]
    public void ADisconnectVeilIsNotLoggedInElsewhere(string text, string word)
    {
        var r = GameScreenClassifier.ClassifyVeil(text, 0.99);
        Assert.Equal(word, r.VeilWord);
        Assert.True(ScreenVeil.IsSignedOut(r.VeilWord));
        Assert.False(VeilWatch.ForbidsReconnect(r.VeilWord, deathHandled: false, signedOutKnown: false));
        Assert.Equal("personnage déconnecté par le jeu (voile du jeu)", new VeilWatch().Update(r));
    }

    [Theory]
    [InlineData(Elsewhere)]
    [InlineData("Your account signed in from another location, so this session was closed. Logout")]
    public void LoggedInElsewhereAlwaysForbidsAReconnect(string text)
    {
        var r = GameScreenClassifier.ClassifyVeil(text, 0.99);
        Assert.False(ScreenVeil.IsSignedOut(r.VeilWord));
        Assert.True(VeilWatch.ForbidsReconnect(r.VeilWord, deathHandled: true, signedOutKnown: true));
        Assert.Equal("compte connecté ailleurs (voile du jeu)", new VeilWatch().Update(r, deathHandled: true, signedOutKnown: true));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Logout")]
    public void AnUnreadTitleIsJudgedOnlyIfTheDisconnectIsNotKnown(string text)
    {
        var r = GameScreenClassifier.ClassifyVeil(text, 0.99);
        Assert.True(VeilWatch.ForbidsReconnect(r.VeilWord, false, signedOutKnown: false));
        Assert.False(VeilWatch.ForbidsReconnect(r.VeilWord, false, signedOutKnown: true));
        var watch = new VeilWatch();
        for (var i = 0; i < VeilWatch.UnreadLimit; i++)
        {
            Assert.Null(watch.Update(r, signedOutKnown: true));
        }
        // La déconnexion n'est plus sûre : arrêt, comme avant.
        Assert.NotNull(watch.Update(r));
    }

    [Fact]
    public void ADeathForbidsOnlyWhenNobodyHandlesIt()
    {
        Assert.False(VeilWatch.ForbidsReconnect("knocked out", deathHandled: true, signedOutKnown: false));
        Assert.True(VeilWatch.ForbidsReconnect("knocked out", deathHandled: false, signedOutKnown: true));
    }

    private static GetUpChooser.Word W(string text, int x, int y) => new(text, x - 40, y - 10, 80, 20);

    [Fact]
    public void TheVeilButtonIsClickedOnlyWithItsTitleAndAlone()
    {
        Assert.Equal((960, 640), SignedOutChooser.Choose([W("SIGNED OUT", 960, 420), W("You have been signed out for being", 960, 500), W("Logout", 960, 640)]));
        // Même bouton lu deux fois (clair, foncé) ; « Ok » lu « 0k ».
        Assert.Equal((960, 640), SignedOutChooser.Choose([W("Failed to connect", 960, 420), W("0k", 960, 640), W("Ok", 962, 641)]));
        Assert.Null(SignedOutChooser.Choose([W("Logout", 960, 640)]));
        Assert.Null(SignedOutChooser.Choose([W("Signed out", 960, 420)]));
        Assert.Null(SignedOutChooser.Choose([W("Signed out", 960, 420), W("Logout", 800, 640), W("Ok", 1100, 640)]));
        Assert.Null(SignedOutChooser.Choose([W("Logged in elsewhere", 960, 420), W("signed out", 960, 500), W("Logout", 960, 640)]));
        Assert.Null(SignedOutChooser.Choose([W("signed in from another location", 960, 420), W("signed out", 960, 500), W("Logout", 960, 640)]));
        Assert.Null(SignedOutChooser.Choose([W("Signed out", 960, 420), W("Go Home", 800, 640), W("Ok", 960, 640)]));
    }

    [Fact]
    public void TheVeilButtonIsRetriedSlowlyAndNotForever()
    {
        Assert.True(CycleRestart.ShouldLeaveVeil(true, false, false, 0, null, T0));
        Assert.False(CycleRestart.ShouldLeaveVeil(true, veilSeen: true, false, 0, null, T0));
        Assert.False(CycleRestart.ShouldLeaveVeil(true, false, julienSince: true, 0, null, T0));
        Assert.False(CycleRestart.ShouldLeaveVeil(true, false, false, 1, T0, T0 + TimeSpan.FromSeconds(29)));
        Assert.True(CycleRestart.ShouldLeaveVeil(true, false, false, 1, T0, T0 + TimeSpan.FromSeconds(30)));
        Assert.False(CycleRestart.ShouldLeaveVeil(true, false, false, CycleRestart.MaxVeilClicks, T0, T0 + TimeSpan.FromHours(1)));
    }

    // --- Lecteur reconnecté : le bot avant le jeu (D-133) ---

    private static ReconnectInput Closed => new() { Now = T0, State = ReaderState.Perdu, GameRunning = true, TitleSince = T0 - TimeSpan.FromMinutes(1) };

    [Fact]
    public void TheBotNeverReconnectsWhileTheGameMayBeLinked()
    {
        Assert.Null(ReaderReconnect.WhyNot(Closed));
        Assert.Contains("l'éjecterait", ReaderReconnect.WhyNot(Closed with { TitleSince = null }));
        // Écran à peine arrivé : on attend qu'il tienne.
        Assert.Equal("", ReaderReconnect.WhyNot(Closed with { TitleSince = T0 - TimeSpan.FromSeconds(4) }));
        // Jeu fermé : relié à rien.
        Assert.Null(ReaderReconnect.WhyNot(Closed with { TitleSince = null, GameRunning = false }));
    }

    [Fact]
    public void AReaderLostJustAfterEnterWaitsBecauseTheGameIsLinking()
    {
        // Relecture du 24/12 : clic « ENTER BITCRAFT », lecteur perdu 1 s après, écran de connexion encore affiché.
        Assert.Equal("", ReaderReconnect.WhyNot(Closed with { LastEntryEnd = T0 - TimeSpan.FromSeconds(1) }));
        Assert.Equal("", ReaderReconnect.WhyNot(Closed with { LastEntryEnd = T0 - TimeSpan.FromSeconds(119) }));
        Assert.Null(ReaderReconnect.WhyNot(Closed with { LastEntryEnd = T0 - ReaderReconnect.AfterEntry }));
        Assert.Null(ReaderReconnect.WhyNot(Closed with { LastEntryEnd = T0 - TimeSpan.FromSeconds(1), GameRunning = false }));
    }

    [Theory]
    [InlineData(false, false, true, true, false)]
    [InlineData(false, false, false, false, false)]
    [InlineData(true, false, true, true, true)]
    [InlineData(false, true, true, true, true)]
    [InlineData(false, false, true, false, true)]
    public void AReconnectInProgressIsAbandonedAsSoonAsTheGameMayLink(bool julien, bool veil, bool running, bool title, bool abort) =>
        Assert.Equal(abort, ReaderReconnect.MustAbort(julien, veil, running, title) is not null);

    [Theory]
    [InlineData(ReaderState.Perdu, true)]
    [InlineData(ReaderState.Erreur, true)]
    [InlineData(ReaderState.Deconnecte, true)]
    [InlineData(ReaderState.Connexion, false)]
    [InlineData(ReaderState.Connecte, false)]
    public void OnlyADeadReaderIsReplaced(ReaderState state, bool dead) => Assert.Equal(dead, ReaderReconnect.IsDead(state, null, T0));

    [Fact]
    public void AReaderMuteForTenMinutesIsDead()
    {
        Assert.False(ReaderReconnect.IsDead(ReaderState.Connecte, T0 - TimeSpan.FromMinutes(9), T0));
        Assert.True(ReaderReconnect.IsDead(ReaderState.Connecte, T0 - TimeSpan.FromMinutes(10), T0));
    }

    [Fact]
    public void ReconnectsAreSpacedOutAndNeverStop()
    {
        Assert.Equal([0, 1, 2, 5, 10, 15, 15], new[] { 0, 1, 2, 3, 4, 5, 40 }.Select(n => (int)ReaderReconnect.PauseAfter(n).TotalMinutes));
        Assert.Equal("", ReaderReconnect.WhyNot(Closed with { Tries = 2, LastEnd = T0 - TimeSpan.FromSeconds(119) }));
        Assert.Null(ReaderReconnect.WhyNot(Closed with { Tries = 2, LastEnd = T0 - TimeSpan.FromSeconds(120) }));
    }

    [Fact]
    public void AClosedGameIsLaunchedOnceAndOnlyAfterTheBot()
    {
        var t = DateTimeOffset.Parse("2026-12-24T23:00:00+01:00");
        Assert.True(ReaderReconnect.ShouldLaunchGame(ReaderState.Connecte, false, gameRunning: false, launches: 0, lastLaunch: null, t, veilSeen: false));
        Assert.False(ReaderReconnect.ShouldLaunchGame(ReaderState.Perdu, true, false, 0, null, t, false));
        Assert.False(ReaderReconnect.ShouldLaunchGame(ReaderState.Connecte, false, gameRunning: true, 0, null, t, false));
        Assert.False(ReaderReconnect.ShouldLaunchGame(ReaderState.Connecte, false, false, 0, null, t, veilSeen: true));
        // 24/12 : plus d'une fois par attente, mais 5 min entre deux et 3 au plus.
        Assert.False(ReaderReconnect.ShouldLaunchGame(ReaderState.Connecte, false, false, 1, t, t + TimeSpan.FromMinutes(4), false));
        Assert.True(ReaderReconnect.ShouldLaunchGame(ReaderState.Connecte, false, false, 1, t, t + TimeSpan.FromMinutes(5), false));
        Assert.False(ReaderReconnect.ShouldLaunchGame(ReaderState.Connecte, false, false, ReaderReconnect.MaxLaunches, t, t + TimeSpan.FromHours(1), false));
    }

    [Fact]
    public void SixLaunchesAreSpreadOverTheFirstHourOfTheWait()
    {
        // 25/12 (plantage dur 74001...) : 3 essais en 10 min puis 2 h sans rien = nuit perdue. Maintenant 0, 5, 10, 20, 35, 60 min.
        var t = DateTimeOffset.Parse("2026-12-25T02:00:00+01:00");
        var (launches, last, at) = (0, (DateTimeOffset?)null, new List<int>());
        for (var m = 0; m <= 120; m++)
        {
            var now = t + TimeSpan.FromMinutes(m);
            if (ReaderReconnect.ShouldLaunchGame(ReaderState.Connecte, false, gameRunning: false, launches, last, now, veilSeen: false))
            {
                (launches, last) = (launches + 1, now);
                at.Add(m);
            }
        }
        Assert.Equal([0, 5, 10, 20, 35, 60], at);
        Assert.True(TimeSpan.FromMinutes(at[^1]) < CycleRestart.MaxWait);
    }

    // --- Mort pendant l'attente ---

    [Fact]
    public void ACharacterDownDoesNotBlockTheRestartButTheRestStillDoes()
    {
        var down = new RestartWatch { SignedIn = true, PositionKnown = true, ScreenNotReady = "personnage à terre", Down = true };
        Assert.Null(CycleRestart.StillThere(down));
        Assert.NotNull(CycleRestart.StillThere(down with { Down = false }));
        Assert.NotNull(CycleRestart.StillThere(down with { ServerTrouble = true }));
        Assert.NotNull(CycleRestart.StillThere(down with { SignedIn = false }));
        Assert.NotNull(CycleRestart.StillThere(down with { OtherSafetyHalt = true }));
    }

    // --- D-143 : annonces du serveur, compte joué ailleurs, déconnexion par le menu, croix d'une fenêtre ---

    [Fact]
    public void AServerAnnouncementIsNeitherAStopNorAForbiddenVeil()
    {
        var r = GameScreenClassifier.ClassifyVeil("Maintenance The server will restart in 15 minutes. Okay", 0.99);
        Assert.True(ScreenVeil.IsAnnouncement(r.VeilWord));
        Assert.False(ScreenVeil.IsSignedOut(r.VeilWord));
        Assert.False(VeilWatch.ForbidsReconnect(r.VeilWord, false, false));
        var watch = new VeilWatch();
        Assert.Null(watch.Update(r));
        Assert.Null(watch.Update(r));
        // « Logged in elsewhere » affiché juste après, sans écran normal entre les deux : arrêt.
        Assert.NotNull(watch.Update(GameScreenClassifier.ClassifyVeil(Elsewhere, 0.99)));
    }

    [Theory]
    [InlineData("Maintenance The server is closing now. Quit")]
    [InlineData("Update required Your game is out of date. Quit")]
    public void AQuitVeilMeansTheGameIsNoLongerLinked(string text) =>
        Assert.True(ScreenVeil.IsSignedOut(GameScreenClassifier.ClassifyVeil(text, 0.99).VeilWord));

    [Theory]
    [InlineData("Maintenance Please logout before 5 AM. Okay")]
    [InlineData("News Get updates on our site, everyone will be signed out at 5. Okay")]
    [InlineData("News Go home for the holidays! OKAY")]
    public void AnAnnouncementTextIsNotTakenForAnotherVeil(string text) =>
        Assert.True(ScreenVeil.IsAnnouncement(GameScreenClassifier.ClassifyVeil(text, 0.99).VeilWord));

    [Theory]
    [InlineData("Player Notification Warning Please contact us. Okay")]
    [InlineData("Logged in elsewhere okay Logout")]
    public void AVeilForJulienStillStopsForGood(string text)
    {
        var r = GameScreenClassifier.ClassifyVeil(text, 0.99);
        Assert.True(VeilWatch.ForbidsReconnect(r.VeilWord, deathHandled: true, signedOutKnown: true));
        Assert.NotNull(new VeilWatch().Update(r, deathHandled: true, signedOutKnown: true));
    }

    [Fact]
    public void AStepInThisGameIsProvenOnlyByThreeEqualReadings()
    {
        var p = new BitcraftBot.Perception.Hud.HudMoveProof();
        Assert.False(p.Read("N 8958, E 6747"));
        Assert.False(p.Read("N 8958, E 6747"));
        Assert.False(p.Ready);
        Assert.False(p.Read("N 8958, E 6747"));
        Assert.True(p.Ready);
        // Un chiffre mal lu une fois, une lecture vide, une valeur impossible : pas un pas.
        Assert.False(p.Read("N 8953, E 6747"));
        Assert.False(p.Read("N 8958, E 6747"));
        Assert.False(p.Read(null));
        Assert.False(p.Read("N 958, E 6747"));
        Assert.False(p.Read("N 958, E 6747"));
        Assert.False(p.Read("N 958, E 6747"));
        Assert.False(p.Read("N 8955, E 6747"));
        Assert.False(p.Read("N 8955, E 6747"));
        Assert.True(p.Read("N 8955, E 6747"));
    }

    [Fact]
    public void AnAnnouncementButtonIsClickedOnlyWhenItIsTheOnlyOne()
    {
        var text = W("The server will restart soon", 960, 480);
        Assert.Equal((960, 600), SignedOutChooser.Choose([W("Maintenance", 960, 420), text, W("Okay", 960, 600)]));
        Assert.Equal((960, 600), SignedOutChooser.Choose([W("Maintenance", 960, 420), text, W("QUIT", 960, 600), W("Quit", 961, 600)]));
        Assert.Null(SignedOutChooser.Choose([text, W("Okay", 880, 600), W("Cancel", 1040, 600)]));
        Assert.Null(SignedOutChooser.Choose([text, W("Okay", 880, 600), W("Quit", 1040, 600)]));
        Assert.Null(SignedOutChooser.Choose([W("Okay", 960, 600)]));
        Assert.Null(SignedOutChooser.Choose([text, W("Okay", 960, 600), W("More text", 960, 700)]));
        Assert.Null(SignedOutChooser.Choose([W("Logged in elsewhere", 960, 420), text, W("Okay", 960, 600)]));
        Assert.Null(SignedOutChooser.Choose([text, W("Get Up", 880, 600), W("Okay", 960, 600)]));
        Assert.Null(SignedOutChooser.Choose([W("Player Notification", 960, 420), text, W("Okay", 960, 600)]));
        Assert.Equal((960, 600), SignedOutChooser.Choose([W("Get updates on our web site", 960, 420), W("Okay", 960, 600)]));
    }

    private static ServerPosition At(double x, double z) => new(x, z);

    [Fact]
    public void ACharacterMovingWhileThisGameIsOutMeansJulienPlaysElsewhere()
    {
        var w = new ElsewhereWatch();
        Assert.False(w.Update(true, true, At(100, 100), T0));
        // Derniers pas encore en route : ils ne comptent pas.
        Assert.False(w.Update(true, true, At(110, 100), T0.AddSeconds(5)));
        Assert.False(w.Update(true, true, At(110, 100), T0.AddSeconds(11)));
        Assert.False(w.Update(true, true, At(110, 100), T0.AddMinutes(20)));
        Assert.True(w.Update(true, true, At(120, 100), T0.AddMinutes(21)));
    }

    [Fact]
    public void ACharacterMovingInThisGameOrSignedOutProvesNothing()
    {
        var w = new ElsewhereWatch();
        for (var i = 0; i < 60; i++)
        {
            Assert.False(w.Update(gameOut: false, true, At(i * 5, 0), T0.AddSeconds(i)));
            Assert.False(w.Update(true, signedIn: false, At(i * 5, 0), T0.AddSeconds(i)));
        }
    }

    [Fact]
    public void TheBotNeverEntersWhileTheAccountIsAlreadyInGame()
    {
        Assert.True(CycleRestart.ShouldReenter(RestartCause.Deconnexion, true, false, false, true, false, signedIn: false));
        Assert.False(CycleRestart.ShouldReenter(RestartCause.Deconnexion, true, false, false, true, false, signedIn: true));
    }

    [Fact]
    public void TheMenuLogoutNeedsADeadLinkAndAQuietGame()
    {
        var i = Closed with { TitleSince = null };
        var since = T0 - ReaderReconnect.InGameStable;
        bool Ask(ReconnectInput x, DateTimeOffset? inGame, bool veil = false, bool julien = false, int done = 0, DateTimeOffset? last = null) =>
            ReaderReconnect.ShouldLogOut(x, inGame, veil, julien, done, last);
        Assert.True(Ask(i, since));
        Assert.False(Ask(i, null));
        Assert.False(Ask(i, since.AddSeconds(1)));
        Assert.False(Ask(i with { State = ReaderState.Connecte }, since));
        Assert.False(Ask(i with { GameRunning = false }, since));
        Assert.False(Ask(i with { LastEntryEnd = T0.AddSeconds(-90) }, since));
        Assert.False(Ask(i, since, veil: true));
        Assert.False(Ask(i, since, julien: true));
        Assert.False(Ask(i, since, done: 1, last: T0.AddMinutes(-4)));
        Assert.True(Ask(i, since, done: 1, last: T0.AddMinutes(-5)));
        Assert.False(Ask(i, since, done: ReaderReconnect.MaxLogouts, last: T0.AddHours(-1)));
    }

    [Fact]
    public void TheMenuLogoutNeverPicksExitToDesktop()
    {
        GetUpChooser.Word[] menu = [W("OPTIONS", 960, 300), W("Settings", 960, 380), W("Logout", 960, 620), W("Exit to Desktop", 960, 680)];
        Assert.Equal((960, 620), MenuLogoutChooser.Logout(menu));
        Assert.Equal((960, 620), MenuLogoutChooser.Logout([.. menu, W("LOGOUT", 962, 621)]));
        Assert.Null(MenuLogoutChooser.Logout([W("Logout", 960, 620)]));
        Assert.Null(MenuLogoutChooser.Logout([W("Exit to Desktop", 960, 680)]));
        Assert.Null(MenuLogoutChooser.Confirm(menu));

        GetUpChooser.Word[] ask = [W("Are you sure?", 960, 420), W("Are you sure you want to log", 960, 460), W("out of BitCraft?", 960, 480),
            W("Logout", 960, 530), W("Cancel", 960, 570)];
        Assert.Equal((960, 530), MenuLogoutChooser.Confirm(ask));
        // Le menu derrière la question reste lisible ; chaque ligne peut être lue deux fois.
        Assert.Equal((960, 530), MenuLogoutChooser.Confirm([.. ask, .. ask, W("Logout", 960, 620), W("Exit to Desktop", 960, 680)]));
        Assert.Null(MenuLogoutChooser.Logout([.. ask, .. menu]));
        // Question d'« Exit to Desktop » : jamais.
        Assert.Null(MenuLogoutChooser.Confirm([W("Are you sure?", 960, 420), W("Are you sure you want to exit BitCraft?", 960, 460),
            W("Exit To Desktop", 960, 530), W("Cancel", 960, 570), W("Logout", 960, 540)]));
    }

    [Fact]
    public void TheCrossComesBeforeEscapeAndUnderTheSameConditions()
    {
        var i = new EscapeInput
        {
            BlockedSince = T0, Now = T0 + CycleRestart.CrossAfter, ReaderConnected = true, SignedIn = true, Screen = EscapeScreen.Bloque,
        };
        Assert.True(CycleRestart.MayCloseWindow(i, 0, null));
        Assert.NotNull(CycleRestart.WhyNoEscape(i));
        Assert.False(CycleRestart.MayCloseWindow(i with { Now = T0.AddSeconds(59) }, 0, null));
        Assert.False(CycleRestart.MayCloseWindow(i, CycleRestart.MaxCrossClicks, null));
        Assert.False(CycleRestart.MayCloseWindow(i, 1, i.Now.AddSeconds(-9)));
        Assert.False(CycleRestart.MayCloseWindow(i with { AlreadySent = true }, 0, null));
        Assert.False(CycleRestart.MayCloseWindow(i with { JulienSince = true }, 0, null));
        Assert.False(CycleRestart.MayCloseWindow(i with { OverlayHalt = true }, 0, null));
        Assert.False(CycleRestart.MayCloseWindow(i with { VeilSeen = true }, 0, null));
        Assert.False(CycleRestart.MayCloseWindow(i with { Screen = EscapeScreen.EnJeu }, 0, null));
    }

    // 24/12 soir (nuit dure 74021) : panne du serveur finie, écran bloqué depuis plus de 5 min. Avant : une croix, puis Échap 5 s
    // après. Maintenant : les 3 croix d'abord, Échap ensuite, toujours une seule et aux mêmes conditions (D-138, D-140).
    [Fact]
    public void EscapeWaitsForTheThreeCrossesWhenBothAreAllowedTogether()
    {
        var i = new EscapeInput
        {
            BlockedSince = T0, Now = T0.AddMinutes(20), ReaderConnected = true, SignedIn = true, Screen = EscapeScreen.Bloque,
        };
        Assert.Null(CycleRestart.WhyNoEscape(i));
        Assert.True(CycleRestart.MayCloseWindow(i, 0, null));
        // Une croix cliquée : Échap attend, la croix suivante vient 10 s après.
        Assert.True(CycleRestart.CrossPending(1, i.Now, i.Now.AddSeconds(5)));
        Assert.NotNull(CycleRestart.WhyNoEscape(i with { Now = i.Now.AddSeconds(5), CrossPending = true }));
        Assert.True(CycleRestart.MayCloseWindow(i with { Now = i.Now.AddSeconds(10) }, 1, i.Now));
        // 3 croix essayées : Échap permise.
        Assert.False(CycleRestart.CrossPending(CycleRestart.MaxCrossClicks, i.Now, i.Now.AddSeconds(5)));
        // Croix plus trouvée depuis 30 s : Échap n'attend plus.
        Assert.False(CycleRestart.CrossPending(1, i.Now, i.Now + CycleRestart.CrossGrace));
        // Aucune croix cliquée (cadre pas reconnu) : rien ne change.
        Assert.False(CycleRestart.CrossPending(0, null, i.Now));
        // La croix ne permet jamais Échap plus tôt.
        Assert.NotNull(CycleRestart.WhyNoEscape(i with { Now = T0.AddMinutes(4), CrossPending = false }));
        Assert.NotNull(CycleRestart.WhyNoEscape(i with { AlreadySent = true, CrossPending = false }));
    }

    [Fact]
    public void TheCrossIsClickedOnlyIfItIsDrawn()
    {
        var pixels = new byte[1920 * 1080 * 4];
        var frame = new Frame { Pixels = pixels, Width = 1920, Height = 1080, CapturedAt = DateTime.Now, Source = new ScreenRect(0, 0, 1920, 1080) };
        var w = new OpenWindow(WindowKind.Fenetre, new ScreenRect(700, 300, 476, 400), Dark: true);
        Assert.False(WindowFrames.CloseButtonSeen(frame, w));
        var (cx, cy) = WindowFrames.CloseButton(w);
        for (var y = -10; y <= 10; y++)
        {
            for (var x = -10 + Math.Abs(y); x <= 10 - Math.Abs(y); x++)
            {
                var cream = Math.Abs(Math.Abs(x) - Math.Abs(y)) <= 0 && Math.Abs(x) <= 4;
                var i = ((cy + y) * 1920 + cx + x) * 4;
                (pixels[i + 2], pixels[i + 1], pixels[i]) = cream ? ((byte)233, (byte)223, (byte)196) : ((byte)0x15, (byte)0x56, (byte)0x7E);
            }
        }
        Assert.True(WindowFrames.CloseButtonSeen(frame, w));
    }

    // --- Nuits simulées ---

    private static async Task<NightRunner> Night(string scenario, int seed, double maintenance = 0, bool screenFaults = true)
    {
        var cfg = SimConfig.Scenario(scenario, seed) with { MaintenancePerHour = maintenance };
        var night = new NightRunner(screenFaults ? cfg : cfg.WithoutScreenFaults(), assist: false) { EscapeAfter5Min = true };
        await night.RunAsync().WaitAsync(TimeSpan.FromSeconds(120));
        return night;
    }

    // Graines qui s'arrêtaient le 24/12 : mort pendant l'attente d'une relance.
    [Theory]
    [InlineData("realiste", 73022)]
    [InlineData("dur", 74026)]
    public async Task ADeathDuringTheWaitNoLongerEndsTheNight(string scenario, int seed) =>
        Assert.Equal("fin de la nuit simulée", (await Night(scenario, seed)).EndReason);

    [Fact]
    public async Task ARealMaintenanceNoLongerEndsTheNight()
    {
        // Sans les pannes d'écran (24/12) : elles changent le cours de la nuit, et cette graine n'avait plus de maintenance.
        // 25/12 : la relance plus rapide d'une coupe arrêtée change aussi le cours de la nuit : 77001 n'a plus de maintenance, 77002 en a une.
        var night = await Night("realiste", 77002, maintenance: 0.3, screenFaults: false);
        Assert.Contains(night.World.Tally.Events, e => e.Kind == "maintenance");
        Assert.True(night.Counters.GetValueOrDefault("lecteur reconnecté") > 0);
        Assert.Equal("fin de la nuit simulée", night.EndReason);
    }
}

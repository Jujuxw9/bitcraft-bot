using BitcraftBot.Engine;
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
        Assert.True(ReaderReconnect.ShouldLaunchGame(ReaderState.Connecte, false, gameRunning: false, alreadyLaunched: false, veilSeen: false));
        Assert.False(ReaderReconnect.ShouldLaunchGame(ReaderState.Perdu, true, false, false, false));
        Assert.False(ReaderReconnect.ShouldLaunchGame(ReaderState.Connecte, false, gameRunning: true, false, false));
        Assert.False(ReaderReconnect.ShouldLaunchGame(ReaderState.Connecte, false, false, alreadyLaunched: true, false));
        Assert.False(ReaderReconnect.ShouldLaunchGame(ReaderState.Connecte, false, false, false, veilSeen: true));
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

    // --- Nuits simulées ---

    private static async Task<NightRunner> Night(string scenario, int seed, double maintenance = 0)
    {
        var night = new NightRunner(SimConfig.Scenario(scenario, seed) with { MaintenancePerHour = maintenance }, assist: false) { EscapeAfter5Min = true };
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
        var night = await Night("realiste", 77001, maintenance: 0.3);
        Assert.Contains(night.World.Tally.Events, e => e.Kind == "maintenance");
        Assert.True(night.Counters.GetValueOrDefault("lecteur reconnecté") > 0);
        Assert.Equal("fin de la nuit simulée", night.EndReason);
    }
}

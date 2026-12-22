using BitcraftBot.Engine;
using BitcraftBot.Input.Actions;

namespace BitcraftBot.Tests.EngineTests;

// v0.5.20 (accord écrit de Julien, 22/12) : une seule touche Échap pendant l'attente d'une relance pour fenêtre inconnue,
// après 5 min d'écran bloqué ; écran pas revenu en jeu 15 s après = arrêt définitif ; Échap jamais ailleurs.
public class RestartEscapeTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 23, 0, 0, TimeSpan.Zero);

    // Cas permis : fenêtre inconnue, écran bloqué depuis 5 min pile, tout le reste sain.
    private static EscapeInput Ok() => new()
    {
        Cause = RestartCause.FenetreInconnue,
        BlockedSince = T0,
        Now = T0 + CycleRestart.EscapeAfter,
        ReaderConnected = true,
        SignedIn = true,
        Screen = EscapeScreen.Bloque,
    };

    [Fact]
    public void EscapeIsAllowedOnlyAfterFiveMinutesOfBlockedScreen()
    {
        Assert.Null(CycleRestart.WhyNoEscape(Ok()));
        Assert.NotNull(CycleRestart.WhyNoEscape(Ok() with { Now = T0 + CycleRestart.EscapeAfter - TimeSpan.FromSeconds(1) }));
        Assert.NotNull(CycleRestart.WhyNoEscape(Ok() with { BlockedSince = null }));
    }

    // Simulateur 22/12 (graines 3059, 3035) : fenêtre ouverte pendant une panne du serveur. Panne finie, fenêtre toujours là
    // depuis 5 min : Échap permise (une fois, mêmes conditions) ; serveur encore en panne : refusée.
    [Fact]
    public void WindowLeftAfterAServerOutageGetsTheSameSingleEscape()
    {
        Assert.Null(CycleRestart.WhyNoEscape(Ok() with { Cause = RestartCause.ServeurEnPanne }));
        Assert.NotNull(CycleRestart.WhyNoEscape(Ok() with { Cause = RestartCause.ServeurEnPanne, ServerTrouble = true }));
        Assert.NotNull(CycleRestart.WhyNoEscape(Ok() with { Cause = RestartCause.ServeurEnPanne, AlreadySent = true }));
    }

    [Fact]
    public void EscapeIsNeverSentInAnyOtherCase()
    {
        var refused = new[]
        {
            Ok() with { Cause = RestartCause.ServeurEnPanne, ServerTrouble = true },
            Ok() with { Cause = RestartCause.Deconnexion },
            Ok() with { AlreadySent = true },
            Ok() with { JulienSince = true },
            Ok() with { VeilSeen = true },
            Ok() with { OverlayHalt = true },
            Ok() with { OtherHalt = true },
            Ok() with { LimitReached = true },
            Ok() with { ReaderConnected = false },
            Ok() with { ServerTrouble = true },
            Ok() with { SignedIn = false },
            Ok() with { SignedIn = null },
            Ok() with { Screen = EscapeScreen.NonLu },
            Ok() with { Screen = EscapeScreen.Demarrage },
            Ok() with { Screen = EscapeScreen.EnJeu },
            Ok() with { Screen = EscapeScreen.Autre },
        };
        foreach (var input in refused)
        {
            Assert.NotNull(CycleRestart.WhyNoEscape(input));
        }
    }

    [Fact]
    public void ScreenNotBackInGameAfterEscapeIsAFinalStop()
    {
        // Deux lectures « en jeu » de suite : la relance continue ; une seule ne suffit pas.
        Assert.Equal(EscapeAfterVerdict.EnJeu, CycleRestart.AfterEscape(2, TimeSpan.FromSeconds(3)));
        Assert.Equal(EscapeAfterVerdict.Attendre, CycleRestart.AfterEscape(1, TimeSpan.FromSeconds(3)));
        Assert.Equal(EscapeAfterVerdict.Attendre, CycleRestart.AfterEscape(0, TimeSpan.FromSeconds(14)));
        // Menu du jeu (ou tout écran pas en jeu) 15 s après : arrêt définitif, dans le doute.
        Assert.Equal(EscapeAfterVerdict.Arret, CycleRestart.AfterEscape(1, CycleRestart.EscapeProof));
        Assert.Equal(EscapeAfterVerdict.Arret, CycleRestart.AfterEscape(0, TimeSpan.FromMinutes(3)));
    }

    private static readonly TimeSpan Fresh = TimeSpan.FromSeconds(1);

    [Fact]
    public void OnlyARecentReadingWithAWindowOrUnknownScreenCountsAsBlocked()
    {
        Assert.Equal(EscapeScreen.Bloque, CycleRestart.ScreenFor(true, Fresh, false, true, false, false));
        Assert.Equal(EscapeScreen.Bloque, CycleRestart.ScreenFor(true, Fresh, false, false, true, false));
        // Écran pas lu (jeu caché par un autre programme) ou lecture trop vieille : pas bloqué.
        Assert.Equal(EscapeScreen.NonLu, CycleRestart.ScreenFor(false, Fresh, false, true, true, false));
        Assert.Equal(EscapeScreen.NonLu, CycleRestart.ScreenFor(true, TimeSpan.FromSeconds(5), false, true, false, false));
        // Accueil, connexion, chargement ou voile : jamais bloqué, même avec une zone crème.
        Assert.Equal(EscapeScreen.Demarrage, CycleRestart.ScreenFor(true, Fresh, true, true, true, false));
        // Chat ouvert (écran pas prêt, sans fenêtre ni écran inconnu) : pas de décompte.
        Assert.Equal(EscapeScreen.Autre, CycleRestart.ScreenFor(true, Fresh, false, false, false, false));
        Assert.Equal(EscapeScreen.EnJeu, CycleRestart.ScreenFor(true, Fresh, false, false, false, true));
    }

    [Fact]
    public void CountdownRestartsOnAnyNonBlockedReading()
    {
        var since = CycleRestart.BlockedSince(null, EscapeScreen.Bloque, T0);
        Assert.Equal(T0, since);
        Assert.Equal(T0, CycleRestart.BlockedSince(since, EscapeScreen.Bloque, T0 + TimeSpan.FromMinutes(3)));
        foreach (var other in new[] { EscapeScreen.NonLu, EscapeScreen.EnJeu, EscapeScreen.Demarrage, EscapeScreen.Autre })
        {
            Assert.Null(CycleRestart.BlockedSince(since, other, T0 + TimeSpan.FromMinutes(3)));
        }
    }

    [Fact]
    public void WelcomeThenUnknownScreenDoesNotAddUp()
    {
        // 4 min 50 d'accueil, puis un écran inconnu : le décompte part de l'écran inconnu, pas d'Échap 10 s après.
        DateTimeOffset? since = null;
        for (var s = 0; s < 290; s++)
        {
            since = CycleRestart.BlockedSince(since, EscapeScreen.Demarrage, T0 + TimeSpan.FromSeconds(s));
        }
        var now = T0 + TimeSpan.FromSeconds(300);
        since = CycleRestart.BlockedSince(since, EscapeScreen.Bloque, T0 + TimeSpan.FromSeconds(290));
        since = CycleRestart.BlockedSince(since, EscapeScreen.Bloque, now);
        Assert.NotNull(CycleRestart.WhyNoEscape(Ok() with { BlockedSince = since, Now = now }));
        // Jeu caché 5 min (écran pas lu), puis de nouveau visible et bloqué : décompte reparti de zéro.
        since = CycleRestart.BlockedSince(null, EscapeScreen.NonLu, T0);
        since = CycleRestart.BlockedSince(since, EscapeScreen.Bloque, T0 + TimeSpan.FromMinutes(5));
        Assert.NotNull(CycleRestart.WhyNoEscape(Ok() with { BlockedSince = since, Now = T0 + TimeSpan.FromMinutes(5) }));
    }

    private sealed class Device : IInputDevice
    {
        public readonly List<string> Events = [];

        public (int X, int Y) CursorPosition() => (0, 0);
        public bool IsForeground(IntPtr window) => true;
        public void MoveTo(int x, int y) { }
        public void LeftDown() => Events.Add("left down");
        public void LeftUp() => Events.Add("left up");
        public void KeyDown(ushort scanCode) => Events.Add($"down 0x{scanCode:X2}");
        public void KeyUp(ushort scanCode) => Events.Add($"up 0x{scanCode:X2}");
    }

    private static (ActionController, Device) Make(Func<DateTime>? lastKey = null)
    {
        var device = new Device();
        var context = new ActionContext
        {
            GameWindow = () => new IntPtr(42),
            GameVisible = () => true,
            // L'écran n'est pas en jeu : c'est justement le cas de la relance.
            ScreenNotReady = () => "fenêtre du jeu ouverte (inconnue)",
            LastPhysicalKey = lastKey ?? (() => DateTime.MinValue),
        };
        var controller = new ActionController(device, context, random: new Random(1), delay: (_, t) => { t.ThrowIfCancellationRequested(); return Task.CompletedTask; });
        return (controller, device);
    }

    [Fact]
    public async Task EscapeGoesOnlyThroughItsOwnPathAndKeepsTheOtherSafeties()
    {
        var (controller, device) = Make();
        // Chemin ordinaire : Échap toujours refusée (pas dans la liste permise).
        Assert.Equal(ActionOutcome.Refuse, (await controller.PressAsync("essai", GameKeys.Escape)).Outcome);
        Assert.DoesNotContain(GameKeys.Escape, GameKeys.Allowed.Keys);
        Assert.Empty(device.Events);
        // Chemin dédié : une touche Échap, malgré l'écran pas en jeu.
        Assert.True((await controller.PressRestartEscapeAsync("relance")).Done);
        Assert.Equal(["down 0x01", "up 0x01"], device.Events);
        device.Events.Clear();
        // Arrêt (F7, F8, sécurité) : refusée.
        controller.Halt("pause F7", HaltKind.Securite);
        Assert.Equal(ActionOutcome.Refuse, (await controller.PressRestartEscapeAsync("relance")).Outcome);
        Assert.Empty(device.Events);
    }

    [Fact]
    public async Task EscapeIsRefusedWhileJulienTypes()
    {
        var (controller, device) = Make(() => DateTime.Now);
        Assert.Equal(ActionOutcome.Refuse, (await controller.PressRestartEscapeAsync("relance")).Outcome);
        Assert.Empty(device.Events);
    }

    [Fact]
    public async Task OtherKeysStillNeedTheScreenInGame()
    {
        var (controller, device) = Make();
        Assert.Equal(ActionOutcome.Refuse, (await controller.PressAsync("essai", GameKeys.E)).Outcome);
        Assert.Empty(device.Events);
    }
}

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
    };

    [Fact]
    public void EscapeIsAllowedOnlyAfterFiveMinutesOfBlockedScreen()
    {
        Assert.Null(CycleRestart.WhyNoEscape(Ok()));
        Assert.NotNull(CycleRestart.WhyNoEscape(Ok() with { Now = T0 + CycleRestart.EscapeAfter - TimeSpan.FromSeconds(1) }));
        Assert.NotNull(CycleRestart.WhyNoEscape(Ok() with { BlockedSince = null }));
    }

    [Fact]
    public void EscapeIsNeverSentInAnyOtherCase()
    {
        var refused = new[]
        {
            Ok() with { Cause = RestartCause.ServeurEnPanne },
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
            Ok() with { StartupOrLoading = true },
        };
        foreach (var input in refused)
        {
            Assert.NotNull(CycleRestart.WhyNoEscape(input));
        }
    }

    [Fact]
    public void ScreenNotBackInGameAfterEscapeIsAFinalStop()
    {
        Assert.Equal(EscapeAfterVerdict.EnJeu, CycleRestart.AfterEscape(true, TimeSpan.FromSeconds(2)));
        Assert.Equal(EscapeAfterVerdict.Attendre, CycleRestart.AfterEscape(false, TimeSpan.FromSeconds(14)));
        // Menu du jeu (ou tout écran pas en jeu) 15 s après : arrêt définitif, dans le doute.
        Assert.Equal(EscapeAfterVerdict.Arret, CycleRestart.AfterEscape(false, CycleRestart.EscapeProof));
        Assert.Equal(EscapeAfterVerdict.Arret, CycleRestart.AfterEscape(false, TimeSpan.FromMinutes(3)));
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

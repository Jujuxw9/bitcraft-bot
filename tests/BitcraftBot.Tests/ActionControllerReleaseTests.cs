using BitcraftBot.Input.Actions;
using BitcraftBot.Input.Human;

namespace BitcraftBot.Tests;

// Relâchement des touches : une touche que Windows refuse de relâcher n'empêche pas de relâcher les autres.
public class ActionControllerReleaseTests
{
    private sealed class FailingDevice : IInputDevice
    {
        public readonly List<string> Events = [];
        public readonly HashSet<ushort> Down = [];
        public readonly HashSet<ushort> FailUp = [];
        public bool FailLeftUp;
        public bool LeftIsDown;
        public Action? OnKeyDown;

        public (int X, int Y) Cursor = (100, 100);

        public (int X, int Y) CursorPosition() => Cursor;
        public bool IsForeground(IntPtr window) => true;
        public void MoveTo(int x, int y) => Cursor = (x, y);
        public void LeftDown() { LeftIsDown = true; Events.Add("left down"); }

        public void LeftUp()
        {
            Events.Add("left up");
            if (FailLeftUp)
            {
                throw new InvalidOperationException("Envoi refusé par Windows (code 5).");
            }
            LeftIsDown = false;
        }

        public void KeyDown(ushort scanCode) { Down.Add(scanCode); Events.Add($"down {GameKeys.Name(scanCode)}"); OnKeyDown?.Invoke(); }

        public void KeyUp(ushort scanCode)
        {
            Events.Add($"up {GameKeys.Name(scanCode)}");
            if (FailUp.Contains(scanCode))
            {
                throw new InvalidOperationException("Envoi refusé par Windows (code 5).");
            }
            Down.Remove(scanCode);
        }
    }

    private static readonly Func<int, CancellationToken, Task> NoWait = (_, token) =>
    {
        token.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    };

    private static (ActionController Controller, FailingDevice Device, List<string> Log) Make()
    {
        var device = new FailingDevice();
        var context = new ActionContext
        {
            GameWindow = () => new IntPtr(42),
            GameVisible = () => true,
        };
        var controller = new ActionController(device, context, random: new Random(1), delay: NoWait);
        var log = new List<string>();
        controller.Log += (level, message) => log.Add($"{level}: {message}");
        return (controller, device, log);
    }

    [Fact]
    public async Task Une_touche_qui_echoue_n_empeche_pas_les_autres_d_etre_relachees()
    {
        var (controller, device, log) = Make();
        device.FailUp.Add(GameKeys.E);
        var result = await controller.PressAsync("Repas", GameKeys.Shift, GameKeys.E);
        // E a échoué, mais Maj a quand même été relâchée ; l'erreur est rendue à la fin.
        Assert.Equal(ActionOutcome.Erreur, result.Outcome);
        Assert.Equal(["down Maj", "down E", "up E", "up Maj"], device.Events);
        Assert.DoesNotContain(GameKeys.Shift, device.Down);
        Assert.Contains(log, l => l.StartsWith("Erreur: Touche E pas relâchée"));
        Assert.True(controller.HoldsInput);
    }

    [Fact]
    public async Task Relachement_general_reessaie_la_touche_restee_tenue()
    {
        var (controller, device, _) = Make();
        device.FailUp.Add(GameKeys.E);
        await controller.PressAsync("Repas", GameKeys.Shift, GameKeys.E);
        device.FailUp.Clear();
        Assert.Equal(0, controller.ReleaseAll("essai"));
        Assert.Empty(device.Down);
        Assert.False(controller.HoldsInput);
    }

    [Fact]
    public async Task Pendant_un_arret_l_echec_du_relachement_ne_leve_pas()
    {
        var (controller, device, log) = Make();
        device.FailUp.Add(GameKeys.Shift);
        device.OnKeyDown = () => { if (device.Down.Count == 1) controller.Halt("fermeture du bot", HaltKind.Securite); };
        var result = await controller.PressAsync("Repas", GameKeys.Shift, GameKeys.E);
        Assert.Equal(ActionOutcome.Interrompu, result.Outcome);
        Assert.Contains(log, l => l.StartsWith("Erreur: Touche Maj pas relâchée"));
    }

    [Fact]
    public async Task Bouton_qui_echoue_est_journalise_et_retente_par_le_relachement_general()
    {
        var (controller, device, _) = Make();
        device.FailLeftUp = true;
        var result = await controller.ClickAsync("Clic", 900, 500, new SafeArea(0, 0, 1919, 1079), new HumanMouse(new Random(3)));
        Assert.Equal(ActionOutcome.Erreur, result.Outcome);
        Assert.True(device.LeftIsDown);
        Assert.True(controller.HoldsInput);
        device.FailLeftUp = false;
        Assert.Equal(0, controller.ReleaseAll("essai"));
        Assert.False(device.LeftIsDown);
    }

    [Fact]
    public void Relachement_general_sans_rien_de_tenu_n_envoie_rien()
    {
        var (controller, device, log) = Make();
        Assert.Equal(0, controller.ReleaseAll("essai"));
        Assert.Empty(device.Events);
        Assert.Empty(log);
    }

    [Fact]
    public async Task Relachement_general_ne_leve_jamais()
    {
        var (controller, device, _) = Make();
        device.FailUp.Add(GameKeys.Shift);
        device.FailUp.Add(GameKeys.E);
        await controller.PressAsync("Repas", GameKeys.Shift, GameKeys.E);
        Assert.Equal(2, controller.ReleaseAll("essai"));
    }
}

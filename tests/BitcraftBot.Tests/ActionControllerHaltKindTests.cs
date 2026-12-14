using BitcraftBot.Input.Actions;
using BitcraftBot.Input.Human;

namespace BitcraftBot.Tests;

// D-099 : un blocage de tâche laisse partir les capacités ; un arrêt de sécurité les arrête aussi.
public class ActionControllerHaltKindTests
{
    private sealed class Device : IInputDevice
    {
        public readonly List<string> Events = [];
        public (int X, int Y) Cursor = (100, 100);
        public Func<(int X, int Y), (int X, int Y)>? CursorOverride;

        public (int X, int Y) CursorPosition() => CursorOverride?.Invoke(Cursor) ?? Cursor;
        public bool IsForeground(IntPtr window) => true;
        public void MoveTo(int x, int y) => Cursor = (x, y);
        public void LeftDown() => Events.Add("left down");
        public void LeftUp() => Events.Add("left up");
        public void KeyDown(ushort scanCode) => Events.Add($"down {GameKeys.Name(scanCode)}");
        public void KeyUp(ushort scanCode) => Events.Add($"up {GameKeys.Name(scanCode)}");
    }

    private static (ActionController Controller, Device Device) Make()
    {
        var device = new Device();
        var context = new ActionContext { GameWindow = () => new IntPtr(42), GameVisible = () => true };
        var controller = new ActionController(device, context, random: new Random(1), delay: (_, t) => { t.ThrowIfCancellationRequested(); return Task.CompletedTask; });
        return (controller, device);
    }

    private static ushort AbilityKey => GameKeys.ForSlot(7)!.Value;

    [Fact]
    public async Task Blocage_de_tache_laisse_partir_les_capacites()
    {
        var (controller, _) = Make();
        controller.Halt("premier coup : M a lancé autre chose qu'une récolte, vérifier le jeu");
        Assert.False(controller.IsSafetyHalt);
        Assert.Null(controller.WhyNotIndependent());
        Assert.True((await controller.PressIndependentAsync("Capacité", AbilityKey)).Done);
    }

    [Theory]
    [InlineData("écran : mort du personnage")]
    [InlineData("serveur : connecté ailleurs")]
    [InlineData("arrêt demandé (F8)")]
    [InlineData("erreur inattendue")]
    public async Task Arret_de_securite_arrete_aussi_les_capacites(string reason)
    {
        var (controller, device) = Make();
        controller.Halt(reason, HaltKind.Securite);
        Assert.True(controller.IsSafetyHalt);
        Assert.NotNull(controller.WhyNotIndependent());
        Assert.Equal(ActionOutcome.Refuse, (await controller.PressIndependentAsync("Capacité", AbilityKey)).Outcome);
        Assert.Empty(device.Events);
    }

    [Fact]
    public async Task Securite_apres_un_blocage_prend_la_place_du_blocage()
    {
        var (controller, _) = Make();
        controller.Halt("pause (F7)");
        controller.Halt("écran : mort du personnage", HaltKind.Securite);
        Assert.True(controller.IsSafetyHalt);
        Assert.Equal("écran : mort du personnage", controller.HaltReason);
        Assert.Equal(ActionOutcome.Refuse, (await controller.PressIndependentAsync("Capacité", AbilityKey)).Outcome);
    }

    [Fact]
    public void Blocage_apres_une_securite_ne_l_affaiblit_pas()
    {
        var (controller, _) = Make();
        controller.Halt("écran : mort du personnage", HaltKind.Securite);
        controller.Halt("premier coup raté");
        Assert.True(controller.IsSafetyHalt);
        Assert.Equal("écran : mort du personnage", controller.HaltReason);
    }

    [Fact]
    public async Task Reprise_explicite_leve_l_arret_de_securite()
    {
        var (controller, _) = Make();
        controller.Halt("écran : mort du personnage", HaltKind.Securite);
        controller.Resume("reprise demandée (F7)");
        Assert.False(controller.IsHalted);
        Assert.False(controller.IsSafetyHalt);
        Assert.True((await controller.PressIndependentAsync("Capacité", AbilityKey)).Done);
    }

    [Fact]
    public async Task Souris_bougee_est_un_arret_de_securite()
    {
        var (controller, device) = Make();
        var moves = 0;
        device.CursorOverride = c => ++moves > 3 ? (c.X + 50, c.Y) : c;
        var result = await controller.ClickAsync("Clic", 900, 500, new SafeArea(0, 0, 1919, 1079), new HumanMouse(new Random(3)));
        Assert.Equal(ActionOutcome.Interrompu, result.Outcome);
        Assert.True(controller.IsSafetyHalt);
        Assert.NotNull(controller.WhyNotIndependent());
    }
}

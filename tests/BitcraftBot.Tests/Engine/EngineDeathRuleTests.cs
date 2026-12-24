using BitcraftBot.Engine;
using BitcraftBot.Input.Actions;
using BitcraftBot.Input.Human;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.World;
using BitcraftBot.Sim;

namespace BitcraftBot.Tests.EngineTests;

// Une mort pendant le cycle : la fenêtre laisse le module danger faire « Get Up » au lieu de poser un arrêt de sécurité.
[Collection(DangerMemory.Name)]
public class EngineDeathRuleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 22, 0, 0, TimeSpan.FromHours(1));
    private static readonly ScreenReading Dead = GameScreenClassifier.ClassifyVeil("KNOCKED OUT Go Home Get Up", 0.99);
    private static readonly ScreenReading Blank = GameScreenClassifier.ClassifyVeil("", 0.99);
    private static readonly ScreenReading Elsewhere = GameScreenClassifier.ClassifyVeil("You have Logged in elsewhere LOGOUT", 0.99);

    [Theory]
    [InlineData(PlayerEventKind.Death, true, false)]
    [InlineData(PlayerEventKind.Death, false, true)]
    [InlineData(PlayerEventKind.ServerTeleport, true, true)]
    [InlineData(PlayerEventKind.SignedOut, true, true)]
    public void SeuleUneMortPendantLeCycleNArretePas(PlayerEventKind kind, bool cycle, bool stops) =>
        Assert.Equal(stops, DeathRule.StopsBot(new PlayerEvent(kind, "PlayerDied", "texte", StopsBot: true), cycle));

    [Fact]
    public void LeVoileNEstCeluiDeLaMortQueSiLeServeurMontreLePersonnageATerre()
    {
        Assert.True(DeathRule.VeilIsHandled(true, Now, Now));
        Assert.True(DeathRule.VeilIsHandled(true, Now - TimeSpan.FromSeconds(10), Now));
        Assert.False(DeathRule.VeilIsHandled(true, Now - TimeSpan.FromSeconds(20), Now));
        Assert.False(DeathRule.VeilIsHandled(true, null, Now));
        Assert.False(DeathRule.VeilIsHandled(false, Now, Now));
    }

    [Fact]
    public void LeVoileDeLaMortNArretePasPendantLeCycle()
    {
        var watch = new VeilWatch();
        for (var i = 0; i < 10; i++)
        {
            Assert.Null(watch.Update(Dead, deathHandled: true));
            Assert.Null(watch.Update(Blank, deathHandled: true));
        }
        // Le cycle s'arrête pendant ce voile (5e mort) : arrêt posé tout de suite, une fois.
        Assert.Equal("personnage mort (voile du jeu)", watch.Update(Dead));
        Assert.Null(watch.Update(Dead));
    }

    [Fact]
    public void ConnecteAilleursArreteToujours()
    {
        var watch = new VeilWatch();
        Assert.Null(watch.Update(Blank, deathHandled: true));
        Assert.Equal("compte connecté ailleurs (voile du jeu)", watch.Update(Elsewhere, deathHandled: true));
    }

    private sealed class Device : IInputDevice
    {
        public int Clicks;
        public (int X, int Y) At = (100, 100);
        public (int X, int Y) Cursor = (100, 100);

        public (int X, int Y) CursorPosition() => Cursor;
        public bool IsForeground(IntPtr window) => true;
        public void MoveTo(int x, int y) => Cursor = (x, y);
        public void LeftDown()
        {
            Clicks++;
            At = Cursor;
        }
        public void LeftUp() { }
        public void KeyDown(ushort scanCode) { }
        public void KeyUp(ushort scanCode) { }
    }

    private static readonly SafeArea Middle = new(480, 270, 1440, 810);

    private static (ActionController, Device) UnderTheVeil()
    {
        var device = new Device();
        var context = new ActionContext { GameWindow = () => new IntPtr(42), GameVisible = () => true, ScreenNotReady = () => "personnage à terre" };
        return (new ActionController(device, context, random: new Random(1), delay: (_, t) => { t.ThrowIfCancellationRequested(); return Task.CompletedTask; }), device);
    }

    [Fact]
    public async Task SeulLeClicGetUpPartSousLeVoile()
    {
        var (controller, device) = UnderTheVeil();
        var mouse = new HumanMouse(new Random(1));
        Assert.False((await controller.ClickAsync("clic", 900, 600, Middle, mouse)).Done);
        Assert.Equal(0, device.Clicks);
        Assert.True((await controller.ClickGetUpAsync("Get Up", 900, 600, Middle, mouse, () => null)).Done);
        Assert.Equal(1, device.Clicks);
        Assert.InRange(device.At.X, 870, 930);
        Assert.InRange(device.At.Y, 588, 612);
    }

    [Fact]
    public async Task PasDeClicGetUpSiDeboutOuArrete()
    {
        var (controller, device) = UnderTheVeil();
        var mouse = new HumanMouse(new Random(1));
        Assert.False((await controller.ClickGetUpAsync("Get Up", 900, 600, Middle, mouse, () => "le personnage n'est plus à terre")).Done);
        controller.Halt("grande carte du jeu peut-être restée ouverte");
        Assert.False((await controller.ClickGetUpAsync("Get Up", 900, 600, Middle, mouse, () => null)).Done);
        controller.Halt("F8", HaltKind.Securite);
        Assert.False((await controller.ClickGetUpAsync("Get Up", 900, 600, Middle, mouse, () => null)).Done);
        Assert.Equal(0, device.Clicks);
    }

    // Nuit dure avec au moins une mort : l'ancien bot s'arrêtait à la première, le nouveau se relève et continue.
    [Fact]
    public async Task ApresUneMortLaNuitContinue()
    {
        // Première graine où un ennemi met le personnage à terre (toujours la même : le simulateur est reproductible).
        // 24/12 : ennemis du simulateur alignés sur le jeu (poursuite à 6,7 cases, morsure à 1,7) : un ennemi par heure ne tue plus ; 4.
        var cfg = SimConfig.Scenario("dur", 3101) with { KillerShare = 1, EnemyPerHour = 4 };
        var before = await NightAsync(cfg with { CycleHandlesDeath = false });
        // 24/12 soir (v0.5.27, touche de la carte) : les tirages ont changé ; la graine 3101 a sa mort pendant l'attente d'une relance
        // (fenêtre du serveur), la nuit finit alors sur cette fenêtre. On prend la première graine où la mort finit la nuit.
        for (var i = 0; i < 30 && (before.World.Tally.Deaths == 0 || !before.EndReason.Contains("mort", StringComparison.Ordinal)); i++)
        {
            cfg = cfg with { Seed = cfg.Seed + 1 };
            before = await NightAsync(cfg with { CycleHandlesDeath = false });
        }
        Assert.Equal(1, before.World.Tally.Deaths);
        Assert.Contains("mort", before.EndReason, StringComparison.Ordinal);
        Assert.True(before.World.Down);
        var after = await NightAsync(cfg);
        Assert.True(after.World.Tally.Deaths >= 1);
        // Pas les troncs : des ennemis chaque heure peuvent empêcher tout nouveau dépôt. Le bot se relève et travaille encore.
        // Mort tardive (graine trouvée près de la fin) : la nuit doit alors aller au bout.
        Assert.True(after.EndedAt > before.EndedAt + TimeSpan.FromMinutes(30) || after.EndReason.Contains("fin de la nuit", StringComparison.Ordinal),
            $"{before.EndedAt} puis {after.EndedAt} : {after.EndReason}");
    }

    private static async Task<NightRunner> NightAsync(SimConfig cfg)
    {
        var night = new NightRunner(cfg, assist: false) { EscapeAfter5Min = true };
        await night.RunAsync().WaitAsync(TimeSpan.FromSeconds(120));
        return night;
    }
}

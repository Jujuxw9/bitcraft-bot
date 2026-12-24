using BitcraftBot.Input.Actions;
using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests;

// 24/12 (essai v0.5.24, coupes à la main de Julien) : 3 reprises après l'endurance perdues, « aucun clic retenu »
// (10h05, 10h56 : clic sur un arbre lointain, personnage arrivé en marchant) ou « caméra tournée » (10h11).
// Sans point valable, le bot vise maintenant l'arbre lui-même (ResumeStep.Viser), sauf pendant une tâche du moteur.
public class ResumeAimTests
{
    private const ulong Pine = 42;
    private const ulong Neighbour = 43;
    private static readonly DateTimeOffset T0 = new(2026, 12, 24, 9, 58, 21, TimeSpan.Zero);
    private static readonly ServerPosition Here = new(6805, 9381);

    private static NearbyResource Res(ulong id) =>
        new(id, WildTrees.IdOf("Young Pine Tree"), "Young Pine Tree", 4, "Tree", Here, 1) { Health = 17756, MaxHealth = 20000 };

    private static ResumeInput In(double seconds, string? action, double stamina, ClickPoint? click = null, int cameraMoves = 0,
        ulong actionTarget = Pine, bool engine = false) => new()
        {
            Now = T0.AddSeconds(seconds),
            Enabled = true,
            Action = action is null ? null : new ActionInfo(action, 0, 1000, actionTarget, null),
            Position = Here,
            Stamina = stamina,
            MaxStamina = 305,
            Resources = [Res(Pine), Res(Neighbour)],
            LastClick = click,
            CameraMoves = cameraMoves,
            BotRelaunches = engine,
        };

    // Coupe lancée par un clic sur un arbre lointain (personnage arrivé en marchant) : aucun point retenu.
    private static HarvestResume Exhausted(bool engine = false)
    {
        var r = new HarvestResume();
        var walkedClick = new ClickPoint(945, 392, T0.AddSeconds(-8.5), new ServerPosition(Here.X + 30, Here.Z), 0);
        r.Update(In(0, "Extract", 300, walkedClick, engine: engine));
        Assert.Null(r.Point);
        Assert.Contains("faute d'endurance", r.Update(In(366, null, 1, walkedClick, engine: engine)).Log);
        return r;
    }

    [Fact]
    public void Trial1005NoClickKeptBotAimsAndKeepsItsPoint()
    {
        var r = Exhausted();
        var aim = r.Update(In(400, null, 300));
        Assert.Equal(ResumeStep.Viser, aim.Step);
        Assert.Equal(Pine, aim.Resource);
        Assert.Contains("vise l'arbre lui-même", aim.Log);
        // La visée prend son temps (W, image, contour) : pas d'échec compté avant AimTimeout.
        Assert.Equal(ResumeStep.Rien, r.Update(In(430, null, 300)).Step);
        Assert.Equal(0, r.Failures);
        // Le premier coup du bot pose son point (comme un clic) juste avant M, puis le serveur montre la coupe.
        var botPoint = new ClickPoint(930, 489, T0.AddSeconds(431), Here, 0);
        var ok = r.Update(In(432, "Extract", 299, botPoint));
        Assert.Contains("reprise (confirmé", ok.Log);
        Assert.False(ok.Alert);
        Assert.Equal(botPoint, r.Point);
        // Pause suivante : simple M sur le point de la visée.
        r.Update(In(800, null, 1, botPoint));
        var again = r.Update(In(840, null, 300, botPoint));
        Assert.Equal(ResumeStep.Interact, again.Step);
        Assert.Equal((930, 489), (again.X, again.Y));
    }

    [Fact]
    public void Trial1011CameraTurnedBotAims()
    {
        var click = new ClickPoint(945, 392, T0.AddSeconds(-1), Here, 0);
        var r = new HarvestResume();
        r.Update(In(0, "Extract", 300, click));
        Assert.Equal(click, r.Point);
        r.Update(In(366, null, 1, click));
        var aim = r.Update(In(400, null, 300, click, cameraMoves: 3));
        Assert.Equal(ResumeStep.Viser, aim.Step);
        Assert.Contains("caméra tournée", aim.Log);
    }

    [Fact]
    public void AimRefusedNowIsAskedAgainWithoutFailure()
    {
        var r = Exhausted();
        Assert.Equal(ResumeStep.Viser, r.Update(In(400, null, 300)).Step);
        r.NotSent(); // contrôleur occupé (geste en cours, F7…)
        var again = r.Update(In(401, null, 300));
        Assert.Equal(ResumeStep.Viser, again.Step);
        Assert.Null(again.Log); // pas une ligne de journal toutes les 0,7 s
        Assert.Equal(0, r.Failures);
    }

    [Fact]
    public void TwoFailedAimsStopWithAClearAlert()
    {
        var r = Exhausted();
        Assert.Equal(ResumeStep.Viser, r.Update(In(400, null, 300)).Step);
        r.AimFailed();
        var retry = r.Update(In(410, null, 300));
        Assert.Contains("nouvel essai", retry.Log);
        Assert.Equal(ResumeStep.Viser, r.Update(In(411, null, 300)).Step);
        r.AimFailed();
        var stop = r.Update(In(420, null, 300));
        Assert.True(stop.Alert);
        Assert.Contains("cliquez une fois sur l'arbre", stop.Log);
        Assert.False(r.Active);
    }

    [Fact]
    public void AimWithoutAnyAnswerTimesOut()
    {
        var r = Exhausted();
        r.Update(In(400, null, 300));
        var late = r.Update(In(400 + HarvestResume.AimTimeout.TotalSeconds + 1, null, 300));
        Assert.Contains("nouvel essai", late.Log);
        Assert.Equal(1, r.Failures);
    }

    [Fact]
    public void AimMayTakeASameTierNeighbour()
    {
        var r = Exhausted();
        r.Update(In(400, null, 300));
        var d = r.Update(In(420, "Extract", 299, actionTarget: Neighbour));
        Assert.False(d.Alert);
        Assert.Contains("voisin", d.Log);
        Assert.True(r.Active);
    }

    [Fact]
    public void DuringAnEngineTaskTheEngineRelaunchesNotTheResume()
    {
        var r = Exhausted(engine: true);
        var d = r.Update(In(400, null, 300, engine: true));
        Assert.Equal(ResumeStep.Rien, d.Step);
        Assert.Contains("relance la coupe elle-même", d.Log);
        Assert.False(r.Active);
    }

    [Fact]
    public void BotCutIsNotResumedAloneOnceTheEngineStopped()
    {
        // Relecture croisée du 24/12 : coupe de la tâche du bot, pause d'endurance, puis la tâche s'arrête (8 h, F8, panne, attente
        // d'une relance). Avant : la visée de la reprise relançait seule la coupe, moteur arrêté. Même chose avec un point valable.
        var r = Exhausted(engine: true);
        var d = r.Update(In(400, null, 300, engine: false));
        Assert.Equal(ResumeStep.Rien, d.Step);
        Assert.Contains("tâche du bot", d.Log);
        Assert.False(r.Active);
        var click = new ClickPoint(945, 392, T0.AddSeconds(-1), Here, 0);
        var withPoint = new HarvestResume();
        withPoint.Update(In(0, "Extract", 300, click, engine: true));
        withPoint.Update(In(366, null, 1, click, engine: true));
        Assert.Equal(ResumeStep.Rien, withPoint.Update(In(400, null, 300, click)).Step);
        // Coupe suivante à la main (moteur arrêté) : la reprise revient comme avant.
        var manual = Exhausted();
        Assert.Equal(ResumeStep.Viser, manual.Update(In(400, null, 300)).Step);
    }

    [Fact]
    public void HandCutAfterABotTaskIsResumedAsBefore()
    {
        // Relecture PR 107 : tâche du bot (rien de suivi), F8, puis Julien coupe lui-même : sa coupe se reprend toujours.
        var r = new HarvestResume();
        r.Update(In(0, null, 300, engine: true));
        r.Update(In(10, "Extract", 300));
        r.Update(In(366, null, 1));
        Assert.Equal(ResumeStep.Viser, r.Update(In(400, null, 300)).Step);
        // Coupe du bot en pause, moteur arrêté, Julien relance lui-même la coupe : la pause suivante se reprend.
        var b = Exhausted(engine: true);
        b.Update(In(380, "Extract", 300));
        b.Update(In(700, null, 1));
        Assert.Equal(ResumeStep.Viser, b.Update(In(740, null, 300)).Step);
    }

    [Fact]
    public void ValidPointStillUsesPlainInteract()
    {
        var click = new ClickPoint(945, 392, T0.AddSeconds(-1), Here, 0);
        var r = new HarvestResume();
        r.Update(In(0, "Extract", 300, click));
        r.Update(In(366, null, 1, click));
        Assert.Equal(ResumeStep.Interact, r.Update(In(400, null, 300, click)).Step);
    }
}

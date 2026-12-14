using BitcraftBot.Engine;

namespace BitcraftBot.Tests.EngineTests;

// Moteur : les gardes (arrêt de sécurité, panne du serveur courte ou longue, attaque, faim, pause, F8).
public class EngineGuardsTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);

    private static GuardInput At(double seconds, double? health = 100, double? satiation = 50, string? trouble = null,
        string? halt = null, bool pause = false, string? stop = null) => new()
    {
        Now = T0.AddSeconds(seconds),
        Health = health,
        Satiation = satiation,
        Trouble = trouble,
        SafetyHalt = halt,
        PauseRequested = pause,
        StopRequested = stop,
    };

    [Fact]
    public void SafetyHaltStopsAndKeepsTheReason()
    {
        var v = new Guards().Evaluate(At(0, halt: "M sans récolte", pause: true));
        Assert.Equal(GuardAction.Stop, v.Action);
        Assert.Equal(StopKind.ArretSecurite, v.End!.Kind);
        Assert.Contains("M sans récolte", v.End.Reason);
    }

    [Fact]
    public void ShortTroubleWaitsThenContinues()
    {
        var g = new Guards();
        var first = g.Evaluate(At(0, trouble: "lecteur muet"));
        Assert.Equal(GuardAction.Wait, first.Action);
        Assert.Equal(EngineState.EnAttente, first.WaitState);
        Assert.Equal(GuardAction.Wait, g.Evaluate(At(110, trouble: "lecteur muet")).Action);
        // Revenu sain avant 2 min : la tâche continue.
        Assert.Equal(GuardAction.Continue, g.Evaluate(At(115)).Action);
        // Une nouvelle panne repart de zéro.
        Assert.Equal(GuardAction.Wait, g.Evaluate(At(200, trouble: "lecteur muet")).Action);
        Assert.Equal(GuardAction.Wait, g.Evaluate(At(300, trouble: "lecteur muet")).Action);
    }

    [Fact]
    public void LongTroubleStops()
    {
        var g = new Guards();
        g.Evaluate(At(0, trouble: "lecteur muet"));
        var v = g.Evaluate(At(120, trouble: "lecteur muet"));
        Assert.Equal(GuardAction.Stop, v.Action);
        Assert.Equal(StopKind.ArretSecurite, v.End!.Kind);
        Assert.Contains("lecteur muet", v.End.Reason);
    }

    [Fact]
    public void FallingHealthIsAnAttack()
    {
        var g = new Guards();
        Assert.Equal(GuardAction.Continue, g.Evaluate(At(0, health: 100)).Action);
        var v = g.Evaluate(At(1, health: 92));
        Assert.Equal(GuardAction.Stop, v.Action);
        Assert.Equal(StopKind.Attaque, v.End!.Kind);
        Assert.StartsWith("attaqué", v.End.Reason);
    }

    [Fact]
    public void HealthLostDuringAnOutageIsSeenOnReturn()
    {
        var g = new Guards();
        g.Evaluate(At(0, health: 100));
        // Serveur muet : la vie n'est pas jugée (instantané vieux), mais la référence est gardée.
        Assert.Equal(GuardAction.Wait, g.Evaluate(At(5, health: 100, trouble: "lecteur muet")).Action);
        var v = g.Evaluate(At(30, health: 70));
        Assert.Equal(GuardAction.Stop, v.Action);
        Assert.Equal(StopKind.Attaque, v.End!.Kind);
    }

    [Fact]
    public void UnknownSatiationCountsAsAnAttack()
    {
        // Satiété pas lue : on ne suppose pas la faim (prudence).
        var g = new Guards();
        g.Evaluate(At(0, health: 100, satiation: null));
        Assert.Equal(StopKind.Attaque, g.Evaluate(At(1, health: 90, satiation: null)).End!.Kind);
    }

    [Fact]
    public void HungerIsNotAnAttack()
    {
        var g = new Guards();
        g.Evaluate(At(0, health: 100, satiation: 0));
        Assert.Equal(GuardAction.Continue, g.Evaluate(At(1, health: 95, satiation: 0)).Action);
        Assert.Equal(GuardAction.Continue, g.Evaluate(At(2, health: 90, satiation: 0)).Action);
        // Il mange : la référence est la vie d'après la faim, pas celle d'avant.
        Assert.Equal(GuardAction.Continue, g.Evaluate(At(3, health: 90, satiation: 20)).Action);
        // Mais une vraie baisse ensuite est une attaque.
        Assert.Equal(StopKind.Attaque, g.Evaluate(At(4, health: 80, satiation: 20)).End!.Kind);
    }

    [Fact]
    public void RisingHealthAndTinyNoiseAreFine()
    {
        var g = new Guards();
        g.Evaluate(At(0, health: 50));
        Assert.Equal(GuardAction.Continue, g.Evaluate(At(1, health: 60)).Action);
        Assert.Equal(GuardAction.Continue, g.Evaluate(At(2, health: 59.8)).Action);
        Assert.Equal(GuardAction.Stop, g.Evaluate(At(3, health: 55)).Action);
    }

    [Fact]
    public void PauseWaitsAndStopStops()
    {
        var g = new Guards();
        var p = g.Evaluate(At(0, pause: true));
        Assert.Equal(GuardAction.Wait, p.Action);
        Assert.Equal(EngineState.EnPause, p.WaitState);
        var s = g.Evaluate(At(1, pause: true, stop: "F8"));
        Assert.Equal(GuardAction.Stop, s.Action);
        Assert.Equal(new TaskEnd(StopKind.ArretDemande, "F8"), s.End);
    }
}

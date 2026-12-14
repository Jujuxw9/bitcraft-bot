using BitcraftBot.Core.Logging;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// Moteur (chantier 3) : le TaskRunner. Une tâche à la fois, fin toujours propre, pause, arrêt, état juste.
public class EngineRunnerTests
{
    private static readonly TimeSpan RealLimit = TimeSpan.FromSeconds(10);

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    [Fact]
    public async Task OnlyOneTaskAtATime()
    {
        var h = new EngineHarness();
        var release = NewSignal();
        var first = new ScriptTask("Première", async ctx =>
        {
            await release.Task.WaitAsync(ctx.Token);
            return TaskEnd.Finished("finie");
        });
        Assert.Null(h.Runner.Start(first));
        Assert.True(h.Runner.IsBusy);
        var refused = h.Runner.Start(new ScriptTask("Seconde", _ => Task.FromResult(TaskEnd.Finished("x"))));
        Assert.NotNull(refused);
        Assert.Contains("Première", refused);
        release.SetResult();
        await h.Runner.Completion.WaitAsync(RealLimit);
        Assert.False(h.Runner.IsBusy);
        // Une fois libre, une nouvelle tâche est acceptée.
        var stop = await h.RunAsync(new ScriptTask("Seconde", _ => Task.FromResult(TaskEnd.Finished("seconde finie"))));
        Assert.Equal("seconde finie", stop.Reason);
        Assert.Equal("Seconde", stop.TaskName);
    }

    public static TheoryData<string> Endings => ["succès", "échec", "arrêt", "exception"];

    [Theory]
    [MemberData(nameof(Endings))]
    public async Task AlwaysEndsCleanly(string ending)
    {
        var h = new EngineHarness();
        var task = new ScriptTask("Essai", async ctx =>
        {
            ctx.BeginStep("Seule étape");
            switch (ending)
            {
                case "succès":
                    return TaskEnd.Finished("tout est fait");
                case "échec":
                    return TaskEnd.Failed("raté");
                case "arrêt":
                    // Un geste qui ne finit jamais : seul l'arrêt peut le couper.
                    await ctx.GestureAsync(async t =>
                    {
                        h.Runner.Stop("F8");
                        await Task.Delay(Timeout.Infinite, t);
                        return SkillResult.Ok();
                    });
                    return TaskEnd.Finished("ne doit pas arriver");
                default:
                    throw new InvalidOperationException("panne simulée");
            }
        });
        var stop = await h.RunAsync(task);
        var (kind, reason) = ending switch
        {
            "succès" => (StopKind.Fin, "tout est fait"),
            "échec" => (StopKind.Echec, "raté"),
            "arrêt" => (StopKind.ArretDemande, "F8"),
            _ => (StopKind.Erreur, "arrêtée par une erreur : panne simulée"),
        };
        Assert.Equal(kind, stop.Kind);
        Assert.Equal(reason, stop.Reason);
        Assert.False(h.Runner.IsBusy);
        Assert.Equal(EngineState.Libre, h.Runner.Status.State);
        Assert.Null(h.Runner.Status.TaskName);
        // Toujours relançable.
        var again = await h.RunAsync(new ScriptTask("Encore", _ => Task.FromResult(TaskEnd.Finished("ok"))));
        Assert.Equal("ok", again.Reason);
    }

    [Fact]
    public async Task ExceptionIsLoggedAsError()
    {
        var h = new EngineHarness();
        var stop = await h.RunAsync(new ScriptTask("Essai", _ => throw new InvalidOperationException("boum")));
        Assert.Equal(StopKind.Erreur, stop.Kind);
        Assert.True(h.Log.Has(LogLevel.Erreur, "boum"));
        Assert.True(h.Log.Has(LogLevel.Alerte, "arrêtée par une erreur"));
    }

    [Fact]
    public async Task PauseWaitsForTheGestureThenResumes()
    {
        var h = new EngineHarness();
        var inGesture = NewSignal();
        var releaseGesture = NewSignal();
        var paused = NewSignal();
        var gestureCancelled = false;
        var secondStepStarted = false;
        h.Runner.StatusChanged += s =>
        {
            if (s.State == EngineState.EnPause)
            {
                paused.TrySetResult();
            }
        };
        var task = new ScriptTask("Deux étapes", async ctx =>
        {
            ctx.BeginStep("Geste");
            await ctx.GestureAsync(async t =>
            {
                inGesture.SetResult();
                await releaseGesture.Task;
                gestureCancelled = t.IsCancellationRequested;
                return SkillResult.Ok();
            });
            await ctx.CheckGuardsAsync();
            ctx.BeginStep("Après");
            secondStepStarted = true;
            return TaskEnd.Finished("fini");
        });
        Assert.Null(h.Runner.Start(task));
        await inGesture.Task.WaitAsync(RealLimit);
        h.Runner.Pause();
        // Le geste n'est pas interrompu : il finit, puis la pause prend effet.
        Assert.NotEqual(EngineState.EnPause, h.Runner.Status.State);
        releaseGesture.SetResult();
        await paused.Task.WaitAsync(RealLimit);
        Assert.False(gestureCancelled);
        Assert.False(secondStepStarted);
        Assert.Equal("pause demandée (F7)", h.Runner.Status.WaitReason);
        h.Runner.Resume();
        await h.Runner.Completion.WaitAsync(RealLimit);
        Assert.True(secondStepStarted);
        Assert.Equal(StopKind.Fin, h.Runner.Status.LastStop!.Kind);
        Assert.Contains(h.Statuses, s => s.State == EngineState.EnMarche && s.StepName == "Geste" && s.Version > 1);
    }

    [Fact]
    public async Task StatusIsRightAtEachStep()
    {
        var h = new EngineHarness();
        h.World.Cart = new CartInfo(9, new ServerPosition(0, 0), false, 1, 4, 3);
        var seen = new List<(string? Step, int Count, EngineState State)>();
        var task = new ScriptTask("Comptage", async ctx =>
        {
            ctx.BeginStep("Un");
            seen.Add((h.Runner.Status.StepName, h.Runner.Status.Counters.GetValueOrDefault("pas"), h.Runner.Status.State));
            ctx.Count("pas");
            await ctx.Skills.WaitAsync(TimeSpan.FromSeconds(3), ctx.Token);
            ctx.BeginStep("Deux");
            seen.Add((h.Runner.Status.StepName, h.Runner.Status.Counters.GetValueOrDefault("pas"), h.Runner.Status.State));
            ctx.Count("pas");
            await ctx.CheckGuardsAsync();
            return TaskEnd.Finished("deux pas");
        });
        var start = h.Clock.Now;
        var stop = await h.RunAsync(task);
        Assert.Equal([("Un", 0, EngineState.EnMarche), ("Deux", 1, EngineState.EnMarche)], seen);
        var statuses = h.Statuses.ToList();
        // Versions toujours croissantes, une seule tâche, début noté.
        Assert.True(statuses.Zip(statuses.Skip(1)).All(p => p.Second.Version > p.First.Version));
        Assert.Equal(start, statuses.First().Since);
        Assert.Contains(statuses, s => s.StepName == "Deux" && s.StepSince == start + TimeSpan.FromSeconds(3));
        // Après la fin : libre, compteurs et chariot gardés pour l'affichage, raison donnée.
        var last = h.Runner.Status;
        Assert.Equal(2, last.Counters["pas"]);
        Assert.Equal("1/4", last.Cart!.CargoText);
        Assert.Equal("deux pas", stop.Reason);
        Assert.True(h.Log.Has(LogLevel.Info, "Étape « Un » : début"));
    }

    [Fact]
    public async Task ThrowingSubscriberNeverBreaksTheEngine()
    {
        var h = new EngineHarness();
        h.Runner.StatusChanged += _ => throw new InvalidOperationException("abonné cassé");
        var stop = await h.RunAsync(new ScriptTask("Essai", ctx =>
        {
            ctx.BeginStep("Étape");
            ctx.Count("x");
            return Task.FromResult(TaskEnd.Finished("fini malgré l'abonné"));
        }));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal("fini malgré l'abonné", stop.Reason);
        Assert.True(h.Log.Has(LogLevel.Alerte, "abonné"));
        // Le second abonné (celui du harnais) a tout reçu quand même.
        Assert.Contains(h.Statuses, s => s.State == EngineState.Libre && s.LastStop is not null);
    }

    [Fact]
    public async Task GuardBeatsAGestureAndCancelsIt()
    {
        var h = new EngineHarness();
        var cancelled = false;
        var stop = await h.RunAsync(new ScriptTask("Essai", async ctx =>
        {
            ctx.BeginStep("Geste long");
            await ctx.GestureAsync(async t =>
            {
                // Arrêt de sécurité 2 s plus tard (heure factice), pendant le geste.
                h.Clock.At(TimeSpan.FromSeconds(2), () => h.Gate.Halt = "gestes bloqués");
                try
                {
                    await Task.Delay(Timeout.Infinite, t);
                }
                catch (OperationCanceledException)
                {
                    cancelled = true;
                    throw;
                }
                return SkillResult.Ok();
            });
            return TaskEnd.Finished("ne doit pas arriver");
        }));
        Assert.True(cancelled);
        Assert.Equal(StopKind.ArretSecurite, stop.Kind);
        Assert.Contains("gestes bloqués", stop.Reason);
    }

    [Fact]
    public async Task ShortServerTroubleWaitsThenContinues()
    {
        var h = new EngineHarness();
        var t0 = h.Clock.Now;
        h.World.TroubleAt = now => now < t0 + TimeSpan.FromSeconds(30) ? "aucun message depuis 30 s" : null;
        var stop = await h.RunAsync(new ScriptTask("Essai", async ctx =>
        {
            await ctx.CheckGuardsAsync();
            return TaskEnd.Finished("continuée");
        }));
        Assert.Equal("continuée", stop.Reason);
        Assert.Contains(h.Statuses, s => s.State == EngineState.EnAttente && s.WaitReason!.Contains("serveur", StringComparison.Ordinal));
        Assert.True(h.Clock.Now >= t0 + TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task StopWhenIdleOrTwiceIsHarmless()
    {
        var h = new EngineHarness();
        h.Runner.Stop("rien à arrêter");
        h.Runner.Pause();
        h.Runner.Resume();
        Assert.Equal(EngineState.Libre, h.Runner.Status.State);
        Assert.Empty(h.Statuses);
        var stop = await h.RunAsync(new ScriptTask("Essai", async ctx =>
        {
            h.Runner.Stop("premier");
            h.Runner.Stop("second");
            await ctx.CheckGuardsAsync();
            return TaskEnd.Finished("ne doit pas arriver");
        }));
        Assert.Equal(StopKind.ArretDemande, stop.Kind);
        Assert.Equal("premier", stop.Reason);
    }
}

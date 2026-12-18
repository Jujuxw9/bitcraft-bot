using System.Globalization;
using BitcraftBot.Core.Logging;

namespace BitcraftBot.Engine;

// Ce qu'une tâche reçoit pour travailler : le monde, les savoir-faire, le jeton, et les outils d'étape.
// Règles tenues ici : gardes avant chaque étape et pendant chaque attente (Guards.Poll au plus) ; une garde qui dit
// « arrêt » annule le geste en cours par son jeton ; la pause n'interrompt pas un geste, elle prend effet après.
public sealed class TaskContext
{
    private readonly TaskRunner _runner;
    private string? _step;
    private DateTimeOffset _stepSince;

    internal TaskContext(TaskRunner runner, IWorldView world, ISkills skills, CancellationToken token)
    {
        _runner = runner;
        World = world;
        Skills = skills;
        Token = token;
    }

    public IWorldView World { get; }

    public ISkills Skills { get; }

    // Annulé par Stop (F8) ou par une garde.
    public CancellationToken Token { get; }

    public DateTimeOffset Now => World.Now;

    // Gardes avant une étape : rend la main si tout va bien, attend (pause, panne du serveur) en regardant toutes
    // les Guards.Poll, ou lève TaskStoppedException. Rend le temps passé à attendre.
    public async Task<TimeSpan> CheckGuardsAsync()
    {
        var started = Now;
        var waited = false;
        while (true)
        {
            Token.ThrowIfCancellationRequested();
            var verdict = _runner.EvaluateGuards();
            switch (verdict.Action)
            {
                case GuardAction.Stop:
                    throw new TaskStoppedException(verdict.End!);
                case GuardAction.Wait:
                    if (_runner.EnterWait(verdict.WaitState, verdict.Reason))
                    {
                        Log(LogLevel.Info, $"Tâche en attente : {verdict.Reason}.");
                    }
                    waited = true;
                    await Skills.WaitAsync(Guards.Poll, Token).ConfigureAwait(false);
                    break;
                default:
                    if (waited && _runner.LeaveWait())
                    {
                        Log(LogLevel.Info, "Tâche reprise.");
                    }
                    return waited ? Now - started : TimeSpan.Zero;
            }
        }
    }

    // Début d'une étape : nom affiché, heure de début, ligne de journal.
    public void BeginStep(string name)
    {
        _step = name;
        _stepSince = Now;
        _runner.SetStep(name, _stepSince);
        _runner.ReportBegin(name, _stepSince);
        Log(LogLevel.Info, $"Étape « {name} » : début.");
    }

    // Fin réussie de l'étape, avec la preuve lue sur le serveur.
    public void EndStep(string proof)
    {
        Log(LogLevel.Info, $"Étape « {_step} » réussie en {Elapsed()} : {proof}.");
        _runner.ReportEnd(Now, true, proof);
    }

    // Fin ratée de l'étape, avec la raison.
    public void FailStep(string reason)
    {
        Log(LogLevel.Alerte, $"Étape « {_step} » ratée en {Elapsed()} : {reason}.");
        _runner.ReportEnd(Now, false, reason);
    }

    // Un geste (savoir-faire), surveillé par les gardes toutes les Guards.Poll : une garde « arrêt » annule son jeton
    // et lève TaskStoppedException. La pause et la panne du serveur n'interrompent pas le geste.
    public async Task<SkillResult> GestureAsync(Func<CancellationToken, Task<SkillResult>> gesture)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var running = gesture(cts.Token);
        TaskEnd? stop = null;
        while (!running.IsCompleted && !Token.IsCancellationRequested)
        {
            var tick = Skills.WaitAsync(Guards.Poll, cts.Token);
            await Task.WhenAny(running, tick).ConfigureAwait(false);
            if (running.IsCompleted || Token.IsCancellationRequested)
            {
                break;
            }
            var verdict = _runner.EvaluateGuards();
            if (verdict.Action == GuardAction.Stop)
            {
                stop = verdict.End;
                cts.Cancel();
                break;
            }
        }
        SkillResult result;
        try
        {
            result = await running.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stop is not null || Token.IsCancellationRequested)
        {
            result = SkillResult.Halted("geste annulé");
        }
        if (stop is not null)
        {
            throw new TaskStoppedException(stop);
        }
        Token.ThrowIfCancellationRequested();
        return result;
    }

    // Attend une preuve, en regardant les gardes toutes les Guards.Poll. idleTimeout repart à chaque Progress ;
    // le temps passé en pause ou en panne ne compte pas. Vrai = prouvé ; faux = délai dépassé.
    public async Task<bool> WaitForAsync(Func<WaitSignal> proof, TimeSpan idleTimeout)
    {
        var deadline = Now + idleTimeout;
        while (true)
        {
            deadline += await CheckGuardsAsync().ConfigureAwait(false);
            switch (proof())
            {
                case WaitSignal.Done:
                    return true;
                case WaitSignal.Progress:
                    deadline = Now + idleTimeout;
                    break;
            }
            if (Now >= deadline)
            {
                return false;
            }
            await Skills.WaitAsync(Guards.Poll, Token).ConfigureAwait(false);
        }
    }

    // Ajoute à un compteur affiché (« arbres coupés »…).
    public void Count(string name, int by = 1) => _runner.AddCounter(name, by);

    public void Log(LogLevel level, string message) => _runner.Log(level, message);

    private string Elapsed() =>
        (Now - _stepSince).TotalSeconds.ToString("0.0", CultureInfo.GetCultureInfo("fr-FR")) + " s";
}

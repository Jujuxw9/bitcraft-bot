namespace BitcraftBot.Core.Night;

public enum GuardianAction
{
    Rien,
    Relancer,
}

// Ce que le gardien voit au moment de décider (lu par le programme du gardien, testé ici avec des valeurs).
// GamePidRunning : le jeu lancé par le bot tourne ; OtherGameRunning : un jeu que le bot n'a pas lancé tourne (celui de Julien).
public sealed record GuardianView(
    Heartbeat? Beat,
    DateTimeOffset Now,
    bool BotAlive,
    bool OtherBotRunning,
    bool GamePidRunning,
    bool OtherGameRunning,
    bool SessionLocked,
    TimeSpan SinceUserInput,
    GuardianHistory History);

public sealed record GuardianDecision(GuardianAction Action, string Reason, bool KillBot = false, bool CloseGame = false);

// v0.5.9 (E-006) : règle pure du gardien. Une décision par passage (toutes les 5 min). Relecture du 19/12 : garde qui
// s'éteint seule après 12 h, jamais quand Julien utilise le PC ou qu'il est verrouillé, jamais le jeu de Julien, jamais deux
// bots (au moindre doute), attente qui s'allonge entre deux relances sans abandon (D-133 : « se relance toujours »).
public static class GuardianRule
{
    public static readonly TimeSpan Stale = TimeSpan.FromMinutes(3);
    public static readonly TimeSpan StartupGrace = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan GuardMax = TimeSpan.FromHours(12);
    public static readonly TimeSpan UserIdle = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan BudgetWindow = TimeSpan.FromHours(2);
    // D-133 : attente qui s'allonge (le gardien passe toutes les 5 min) : 0, 5, 10, puis 15 min entre deux relances.
    public static readonly TimeSpan[] Waits = [TimeSpan.Zero, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(15)];

    public static GuardianDecision Decide(GuardianView v)
    {
        if (v.Beat is not { } beat)
        {
            return new(GuardianAction.Rien, "pas de signal de vie (garde jamais allumée, ou fichier illisible)");
        }
        if (!beat.Guarded)
        {
            return new(GuardianAction.Rien, "garde de nuit éteinte dans le bot");
        }
        if (beat.GuardedSince is not { } since || v.Now - since > GuardMax)
        {
            return new(GuardianAction.Rien, $"garde de nuit allumée depuis plus de {GuardMax.TotalHours:0} h : éteinte d'office (la rallumer dans le bot)");
        }
        // Relecture du 19/12 : seulement un bot qui récoltait (tâche en marche ou en attente du serveur), ou un bot déjà relancé
        // par le gardien. Bot sans tâche ou en pause (F7) : Julien est peut-être en train de jouer, on n'y touche pas.
        if (beat.EngineState is not ("EnMarche" or "EnAttente") && !beat.RelaunchedByGuardian)
        {
            return new(GuardianAction.Rien, $"pas de récolte en cours au dernier signal (état « {beat.EngineState} ») : Julien joue peut-être");
        }
        if (beat.ClosedCleanly)
        {
            return new(GuardianAction.Rien, "bot fermé proprement (par Julien) : pas de relance");
        }
        if (beat.Blocked is { } blocked)
        {
            return new(GuardianAction.Rien, $"bot bloqué ({blocked}) : une relance ne réglerait rien");
        }
        // Bot vivant regardé d'abord : ses propres gestes comptent comme « souris ou clavier utilisés » (relecture du 19/12).
        var age = v.Now - beat.At;
        var uiAge = v.Now - beat.UiAt;
        if (v.BotAlive && v.Now - beat.StartedAt < StartupGrace)
        {
            return new(GuardianAction.Rien, "bot qui démarre (période de grâce)");
        }
        if (v.BotAlive && age < Stale && uiAge < Stale)
        {
            return new(GuardianAction.Rien, $"bot vivant (signal il y a {age.TotalSeconds:0} s)");
        }
        if (v.SessionLocked)
        {
            return new(GuardianAction.Rien, "session Windows verrouillée : le bot ne pourrait ni voir ni cliquer dans le jeu");
        }
        if (v.SinceUserInput < UserIdle)
        {
            return new(GuardianAction.Rien, $"souris ou clavier utilisés il y a {v.SinceUserInput.TotalMinutes:0} min : Julien est peut-être là");
        }
        if (v.OtherBotRunning)
        {
            return new(GuardianAction.Rien, "un autre bot tourne (ou un programme qui y ressemble) : jamais deux bots");
        }
        if (v.OtherGameRunning)
        {
            return new(GuardianAction.Rien, "un jeu que le bot n'a pas lancé est ouvert (celui de Julien) : on n'y touche pas");
        }
        var recent = v.History.Relaunches.Where(t => v.Now - t < BudgetWindow).OrderBy(t => t).ToList();
        if (recent.Count > 0)
        {
            var wait = Waits[Math.Min(recent.Count, Waits.Length - 1)];
            if (v.Now - recent[^1] < wait)
            {
                return new(GuardianAction.Rien, $"relance faite il y a {(v.Now - recent[^1]).TotalMinutes:0} min : attente de {wait.TotalMinutes:0} min ({recent.Count} relance(s) en {BudgetWindow.TotalHours:0} h)");
            }
        }
        var why = !v.BotAlive ? "bot disparu (plantage ?)"
            : age >= Stale ? $"bot figé (signal il y a {age.TotalMinutes:0} min)"
            : $"fenêtre du bot figée (dernier passage il y a {uiAge.TotalMinutes:0} min)";
        return new(GuardianAction.Relancer, $"{why} : relance (bot d'abord, le jeu ensuite)", KillBot: v.BotAlive, CloseGame: v.GamePidRunning);
    }
}

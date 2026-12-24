namespace BitcraftBot.Engine;

public enum AutoStartStep
{
    Attendre,
    Compter,
    Lancer,
    Fini,
}

// Ce que le bot sait au moment de décider. Halted : raison de l'arrêt des actions (F7, F8, mort, voile…). Taken : une tâche ou un geste du bot tourne déjà.
// NotReady : ce qui retient le départ pour l'instant (écran, fenêtre ouverte, serveur), null = prêt.
public sealed record AutoStartInput(bool Enabled, bool BotRunning, bool Taken, string? Halted, string? NotReady);

// « Démarrer tout seul une fois en jeu » (Julien, 24/12) : une seule fois par lancement du bot, après son entrée dans le jeu.
// Règle pure : un compte à rebours, repris à zéro si quelque chose retient le départ, puis la même chose que F3.
// Jamais après un arrêt (F7, F8, mort, voile) : seul Julien le lève.
public sealed class AutoStartRule(DateTime startedAt)
{
    public static readonly TimeSpan Countdown = TimeSpan.FromSeconds(5);
    // Entrée dans le jeu à la main comprise.
    public static readonly TimeSpan GiveUpAfter = TimeSpan.FromMinutes(5);

    private DateTime? _countingSince;
    private bool _over;

    // Raison de l'attente ou de la fin (français, pour le journal).
    public string Why { get; private set; } = "";

    public int SecondsLeft { get; private set; }

    public bool Counting => _countingSince is not null && !_over;

    public void Cancel(string why)
    {
        if (!_over)
        {
            End(why);
        }
    }

    public AutoStartStep Next(AutoStartInput now, DateTime at)
    {
        if (_over)
        {
            return AutoStartStep.Fini;
        }
        if (!now.Enabled)
        {
            return End("option éteinte");
        }
        if (!now.BotRunning)
        {
            return End("bot arrêté");
        }
        if (now.Taken)
        {
            return End("une tâche tourne déjà");
        }
        if (now.Halted is { } halted)
        {
            return End($"actions bloquées ({halted})");
        }
        if (now.NotReady is { } reason)
        {
            _countingSince = null;
            if (at - startedAt > GiveUpAfter)
            {
                return End($"toujours pas prêt après {GiveUpAfter.TotalMinutes:0} min ({reason})");
            }
            Why = reason;
            return AutoStartStep.Attendre;
        }
        _countingSince ??= at;
        var left = Countdown - (at - _countingSince.Value);
        if (left <= TimeSpan.Zero)
        {
            _over = true;
            Why = "lancé";
            return AutoStartStep.Lancer;
        }
        SecondsLeft = (int)Math.Ceiling(left.TotalSeconds);
        return AutoStartStep.Compter;
    }

    private AutoStartStep End(string why)
    {
        _over = true;
        Why = why;
        return AutoStartStep.Fini;
    }
}

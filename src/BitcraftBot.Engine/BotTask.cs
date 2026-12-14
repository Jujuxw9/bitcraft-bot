namespace BitcraftBot.Engine;

// Une tâche (3.4) : une boucle d'étapes. Elle rend sa fin normale ; les gardes l'arrêtent par TaskStoppedException.
public abstract class BotTask
{
    // Nom affiché, en français (« Récolter du bois T2 »).
    public abstract string Name { get; }

    public abstract Task<TaskEnd> RunAsync(TaskContext context);
}

// Arrêt décidé pendant une tâche (garde ou savoir-faire Halted). Le TaskRunner l'attrape.
public sealed class TaskStoppedException(TaskEnd end) : Exception(end.Reason)
{
    public TaskEnd End { get; } = end;
}

// Ce que rend la preuve d'une attente : rien encore, un progrès (le délai repart), ou c'est prouvé.
public enum WaitSignal
{
    Pending,
    Progress,
    Done,
}

using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

public enum GuardAction
{
    Continue,
    Wait,
    Stop,
}

// Verdict des gardes. Wait : WaitState dit EnPause ou EnAttente. Stop : End dit pourquoi.
public sealed record GuardVerdict(GuardAction Action, string? Reason = null, EngineState WaitState = EngineState.EnMarche, TaskEnd? End = null)
{
    public static readonly GuardVerdict Continue = new(GuardAction.Continue);
}

// Ce que les gardes regardent à un instant donné.
public sealed record GuardInput
{
    public required DateTimeOffset Now { get; init; }
    public string? SafetyHalt { get; init; }
    public string? Trouble { get; init; }
    public double? Health { get; init; }
    public double? Satiation { get; init; }
    public double? MaxHealth { get; init; }

    // Vie perdue à cause du froid ou de la chaleur, en cumul (PlayerSnapshot.ClimateDamage).
    public double ClimateDamage { get; init; }

    public bool PauseRequested { get; init; }
    public string? StopRequested { get; init; }

    // Chantier 7 : danger lu sur le serveur (ennemis, menaces, à terre). Null : pas évalué.
    public DangerAssessment? Danger { get; init; }
}

// Les gardes (3.3), regardées avant chaque étape et pendant chaque attente. Le danger passe avant la tâche.
// Ordre : arrêt de sécurité, arrêt demandé (F8), serveur en panne, vie qui baisse, pause (F7).
public sealed class Guards
{
    // Plus longue attente sans regarder les gardes.
    public static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(250);

    // Serveur en panne plus longtemps : arrêt.
    public static readonly TimeSpan TroubleLimit = TimeSpan.FromMinutes(2);

    // Baisse de vie en dessous de laquelle on ne crie pas à l'attaque (arrondis du serveur).
    public const double HealthDropTolerance = 0.5;

    private DateTimeOffset? _troubleSince;
    private double? _health;
    private ClimateCredit _climate = new();

    // Nouvelle tâche : la vie de référence et la panne sont oubliées.
    public void Reset()
    {
        _troubleSince = null;
        _health = null;
        _climate = new();
    }

    public GuardVerdict Evaluate(GuardInput i)
    {
        if (!string.IsNullOrWhiteSpace(i.SafetyHalt))
        {
            return new(GuardAction.Stop, i.SafetyHalt, End: TaskEnd.Halted($"arrêt de sécurité : {i.SafetyHalt}"));
        }
        if (i.StopRequested is { } stop)
        {
            return new(GuardAction.Stop, stop, End: new TaskEnd(StopKind.ArretDemande, stop));
        }
        if (!string.IsNullOrWhiteSpace(i.Trouble))
        {
            _troubleSince ??= i.Now;
            if (i.Now - _troubleSince >= TroubleLimit)
            {
                return new(GuardAction.Stop, i.Trouble,
                    End: TaskEnd.Halted($"serveur en panne depuis {TroubleLimit.TotalMinutes:0} min : {i.Trouble}") with { Cause = StopCause.ServeurEnPanne });
            }
            // Pendant la panne, l'instantané est vieux : la vie n'est pas jugée.
            return new(GuardAction.Wait, $"serveur en panne : {i.Trouble}", EngineState.EnAttente);
        }
        _troubleSince = null;
        // Chantier 7 : un ennemi qui me poursuit, à portée d'attaque, ou personnage à terre : la tâche s'arrête « Attaque »
        // pour laisser la main au module danger (DangerRecovery), avant même le premier coup reçu.
        if (i.Danger is { Level: DangerLevel.Fuite or DangerLevel.ATerre } danger)
        {
            return new(GuardAction.Stop, danger.Reason, End: new TaskEnd(StopKind.Attaque, $"danger : {danger.Reason}"));
        }
        if (i.Health is { } health)
        {
            var hungry = i.Satiation is <= 0;
            // Chantier 7 : ennemis lus et aucun ennemi agressif proche : la baisse vient du climat (froid, chaleur), pas d'une
            // attaque. Ennemis pas lus : comme avant (prudence).
            var climate = i.Danger is { EnemiesRead: true, EnemyNear: false };
            var reference = _health ?? health;
            // Jeu 1.1 : dégâts du climat dits par le serveur : une baisse qu'ils expliquent en entier n'est pas une attaque, même
            // avec un ennemi dans les parages. Un ennemi qui poursuit ou tout près a déjà fait fuir, juste au-dessus.
            climate |= _climate.Explains(_health, health, i.ClimateDamage, i.MaxHealth, i.Now);
            if (health < reference - HealthDropTolerance && !hungry && !climate)
            {
                return new(GuardAction.Stop, "vie qui baisse",
                    End: new TaskEnd(StopKind.Attaque, $"attaqué : vie {reference:0} → {health:0}"));
            }
            // Vie qui remonte, ou qui baisse par la faim : nouvelle référence.
            if (_health is null || health > reference || hungry || climate)
            {
                _health = health;
            }
        }
        if (i.PauseRequested)
        {
            return new(GuardAction.Wait, "pause demandée (F7)", EngineState.EnPause);
        }
        return GuardVerdict.Continue;
    }
}

using System.Collections.Concurrent;
using BitcraftBot.Core.Logging;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// Horloge factice : avance seulement quand une attente injectée est faite, et joue alors les changements prévus.
public sealed class FakeClock
{
    private readonly object _lock = new();
    private readonly List<(DateTimeOffset At, Action Act)> _scheduled = [];
    private DateTimeOffset _now = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);

    public DateTimeOffset Now
    {
        get
        {
            lock (_lock)
            {
                return _now;
            }
        }
    }

    public void At(TimeSpan after, Action act)
    {
        lock (_lock)
        {
            _scheduled.Add((_now + after, act));
        }
    }

    public void Advance(TimeSpan by)
    {
        List<Action> due;
        lock (_lock)
        {
            _now += by;
            var now = _now;
            due = _scheduled.Where(s => s.At <= now).Select(s => s.Act).ToList();
            _scheduled.RemoveAll(s => s.At <= now);
        }
        foreach (var act in due)
        {
            act();
        }
    }
}

// Monde factice : un instantané qu'on remplace d'un coup, un chariot, une panne du serveur, le message « inventory is full ».
public sealed class FakeWorld(FakeClock clock) : IWorldView
{
    private readonly object _lock = new();
    private PlayerSnapshot? _snapshot;
    private CartInfo? _cart;

    public FakeClock Clock => clock;

    // Relief (null = inconnu, comme avant).
    public Func<int, int, (short Elevation, short Water)?>? Terrain { get; set; }

    public Func<int, int, (short Elevation, short Water)?>? TerrainAround(double east, double north, double radius) => Terrain;

    public PlayerSnapshot? Snapshot
    {
        get
        {
            lock (_lock)
            {
                return _snapshot;
            }
        }
        set
        {
            lock (_lock)
            {
                _snapshot = value;
            }
        }
    }

    public CartInfo? Cart
    {
        get
        {
            lock (_lock)
            {
                return _cart;
            }
        }
        set
        {
            lock (_lock)
            {
                _cart = value;
            }
        }
    }

    // Chèvre qui suit (null = aucune).
    public CartInfo? Goat { get; set; }

    // Panne du serveur selon l'heure factice (null = sain).
    public Func<DateTimeOffset, string?> TroubleAt { get; set; } = _ => null;

    public DateTimeOffset? InventoryFullAt { get; set; }

    // v0.5.11 (cycle) : ressources gardées en mémoire hors de la zone lue, et arbres qui repoussent.
    public IReadOnlyList<NearbyResource> Remembered { get; set; } = [];

    public IReadOnlyList<(NearbyResource Resource, DateTime ReturnsAt)> Regrowing { get; set; } = [];

    public string? Trouble => TroubleAt(Now);

    public DateTimeOffset Now => clock.Now;

    public bool InventoryFullSeen(DateTimeOffset since) => InventoryFullAt is { } at && at >= since;

    public void Update(Func<PlayerSnapshot, PlayerSnapshot> change)
    {
        lock (_lock)
        {
            _snapshot = change(_snapshot ?? new PlayerSnapshot());
        }
    }

    public void UpdateCart(Func<CartInfo, CartInfo> change)
    {
        lock (_lock)
        {
            _cart = change(_cart!);
        }
    }
}

public sealed class FakeGate : IActionGate
{
    public volatile string? Halt;

    public string? SafetyHalt => Halt;
}

// Savoir-faire factices, scriptés par des fonctions. L'attente avance l'horloge factice, sans attendre vraiment.
public sealed class FakeSkills(FakeClock clock) : ISkills
{
    public Func<NearbyResource, CancellationToken, Task<SkillResult>> Walk { get; set; } = (_, _) => Task.FromResult(SkillResult.Ok());

    public Func<NearbyResource, CancellationToken, Task<SkillResult>> Hit { get; set; } = (_, _) => Task.FromResult(SkillResult.Ok());

    public ConcurrentQueue<ulong> Walked { get; } = new();

    public ConcurrentQueue<ulong> Hits { get; } = new();

    // v0.5.8 : replacement face à l'arbre. Par défaut, comme l'adaptateur sans clavier : pas disponible.
    public Func<NearbyResource, ServerPosition?, CancellationToken, Task<SkillResult>> Reposition { get; set; } =
        (_, _, _) => Task.FromResult(SkillResult.Failed("repositionnement pas disponible", canRetry: true));

    public ConcurrentQueue<ulong> Repositioned { get; } = new();

    // v0.5.9 (E-002) : geste encore en cours côté application (geste figé).
    public volatile string? Busy;

    public string? BusyGesture => Busy;

    // 24/12 : écran qui refuse les gestes (null = permis).
    public Func<string?> Screen { get; set; } = () => null;

    public string? ScreenRefusal => Screen();

    // v0.5.9 (E-004) : repas demandé par le moteur. Par défaut : pas disponible.
    public Func<CancellationToken, Task<SkillResult>> Eat { get; set; } = _ => Task.FromResult(SkillResult.Failed("repas pas disponible", canRetry: true));

    public int Eats;

    public Task<SkillResult> EatAsync(CancellationToken token)
    {
        Eats++;
        return Eat(token);
    }

    public Task<SkillResult> RepositionAsync(NearbyResource resource, ServerPosition? cart, CancellationToken token)
    {
        Repositioned.Enqueue(resource.EntityId);
        return Reposition(resource, cart, token);
    }

    public Task<SkillResult> WalkNearAsync(NearbyResource resource, CancellationToken token)
    {
        Walked.Enqueue(resource.EntityId);
        return Walk(resource, token);
    }

    public Task<SkillResult> FirstHitAsync(NearbyResource resource, CancellationToken token)
    {
        Hits.Enqueue(resource.EntityId);
        return Hit(resource, token);
    }

    public async Task WaitAsync(TimeSpan duration, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        clock.Advance(duration);
        await Task.Yield();
        token.ThrowIfCancellationRequested();
    }
}

public sealed class ListLog : IEngineLog
{
    public ConcurrentQueue<(LogLevel Level, string Message)> Lines { get; } = new();

    public void Write(LogLevel level, string message) => Lines.Enqueue((level, message));

    public bool Has(LogLevel level, string part) => Lines.Any(l => l.Level == level && l.Message.Contains(part, StringComparison.Ordinal));
}

// Tout le moteur branché sur des faux.
public sealed class EngineHarness
{
    public FakeClock Clock { get; } = new();
    public FakeWorld World { get; }
    public FakeSkills Skills { get; }
    public FakeGate Gate { get; } = new();
    public ListLog Log { get; } = new();
    public TaskRunner Runner { get; }
    public ConcurrentQueue<EngineStatus> Statuses { get; } = new();

    public EngineHarness()
    {
        World = new FakeWorld(Clock);
        Skills = new FakeSkills(Clock);
        Runner = new TaskRunner(World, Skills, Gate, Log);
        Runner.StatusChanged += s => Statuses.Enqueue(s);
    }

    // Lance la tâche et attend sa fin (10 s réelles au plus : au-delà, le test échoue au lieu de bloquer).
    public async Task<StopInfo> RunAsync(BotTask task)
    {
        Assert.Null(Runner.Start(task));
        await Runner.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(EngineState.Libre, Runner.Status.State);
        return Runner.Status.LastStop!;
    }
}

// Petite tâche scriptée pour les essais du TaskRunner.
public sealed class ScriptTask(string name, Func<TaskContext, Task<TaskEnd>> body) : BotTask
{
    public override string Name => name;

    public override Task<TaskEnd> RunAsync(TaskContext context) => body(context);
}

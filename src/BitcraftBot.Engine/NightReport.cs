using System.Globalization;
using System.Text;
using System.Text.Json;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Bilan du matin (22/12). Une nuit = la tâche lancée par Julien (F3) et toutes ses relances. Gardé sur le disque pendant la
// nuit (bilan-nuit.json), donc encore juste après une relance, une fermeture ou une coupure. Ni jeton, ni e-mail dedans.
// Il complète le rapport d'essai (TrialReport : une tâche, étape par étape, pour Claude) ; celui-ci est pour Julien.
public sealed record NightRestart(DateTimeOffset At, string Cause);

// Geste demandé à Julien pour repartir, d'après l'état du bot à l'arrêt (F3 est refusé tant que les actions sont bloquées).
public enum NightGo
{
    F3,
    F7PuisF3,
    DemarrerPuisF3,
}

public sealed record NightReport
{
    public const int CurrentVersion = 1;

    public int Version { get; init; } = CurrentVersion;
    public DateTimeOffset StartedAt { get; init; }
    // Dernière fois que le bot a écrit pendant une tâche : heure de la coupure s'il a disparu d'un coup.
    public DateTimeOffset LastAliveAt { get; init; }
    // null = une tâche tourne.
    public DateTimeOffset? EndedAt { get; init; }
    public string TaskName { get; init; } = "";

    // Genres de récolte de la nuit, le dernier en fin de liste (vide : bois, ou bilan d'avant la v0.5.16).
    public List<HarvestKind> Kinds { get; init; } = [];

    // Arbres, roches ou plantes, selon Kinds ; de même « troncs » plus bas : pierres, ou toute la cueillette.
    public int Trees { get; init; }
    // Troncs (cargo) dont l'arrivée au stash est prouvée sur le serveur, pile par pile.
    public int Trunks { get; init; }
    public int Deposits { get; init; }
    // 24/12 : troncs estimés dans l'onglet Nuit au F3 (NightEstimate ; null : pas de cases choisies ou bilan plus ancien).
    public int? EstimatedTrunks { get; init; }
    public int Flights { get; init; }
    public int Deaths { get; init; }
    // Temps de travail : ni pause, ni panne du serveur, ni attente de la repousse.
    public TimeSpan Worked { get; init; }
    public List<NightRestart> Restarts { get; init; } = [];
    // Tas de troncs à moi vus au sol pendant la nuit (identité → plus grand nombre de troncs lu).
    public Dictionary<ulong, int> TrunksOnGround { get; init; } = [];
    // Tas tombés avant le départ, avec leurs troncs : seul ce qui s'y ajoute est perdu cette nuit.
    public Dictionary<ulong, int> OldBags { get; init; } = [];

    public StopKind? StopKind { get; init; }
    public StopCause StopCause { get; init; }
    public string? StopReason { get; init; }
    // Le bot a disparu sans écrire de fin (plantage, PC éteint, coupure de courant).
    public bool Interrupted { get; init; }
    // Limite de 8 h de bot par jour atteinte au moment de l'arrêt.
    public bool DayOver { get; init; }
    public NightGo Go { get; init; }
    // Relance automatique attendue (cause), ou abandonnée (raison).
    public string? RestartPending { get; init; }
    public string? RestartGaveUp { get; init; }
    // Bouton « VU » : la carte est cachée et le prochain F3 commence un nouveau bilan.
    public bool Seen { get; init; }
    // Bilan lisible, dans le dossier des journaux.
    public string? MarkdownPath { get; init; }

    public int LostTrunks => TrunksOnGround.Values.Sum();
}

// Où garder le bilan. Les erreurs d'écriture sont attrapées par NightTracker (jamais fatales).
public interface INightStore
{
    NightReport? Load();

    void Save(NightReport report);
}

// JSON à côté du bot et texte dans le dossier des journaux. Écriture forcée sur le disque avant le remplacement, et version
// d'avant gardée (.bak) : une coupure de courant en pleine écriture ne perd que les dernières secondes.
public sealed class NightReportFile(string path) : INightStore
{
    public const string FileName = "bilan-nuit.json";

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private string Backup => path + ".bak";

    public NightReport? Load() => Read(path) ?? Read(Backup);

    public void Save(NightReport report)
    {
        Write(path, JsonSerializer.Serialize(report, Options), Backup);
        if (report.MarkdownPath is { Length: > 0 } markdown)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(markdown)!);
            Write(markdown, NightText.Markdown(report), null);
        }
    }

    private static NightReport? Read(string file)
    {
        try
        {
            return File.Exists(file) && JsonSerializer.Deserialize<NightReport>(File.ReadAllText(file, Encoding.UTF8), Options)
                is { Version: NightReport.CurrentVersion } r ? r : null;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void Write(string file, string text, string? backup)
    {
        var temp = file + ".tmp";
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(new UTF8Encoding(false).GetBytes(text));
            stream.Flush(flushToDisk: true);
        }
        // Un fichier principal illisible ne remplace jamais la copie saine.
        if (backup is not null && Read(file) is not null)
        {
            File.Replace(temp, file, backup);
        }
        else
        {
            File.Move(temp, file, overwrite: true);
        }
    }
}

// Ce que le moteur signale au bilan (n'importe quel fil).
public interface ITaskObserver
{
    void TaskStarted(string taskName, DateTimeOffset at);

    // Compté maintenant (jamais les compteurs relus d'un point de reprise).
    void Counted(string name, int by);

    void TaskStopped(StopInfo stop);
}

// Tient le bilan à jour. Sûr entre fils. Une erreur d'écriture est signalée une fois, puis réessayée à la sauvegarde suivante.
// markdownFor : chemin du bilan lisible d'une nuit qui commence à cette heure.
public sealed class NightTracker : ITaskObserver
{
    public static readonly TimeSpan SaveEvery = TimeSpan.FromSeconds(30);
    public const string WindowsStop = "arrêt de Windows";
    // F3 à la main moins de 2 h après une panne ou une coupure (bilan pas encore « VU ») : même nuit, comme le point de reprise.
    // Après un arrêt voulu ou une fin normale (essai du soir), un F3 commence un nouveau bilan.
    public static readonly TimeSpan SameNight = CheckpointRule.MaxAge;
    // Trou plus long entre deux passages : PC en veille ou bot figé, pas du travail.
    public static readonly TimeSpan MaxGap = TimeSpan.FromMinutes(1);
    // Des troncs peuvent encore tomber juste après l'arrêt.
    public static readonly TimeSpan GroundAfterStop = TimeSpan.FromMinutes(5);

    // Étapes où le bot attend (repousse, pause de trajet) ou se met à l'abri.
    private static readonly string[] NotWork = [WoodCycleLoop.RegrowthStep, WoodCycleLoop.TreesWaitStep, WoodCycleLoop.ReliefStep, WoodCycleLoop.PauseStep, DangerRecovery.FleeStep];

    private readonly object _lock = new();
    private readonly INightStore _store;
    private readonly Func<DateTimeOffset, string?> _markdownFor;
    private readonly Action<string>? _problem;
    private NightReport? _report;
    private DateTimeOffset? _lastTick;
    private bool _working;
    private DateTimeOffset _savedAt = DateTimeOffset.MinValue;
    private string? _expected;
    private bool _saveFailed;
    private int? _nextEstimate;

    public NightTracker(INightStore store, Func<DateTimeOffset, string?> markdownFor, Action<string>? problem = null)
    {
        _store = store;
        _markdownFor = markdownFor;
        _problem = problem;
        try
        {
            _report = store.Load();
        }
        catch (Exception ex)
        {
            _problem?.Invoke($"Bilan de la nuit illisible : {ex.Message}");
        }
        if (_report is { EndedAt: null } cut)
        {
            // Le bot d'avant a disparu sans finir.
            Set(cut with { EndedAt = cut.LastAliveAt, Interrupted = true, Go = NightGo.F3 });
        }
        else if (_report is { RestartPending: not null } waiting)
        {
            Set(waiting with { Go = NightGo.F3, RestartPending = null, RestartGaveUp = "le bot s'est coupé pendant l'attente" });
        }
    }

    // Comment repartir, lu au moment d'un arrêt.
    public Func<NightGo>? Go { get; set; }

    // Limite de 8 h par jour atteinte, lue au moment d'un arrêt.
    public Func<bool>? DayOver { get; set; }

    public event Action? Changed;

    // Estimation de l'onglet Nuit, posée juste avant un F3 : gardée par le bilan s'il en commence un nouveau.
    public int? NextEstimate
    {
        get
        {
            lock (_lock)
            {
                return _nextEstimate;
            }
        }
        set
        {
            lock (_lock)
            {
                _nextEstimate = value;
            }
        }
    }

    public NightReport? Report
    {
        get
        {
            lock (_lock)
            {
                return _report;
            }
        }
    }

    // Juste avant une relance (automatique ou par le gardien) : la tâche suivante continue la même nuit.
    public void ExpectRestart(string cause)
    {
        lock (_lock)
        {
            _expected = cause;
        }
    }

    // Relance refusée avant même de commencer : le prochain F3 de Julien n'en est pas une.
    public void ExpectNoRestart()
    {
        lock (_lock)
        {
            _expected = null;
        }
    }

    public void TaskStarted(string taskName, DateTimeOffset at) => Update(r =>
    {
        var cause = _expected;
        _expected = null;
        var estimate = _nextEstimate;
        _nextEstimate = null;
        _lastTick = at;
        _working = true;
        var idle = r is null ? TimeSpan.MaxValue : at - (r.EndedAt ?? r.LastAliveAt);
        if (r is not null && (cause is not null || (!r.Seen && !Wanted(r) && idle >= TimeSpan.Zero && idle < SameNight)))
        {
            // Relance à la main : dite aussi, avec ce qui avait arrêté le bot.
            cause ??= r.Interrupted ? $"bot coupé d'un coup vers {(r.EndedAt ?? at).ToLocalTime():HH:mm}, relancé à la main" : "relancé à la main après un arrêt";
            return r with
            {
                Kinds = KindsWith(r.Kinds.Count > 0 ? r.Kinds : KindsWith([], r.TaskName), taskName),
                TaskName = taskName,
                LastAliveAt = at,
                EndedAt = null,
                StopKind = null,
                StopCause = StopCause.Aucune,
                StopReason = null,
                Interrupted = false,
                DayOver = false,
                RestartPending = null,
                RestartGaveUp = null,
                Seen = false,
                Go = NightGo.F3,
                Restarts = [.. r.Restarts, new NightRestart(at, cause)],
            };
        }
        return new NightReport
        {
            StartedAt = at,
            LastAliveAt = at,
            TaskName = taskName,
            Kinds = KindsWith([], taskName),
            MarkdownPath = _markdownFor(at),
            EstimatedTrunks = estimate,
            Restarts = cause is null ? [] : [new NightRestart(at, cause)],
        };
    });

    private static List<HarvestKind> KindsWith(List<HarvestKind> known, string taskName) =>
        HarvestTargets.KindOfTask(taskName) is { } k ? [.. known.Where(x => x != k), k] : known;

    // Arrêt voulu par Julien (F8, bouton, fermeture du bot), ou travail fini. Une anomalie du PC, la durée maximale ou un
    // redémarrage de Windows ne sont pas voulus : la nuit continue au F3 suivant.
    private static bool Wanted(NightReport r) => !r.Interrupted
        && (r.StopKind == Engine.StopKind.Fin || (r.StopKind == Engine.StopKind.ArretDemande
            && new[] { "(F8)", "avec le bouton", "fermeture du bot" }.Any(w => r.StopReason?.Contains(w, StringComparison.OrdinalIgnoreCase) == true)));

    public void Counted(string name, int by)
    {
        if (name is HarvestWoodLoop.TreesCut or WoodCycleLoop.Deposits or DangerRecovery.Flights or DangerRecovery.DeathsCounter)
        {
            Update(r => r is null ? null : name switch
            {
                HarvestWoodLoop.TreesCut => r with { Trees = r.Trees + by },
                WoodCycleLoop.Deposits => r with { Deposits = r.Deposits + by },
                DangerRecovery.Flights => r with { Flights = r.Flights + by },
                _ => r with { Deaths = r.Deaths + by },
            });
        }
    }

    // Troncs arrivés au stash (preuve du serveur).
    public void TrunksStored(int count)
    {
        if (count > 0)
        {
            Update(r => r is null ? null : r with { Trunks = r.Trunks + count });
        }
    }

    // Tas de troncs à moi au sol, lus sur le serveur à cet instant. dropped : dernier ajout au tas (null : minuterie pas lue,
    // rien n'est prouvé). Même règle que OverflowWatch : un tas d'avant le départ ne compte que s'il grossit.
    public void GroundTrunks(IReadOnlyCollection<(ulong Bag, int Trunks, DateTimeOffset? Dropped)> bags, DateTimeOffset at)
    {
        lock (_lock)
        {
            if (_report is not { } r || (r.EndedAt is { } end && at - end > GroundAfterStop))
            {
                return;
            }
            Dictionary<ulong, int>? old = null;
            Dictionary<ulong, int>? lost = null;
            foreach (var (bag, trunks, dropped) in bags)
            {
                if (dropped is not { } fell)
                {
                    continue;
                }
                var known = r.OldBags.TryGetValue(bag, out var before);
                if (!known && !r.TrunksOnGround.ContainsKey(bag) && fell < r.StartedAt - OverflowWatch.ClockSlack)
                {
                    (old ??= new(r.OldBags))[bag] = trunks;
                    continue;
                }
                if (trunks - before > r.TrunksOnGround.GetValueOrDefault(bag))
                {
                    (lost ??= new(r.TrunksOnGround))[bag] = trunks - before;
                }
            }
            if (old is null && lost is null)
            {
                return;
            }
            Set(r with { OldBags = old ?? r.OldBags, TrunksOnGround = lost ?? r.TrunksOnGround });
        }
        Changed?.Invoke();
    }

    // Toutes les quelques secondes : temps de travail et signe de vie.
    public void Tick(DateTimeOffset now, EngineStatus status)
    {
        lock (_lock)
        {
            if (_report is not { EndedAt: null } r)
            {
                return;
            }
            r = Elapse(r, now);
            _working = status.State == EngineState.EnMarche
                && !NotWork.Any(step => status.StepName?.StartsWith(step, StringComparison.Ordinal) == true);
            _report = r;
            if (now - _savedAt < SaveEvery && now >= _savedAt)
            {
                return;
            }
            Set(r);
        }
        Changed?.Invoke();
    }

    public void TaskStopped(StopInfo stop) => Update(r => r is null or { EndedAt: not null } ? r : Elapse(r, stop.At) with
    {
        EndedAt = stop.At,
        StopKind = stop.Kind,
        StopCause = stop.Cause,
        StopReason = stop.Reason,
        DayOver = DayOver?.Invoke() == true,
        Go = Go?.Invoke() ?? NightGo.F3,
    });

    // Fermeture du bot ou de Windows : la fin est écrite tout de suite, la tâche n'aura peut-être pas le temps de finir.
    public void Closing(string reason, DateTimeOffset at)
    {
        TaskStopped(new StopInfo(Engine.StopKind.ArretDemande, reason, "", at));
        RestartAbandoned(reason);
    }

    public void RestartWaiting(string cause) => Update(r => r is null ? null : r with { RestartPending = cause, RestartGaveUp = null });

    // Sans effet si aucune relance n'était attendue.
    public void RestartAbandoned(string why)
    {
        ExpectNoRestart();
        Update(r => r is { RestartPending: not null } ? r with { RestartPending = null, RestartGaveUp = why, Go = Go?.Invoke() ?? NightGo.F3 } : r);
    }

    public void MarkSeen() => Update(r => r is null ? null : r with { Seen = true });

    private NightReport Elapse(NightReport r, DateTimeOffset now)
    {
        var gap = _lastTick is { } last ? now - last : TimeSpan.Zero;
        _lastTick = now;
        return r with
        {
            LastAliveAt = now,
            Worked = _working && gap > TimeSpan.Zero && gap <= MaxGap ? r.Worked + gap : r.Worked,
        };
    }

    private void Update(Func<NightReport?, NightReport?> change)
    {
        lock (_lock)
        {
            var next = change(_report);
            if (next is null || ReferenceEquals(next, _report))
            {
                return;
            }
            Set(next);
        }
        Changed?.Invoke();
    }

    // Sous verrou.
    private void Set(NightReport next)
    {
        _report = next;
        _savedAt = next.LastAliveAt;
        try
        {
            _store.Save(next);
            _saveFailed = false;
        }
        catch (Exception ex)
        {
            if (!_saveFailed)
            {
                _saveFailed = true;
                _problem?.Invoke($"Bilan de la nuit pas enregistré : {ex.Message} (nouvel essai dans {SaveEvery.TotalSeconds:0} s)");
            }
        }
    }
}

// Le bilan en mots simples. Fonctions pures.
public static class NightText
{
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    // Ce qui s'est passé, et ce que Julien doit faire.
    public sealed record Ending(string What, string Todo, bool Good);

    public static IReadOnlyList<(string Label, string Value)> Rows(NightReport r) =>
    [
        (Words(r).Stored, $"{r.Trunks.ToString("N0", Fr)} en {r.Deposits} dépôt{S(r.Deposits)} complet{S(r.Deposits)}"),
        .. r.EstimatedTrunks is { } e ? new[] { ("Estimé au départ", $"environ {e.ToString("N0", Fr)} (onglet Nuit)") } : [],
        (Words(r).Cut, r.Trees.ToString("N0", Fr)),
        ("Temps de travail", $"{Duration(r.Worked)} sur {Duration((r.EndedAt ?? r.LastAliveAt) - r.StartedAt)}"),
        ("Relances", r.Restarts.Count == 0 ? "aucune"
            : $"{r.Restarts.Count} : " + string.Join(", ", r.Restarts.GroupBy(x => x.Cause).Select(g => g.Count() > 1 ? $"{g.Key} ({g.Count()} fois)" : g.Key))),
        ("Dangers", r.Flights == 0 && r.Deaths == 0 ? "aucun" : $"{r.Flights} fuite{S(r.Flights)}, {r.Deaths} mort{S(r.Deaths)}"),
        (Words(r).Lost, r.LostTrunks == 0 ? "rien vu au sol" : $"{r.LostTrunks} au sol"),
    ];

    // Noms des lignes : ceux de la récolte ; une nuit qui en mélange plusieurs a des mots neutres.
    private static (string Stored, string Cut, string Lost) Words(NightReport r) =>
        r.Kinds.Count > 1 ? ("Récolte déposée", "Arbres, roches ou plantes", "Récolte perdue") : Kind(r) switch
        {
            HarvestKind.Pierre => ("Pierres déposées", "Roches cassées", "Pierres perdues"),
            HarvestKind.Cueillette => ("Cueillette déposée", "Plantes cueillies", "Cueillette perdue"),
            _ => ("Troncs déposés", "Arbres coupés", "Troncs perdus"),
        };

    // Récolte de la dernière tâche : c'est elle qui s'est arrêtée.
    private static HarvestKind Kind(NightReport r) => r.Kinds.Count > 0 ? r.Kinds[^1] : HarvestKind.Bois;

    public static string Period(NightReport r)
    {
        var start = r.StartedAt.ToLocalTime();
        var from = $"{start.ToString("dd/MM HH:mm", Fr)}";
        return r.EndedAt is { } end ? $"{from} → {end.ToLocalTime().ToString("HH:mm", Fr)}" : $"{from} → en cours";
    }

    public static Ending Explain(NightReport r)
    {
        var end = Choose(r);
        var go = r.Go switch
        {
            NightGo.F7PuisF3 => "F7 puis F3",
            NightGo.DemarrerPuisF3 => "« Démarrer » puis F3",
            _ => "F3",
        };
        return end with { Todo = end.Todo.Replace("{go}", go, StringComparison.Ordinal) };
    }

    private static Ending Choose(NightReport r)
    {
        if (r.EndedAt is not { } ended)
        {
            return new("Le bot travaille encore.", "Rien.", true);
        }
        var at = ended.ToLocalTime().ToString("HH:mm", Fr);
        if (r.Interrupted)
        {
            return new($"Le bot s'est coupé d'un coup vers {at} : plantage, PC éteint ou coupure de courant.",
                "Regarder si le jeu et le chariot vont bien, puis {go}.", false);
        }
        if (r.RestartPending is { } pending)
        {
            return new($"Arrêt passager à {at} ({pending}). Le bot repart seul dès que c'est réglé.",
                "Rien. Si ça dure, vérifier que le jeu est ouvert et connecté.", true);
        }
        var end = Known(r);
        if (r.RestartGaveUp is not { } why)
        {
            return end;
        }
        // Ce qui a empêché la relance passe avant la première panne : c'est l'état du jeu maintenant.
        if (why.Contains("voile", StringComparison.OrdinalIgnoreCase))
        {
            return Veil;
        }
        return end with
        {
            What = $"{end.What} Relance abandonnée : {why}.",
            Todo = why.Contains("arrêt de sécurité", StringComparison.OrdinalIgnoreCase) ? "Regarder d'abord ce qui se passe dans le jeu, puis {go}." : end.Todo,
        };
    }

    // Mort ou compte pris ailleurs, le bot ne sait pas lequel : jamais « F3 » tout court (jamais deux bots en même temps).
    private static readonly Ending Veil = new("Le personnage est mort, ou le compte a été connecté ailleurs.",
        "Regarder le jeu. S'il est mort : Get Up (pas Go Home), puis {go}. Sinon : vérifier que l'autre bot est éteint, puis relancer le bot avant le jeu.", false);

    // Du plus précis au plus général : une raison inconnue est montrée telle quelle, jamais devinée.
    // « {go} » : F3, F7 puis F3, ou « Démarrer » puis F3.
    private static Ending Known(NightReport r)
    {
        var reason = r.StopReason ?? "raison inconnue";
        var kind = Kind(r);
        var noun = HarvestTargets.Noun(kind);
        bool Has(params string[] parts) => parts.Any(p => reason.Contains(p, StringComparison.OrdinalIgnoreCase));
        bool Step(params string[] names) => names.Any(n => reason.StartsWith(n, StringComparison.OrdinalIgnoreCase));

        switch (r.StopCause)
        {
            case StopCause.ObjetPerdu:
                return new($"{(kind switch { HarvestKind.Pierre => "Des pierres sont tombées", HarvestKind.Cueillette => "Une partie de la cueillette est tombée", _ => "Des troncs sont tombés" })} au sol : le bot s'est arrêté pour ne pas en perdre plus.",
                    $"Ramasser {(kind switch { HarvestKind.Pierre => "les pierres", HarvestKind.Cueillette => "la cueillette", _ => "les troncs" })} près du chariot, vérifier sa place, puis {{go}}.", false);
            case StopCause.ArbreInterdit:
                return new($"Le bot a touché {(kind == HarvestKind.Bois ? "un arbre planté, fertile ou inconnu" : "autre chose que ce qu'il devait récolter (planté ou inconnu)")}, et s'est arrêté.",
                    $"Regarder {(kind == HarvestKind.Bois ? "cet arbre" : "ce qui est devant le personnage")}, et prévenir Claude avant de relancer.", false);
            case StopCause.Famine:
                return new("Plus rien à manger.", "Mettre de la nourriture en tête du sac, puis {go}.", false);
            case StopCause.ServeurEnPanne:
                return new("Le serveur du jeu ne répondait plus.", "Vérifier que le jeu est connecté, puis {go}.", false);
            case StopCause.RelanceRefusee:
                return new("Le bot a planté, a été relancé, mais n'a pas pu reprendre seul.", "Vérifier le personnage et le chariot, puis {go}.", false);
        }
        if (Has("geste figé"))
        {
            return new("Un geste du bot est resté bloqué.", "F8, fermer le bot et le jeu, relancer le bot, puis F3.", false);
        }
        if (r.StopKind == Engine.StopKind.Erreur || Has("erreur inattendue"))
        {
            return new("Une erreur du bot a arrêté le travail.", "Prévenir Claude, puis {go}.", false);
        }
        if (reason == NightTracker.WindowsStop)
        {
            return new("Windows s'est éteint ou a redémarré (mise à jour ?).", "Rouvrir le bot, puis le jeu, puis F3.", false);
        }
        if (Has("fermeture du bot"))
        {
            return new("Le bot a été fermé.", "Rien. Pour repartir : {go}.", true);
        }
        if (Has("(F8)"))
        {
            return new("Arrêté avec F8.", "Rien. Pour repartir : {go}.", true);
        }
        if (Has("anomalie détectée"))
        {
            return new("Le PC manquait de mémoire ou de puissance : le bot s'est arrêté.", "Prévenir Claude, puis {go}.", false);
        }
        if (Has("arrêt demandé avec le bouton"))
        {
            return new("Arrêté avec le bouton.", "Rien. Pour repartir : {go}.", true);
        }
        if (Has("objectif atteint", "heure de fin atteinte"))
        {
            return new($"Travail fini : {reason}.", "Rien. Pour repartir : {go}.", true);
        }
        if (Has("mort ou connexion ailleurs"))
        {
            return Veil;
        }
        if (Has("connecté ailleurs"))
        {
            return new("Le compte a été connecté ailleurs.", "Vérifier que l'autre bot est éteint, puis relancer le bot avant le jeu.", false);
        }
        if (Has("déconnecté par le menu"))
        {
            return new("Un danger n'a pas pu être fui : le bot a déconnecté le personnage pour le protéger.",
                "Relancer le bot, puis le jeu, retrouver le chariot, puis F3.", false);
        }
        if (Has("morts : arrêt"))
        {
            return new($"{DangerRules.MaxDeaths} morts : le coin est trop dangereux.", "Relever le personnage (Get Up), changer de coin, puis {go}.", false);
        }
        if (Has("personnage mort", "à terre", "Get Up", "point de réapparition"))
        {
            return new("Le personnage est mort.", "Le relever si besoin (Get Up, pas Go Home), retrouver le chariot, puis {go}.", false);
        }
        if (Has("coin trop dangereux"))
        {
            return new("Trop de fuites : ce coin est trop dangereux.", "Emmener le personnage et le chariot dans un autre coin, puis {go}.", false);
        }
        if (Step("danger :", "attaqué", "fuite"))
        {
            return new("Un danger que le bot n'a pas pu fuir.", "Mettre le personnage à l'abri, vérifier le chariot, puis {go}.", false);
        }
        if (Has("déconnecté"))
        {
            return new("Le personnage a été déconnecté du jeu.", "Relancer le bot, puis le jeu, puis F3.", false);
        }
        if (Has("téléporté", "déplacé par le serveur"))
        {
            return new("Le jeu a déplacé le personnage.", "Retrouver le chariot, puis {go}.", false);
        }
        // Après les causes qui demandent un geste : sinon « 8 h atteintes » cacherait un personnage mort.
        if (r.DayOver || Has("8 h de bot"))
        {
            return new("Les 8 h de bot sont faites.", "Rien : c'est normal. Le bot peut repartir après 6 h du matin ({go}).", true);
        }
        if (Has("durée maximale"))
        {
            return new("La durée de session est finie.", "Rien : c'est normal. Pour repartir : {go}.", true);
        }
        if (Has("souris bougée"))
        {
            return new("La souris a bougé : le bot a laissé la main.", "Rien. Pour repartir : {go}.", true);
        }
        if (Has("échecs de suite"))
        {
            return new(kind == HarvestKind.Bois ? "Trop d'arbres ratés de suite." : $"Trop de {noun}s ratées de suite.", "Regarder si une fenêtre, la neige, la caméra ou le feuillage cache les arbres, puis {go}.", false);
        }
        if (Has("sac encore presque plein"))
        {
            return new("Le sac est resté presque plein après le dépôt.", "Enlever de la nourriture ou des outils du sac, puis {go}.", false);
        }
        if (Has("objets peut-être perdus"))
        {
            return new("Le compte n'est pas bon après un dépôt : des objets manquent peut-être.", "Regarder au sol près du stash, puis {go}.", false);
        }
        if (Step("Déposer à Riverwood"))
        {
            return new($"Le dépôt a raté ({reason}).", Has("dépôt partiel", "refus de suite")
                ? "Vérifier la place dans le Settlement Stash, puis {go}." : "Regarder où sont le personnage et le chariot, puis {go}.", false);
        }
        if (Has("aucun chariot") || Step("Sortir le chariot", "Reprendre le chariot", "Ramener le chariot"))
        {
            return new($"Problème avec le chariot ({reason}).", $"Mettre le chariot et le personnage près des {noun}s, puis {{go}}.", false);
        }
        if (Step("Aller à Riverwood", "Aller couper", "trajet"))
        {
            return new($"Le bot n'a pas réussi à marcher jusqu'au bout ({reason}).", "Débloquer le personnage et le chariot, puis {go}.", false);
        }
        if (r.StopKind == Engine.StopKind.Fin && Has("chariot plein", "sac plein", "sac presque plein"))
        {
            return new($"Plus de place : {reason}.", "Vider le chariot et le sac, puis {go}.", true);
        }
        if (Has($"plus {HarvestTargets.None(kind)}", $"plus {HarvestTargets.Of(kind)}"))
        {
            return new($"Plus {HarvestTargets.None(kind)} à {(kind switch { HarvestKind.Pierre => "casser", HarvestKind.Cueillette => "cueillir", _ => "couper" })} autour.",
                $"{(kind == HarvestKind.Bois ? "Attendre la repousse, ou changer de coin" : "Changer de coin")}, puis {{go}}.", true);
        }
        return new($"Arrêt : {reason}.", "Regarder le jeu, puis {go}.", r.StopKind == Engine.StopKind.Fin);
    }

    public static string Markdown(NightReport r)
    {
        var end = Explain(r);
        var sb = new StringBuilder();
        sb.AppendLine($"# Bilan de la nuit : {Period(r)}");
        sb.AppendLine();
        sb.AppendLine($"**{end.What}**");
        sb.AppendLine();
        sb.AppendLine($"**À faire : {end.Todo}**");
        sb.AppendLine();
        foreach (var (label, value) in Rows(r))
        {
            sb.AppendLine($"- {label} : {value}");
        }
        if (r.Restarts.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("## Relances");
            sb.AppendLine();
            foreach (var x in r.Restarts)
            {
                sb.AppendLine($"- {x.At.ToLocalTime().ToString("HH:mm", Fr)} : {x.Cause}");
            }
        }
        sb.AppendLine();
        sb.AppendLine("## Pour Claude");
        sb.AppendLine();
        sb.AppendLine($"- Tâche : {r.TaskName}");
        sb.AppendLine($"- Message exact de l'arrêt : {r.StopReason ?? "aucun"}");
        sb.AppendLine("- Détail de chaque tâche : fichiers « rapport_… » du dossier des journaux.");
        return sb.ToString();
    }

    public static string Duration(TimeSpan t) =>
        t < TimeSpan.Zero ? "0 min" : t.TotalMinutes < 60 ? $"{(int)t.TotalMinutes} min" : $"{(int)t.TotalHours} h {t.Minutes:00}";

    private static string S(int n) => n > 1 ? "s" : "";
}

using System.Text.Json;

namespace BitcraftBot.Core.Safety;

// v0.5.0 (D-116, Julien 12/12) : temps en ligne du personnage, Julien et bot confondus, d'après le serveur.
// 8 h au plus par jour : au-delà, le bot n'agit plus. La journée change à 6 h du matin (Julien joue parfois après minuit).
// Le serveur donne le début de la session en cours et le total des sessions finies : une session jouée sans le bot est
// retrouvée par la différence des totaux.
public sealed class OnlineTime
{
    public static readonly TimeSpan DayLimit = TimeSpan.FromHours(8);
    // v0.5.10 (E-009, Julien 20/12) : 6 h au plus ; v0.5.12 (Julien 21/12) : 8 h, toute la nuit, sous la limite de 8 h par jour.
    public static readonly TimeSpan SessionLimit = TimeSpan.FromHours(8);
    public const int DayStartHour = 6;
    private const int KeepDays = 28;

    public sealed class Session
    {
        // Secondes Unix. Guess : durée connue, mais heure exacte inconnue (jouée sans le bot).
        public long Start { get; set; }
        public long End { get; set; }
        public bool Guess { get; set; }

        // Déjà comprise dans le dernier total connu du serveur.
        public bool Counted { get; set; }
    }

    public sealed class Data
    {
        public List<Session> Sessions { get; set; } = [];

        // Dernier total des sessions finies donné par le serveur.
        public long? KnownTotal { get; set; }

        // v0.5.12 (Julien 21/12, « seulement le bot ») : périodes où une tâche du bot tournait (secondes Unix).
        public List<Session> BotRuns { get; set; } = [];
    }

    private readonly Data _data;

    public OnlineTime(Data? data = null) => _data = data ?? new Data();

    // now : heure du serveur. signInUnix : début de la session en cours ; finishedTotal : total des sessions finies.
    public void Update(DateTimeOffset now, bool signedIn, long? signInUnix, long? finishedTotal)
    {
        var unix = now.ToUnixTimeSeconds();
        if (finishedTotal is { } total)
        {
            if (_data.KnownTotal is { } known && total > known)
            {
                // Sessions finies depuis la dernière lecture : celle que l'on suivait, et celles jouées sans le bot.
                var last = _data.Sessions.LastOrDefault(s => !s.Guess);
                var lastSeen = last?.End ?? unix;
                var missing = total - known - _data.Sessions.Where(s => s is { Guess: false, Counted: false }).Sum(s => s.End - s.Start);
                var room = (signedIn && signInUnix is > 0 and { } si ? si : unix) - lastSeen;
                missing = Math.Min(missing, Math.Max(0, room));
                // Moins d'une minute : simple arrondi de fin de session.
                if (missing >= 60)
                {
                    _data.Sessions.Add(new Session { Start = lastSeen, End = lastSeen + missing, Guess = true });
                }
                _data.Sessions.ForEach(s => s.Counted = true);
            }
            _data.KnownTotal = total;
        }
        if (signedIn && signInUnix is > 0 and { } start && start <= unix)
        {
            var current = _data.Sessions.FirstOrDefault(s => !s.Guess && s.Start == start);
            if (current is null)
            {
                _data.Sessions.Add(current = new Session { Start = start, End = unix });
            }
            current.End = Math.Max(current.End, unix);
        }
        _data.Sessions.RemoveAll(s => s.End < unix - KeepDays * 86400L);
    }

    public TimeSpan Today(DateTimeOffset now) => Between(DayStart(now), now);

    // v0.5.12 (Julien 21/12) : la limite de 8 h par jour ne compte que le temps où le bot agit (une tâche tourne), et non plus le
    // temps de jeu de Julien sans le bot. Appelé à chaque instantané : active = une tâche du moteur tourne.
    public static readonly TimeSpan BotGap = TimeSpan.FromMinutes(2);

    public void NoteBot(DateTimeOffset now, bool active)
    {
        if (!active)
        {
            return;
        }
        var unix = now.ToUnixTimeSeconds();
        var last = _data.BotRuns.LastOrDefault();
        if (last is not null && unix >= last.End && unix - last.End <= (long)BotGap.TotalSeconds)
        {
            last.End = unix;
        }
        else if (last is null || unix > last.End)
        {
            _data.BotRuns.Add(new Session { Start = unix, End = unix });
        }
        _data.BotRuns.RemoveAll(s => s.End < unix - KeepDays * 86400L);
    }

    public TimeSpan BotToday(DateTimeOffset now)
    {
        long a = DayStart(now).ToUnixTimeSeconds(), b = now.ToUnixTimeSeconds();
        return TimeSpan.FromSeconds(_data.BotRuns.Sum(s => Math.Max(0, Math.Min(s.End, b) - Math.Max(s.Start, a))));
    }

    public bool BotDayIsOver(DateTimeOffset now) => BotToday(now) >= DayLimit;

    public TimeSpan Last28Days(DateTimeOffset now) => Between(now.AddDays(-KeepDays), now);

    public bool DayIsOver(DateTimeOffset now) => Today(now) >= DayLimit;

    private TimeSpan Between(DateTimeOffset from, DateTimeOffset to)
    {
        long a = from.ToUnixTimeSeconds(), b = to.ToUnixTimeSeconds();
        return TimeSpan.FromSeconds(_data.Sessions.Sum(s => Math.Max(0, Math.Min(s.End, b) - Math.Max(s.Start, a))));
    }

    // Début de la journée de jeu (6 h, heure de Julien).
    public static DateTimeOffset DayStart(DateTimeOffset now)
    {
        var local = now.ToLocalTime();
        var start = new DateTimeOffset(local.Year, local.Month, local.Day, DayStartHour, 0, 0, local.Offset);
        return local < start ? start.AddDays(-1) : start;
    }

    public static string French(TimeSpan t) => $"{(int)t.TotalHours} h {t.Minutes:00}";

    public void Save(string path)
    {
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(_data));
        File.Move(temp, path, overwrite: true);
    }

    public static OnlineTime Load(string path) =>
        new(File.Exists(path) ? JsonSerializer.Deserialize<Data>(File.ReadAllText(path)) : null);
}

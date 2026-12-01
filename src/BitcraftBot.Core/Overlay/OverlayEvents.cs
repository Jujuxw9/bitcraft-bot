namespace BitcraftBot.Core.Overlay;

// Sorte d'événement montré dans le journal de l'overlay et dans les bulles (chantier overlay, étape 7).
public enum OverlayEventKind
{
    Info,
    Success,
    Alert,
    Pause,
}

// Un événement important : heure, sorte et texte court.
public sealed record OverlayEvent(DateTimeOffset At, OverlayEventKind Kind, string Text);

// Journal des événements importants (début ou fin de tâche, premier coup, alertes, pause, arrêt).
// Garde les derniers seulement ; sans dépendance à WPF, l'heure est donnée par l'appelant (testable).
public sealed class OverlayJournal
{
    public const int Capacity = 6;

    private readonly List<OverlayEvent> _events = [];

    public int Count => _events.Count;

    // Ajoute un événement ; une répétition identique et immédiate est ignorée (le suivi de récolte répète ses lignes).
    public bool Add(OverlayEventKind kind, string text, DateTimeOffset now)
    {
        text = text.Trim();
        if (text.Length == 0 || (_events.Count > 0 && _events[^1].Kind == kind && _events[^1].Text == text))
        {
            return false;
        }
        _events.Add(new OverlayEvent(now, kind, text));
        if (_events.Count > Capacity)
        {
            _events.RemoveAt(0);
        }
        return true;
    }

    // Lignes de la page « Journal » : le plus récent en haut, « 14:32  ✔ texte ».
    public IReadOnlyList<string> Lines() =>
        _events.AsEnumerable().Reverse().Select(e => $"{e.At.ToLocalTime():HH:mm}  {Mark(e.Kind)} {e.Text}").ToList();

    // Signe devant le texte (vide pour une information simple).
    public static string Mark(OverlayEventKind kind) => kind switch
    {
        OverlayEventKind.Success => "✔",
        OverlayEventKind.Alert => "✖",
        OverlayEventKind.Pause => "⏸",
        _ => "•",
    };
}

// Bulles de notification : s'effacent seules après 4 s, 3 au plus à l'écran (la plus ancienne part la première).
public sealed class OverlayToasts
{
    public const int MaxVisible = 3;
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(4);

    private readonly List<OverlayEvent> _toasts = [];

    // Affiche une bulle ; renvoie faux si le même texte est déjà à l'écran.
    public bool Add(OverlayEventKind kind, string text, DateTimeOffset now)
    {
        Purge(now);
        text = text.Trim();
        if (text.Length == 0 || _toasts.Any(t => t.Text == text))
        {
            return false;
        }
        _toasts.Add(new OverlayEvent(now, kind, text));
        while (_toasts.Count > MaxVisible)
        {
            _toasts.RemoveAt(0);
        }
        return true;
    }

    // Bulles encore visibles à cet instant (la plus récente en dernier).
    public IReadOnlyList<OverlayEvent> Visible(DateTimeOffset now)
    {
        Purge(now);
        return _toasts.ToList();
    }

    private void Purge(DateTimeOffset now) => _toasts.RemoveAll(t => now - t.At >= Lifetime);
}

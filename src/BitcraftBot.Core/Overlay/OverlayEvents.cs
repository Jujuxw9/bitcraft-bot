namespace BitcraftBot.Core.Overlay;

// Sorte d'événement montré dans les bulles (chantier overlay, étape 7 ; v0.5.7 : bulles des arrêts seulement).
public enum OverlayEventKind
{
    Info,
    Success,
    Alert,
    Pause,
}

// Un événement important : heure, sorte et texte court.
public sealed record OverlayEvent(DateTimeOffset At, OverlayEventKind Kind, string Text);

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

// v0.4.44 (Julien, 02/12 : « fais quelque chose pour qu'on arrive bien à lire ») : une bulle = un titre court en gras
// et, dessous, le détail en plus petit (coupé proprement s'il est long ; la phrase entière reste dans le journal du bot).
public static class ToastText
{
    // Signe devant le titre d'une bulle.
    public static string Mark(OverlayEventKind kind) => kind switch
    {
        OverlayEventKind.Success => "✔",
        OverlayEventKind.Alert => "✖",
        OverlayEventKind.Pause => "⏸",
        _ => "•",
    };

    public const int MaxTitle = 40;
    public const int MaxDetail = 90;

    public static (string Title, string? Detail) Split(string text)
    {
        text = text.Trim().TrimStart('✔', '✖', '⏸', '■', '•', ' ').TrimEnd('.', ' ');
        var title = text;
        string? detail = null;
        var colon = text.IndexOf(" : ", StringComparison.Ordinal);
        var dot = text.IndexOf(". ", StringComparison.Ordinal);
        if (colon > 0 && colon <= MaxTitle)
        {
            (title, detail) = (text[..colon], text[(colon + 3)..]);
        }
        else if (dot > 0 && dot <= MaxTitle)
        {
            (title, detail) = (text[..dot], text[(dot + 2)..]);
        }
        else if (text.Length > MaxTitle)
        {
            var cut = text.LastIndexOf(' ', MaxTitle);
            cut = cut > 10 ? cut : MaxTitle;
            (title, detail) = (text[..cut].TrimEnd(',', ' '), text[cut..].Trim());
        }
        if (detail is null)
        {
            return (title, null);
        }
        detail = detail.Trim().TrimEnd('.', ' ');
        if (detail.Length > MaxDetail)
        {
            var cut = detail.LastIndexOf(' ', MaxDetail);
            detail = detail[..(cut > 20 ? cut : MaxDetail)].TrimEnd(',', ';', ' ') + "…";
        }
        return detail.Length == 0 ? (title, null) : (title, char.ToUpperInvariant(detail[0]) + detail[1..]);
    }
}

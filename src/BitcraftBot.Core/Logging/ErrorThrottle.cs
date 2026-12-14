namespace BitcraftBot.Core.Logging;

// Journal sans inondation : une ligne par sorte d'erreur (lieu + type) et par période (une minute par défaut).
// Les erreurs tues sont comptées et annoncées avec la ligne suivante. Sûr entre plusieurs fils.
public sealed class ErrorThrottle
{
    private readonly object _lock = new();
    private readonly Dictionary<string, (DateTime Last, int Hidden)> _seen = [];

    public ErrorThrottle(TimeSpan? period = null)
    {
        Period = period ?? TimeSpan.FromMinutes(1);
    }

    public TimeSpan Period { get; }

    // Vrai si cette erreur doit être écrite maintenant ; hidden = nombre d'erreurs de la même sorte tues depuis.
    public bool ShouldLog(string key, DateTime now, out int hidden)
    {
        lock (_lock)
        {
            if (_seen.TryGetValue(key, out var s) && now - s.Last < Period)
            {
                _seen[key] = (s.Last, s.Hidden + 1);
                hidden = 0;
                return false;
            }
            hidden = s.Hidden;
            _seen[key] = (now, 0);
            return true;
        }
    }
}

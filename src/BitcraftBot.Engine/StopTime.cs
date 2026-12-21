namespace BitcraftBot.Engine;

// v0.5.9 (E-007) : « HH:mm » → prochaine fois que cette heure arrive après « now » (ce soir ou demain matin, passage de minuit
// compris) ; vide ou illisible : aucune heure de fin.
public static class StopTime
{
    public static DateTimeOffset? Next(string? text, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(text) || !TimeOnly.TryParseExact(text.Trim().Replace('h', ':'), ["H:mm", "HH:mm"],
                System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var time))
        {
            return null;
        }
        var today = new DateTimeOffset(now.Date + time.ToTimeSpan(), now.Offset);
        return today > now ? today : today.AddDays(1);
    }
}

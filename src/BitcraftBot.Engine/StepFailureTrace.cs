using System.Globalization;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// 25/12 (préparation du premier essai réel) : à chaque étape ratée, une ligne « État à l'échec » au journal (position, marche,
// véhicule monté, véhicules, endurance, santé, écran, fenêtres) et une image de l'écran. But : comprendre la cause d'un échec
// avec le seul journal, sans refaire l'essai. Fonctions pures, testées sans jeu.
public static class StepFailureTrace
{
    // Au plus une image toutes les 30 s : une suite d'échecs rapides (tronçons) ne remplit pas le disque.
    public static readonly TimeSpan ImageEvery = TimeSpan.FromSeconds(30);

    public const string ImageSubject = "etape-ratee";

    public static bool ImageDue(DateTimeOffset? last, DateTimeOffset now) => last is not { } l || now - l >= ImageEvery;

    // screen : état de l'écran lu (null : pas lu) et son âge ; windows : fenêtres du jeu ouvertes, en français.
    public static string Line(string step, PlayerSnapshot? s, string? vehicles, string? screen, TimeSpan? screenAge, IReadOnlyList<string> windows)
    {
        var fr = CultureInfo.GetCultureInfo("fr-FR");
        var parts = new List<string>();
        if (s?.Position is not { } p)
        {
            parts.Add("position pas lue");
        }
        else
        {
            parts.Add($"position {p.ScreenText}");
            parts.Add(s.Walking switch
            {
                true when s.Destination is { } d => $"en marche vers {d.ScreenText} ({p.ScreenDistanceTo(d).ToString("0.0", fr)} cases)",
                true => "en marche",
                false => "arrêté",
                null => "marche pas lue",
            });
        }
        if (s is not null)
        {
            parts.Add(s.MountedOn is { } m ? $"monté sur le véhicule n° {m}" : "à pied");
            if (s.Stamina is { } st)
            {
                parts.Add($"endurance {st.ToString("0", fr)}" + (s.MaxStamina is { } ms ? $"/{ms.ToString("0", fr)}" : ""));
            }
            if (s.Health is { } h)
            {
                parts.Add($"santé {h.ToString("0", fr)}" + (s.MaxHealth is { } mh ? $"/{mh.ToString("0", fr)}" : ""));
            }
            if (s.Action is { } a)
            {
                parts.Add($"action en cours « {a.French} »");
            }
        }
        parts.Add(screen is null ? "écran pas lu" : $"écran : {screen}" + (screenAge is { } age && age > TimeSpan.FromSeconds(3) ? $" (lu il y a {age.TotalSeconds.ToString("0", fr)} s)" : ""));
        parts.Add(windows.Count == 0 ? "aucune fenêtre du jeu" : $"fenêtre(s) : {string.Join(", ", windows)}");
        if (!string.IsNullOrWhiteSpace(vehicles))
        {
            parts.Add($"véhicules : {vehicles}");
        }
        return $"État à l'échec de « {step} » : {string.Join(" ; ", parts)}.";
    }
}

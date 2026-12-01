namespace BitcraftBot.Core.Overlay;

// Chantier overlay du 01/12 (étape 5) : textes des pages « État » et « Inventaire » du menu.
// Pur calcul de texte (aucune dépendance au serveur) : la fenêtre du bot donne les valeurs lues.
public static class OverlayInfo
{
    public const int BarWidth = 10;

    // Barre de texte « ████░░░░░░ » pour une part entre 0 et 1.
    public static string Bar(double fraction, int width = BarWidth)
    {
        var f = double.IsNaN(fraction) ? 0 : Math.Clamp(fraction, 0, 1);
        var filled = (int)Math.Round(f * width, MidpointRounding.AwayFromZero);
        return new string('█', filled) + new string('░', width - filled);
    }

    // Part remplie (null si le maximum est inconnu ou nul).
    public static double? Fraction(double? value, double? max) =>
        value is { } v && max is { } m && m > 0 ? Math.Clamp(v / m, 0, 1) : null;

    // « Vie  ████████░░ 80 % » ; « Vie  — » si la valeur n'est pas lue.
    public static string Gauge(string label, double? value, double? max)
    {
        var f = Fraction(value, max);
        return f is null ? $"{label} : —" : $"{label} : {Bar(f.Value)} {Math.Round(f.Value * 100):0} %";
    }

    // Durée de jeu « 3 h 25 » ou « 42 min ».
    public static string Duration(int? seconds)
    {
        if (seconds is not { } s || s < 0)
        {
            return "—";
        }
        var minutes = s / 60;
        return minutes >= 60 ? $"{minutes / 60} h {minutes % 60:00}" : $"{minutes} min";
    }

    // Page « État » : vie, endurance, faim, tâche en cours, arbre surveillé, temps de jeu.
    public static IReadOnlyList<string> StateLines(double? health, double? maxHealth, double? stamina, double? maxStamina,
        double? satiation, double? maxSatiation, string? task, string? tree, double? treeRemaining, int? timePlayedSeconds)
    {
        var lines = new List<string>
        {
            Gauge("Vie", health, maxHealth),
            Gauge("Endurance", stamina, maxStamina),
            Gauge("Faim", satiation, maxSatiation),
            $"Tâche : {(string.IsNullOrWhiteSpace(task) ? "aucune" : task)}",
        };
        if (!string.IsNullOrWhiteSpace(tree))
        {
            lines.Add(treeRemaining is { } r ? $"Arbre : {tree} ({Math.Round(r * 100):0} %)" : $"Arbre : {tree}");
        }
        lines.Add($"Temps de jeu : {Duration(timePlayedSeconds)}");
        return lines;
    }

    // « Sac : ████░░░░░░ 12/30 cases » ; « Sac : — » si le serveur n'a rien donné (capacité nulle).
    public static string Fill(string label, int used, int capacity) =>
        capacity <= 0
            ? $"{label} : —"
            : $"{label} : {Bar((double)used / capacity)} {used}/{capacity} cases";

    // Page « Inventaire » : remplissage du sac, du chariot et de la monture, puis les derniers objets gagnés.
    // known = false : le serveur refuse l'inventaire (page « Aucune donnée »).
    public static IReadOnlyList<string> InventoryLines(bool known, (int Used, int Capacity) bag, (int Used, int Capacity) vehicles,
        IReadOnlyList<string> recentGains)
    {
        if (!known)
        {
            return [];
        }
        var lines = new List<string>
        {
            Fill("Sac et ceinture", bag.Used, bag.Capacity),
            Fill("Chariot et monture", vehicles.Used, vehicles.Capacity),
        };
        lines.AddRange(recentGains.Count == 0 ? ["Derniers objets : aucun"] : recentGains.Select(g => $"+ {g}"));
        return lines;
    }
}

// Mémoire des derniers objets gagnés : compare deux relevés du contenu (clé = objet, valeur = quantité).
// La première relève fixe seulement la référence (rien n'est « gagné » au départ).
public sealed class RecentGains
{
    private readonly int _max;
    private readonly List<string> _recent = [];
    private Dictionary<string, int>? _last;

    public RecentGains(int max = 4) => _max = Math.Max(1, max);

    // Les plus récents d'abord.
    public IReadOnlyList<string> Items => _recent;

    public void Update(IReadOnlyDictionary<string, int> now)
    {
        if (_last is not null)
        {
            foreach (var (name, qty) in now)
            {
                var gain = qty - _last.GetValueOrDefault(name);
                if (gain > 0)
                {
                    _recent.Insert(0, $"{gain} {name}");
                }
            }
            if (_recent.Count > _max)
            {
                _recent.RemoveRange(_max, _recent.Count - _max);
            }
        }
        _last = new Dictionary<string, int>(now);
    }

    // Liaison coupée : la prochaine relève sert de nouvelle référence.
    public void Reset() => _last = null;
}

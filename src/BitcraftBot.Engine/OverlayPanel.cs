using System.Globalization;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Couleur de l'état affiché (spécification moteur.md, 6) : vert en marche, orange en pause ou en attente,
// rouge arrêté, gris libre.
public enum PanelTone
{
    Libre,
    EnMarche,
    Attente,
    Arret,
}

// Ce que montre le panneau : 6 lignes de texte et la couleur de l'état (première ligne).
public sealed record PanelView(IReadOnlyList<string> Lines, PanelTone Tone);

// Ce que la fenêtre ajoute à l'état du moteur.
// Tier : palier choisi (F6). ServerTrouble : santé du lecteur (null = OK). Blocked : actions du bot bloquées alors
// que le moteur est libre (raison). Note : dernier refus de F3, montré tant que le moteur est libre.
public sealed record PanelContext(int Tier, string? ServerTrouble = null, string? Blocked = null, string? Note = null,
    bool PauseRequested = false,
    // E-011 : pierre choisie au lieu du bois (textes seulement).
    HarvestKind Kind = HarvestKind.Bois,
    // 23/12 : ce que F3 lancera (interrupteur « Cycle complet »), ou ce qui tourne.
    bool FullCycle = false,
    // 24/12 : essai court d'un tour coché dans l'onglet Nuit (texte seulement).
    bool OneTour = false);

// Texte du panneau de l'overlay (D-133). Fonction pure : testée sans écran.
// Police à chasse fixe côté vue : les colonnes de droite (durée, chariot) sont alignées par des espaces.
public static class OverlayPanel
{
    // Largeur d'une ligne, en caractères.
    public const int Width = 60;

    public const int LineCount = 6;

    // Longueur maximale de l'état du serveur (ligne 5) ; le dernier arrêt prend le reste.
    public const int ServerWidth = 24;

    public static PanelView Lines(EngineStatus status, DateTimeOffset now, PanelContext context)
    {
        var tone = status.State switch
        {
            EngineState.EnMarche => PanelTone.EnMarche,
            EngineState.EnPause or EngineState.EnAttente => PanelTone.Attente,
            EngineState.Arrete => PanelTone.Arret,
            _ => string.IsNullOrWhiteSpace(context.Blocked) ? PanelTone.Libre : PanelTone.Arret,
        };
        var lines = new[]
        {
            StateLine(status, now, context),
            TaskLine(status, context),
            StepLine(status, now, context),
            CountersLine(status, context.Kind),
            ServerLine(status, context),
            KeysLine(status, context),
        };
        return new PanelView(lines, tone);
    }

    private static string StateLine(EngineStatus status, DateTimeOffset now, PanelContext context)
    {
        var state = status.State switch
        {
            EngineState.EnMarche => "EN MARCHE",
            EngineState.EnPause => "EN PAUSE",
            EngineState.EnAttente => "EN ATTENTE",
            EngineState.Arrete => "ARRÊT EN COURS",
            _ => string.IsNullOrWhiteSpace(context.Blocked) ? "LIBRE" : "ARRÊTÉ (F7 pour reprendre)",
        };
        var duration = status.Busy && status.Since is { } since ? Clock(now - since) : "";
        return Columns($"BOT   {state}", duration);
    }

    private static string TaskLine(EngineStatus status, PanelContext context) =>
        Fit(status.Busy && status.TaskName is { } name
            ? $"Tâche  {name}{(context.FullCycle ? "" : " (sans dépôt)")}"
            : $"F3 lance : {(context.OneTour ? $"ESSAI COURT, un tour, {HarvestTargets.Word(context.Kind)} T{context.Tier}, avec dépôt" : Mode(context.FullCycle, context.Kind, context.Tier))}", Width);

    // 23/12 (essai de la v0.5.22 : « Cycle complet » était éteint sans que rien ne le dise) : le mode en clair, avant et au F3.
    public static string Mode(bool fullCycle, HarvestKind kind, int tier) => fullCycle
        ? $"CYCLE COMPLET, {HarvestTargets.Word(kind)} T{tier}, avec dépôt"
        : $"RÉCOLTE SEULE, {HarvestTargets.Word(kind)} T{tier}, sans dépôt";

    private static string StepLine(EngineStatus status, DateTimeOffset now, PanelContext context)
    {
        switch (status.State)
        {
            case EngineState.EnPause or EngineState.EnAttente:
                return Fit($"Attente  {status.WaitReason ?? "—"}", Width);
            case EngineState.Arrete:
                return "Étape  arrêt en cours, fin du geste…";
            case EngineState.EnMarche:
                if (status.StepName is not { } step)
                {
                    return "Étape  —";
                }
                var suffix = status.StepSince is { } at ? $" ({Short(now - at)})" : "";
                return Fit($"Étape  {step}", Width - suffix.Length) + suffix;
            default:
                if (!string.IsNullOrWhiteSpace(context.Note))
                {
                    return Fit(context.Note, Width);
                }
                if (!string.IsNullOrWhiteSpace(context.Blocked))
                {
                    return Fit($"Bloqué : {context.Blocked}", Width);
                }
                // 24/12 : la raison du dernier arrêt sur toute la ligne (coupée à 25 caractères environ plus bas).
                return status.LastStop is { } last ? Fit($"Arrêté : {last.Reason}", Width) : "Étape  —";
        }
    }

    private static string CountersLine(EngineStatus status, HarvestKind kind)
    {
        int Get(string name) => status.Counters.TryGetValue(name, out var n) ? n : 0;
        var cut = Get(HarvestWoodLoop.TreesCut);
        var missed = Get(HarvestWoodLoop.Misses);
        var neighbours = Get(HarvestWoodLoop.Neighbours);
        var left = $"{Capital(HarvestTargets.Noun(kind))}s {cut} {Plural(cut, HarvestTargets.Done(kind))} · {missed} {Plural(missed, "raté")} · {neighbours} {Plural(neighbours, "voisin")}";
        return Columns(left, $"Chariot {status.Cart?.CargoText ?? "—"}");
    }

    private static string Capital(string word) => char.ToUpperInvariant(word[0]) + word[1..];

    private static string ServerLine(EngineStatus status, PanelContext context)
    {
        var server = Fit($"Serveur {(string.IsNullOrWhiteSpace(context.ServerTrouble) ? "OK" : context.ServerTrouble)}", ServerWidth);
        string stop;
        if (status.LastStop is { } last)
        {
            var at = $" ({last.At.ToString("HH:mm", CultureInfo.InvariantCulture)})";
            var room = Width - server.Length - 2 - at.Length;
            stop = Fit($"Dernier arrêt : {last.Reason}", room) + at;
        }
        else
        {
            stop = "Dernier arrêt : —";
        }
        return server + "  " + stop;
    }

    private static string KeysLine(EngineStatus status, PanelContext context)
    {
        var paused = status.State == EngineState.EnPause || context.PauseRequested;
        return $"F3 Démarrer  F6 Palier T{context.Tier}  F7 {(paused ? "Reprendre" : "Pause")}  F8 Stop  F1 Masquer";
    }

    // Texte à gauche, texte à droite, alignés sur Width (le texte de gauche est coupé s'il faut).
    private static string Columns(string left, string right)
    {
        if (right.Length == 0)
        {
            return Fit(left, Width);
        }
        left = Fit(left, Width - right.Length - 2);
        return left + new string(' ', Width - left.Length - right.Length) + right;
    }

    // Coupe proprement un texte trop long : au dernier espace, avec « … ». Jamais plus de max caractères.
    public static string Fit(string text, int max)
    {
        text = text.Trim();
        if (text.Length <= max)
        {
            return text;
        }
        if (max <= 1)
        {
            return max == 1 ? "…" : "";
        }
        var cut = text.LastIndexOf(' ', max - 1);
        if (cut < max / 2)
        {
            cut = max - 1;
        }
        return text[..cut].TrimEnd(' ', ',', ';', ':', '·', '(', '«') + "…";
    }

    // Durée de la tâche : 00:12:40.
    public static string Clock(TimeSpan d)
    {
        if (d < TimeSpan.Zero)
        {
            d = TimeSpan.Zero;
        }
        return $"{(int)d.TotalHours:00}:{d.Minutes:00}:{d.Seconds:00}";
    }

    // Durée de l'étape : 0:31, 12:05, 1:02:03.
    public static string Short(TimeSpan d)
    {
        if (d < TimeSpan.Zero)
        {
            d = TimeSpan.Zero;
        }
        return d.TotalHours >= 1 ? $"{(int)d.TotalHours}:{d.Minutes:00}:{d.Seconds:00}" : $"{(int)d.TotalMinutes}:{d.Seconds:00}";
    }

    private static string Plural(int n, string word) => n > 1 ? word + "s" : word;
}

using BitcraftBot.Perception.Capture;

namespace BitcraftBot.Perception.Screen;

// Grande carte du jeu, vue sur une image neuve. Fermée = barres du jeu visibles (preuve positive) : « carte pas reconnue » ne prouve rien.
public enum MapSight
{
    Incertaine,
    Ouverte,
    Fermee,
}

public enum MapCloseEnd
{
    Fermee,
    ATerre,
    // Ni la touche ni l'attente n'ont prouvé la fermeture : aucun geste ne part tant que l'écran n'est pas « en jeu » (ScreenGate).
    PasProuvee,
}

public sealed record MapCloseResult(MapCloseEnd End, int Keys, string Detail)
{
    // Gestes encore permis si la lecture de l'écran (une par seconde) montre la carte : seulement quand elle vient d'être vue fermée.
    public DateTime AllowedUntil(DateTime now) => End == MapCloseEnd.Fermee ? now.AddSeconds(4) : DateTime.MinValue;
}

// Ce dont la fermeture a besoin, donné par la fenêtre (ou par un jeu simulé dans les tests).
public sealed record MapCloseTools
{
    public required Func<Task<MapSight>> Look { get; init; }

    // Raison de ne pas appuyer maintenant (contrôleur d'actions), null = permis.
    public required Func<string?> WhyNot { get; init; }

    // Même touche que pour ouvrir. Sent : la touche est partie, ou a pu partir.
    public required Func<Task<(bool Sent, string Detail)>> Press { get; init; }

    // Personnage à terre : la touche serait refusée, la carte est refermée une fois relevé.
    public Func<bool> Down { get; init; } = () => false;

    // Arrêt demandé (F7, F8) : fermeture tentée quand même, mais vite.
    public Func<bool> Stopping { get; init; } = () => false;

    // Refus qui ne passera pas tout seul (actions bloquées, jeu fermé) : inutile d'attendre.
    public Func<string, bool> IsFinal { get; init; } = _ => false;

    public Func<TimeSpan, Task> Delay { get; init; } = Task.Delay;

    // Nuit simulée dure 74019 (même chose que l'essai du 24/12 à 1 h) : carte ouverte par le bot, puis lue « jeu sans ses barres »
    // pendant 1 à 2 min ; aucune touche ne partait, le bot restait figé carte ouverte et mourait sans pouvoir lâcher le chariot.
    // Donné seulement quand le bot a lui-même vu la carte ouverte. Une seule touche de la carte, sans le contrôle de l'écran.
    public Func<Task<(bool Sent, string Detail)>>? PressBlind { get; init; }

    // L'écran est lu « jeu sans ses barres » (et pas chargement, connexion, voile…) : la seule lecture où la carte peut se cacher.
    public Func<bool> HudHidden { get; init; } = () => false;
}

// Essai du 24/12 : un écran mal reconnu pendant 10 s arrêtait la nuit entière (« carte peut-être restée ouverte »).
// La touche ne part que si la carte est VUE ouverte : sur un écran incertain ou en jeu, elle l'ouvrirait.
public static class MapCloser
{
    public static readonly TimeSpan Step = TimeSpan.FromMilliseconds(500);

    // Temps laissé à la carte pour disparaître avant de croire la touche perdue.
    public static readonly TimeSpan AfterKey = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan SureAfterKeys = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan Max = TimeSpan.FromSeconds(45);
    public static readonly TimeSpan MaxWhenStopping = TimeSpan.FromSeconds(5);
    public const int MaxKeys = 3;

    // Écran lu « jeu sans ses barres » sans interruption pendant ce temps, aucune touche encore partie : une touche à l'aveugle.
    public static readonly TimeSpan BlindAfter = TimeSpan.FromSeconds(5);

    // Une touche avalée par le jeu (nuit extrême 75002) laissait la carte jusqu'au bout de la nuit : une seconde, 10 s après la
    // première, si l'écran est toujours lu « jeu sans ses barres ». Une carte fermée rend ses barres au jeu en 1 s.
    public const int MaxBlindKeys = 2;
    public static readonly TimeSpan BlindAgainAfter = TimeSpan.FromSeconds(10);

    public static MapSight See(Frame? frame)
    {
        if (frame is null)
        {
            return MapSight.Incertaine;
        }
        if (HudMarks.Read(frame).State is HudSight.Present or HudSight.PartlyHidden)
        {
            return MapSight.Fermee;
        }
        if (GameWindows.IsWorldMap(frame))
        {
            return MapSight.Ouverte;
        }
        // Autre taille d'image : pas de repères possibles, la carte pas vue suffit, comme avant.
        return HudMarks.Supports(frame) ? MapSight.Incertaine : MapSight.Fermee;
    }

    public static async Task<MapCloseResult> CloseAsync(MapCloseTools t)
    {
        var keys = 0;
        var waited = TimeSpan.Zero;
        var sinceKey = AfterKey;
        var detail = "écran jamais reconnu";
        var hidden = TimeSpan.Zero;
        var blind = 0;
        while (true)
        {
            if (t.Down())
            {
                return new MapCloseResult(MapCloseEnd.ATerre, keys, "personnage à terre");
            }
            var sight = await t.Look();
            // Après deux touches, la seconde a pu la rouvrir : fermée seulement si elle l'est encore SureAfterKeys après la dernière.
            if (sight == MapSight.Fermee && (keys <= 1 || sinceKey >= SureAfterKeys))
            {
                return new MapCloseResult(MapCloseEnd.Fermee, keys, blind > 0 ? "barres du jeu revenues après une touche à l'aveugle" : "barres du jeu visibles");
            }
            hidden = sight == MapSight.Incertaine && t.HudHidden() ? hidden : TimeSpan.Zero;
            // Carte que le bot a vue ouverte, écran devenu « jeu sans ses barres » : c'est presque toujours elle, zoomée et pas reconnue.
            // Si c'était autre chose, la carte s'ouvre : elle est alors vue et refermée normalement. Jamais après une touche ordinaire.
            if (t.PressBlind is { } pressBlind && blind < MaxBlindKeys && keys == blind && hidden >= BlindAfter
                && (blind == 0 || sinceKey >= BlindAgainAfter) && !t.Stopping())
            {
                var (sent, said) = await pressBlind();
                if (sent)
                {
                    keys++;
                    blind++;
                    sinceKey = TimeSpan.Zero;
                    detail = "touche à l'aveugle (écran lu « jeu sans ses barres »), fermeture pas encore vue";
                }
                else
                {
                    detail = said;
                    if (t.IsFinal(said))
                    {
                        return new MapCloseResult(MapCloseEnd.PasProuvee, keys, detail);
                    }
                }
            }
            if (sight == MapSight.Ouverte)
            {
                detail = "encore vue à l'écran";
                if (keys < MaxKeys && sinceKey >= AfterKey)
                {
                    if (t.WhyNot() is { } refused)
                    {
                        detail = refused;
                        if (t.IsFinal(refused))
                        {
                            return new MapCloseResult(MapCloseEnd.PasProuvee, keys, detail);
                        }
                    }
                    else
                    {
                        var (sent, said) = await t.Press();
                        if (sent)
                        {
                            keys++;
                            sinceKey = TimeSpan.Zero;
                        }
                        else
                        {
                            detail = said;
                        }
                    }
                }
            }
            if (waited >= (t.Stopping() ? MaxWhenStopping : Max))
            {
                return new MapCloseResult(MapCloseEnd.PasProuvee, keys, detail);
            }
            await t.Delay(Step);
            waited += Step;
            sinceKey += Step;
            hidden += Step;
        }
    }
}

// Après la touche qui ouvre la carte : regards répétés jusqu'à la barre lue. Une carte lente à venir n'est plus prise pour une carte fermée.
public static class MapOpener
{
    public static readonly TimeSpan Step = TimeSpan.FromMilliseconds(500);
    public const int MaxLooks = 8;

    // Carte vue, mais barre toujours illisible après ce nombre de regards sur elle : la refermer.
    public const int UnreadableLooks = 4;

    // look : texte de la barre et vue de la carte sur une image neuve. Sight : dernier regard (Fermee = preuve que rien ne s'est ouvert).
    public static async Task<(MapOpenOutcome Outcome, string? Bar, MapSight Sight)> WaitAsync(
        Func<Task<(string? Bar, MapSight Sight)>> look, Func<TimeSpan, Task>? delay = null)
    {
        delay ??= Task.Delay;
        var seen = 0;
        string? bar = null;
        var sight = MapSight.Incertaine;
        for (var i = 0; i < MaxLooks; i++)
        {
            await delay(Step);
            (bar, sight) = await look();
            if (WorldMapZones.SaysSetDestination(bar))
            {
                return (MapOpenOutcome.Ouverte, bar, sight);
            }
            if (sight == MapSight.Ouverte && ++seen >= UnreadableLooks)
            {
                break;
            }
        }
        return (WorldMapZones.AfterKey(bar, sight == MapSight.Ouverte), bar, sight);
    }
}

// Carte ouverte par une touche du bot et jamais vue refermée : le bot la referme plus tard, dès qu'elle est vraiment vue.
// Jamais une carte ouverte par Julien : tout geste de sa part rend la main. Un seul fil s'en sert.
public sealed class StrayMap
{
    public const int MaxRounds = 3;
    public static readonly TimeSpan BetweenRounds = TimeSpan.FromSeconds(10);

    private DateTime? _since;
    private DateTime _lastRound = DateTime.MinValue;
    private int _rounds;

    public bool Suspected => _since is not null;

    public void Suspect(DateTime now)
    {
        if (_since is null)
        {
            _rounds = 0;
        }
        _since ??= now;
    }

    public void Clear() => _since = null;

    // sight : lecture de l'écran ordinaire (une par seconde).
    public bool ShouldClose(DateTime now, DateTime lastJulienInput, MapSight sight)
    {
        if (_since is not { } since)
        {
            return false;
        }
        if (lastJulienInput > since || sight == MapSight.Fermee)
        {
            // La carte s'ouvre en 4 s au plus : passé ce délai, un écran « en jeu » prouve que rien n'est resté ouvert.
            if (lastJulienInput > since || now - since > TimeSpan.FromSeconds(10))
            {
                Clear();
            }
            return false;
        }
        if (sight != MapSight.Ouverte || _rounds >= MaxRounds || now - _lastRound < BetweenRounds)
        {
            return false;
        }
        _lastRound = now;
        return true;
    }

    // Un tour ne compte que si une touche est partie : sinon trois refus passagers laissaient la carte ouverte pour de bon.
    public void RoundDone(int keys) => _rounds += keys > 0 ? 1 : 0;
}

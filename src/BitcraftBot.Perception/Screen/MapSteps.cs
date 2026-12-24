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

    // v0.5.27 : le seul responsable de la touche de la carte (le même pour tout le bot) et son horloge.
    public required MapKeyOwner Owner { get; init; }

    public required Func<DateTime> Now { get; init; }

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
// v0.5.27 : jamais deux touches sans preuve entre elles (MapKeyOwner) : après une touche, on attend de voir la carte fermée, ou
// 12 s de carte toujours ouverte (touche perdue), avant d'en envoyer une autre. Avant, une touche toutes les 2 s rouvrait la carte
// quand le jeu était lent (écran extrême 75005, dur 74015).
public static class MapCloser
{
    public static readonly TimeSpan Step = TimeSpan.FromMilliseconds(500);
    public static readonly TimeSpan Max = TimeSpan.FromSeconds(45);
    public static readonly TimeSpan MaxWhenStopping = TimeSpan.FromSeconds(5);
    public const int MaxKeys = 3;

    // Écran lu « jeu sans ses barres » sans interruption pendant ce temps, aucune touche encore partie : une touche à l'aveugle.
    public static readonly TimeSpan BlindAfter = TimeSpan.FromSeconds(5);

    // v0.5.27 : une seule touche à l'aveugle par fermeture. La seconde (v0.5.26, nuit extrême 75002) partait sans preuve et rouvrait
    // la carte quand un dialogue cachait les barres (écran dur 74008). Touche avalée : la carte, revue ouverte, est refermée par le
    // responsable de la touche (carte oubliée), sinon l'Échap de l'attente d'une relance (D-138).
    public const int MaxBlindKeys = 1;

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
        var owner = t.Owner;
        var keys = 0;
        var waited = TimeSpan.Zero;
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
            var now = t.Now();
            owner.Saw(sight, now);
            // Fermée vue, et aucune touche pour fermer en attente de son effet : une touche en retard ne peut plus la rouvrir.
            if (sight == MapSight.Fermee && !owner.ClosingPending(now))
            {
                return new MapCloseResult(MapCloseEnd.Fermee, keys, blind > 0 ? "barres du jeu revenues après une touche à l'aveugle" : "barres du jeu visibles");
            }
            hidden = sight == MapSight.Incertaine && t.HudHidden() ? hidden : TimeSpan.Zero;
            // Carte que le bot a vue ouverte, écran devenu « jeu sans ses barres » : c'est presque toujours elle, zoomée et pas reconnue.
            // Si c'était autre chose, la carte s'ouvre : elle est alors vue et refermée normalement. Jamais après une touche ordinaire.
            if (t.PressBlind is { } pressBlind && blind < MaxBlindKeys && keys == blind && hidden >= BlindAfter
                && !t.Stopping() && owner.WhyNotBlind(now) is null)
            {
                var (sent, said) = await pressBlind();
                if (sent)
                {
                    owner.Pressed(MapSight.Ouverte, t.Now(), blind: true);
                    keys++;
                    blind++;
                    hidden = TimeSpan.Zero;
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
                if (keys < MaxKeys && owner.WhyNot(MapSight.Ouverte, sight, now) is null)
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
                            owner.Pressed(MapSight.Ouverte, t.Now());
                            keys++;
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

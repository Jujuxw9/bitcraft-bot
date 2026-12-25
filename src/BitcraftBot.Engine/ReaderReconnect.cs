using BitcraftBot.Server;

namespace BitcraftBot.Engine;

// 24/12 (D-142) : reconnexion du lecteur du serveur pendant l'attente d'une relance, quand sa liaison est fermée pour de bon (maintenance).
// Règle du serveur (BitCraftServer/packages/game/src/lib.rs, « Newest connection wins ») : la connexion la plus récente éjecte l'autre. Le bot
// ne se connecte donc QUE si le jeu n'est relié à rien : jeu fermé, ou écran d'accueil / de connexion (le jeu ne se relie qu'après le clic
// « ENTER BITCRAFT »). Le jeu entre ensuite, après le bot (D-133). Jeu encore en jeu, en chargement ou illisible : attendre.
// Fonctions pures : la fenêtre (MainWindow.Reconnect.cs) et le simulateur lisent l'état et appliquent.
public sealed record ReconnectInput
{
    public required DateTimeOffset Now { get; init; }

    // null : pas de lecteur.
    public ReaderState? State { get; init; }

    // Lecteur en panne sans interruption depuis ce moment (null : sain).
    public DateTimeOffset? TroubleSince { get; init; }

    public bool GameRunning { get; init; }

    // Écran d'accueil ou de connexion vu sans interruption depuis ce moment (null : autre écran, ou pas lu).
    public DateTimeOffset? TitleSince { get; init; }

    // Fin de la dernière entrée dans le jeu faite par le bot (clic « ENTER BITCRAFT »), null = aucune.
    public DateTimeOffset? LastEntryEnd { get; init; }

    // Essais déjà faits pendant cette attente, et fin du dernier.
    public int Tries { get; init; }

    public DateTimeOffset? LastEnd { get; init; }
}

public static class ReaderReconnect
{
    // Liaison ouverte mais muette depuis ce temps : elle est morte sans le dire, elle est remplacée.
    public static readonly TimeSpan MuteFor = TimeSpan.FromMinutes(10);
    // L'écran de connexion doit tenir : pas pendant un passage entre deux écrans.
    public static readonly TimeSpan TitleStable = TimeSpan.FromSeconds(5);
    // Après « ENTER BITCRAFT », le jeu se relie en plusieurs étapes, écran de connexion toujours affiché : ne pas passer après lui.
    public static readonly TimeSpan AfterEntry = TimeSpan.FromMinutes(2);
    // Un essai qui n'aboutit pas dans ce délai est abandonné.
    public static readonly TimeSpan TryMax = TimeSpan.FromSeconds(90);
    // Attente avant l'essai suivant (D-133) : 1, 2, 5, 10, puis 15 min.
    private static readonly int[] PauseMinutes = [1, 2, 5, 10, 15];

    public static TimeSpan PauseAfter(int tries) =>
        tries <= 0 ? TimeSpan.Zero : TimeSpan.FromMinutes(PauseMinutes[Math.Min(tries, PauseMinutes.Length) - 1]);

    // Lecteur qui ne reviendra pas tout seul.
    public static bool IsDead(ReaderState? state, DateTimeOffset? troubleSince, DateTimeOffset now) => state switch
    {
        ReaderState.Connexion => false,
        ReaderState.Connecte => troubleSince is { } since && now - since >= MuteFor,
        _ => true,
    };

    // null = se reconnecter maintenant ; "" = rien à faire (lecteur vivant) ou trop tôt ; sinon la raison d'attendre.
    public static string? WhyNot(ReconnectInput i) =>
        !IsDead(i.State, i.TroubleSince, i.Now) ? ""
        : i.GameRunning && i.TitleSince is null
            ? "liaison du bot fermée, mais le jeu n'est pas à l'écran d'accueil ou de connexion : se connecter maintenant l'éjecterait"
        : i.GameRunning && i.Now - i.TitleSince < TitleStable ? ""
        : i.GameRunning && i.LastEntryEnd is { } entry && i.Now - entry < AfterEntry ? ""
        : i.LastEnd is { } end && i.Now - end < PauseAfter(i.Tries) ? ""
        : null;

    // Connexion en cours (jusqu'à 90 s) : ce qui oblige à l'abandonner tout de suite, null = continuer. Le jeu a pu se relier entre-temps.
    public static string? MustAbort(bool julienActed, bool veilSeen, bool gameRunning, bool titleOnScreen) =>
        julienActed ? "Julien a touché le clavier ou la souris"
        : veilSeen ? "voile du jeu qui interdit la reconnexion"
        : gameRunning && !titleOnScreen ? "le jeu n'est plus à l'écran d'accueil ou de connexion"
        : null;

    // 24/12 (D-143) : le jeu est revenu seul en jeu avant le bot. Attendre qu'il déconnecte le personnage (30 min sans action), ou quitter la
    // partie par son menu (Options, « Logout », confirmation) : retour à l'écran de connexion, puis bot, puis jeu (D-133). Rien n'est éjecté.
    public static readonly TimeSpan InGameStable = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan BetweenLogouts = TimeSpan.FromMinutes(5);
    public const int MaxLogouts = 2;

    // inGameSince : écran « en jeu » sans fenêtre, sans interruption depuis ce moment.
    public static bool ShouldLogOut(ReconnectInput i, DateTimeOffset? inGameSince, bool veilSeen, bool julienActed, int done, DateTimeOffset? last) =>
        IsDead(i.State, i.TroubleSince, i.Now) && i.GameRunning && i.TitleSince is null && !veilSeen && !julienActed && done < MaxLogouts
        && inGameSince is { } since && i.Now - since >= InGameStable
        && (i.LastEntryEnd is not { } entry || i.Now - entry >= AfterEntry)
        && (last is not { } l || i.Now - l >= BetweenLogouts);

    // Jeu fermé (planté, mis à jour) : relancé par Steam, bot déjà connecté (D-133). 24/12 (famille « plantage » du simulateur) : une
    // seule fois par attente ne suffisait pas (jeu replanté pendant son chargement, Steam qui n'ouvre rien : 2 h d'attente, nuit perdue).
    // Maintenant 3 fois au plus par attente, 5 min au moins entre deux, toujours seulement si aucun jeu ne tourne (jamais deux jeux).
    // 25/12 (grande série v0.5.28, plantage dur 74001, 74008, 74010, 74017, toutes dur 74017) : les 3 essais partaient dans les 10
    // premières minutes (jeu replanté au chargement, Steam muet), puis le bot attendait 2 h sans rien tenter et la nuit était perdue.
    // Maintenant 6 essais étalés sur l'heure : 0, 5, 10, 20, 35 et 60 min (écarts 5, 5, 10, 15, 25 min), dans l'attente de 2 h.
    public const int MaxLaunches = 6;
    private static readonly int[] LaunchGapsMinutes = [5, 5, 10, 15, 25];

    // Écart demandé avant l'essai qui suit « launches » essais déjà faits.
    public static TimeSpan GapAfter(int launches) =>
        TimeSpan.FromMinutes(LaunchGapsMinutes[Math.Clamp(launches - 1, 0, LaunchGapsMinutes.Length - 1)]);

    public static bool ShouldLaunchGame(ReaderState? state, bool serverTrouble, bool gameRunning, int launches, DateTimeOffset? lastLaunch,
        DateTimeOffset now, bool veilSeen) =>
        state == ReaderState.Connecte && !serverTrouble && !gameRunning && !veilSeen
        && launches < MaxLaunches && (lastLaunch is not { } last || now - last >= GapAfter(launches));
}

namespace BitcraftBot.Engine;

// v0.5.13 : relance du cycle complet après une panne passagère (nuit seule). Règles pures, testées sans le jeu ;
// la fenêtre (MainWindow.Restart.cs) ne fait que lire l'état et appliquer.
// Trois causes seulement sont relancées : serveur en panne ou lecteur muet, personnage déconnecté par le jeu (inactivité,
// action du serveur), fenêtre inconnue à l'écran. Tout le reste est DÉFINITIF : F8 / F7 de Julien, sa touche ou sa souris,
// objet perdu, arbre interdit touché, limite de 8 h par jour, durée de session, famine, tout autre arrêt de sécurité.
public enum RestartCause
{
    ServeurEnPanne,
    Deconnexion,
    FenetreInconnue,
    // 24/12 (famille « plantage ») : processus du jeu disparu (planté, fermé) ; relancé par Steam pendant l'attente.
    JeuFerme,
}

// Ce que la fenêtre lit au moment de l'arrêt (données structurées, pas de recherche dans le texte de la raison).
public sealed record RestartInput
{
    public required StopInfo Stop { get; init; }

    // La tâche arrêtée était le cycle complet (interrupteur « Cycle complet », WoodCycleLoop).
    public bool CycleTask { get; init; }

    // Contrôleur d'actions : arrêt de sécurité en place (raison quelconque).
    public bool SafetyHalt { get; init; }

    // L'arrêt de sécurité en place est celui posé par une déconnexion du personnage par le jeu (raison notée à la pose).
    public bool DisconnectHalt { get; init; }

    // Simple blocage du contrôleur en place (premier coup qui a visé autre chose, carte restée ouverte…), hors blocage
    // passager du moteur.
    public bool BlockHalt { get; init; }

    // Lecteur du serveur en panne au moment de l'arrêt.
    public bool ServerTrouble { get; init; }

    // Écran pas « en jeu » ou fenêtre du jeu ouverte au moment de l'arrêt (ScreenGate).
    public bool ScreenBlocked { get; init; }

    // Julien a tapé au clavier peu avant l'arrêt (touche physique).
    public bool JulienActive { get; init; }

    // Limite de 8 h par jour atteinte, ou session arrêtée (bouton, durée maximale).
    public bool LimitReached { get; init; }

    // 24/12 : processus du jeu absent au moment de l'arrêt (planté ou fermé).
    public bool GameClosed { get; init; }
}

// v0.5.20 (relecture NO GO du 22/12) : ce que montre la dernière lecture de l'écran, pour le décompte des 5 min avant Échap.
public enum EscapeScreen
{
    // Pas de lecture, ou lecture de plus de 4 s (jeu caché par un autre programme…) : décompte remis à zéro.
    NonLu,
    // En jeu sans fenêtre : décompte remis à zéro.
    EnJeu,
    // Accueil, connexion, chargement ou voile : décompte remis à zéro (l'entrée dans le jeu a son propre chemin).
    Demarrage,
    // Lecture récente : fenêtre du jeu ouverte ou écran inconnu. SEUL cas qui compte pour les 5 min.
    Bloque,
    // Tout le reste (chat ouvert, carte, boîte oui / non, interface cachée…) : décompte remis à zéro.
    Autre,
}

public enum EscapeAfterVerdict
{
    Attendre,
    EnJeu,
    Arret,
}

public sealed record RestartVerdict(RestartCause? Cause, string Reason)
{
    public bool Restart => Cause is not null;
}

// Ce que la fenêtre lit pendant l'attente : la cause a-t-elle disparu ?
public sealed record RestartWatch
{
    public bool ServerTrouble { get; init; }

    // Personnage connecté (serveur) ; null = pas lu.
    public bool? SignedIn { get; init; }

    public bool PositionKnown { get; init; }

    // Raison de l'écran de ne pas agir (ScreenGate.WhyNot), null = en jeu, sans fenêtre.
    public string? ScreenNotReady { get; init; }

    public bool LimitReached { get; init; }

    // Arrêt de sécurité encore en place qui n'est pas celui de la déconnexion (souris, voile, mort…).
    public bool OtherSafetyHalt { get; init; }

    // Voile du jeu qui interdit une reconnexion vu depuis l'arrêt (« Logged in elsewhere », titre pas lu : Julien ou l'autre bot est
    // peut-être connecté). Ni la mort relevée par le cycle, ni « Signed out » (VeilWatch.ForbidsReconnect).
    public bool VeilSeen { get; init; }

    // Personnage à terre d'après le serveur (24/12) : l'écran n'est pas « en jeu », mais c'est le cycle relancé qui le relève (« Get Up »,
    // jamais « Go Home ») et compte les morts : arrêt à la 5e, comme pendant la coupe.
    public bool Down { get; init; }
}

// v0.5.20 : ce que la fenêtre lit pour décider de l'unique touche Échap d'une attente de relance (accord écrit de Julien, 22/12).
public sealed record EscapeInput
{
    // Écran « pas en jeu » sans interruption depuis ce moment (null = écran en jeu maintenant).
    public DateTimeOffset? BlockedSince { get; init; }

    public DateTimeOffset Now { get; init; }

    // Échap déjà envoyée pendant cette attente.
    public bool AlreadySent { get; init; }

    // Touche ou souris de Julien depuis le début de l'attente.
    public bool JulienSince { get; init; }

    // Voile du jeu vu depuis l'arrêt.
    public bool VeilSeen { get; init; }

    // Pause F7 ou arrêt F8 en place.
    public bool OverlayHalt { get; init; }

    // Autre arrêt de sécurité, ou actions bloquées par un contrôle.
    public bool OtherHalt { get; init; }

    public bool ReaderConnected { get; init; }

    public bool ServerTrouble { get; init; }

    // Personnage connecté (serveur) ; null = pas lu.
    public bool? SignedIn { get; init; }

    public bool LimitReached { get; init; }

    // Dernière lecture de l'écran au moment d'envoyer : Échap seulement si elle est « bloqué » (récente, fenêtre ou écran inconnu).
    public EscapeScreen Screen { get; init; }

    // 24/12 soir : une croix de la fenêtre vient d'être cliquée et d'autres sont encore permises (CycleRestart.CrossPending) :
    // Échap attend qu'elles aient été essayées. Ne sert que la croix, jamais Échap plus tôt.
    public bool CrossPending { get; init; }
}

public static class CycleRestart
{
    // v0.5.20 : écran bloqué depuis ce temps pendant l'attente d'une relance : une touche Échap.
    public static readonly TimeSpan EscapeAfter = TimeSpan.FromMinutes(5);
    // Après Échap, l'écran doit être de nouveau « en jeu » avant ce délai ; sinon arrêt définitif (peut-être le menu du jeu).
    public static readonly TimeSpan EscapeProof = TimeSpan.FromSeconds(15);

    // v0.5.20 : Échap permise maintenant ? null = oui ; sinon la raison. UNE par attente,
    // écran bloqué sans interruption depuis 5 min, personnage connecté (serveur sain, lecteur connecté), ni Julien, ni voile,
    // ni F7 / F8, ni autre arrêt, ni limite ; jamais sur l'accueil, la connexion, le chargement ou le voile.
    public static string? WhyNoEscape(EscapeInput i) =>
        WhyNoGesture(i, EscapeAfter) ?? (i.CrossPending ? "croix de la fenêtre pas encore essayée 3 fois" : null);

    // 24/12 (D-143) : avant Échap, la croix d'une fenêtre reconnue à son cadre. Mêmes conditions qu'Échap, écran bloqué depuis 1 min (une demande
    // d'échange se ferme souvent seule avant). 3 clics au plus par attente, plus aucun après Échap. Échap reste la dernière chance, inchangée.
    public static readonly TimeSpan CrossAfter = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan BetweenCrosses = TimeSpan.FromSeconds(10);
    public const int MaxCrossClicks = 3;

    // 24/12 soir (nuit dure 74021) : après une panne du serveur, la croix (1 min) et Échap (5 min) devenaient permises au même
    // moment : une seule croix, ratée, puis Échap 5 s après, ratée elle aussi = arrêt définitif. Échap attend donc les 3 croix tant
    // que la croix de la fenêtre est encore trouvée et cliquée (dernier clic il y a moins de CrossGrace). Plus de chances AVANT
    // Échap ; Échap elle-même ne change pas (une seule, 5 min au moins, 15 s pour revenir en jeu : D-138, D-140).
    public static readonly TimeSpan CrossGrace = TimeSpan.FromSeconds(30);

    public static bool CrossPending(int clicked, DateTimeOffset? lastClicked, DateTimeOffset now) =>
        clicked > 0 && clicked < MaxCrossClicks && lastClicked is { } l && now - l < CrossGrace;

    public static bool MayCloseWindow(EscapeInput i, int done, DateTimeOffset? last) =>
        done < MaxCrossClicks && (last is not { } l || i.Now - l >= BetweenCrosses) && WhyNoGesture(i, CrossAfter) is null;

    private static string? WhyNoGesture(EscapeInput i, TimeSpan after) =>
        // Quelle que soit la cause de l'arrêt (D-140, Julien 24/12) : fenêtre inconnue, panne du serveur finie, ou personnage revenu en
        // jeu après une déconnexion. Seul compte ce qui bloque maintenant.
        i.AlreadySent ? "Échap déjà envoyée pendant cette attente"
        : i.JulienSince ? "Julien a touché le clavier ou la souris"
        : i.VeilSeen ? "voile du jeu vu"
        : i.OverlayHalt ? "pause F7 ou arrêt F8"
        : i.OtherHalt ? "actions bloquées"
        : i.LimitReached ? "limite de 8 h par jour ou session finie"
        : !i.ReaderConnected || i.ServerTrouble ? "lecteur du serveur pas connecté ou en panne"
        : i.SignedIn != true ? "personnage pas connecté"
        : i.Screen != EscapeScreen.Bloque ? "écran pas lu récemment, ou pas bloqué par une fenêtre ou un écran inconnu"
        : i.BlockedSince is not { } since ? "écran en jeu"
        : i.Now - since < after ? $"écran bloqué depuis moins de {after.TotalMinutes:0} min"
        : null;

    // Lecture plus vieille que ce délai : l'écran n'est pas lu (même seuil que ScreenGate.MaxAge).
    public static readonly TimeSpan ReadingMaxAge = TimeSpan.FromSeconds(4);
    // Après Échap : lectures « en jeu » de suite demandées avant de reprendre.
    public const int InGameReadingsAfterEscape = 2;

    // v0.5.20 : ce que la lecture de l'écran donne pour Échap. hasReading faux ou lecture trop vieille = NonLu ; puis démarrage ;
    // puis fenêtre ouverte ou écran inconnu = Bloque ; écran en jeu sans rien = EnJeu ; tout le reste (chat ouvert…) = Autre.
    public static EscapeScreen ScreenFor(bool hasReading, TimeSpan readingAge, bool startupOrLoading, bool windowOpen, bool unknownScreen,
        bool screenReady) =>
        !hasReading || readingAge > ReadingMaxAge ? EscapeScreen.NonLu
        : startupOrLoading ? EscapeScreen.Demarrage
        : windowOpen || unknownScreen ? EscapeScreen.Bloque
        : screenReady ? EscapeScreen.EnJeu
        : EscapeScreen.Autre;

    // v0.5.20 : début du décompte des 5 min : gardé tant que l'écran lu reste « bloqué », remis à zéro dans tous les autres cas.
    // Personnage pas connecté (ou pas lu) : remis à zéro aussi, les 5 min se comptent en jeu (D-140).
    public static DateTimeOffset? BlockedSince(DateTimeOffset? since, EscapeScreen screen, DateTimeOffset now, bool? signedIn = true) =>
        signedIn == true && screen == EscapeScreen.Bloque ? since ?? now : null;

    // v0.5.20 : après Échap : deux lectures « en jeu » de suite = la relance continue ; pas revenu après 15 s = arrêt définitif. Le
    // menu du jeu n'est pas reconnu à coup sûr (aucune capture) : tout écran qui n'est pas « en jeu » compte comme le menu, dans le doute.
    public static EscapeAfterVerdict AfterEscape(int inGameReadingsInARow, TimeSpan sinceEscape) =>
        inGameReadingsInARow >= InGameReadingsAfterEscape ? EscapeAfterVerdict.EnJeu
        : sinceEscape >= EscapeProof ? EscapeAfterVerdict.Arret : EscapeAfterVerdict.Attendre;

    // Plafond : au-delà, arrêt définitif et alerte.
    public const int MaxPerHour = 6;
    public static readonly TimeSpan Window = TimeSpan.FromHours(1);
    // Délai croissant avant de regarder si la cause a disparu : 30 s, 1 min, 2 min, 4 min, puis 5 min.
    public static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan MaxDelay = TimeSpan.FromMinutes(5);
    // Relecture de la cause pendant l'attente.
    public static readonly TimeSpan Poll = TimeSpan.FromSeconds(5);
    // Cause toujours là après ce temps : arrêt définitif (personne ne reconnecte le jeu, par exemple).
    public static readonly TimeSpan MaxWait = TimeSpan.FromHours(2);
    // 23/12 : le temps où le serveur est en panne ne compte pas dans MaxWait (maintenance longue : le bot attend sans rien faire),
    // jusqu'à MaxServerWait d'attente en tout.
    public static readonly TimeSpan MaxServerWait = TimeSpan.FromHours(6);
    // 23/12 : entrée dans le jeu ratée (serveur encore instable) : nouvel essai après 10 min, puis toutes les 20 min, MaxReentries fois au plus.
    // Avant, un seul essai par attente : raté, le bot restait sur l'accueil jusqu'à l'abandon.
    // v0.5.24 : 6 essais au lieu de 3 (simulateur, graines dures 74005 et 74013 : trois entrées ratées en 30 min, puis 1 h 30 sur
    // l'accueil sans rien faire et la nuit perdue). Les essais restent espacés : 0, 10, 30, 50, 70, 90 min, avant l'abandon des 2 h.
    public const int MaxReentries = 6;
    public static readonly TimeSpan ReentryPause = TimeSpan.FromMinutes(10);
    public const int ReentryPauseMaxSteps = 2;

    // Encore permis d'essayer d'entrer maintenant ? done : essais déjà faits ; lastEnd : fin du dernier.
    public static bool MayTryReentry(int done, DateTimeOffset? lastEnd, DateTimeOffset now) =>
        done < MaxReentries && (lastEnd is not { } end || now - end >= Math.Min(done, ReentryPauseMaxSteps) * ReentryPause);

    // Touche de Julien vue moins de ce temps avant l'arrêt : il est là, pas de relance.
    public static readonly TimeSpan JulienRecent = TimeSpan.FromMinutes(2);

    public static string French(RestartCause cause) => cause switch
    {
        RestartCause.ServeurEnPanne => "serveur en panne ou lecteur muet",
        RestartCause.Deconnexion => "personnage déconnecté par le jeu",
        RestartCause.JeuFerme => "jeu fermé ou planté",
        _ => "fenêtre inconnue à l'écran",
    };

    // Relancer ou pas. Ordre : tout ce qui est définitif d'abord.
    public static RestartVerdict Classify(RestartInput i)
    {
        var stop = i.Stop;
        if (!i.CycleTask)
        {
            return Final("pas le cycle complet");
        }
        if (stop.Kind is StopKind.ArretDemande or StopKind.Fin or StopKind.Attaque or StopKind.Erreur)
        {
            return Final(stop.Kind switch
            {
                StopKind.ArretDemande => "arrêt demandé (F8)",
                StopKind.Fin => "fin normale ou limite (objectif, heure de fin, 8 h)",
                StopKind.Attaque => "danger",
                _ => "erreur dans la tâche",
            });
        }
        if (stop.Cause is StopCause.ObjetPerdu or StopCause.ArbreInterdit or StopCause.Famine or StopCause.RelanceRefusee)
        {
            return Final(stop.Cause switch
            {
                StopCause.ObjetPerdu => "objet perdu (troncs au sol)",
                StopCause.ArbreInterdit => "arbre interdit touché",
                StopCause.RelanceRefusee => "relance du gardien refusée : le bot attend Julien",
                _ => "famine",
            });
        }
        if (i.JulienActive)
        {
            return Final("Julien a tapé au clavier");
        }
        if (i.LimitReached)
        {
            return Final("limite de 8 h par jour ou session finie");
        }
        if (i.SafetyHalt)
        {
            return i.DisconnectHalt
                ? new(RestartCause.Deconnexion, French(RestartCause.Deconnexion))
                : Final("arrêt de sécurité (souris, voile, mort, objet perdu, arbre interdit…)");
        }
        if (i.BlockHalt)
        {
            return Final("actions bloquées par un contrôle (premier coup, carte…)");
        }
        // 24/12 (famille « plantage » du simulateur) : un jeu planté sort le personnage SANS raison (serveur : identity_disconnected →
        // sign_out, aucune ligne « signed out ») : ni arrêt de déconnexion, ni panne du lecteur. Le geste suivant échoue (« jeu
        // introuvable », durable) ; si la dernière lecture de l'écran avait moins de 4 s, l'arrêt était jugé définitif. Le processus
        // absent suffit : relance par Steam pendant l'attente (D-133).
        // Seulement un geste raté (« jeu introuvable ») : un arrêt de sécurité de la tâche (danger, coupe pas arrêtée) reste définitif.
        if (i.GameClosed && stop.Kind == StopKind.Echec)
        {
            return new(RestartCause.JeuFerme, French(RestartCause.JeuFerme));
        }
        // Panne prouvée par la garde, ou geste raté pendant que le lecteur était en panne. Un autre arrêt de sécurité de la tâche
        // (arbre interdit, coupe pas arrêtée…) reste définitif même si le serveur toussait au même moment.
        if (stop.Cause == StopCause.ServeurEnPanne || (stop.Kind == StopKind.Echec && i.ServerTrouble))
        {
            return new(RestartCause.ServeurEnPanne, French(RestartCause.ServeurEnPanne));
        }
        if (stop.Kind == StopKind.Echec && i.ScreenBlocked)
        {
            return new(RestartCause.FenetreInconnue, French(RestartCause.FenetreInconnue));
        }
        return Final("arrêt qui n'est pas une panne passagère");
    }

    private static RestartVerdict Final(string why) => new(null, why);

    // v0.5.13 (D2) : une déconnexion n'est relançable que si le jeu l'a faite (inactivité, action du serveur) et que rien
    // n'arrêtait déjà le bot (pause F7, blocage, autre arrêt de sécurité) : sinon l'arrêt d'avant garde la main.
    public static bool IsRestartableDisconnect(Server.World.PlayerEventKind kind, string raw, bool alreadyHalted) =>
        kind == Server.World.PlayerEventKind.SignedOut && raw is ("Inactivity" or "ServerAction") && !alreadyHalted;

    // v0.5.13 : entrée dans le jeu après une déconnexion, par les deux seuls clics du démarrage (accueil, « ENTER BITCRAFT »,
    // bouton relu avant le clic, D-118 / D-123). Rien n'est fermé ni lancé ; le bot est resté connecté, le jeu revient après
    // lui (ordre D-133). Seulement : cause « déconnexion », écran d'accueil ou de connexion reconnu, aucun voile vu depuis
    // l'arrêt, Julien pas là, lecteur du serveur connecté, essai permis (MayTryReentry).
    public static bool ShouldReenter(RestartCause cause, bool startupScreen, bool veilSeen, bool julienSince, bool readerConnected,
        bool alreadyTried, bool signedIn = false) =>
        // Simulateur 22/12 : une panne du serveur ou une fenêtre finit souvent par renvoyer le jeu à l'accueil pendant l'attente ;
        // la cause du départ n'était pas « déconnexion », le bot attendait 2 h puis abandonnait la nuit. L'écran d'accueil
        // reconnu prouve la déconnexion, quelle que soit la cause de l'arrêt (cause gardée pour le journal).
        // signedIn : le serveur montre le personnage en jeu alors que ce jeu-ci est à l'accueil : le compte joue peut-être ailleurs, aucun clic.
        startupScreen && !veilSeen && !julienSince && readerConnected && !alreadyTried && !signedIn;

    // Simulateur 22/12 : quel arrêt la relance peut lever, quelle que soit la cause du départ (une panne du serveur finit souvent en
    // déconnexion). Seulement celui posé par une déconnexion relançable (IsRestartableDisconnect), reconnu à sa raison exacte.
    // Jamais F7 / F8, la souris, le voile, la mort, un arbre interdit ni aucun autre arrêt.
    // 24/12 (Julien, carte de décision du fil « Corser les tests de serveur ») : la liaison du bot est ouverte mais muette (ou en retard)
    // pendant une coupe ; le jeu, lui, tourne et le personnage coupe encore : le sac déborde, des objets tombent. Exception UNIQUE à
    // « aucune action sans serveur » : un seul clic au sol pour arrêter la coupe, si l'écran (lu, frais) montre le jeu sans fenêtre.
    // Jamais si la liaison est fermée ou en connexion, jamais une seconde fois dans la même attente.
    public static bool MayStopCutBlind(Server.ReaderState? state, string? trouble, string? screenNotReady, bool alreadyTried) =>
        state == Server.ReaderState.Connecte && !string.IsNullOrWhiteSpace(trouble) && screenNotReady is null && !alreadyTried;

    public static bool MayLiftHalt(bool safetyHalt, string? haltReason, string? disconnectReason) =>
        safetyHalt && haltReason is not null && haltReason == disconnectReason;

    // Voile « Signed out » / « Failed to connect » : clics sur son bouton, au plus par attente, et temps entre deux.
    public const int MaxVeilClicks = 5;
    public static readonly TimeSpan BetweenVeilClicks = TimeSpan.FromSeconds(30);

    public static bool ShouldLeaveVeil(bool signedOutVeil, bool veilSeen, bool julienSince, int done, DateTimeOffset? last, DateTimeOffset now) =>
        signedOutVeil && !veilSeen && !julienSince && done < MaxVeilClicks && (last is not { } l || now - l >= BetweenVeilClicks);

    // Null = la cause a disparu (tout est revenu) ; sinon ce qui manque encore. Les trois causes demandent la même chose :
    // serveur sain, personnage connecté et placé, écran « en jeu » sans fenêtre (aucun clic, aucune touche pour y arriver).
    public static string? StillThere(RestartWatch w)
    {
        if (w.OtherSafetyHalt)
        {
            return "un autre arrêt de sécurité est en place";
        }
        if (w.LimitReached)
        {
            return "limite de 8 h par jour ou session finie";
        }
        if (w.ServerTrouble)
        {
            return "serveur toujours en panne";
        }
        if (w.SignedIn != true)
        {
            return "personnage pas connecté";
        }
        if (!w.PositionKnown)
        {
            return "position du personnage inconnue";
        }
        if (w.Down)
        {
            return null;
        }
        return w.ScreenNotReady is { } screen ? $"écran pas prêt ({screen})" : null;
    }

    // Arrêt définitif pendant l'attente (pas de relance) : null = on continue d'attendre.
    // troubleUntil : dernier moment où le serveur était en panne pendant cette attente (null : jamais).
    public static string? GiveUp(RestartWatch w, DateTimeOffset waitingSince, DateTimeOffset now, DateTimeOffset? troubleUntil = null) =>
        w.VeilSeen ? "voile du jeu vu (mort ou compte connecté ailleurs) : jamais de reconnexion"
        : w.OtherSafetyHalt ? "un autre arrêt de sécurité est arrivé pendant l'attente"
        : w.LimitReached ? "limite de 8 h par jour ou session finie"
        : now - waitingSince > MaxServerWait ? $"cause toujours là après {MaxServerWait.TotalHours:0} h"
        : now - (troubleUntil is { } t && t > waitingSince ? t : waitingSince) > MaxWait ? $"cause toujours là après {MaxWait.TotalHours:0} h{(troubleUntil is null ? "" : " de serveur sain")}"
        : null;
}

// Relances faites dans l'heure : plafond et délai croissant. Pas sûr entre fils : utilisé sur le fil de l'interface.
public sealed class RestartBudget
{
    private readonly List<DateTimeOffset> _done = [];

    public int InLastHour(DateTimeOffset now)
    {
        _done.RemoveAll(t => now - t >= CycleRestart.Window);
        return _done.Count;
    }

    // Délai avant la prochaine relance, ou null si le plafond de l'heure est atteint.
    public TimeSpan? NextDelay(DateTimeOffset now)
    {
        var n = InLastHour(now);
        if (n >= CycleRestart.MaxPerHour)
        {
            return null;
        }
        var seconds = CycleRestart.FirstDelay.TotalSeconds * Math.Pow(2, n);
        return seconds >= CycleRestart.MaxDelay.TotalSeconds ? CycleRestart.MaxDelay : TimeSpan.FromSeconds(seconds);
    }

    // 24/12 (tests corsés, famille serveur) : D-133, « jeu ou serveur coupé : le bot se relance TOUJOURS ». Pour une panne du serveur ou
    // une déconnexion, le plafond de l'heure n'arrête plus la nuit : il fait attendre que la plus vieille relance sorte de l'heure
    // (5 min au moins). Seule la fenêtre inconnue garde l'arrêt définitif (une fenêtre qui revient sans cesse n'est pas une panne).
    public TimeSpan? NextDelay(DateTimeOffset now, RestartCause cause)
    {
        if (NextDelay(now) is { } delay)
        {
            return delay;
        }
        if (cause == RestartCause.FenetreInconnue)
        {
            return null;
        }
        var free = _done.Min() + CycleRestart.Window - now;
        return free > CycleRestart.MaxDelay ? free : CycleRestart.MaxDelay;
    }

    public void Record(DateTimeOffset at) => _done.Add(at);
}

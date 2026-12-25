using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Qui s'occupe d'une mort (règle de Julien : « Get Up », jamais « Go Home », arrêt après 5 morts).
// Pendant le cycle, c'est le module danger (DangerRecovery) : la fenêtre ne doit alors pas poser d'arrêt de sécurité, ni sur la mort
// dite par le serveur, ni sur son voile « Knocked Out », sinon le clic « Get Up » serait refusé et la nuit finie à la première mort.
// Hors du cycle, personne ne relève le personnage : arrêt, comme avant. Une téléportation (« Go Home » compris) et une
// déconnexion arrêtent toujours.
// cycleRunning vaut aussi pendant l'attente d'une relance du cycle (24/12) : une mort à ce moment-là est relevée par le cycle relancé.
public static class DeathRule
{
    // Le voile reste un instant à l'écran après « Get Up », et l'image lue a une seconde de retard.
    public static readonly TimeSpan VeilGrace = TimeSpan.FromSeconds(15);

    public static bool StopsBot(PlayerEvent ev, bool cycleRunning) =>
        ev.StopsBot && !(ev.Kind == PlayerEventKind.Death && cycleRunning);

    // Le voile vu à l'écran est-il celui d'une mort dont le cycle s'occupe ? lastDown : dernière fois que le serveur a montré
    // le personnage à terre.
    // 25/12 (fil « pannes en chaîne ») : pendant l'attente d'une relance, la cause est souvent un serveur en retard ; son instantané ne
    // montre pas encore le personnage à terre. Le voile de la mort, lu en toutes lettres, était alors pris pour un voile inconnu : arrêt
    // de sécurité et « voile interdisant la reconnexion » = nuit finie. Pendant l'attente, la mort appartient au cycle relancé (même
    // règle que StopsBot pour la mort dite par le serveur) : il relève le personnage (« Get Up »), compté dans les 5 morts. Seulement
    // les mots de la mort, jamais un voile illisible ni « Logged in elsewhere ».
    public static bool VeilIsHandled(bool cycleRunning, DateTimeOffset? lastDown, DateTimeOffset now, bool restartPending = false,
        string? veilWord = null) =>
        cycleRunning && lastDown is { } down && now - down <= VeilGrace
        || restartPending && veilWord is ("knocked out" or "go home" or "get up");
}

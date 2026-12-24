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
    public static bool VeilIsHandled(bool cycleRunning, DateTimeOffset? lastDown, DateTimeOffset now) =>
        cycleRunning && lastDown is { } down && now - down <= VeilGrace;
}

using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Ce que dit la carte « F3 » de l'onglet BOT : ce que F3 va lancer, ou ce que le bot fait en ce moment.
public sealed record LaunchView(string Label, string Title, string Detail, LaunchTone Tone);

// Bloque : F3 serait refusé pour l'instant (gris).
// Cycle : dépôt compris (vert). SansDepot : récolte seule (orange, pour que Julien le voie avant un essai). EnCours : une tâche tourne.
public enum LaunchTone
{
    Cycle,
    SansDepot,
    EnCours,
    Bloque,
}

// Fonction pure, testée sans fenêtre (essai du 23/12 : « Cycle complet » éteint sans que Julien s'en rende compte).
public static class LaunchCard
{
    public static LaunchView Of(EngineStatus status, bool fullCycle, HarvestKind kind, int tier, string? blocked = null, bool oneTour = false)
    {
        if (status.Busy)
        {
            return new LaunchView("LE BOT FAIT", status.TaskName ?? "Tâche en cours",
                status.WaitReason is { } wait ? $"Attente : {wait}" : status.StepName is { } step ? $"Étape : {step}" : "",
                LaunchTone.EnCours);
        }
        // La récolte seule reste orange même bloquée : c'est l'avertissement le plus important.
        var label = blocked is null ? "F3 VA LANCER" : "F3 NE PEUT PAS ENCORE LANCER";
        // 24/12 : essai court (onglet Nuit) : F3 rallume toujours le cycle, donc un seul tour avec dépôt.
        if (oneTour)
        {
            return new LaunchView(label, $"Essai court : un tour, {HarvestTargets.Word(kind)} T{tier}",
                $"{WoodCycleLoop.OneTourTrees} arbres, dépôt à Riverwood, retour à la coupe, puis arrêt. Bilan des gestes au journal.",
                blocked is null ? LaunchTone.Cycle : LaunchTone.Bloque);
        }
        return fullCycle
            ? new LaunchView(label, $"Cycle complet, {HarvestTargets.Word(kind)} T{tier}",
                "Récolte, dépose à Riverwood, revient et recommence.", blocked is null ? LaunchTone.Cycle : LaunchTone.Bloque)
            : new LaunchView(label, $"Récolte seule, {HarvestTargets.Word(kind)} T{tier}",
                "Attention : AUCUN DÉPÔT. Pour déposer à Riverwood, choisir « Cycle complet ».", LaunchTone.SansDepot);
    }
}

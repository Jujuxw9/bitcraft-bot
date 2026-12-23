using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Ce que dit la carte « F3 » de l'onglet BOT : ce que F3 va lancer, ou ce que le bot fait en ce moment.
public sealed record LaunchView(string Label, string Title, string Detail, LaunchTone Tone);

// Cycle : dépôt compris (vert). SansDepot : récolte seule (orange, pour que Julien le voie avant un essai). EnCours : une tâche tourne.
public enum LaunchTone
{
    Cycle,
    SansDepot,
    EnCours,
}

// Fonction pure, testée sans fenêtre (essai du 23/12 : « Cycle complet » éteint sans que Julien s'en rende compte).
public static class LaunchCard
{
    public static LaunchView Of(EngineStatus status, bool fullCycle, HarvestKind kind, int tier)
    {
        if (status.Busy)
        {
            return new LaunchView("LE BOT FAIT", status.TaskName ?? "Tâche en cours",
                status.WaitReason is { } wait ? $"Attente : {wait}" : status.StepName is { } step ? $"Étape : {step}" : "",
                LaunchTone.EnCours);
        }
        return fullCycle
            ? new LaunchView("F3 VA LANCER", $"Cycle complet, {HarvestTargets.Word(kind)} T{tier}",
                "Récolte, dépose à Riverwood, revient et recommence.", LaunchTone.Cycle)
            : new LaunchView("F3 VA LANCER", $"Récolte seule, {HarvestTargets.Word(kind)} T{tier}",
                "Attention : AUCUN DÉPÔT. Pour déposer à Riverwood, choisir « Cycle complet ».", LaunchTone.SansDepot);
    }
}

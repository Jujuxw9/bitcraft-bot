using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Bouton « Lancer dans ces cases » de l'onglet Nuit (Julien, 26/12) : ce qui manque dans la sélection avant de partir.
// F3 dans le jeu garde ses propres règles (aucune case : choix automatique). Règle pure.
public static class NightLaunch
{
    // null : la sélection permet de partir. count null : arbres pas encore lus.
    public static string? WhyNot(CutAreaCount? count, HarvestKind kind)
    {
        if (kind != HarvestKind.Bois)
        {
            return "les cases ne servent qu'au bois : choisis « Bois » dans l'onglet Bot";
        }
        if (count is null)
        {
            return "les arbres autour du stash ne sont pas encore lus (bot connecté et jeu lancé, puis quelques secondes)";
        }
        if (count.Cells == 0)
        {
            return "aucune case choisie : clique « Choisir » puis peins les cases, ou « Proposer une sélection »";
        }
        if (count.Total == 0)
        {
            return $"aucun arbre T{count.Tier} connu dans tes cases";
        }
        return count.Kept + count.CheckOnSite == 0
            ? $"aucun arbre T{count.Tier} de tes cases ne peut être coupé ({count.Why})"
            : null;
    }
}

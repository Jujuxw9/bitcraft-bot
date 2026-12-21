namespace BitcraftBot.Server.World;

// Textes en français pour l'affichage des ressources (âge d'un arbre, direction).
public static class ResourceNames
{
    // Âge d'un arbre, d'après son nom dans les données du jeu (ex. « Mature Oak Tree » → « Mûr »).
    public static string Age(string name)
    {
        if (name.StartsWith("Young ", StringComparison.OrdinalIgnoreCase)) return "Jeune";
        if (name.StartsWith("Mature ", StringComparison.OrdinalIgnoreCase)) return "Mûr";
        if (name.StartsWith("Dead ", StringComparison.OrdinalIgnoreCase)) return "Mort";
        if (name.StartsWith("Planted ", StringComparison.OrdinalIgnoreCase)) return "Planté";
        if (name.StartsWith("Fully Grown ", StringComparison.OrdinalIgnoreCase)) return "Planté, adulte";
        if (name.Contains("Stump", StringComparison.OrdinalIgnoreCase)) return "Souche";
        return "—";
    }

    // Le « Maker's Tree » ne doit jamais être coupé (constat du 2026-11-16).
    public static bool IsForbidden(string name) => name.Contains("Maker", StringComparison.OrdinalIgnoreCase);

    // Arbre que le bot visera plus tard (D-036) : un arbre mûr, pas interdit.
    // v0.5.11 : seulement un arbre sauvage de la liste blanche (WildTrees, jamais planté ni fertile).
    public static bool IsHarvestTarget(NearbyResource r) => WildTrees.IsWild(r) && r.Age == "Mûr";

    // v0.4.41 (Julien, 29/11 : « les deux se visent ») : arbre que les tâches de bois peuvent couper, jeune ou mûr.
    // v0.5.11 (Julien 21/12) : liste blanche WildTrees (identifiant + nom exact) ; tout arbre inconnu, planté ou fertile est refusé.
    public static bool IsTreeTarget(NearbyResource r) => WildTrees.IsWild(r) && r.Age is "Mûr" or "Jeune";

    // Malus (en cases) d'un jeune arbre : un mûr est préféré (plus de vie, moins de changements d'arbre),
    // sauf si un jeune est nettement plus près.
    public const double YoungPenalty = 4;

    // Ordre de choix : distance (cases de l'écran) + malus des jeunes arbres.
    public static double TreeScore(NearbyResource r, double cases) => cases + (r.Age == "Jeune" ? YoungPenalty : 0);

    // Direction à 8 points, vue du personnage. dEast > 0 = vers l'est, dNorth > 0 = vers le nord.
    public static string Direction(double dEast, double dNorth)
    {
        if (Math.Abs(dEast) < 0.25 && Math.Abs(dNorth) < 0.25)
        {
            return "ici";
        }
        // Angle depuis le nord, dans le sens des aiguilles d'une montre.
        var angle = (Math.Atan2(dEast, dNorth) * 180 / Math.PI + 360) % 360;
        string[] names = ["N", "NE", "E", "SE", "S", "SO", "O", "NO"];
        return names[(int)Math.Round(angle / 45) % 8];
    }
}

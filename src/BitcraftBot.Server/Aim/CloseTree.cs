using BitcraftBot.Server.World;

namespace BitcraftBot.Server.Aim;

// v0.5.8 (E-001) : arbre collé au personnage. Le jeu cache la cime d'un arbre tout proche (Julien, 13/12) : le contour vert
// n'entoure plus que le bas du tronc, et la règle contre les souches (OutlineScan.WhyNotTree) le refuse.
// Ce contour court n'est accepté que si le serveur dit qu'il n'y a rien d'autre à cet endroit : l'arbre vivant, aucune autre
// ressource (souche, rocher, buisson) et aucun véhicule (chariot) tout près de lui. Le serveur confirme encore après M.
public static class CloseTree
{
    // Arbre « collé » : à cette distance du personnage au plus (cases de l'écran).
    public const double Within = 1.5;
    // Aucune autre ressource à cette distance de l'arbre.
    public const double ClearOfResources = 1.0;
    // Aucun véhicule à cette distance de l'arbre.
    public const double ClearOfVehicles = 1.5;

    // null = contour court accepté ; sinon la raison du refus.
    public static string? WhyNot(PlayerSnapshot s, NearbyResource tree)
    {
        if (s.Position is not { } me || me.ScreenDistanceTo(tree.Position) > Within)
        {
            return $"arbre à plus de {Within:0.0} case du personnage";
        }
        if (s.Resources.FirstOrDefault(r => r.EntityId == tree.EntityId) is not { } live || live.Health is <= 0)
        {
            return "arbre plus vivant sur le serveur";
        }
        if (s.Resources.FirstOrDefault(r => r.EntityId != tree.EntityId && r.Position.ScreenDistanceTo(tree.Position) <= ClearOfResources) is { } other)
        {
            return $"« {other.Name} » juste à côté de l'arbre";
        }
        if (s.Vehicles.Any(v => v.ScreenDistanceTo(tree.Position) <= ClearOfVehicles))
        {
            return "chariot juste à côté de l'arbre";
        }
        return null;
    }
}

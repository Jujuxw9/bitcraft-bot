namespace BitcraftBot.Server.World;

// 22/12 : où va le bois. Règle exacte du serveur (extract.rs, get_distance ; inventory_state.rs, get_nearby_deployable_inventories ;
// parameters_desc.deposit_to_deployables_range = 15) : le butin entre dans un véhicule sorti si celui-ci est à 15 petites cases au
// plus de l'ARBRE, en pas d'hexagone. La place du personnage ne compte pas. Au-delà, les troncs tombent au sol.
// Les « 5 cases de l'écran » d'avant se mesuraient à vol d'oiseau : en biais, elles font jusqu'à 17 pas.
public static class LootRange
{
    public const int Tiles = 15;

    // Pas d'hexagone entre une ressource (petite case entière) et un véhicule (position fine, arrondie à sa petite case comme le
    // serveur). L'empreinte des gros arbres, qui rapproche d'une ou deux cases, est ignorée : jamais plus permissif que le jeu.
    public static int Steps(ServerPosition resource, ServerPosition vehicle)
    {
        var (vx, vz) = HudCoordinates.SmallTile(vehicle.X, vehicle.Z);
        int rx = (int)Math.Floor(resource.X), rz = (int)Math.Floor(resource.Z);
        var dq = vx - Half(vz) - (rx - Half(rz));
        var dr = vz - rz;
        return (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(dq + dr)) / 2;
    }

    public static bool Reaches(ServerPosition resource, ServerPosition vehicle) => Steps(resource, vehicle) <= Tiles;

    // Premier coup : le voisin pris à la place de l'arbre voulu doit être à portée des mêmes véhicules que lui (la chèvre seule
    // ne suffit pas si l'arbre voulu avait le chariot).
    public static bool SameVehicles(ServerPosition wanted, ServerPosition other, IEnumerable<ServerPosition> vehicles) =>
        vehicles.Where(v => Reaches(wanted, v)).All(v => Reaches(other, v));

    private static int Half(int z) => (int)Math.Floor(z / 2.0);
}

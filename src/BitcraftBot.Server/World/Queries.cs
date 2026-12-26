using System.Globalization;

namespace BitcraftBot.Server.World;

// Requêtes SQL de lecture envoyées au serveur (abonnements). Uniquement des SELECT.
public static class Queries
{
    // Étape 1 : retrouver le personnage du compte (son numéro d'entité) et la région.
    public static IReadOnlyList<string> FindPlayer(string hexIdentity) =>
    [
        $"SELECT * FROM user_state WHERE identity = 0x{hexIdentity}",
        "SELECT * FROM world_region_state",
        "SELECT * FROM world_region_name_state",
    ];

    // Étape 2 : suivre le personnage (position, vie, endurance, faim), et les ressources autour de lui.
    public static IReadOnlyList<string> FollowPlayer(string hexIdentity, ulong entityId, Area? area, bool withHealth = true, bool withInventory = true, bool withExtras = true, bool withTasks = true, bool withTerrain = false, bool withBags = true, bool withVehicles = true, bool withMarket = true, bool withMounting = true, bool withEvents = true, IReadOnlyList<ulong>? terrainExtra = null, Func<ulong, bool>? terrainSkip = null, bool withPlaceables = false)
    {
        var e = entityId.ToString(CultureInfo.InvariantCulture);
        var list = new List<string>(FindPlayer(hexIdentity))
        {
            $"SELECT * FROM mobile_entity_state WHERE entity_id = {e}",
            $"SELECT * FROM health_state WHERE entity_id = {e}",
            $"SELECT * FROM stamina_state WHERE entity_id = {e}",
            $"SELECT * FROM satiation_state WHERE entity_id = {e}",
            $"SELECT * FROM signed_in_player_state WHERE entity_id = {e}",
        };
        // v0.4.52 (P5) : messages du jeu, déconnexion, mort, déplacement par le serveur (raison de chaque arrêt).
        if (withEvents)
        {
            list.AddRange(PlayerEvents.Queries(hexIdentity, entityId));
        }
        if (withInventory)
        {
            // Sac, ceinture et coffres de banque du personnage (inventory_state est publique), et les banques de la région.
            list.Add($"SELECT * FROM inventory_state WHERE owner_entity_id = {e}");
            list.Add($"SELECT * FROM inventory_state WHERE player_owner_entity_id = {e}");
            list.Add("SELECT * FROM bank_state");
            // Repas automatique (v0.3.15) : bonus actifs (bonus de nourriture) et faim maximale.
            list.Add($"SELECT * FROM active_buff_state WHERE entity_id = {e}");
            list.Add($"SELECT * FROM character_stats_state WHERE entity_id = {e}");
            // Tableau de bord (v0.3.17) : expérience des métiers, action en cours, dernier coup de récolte, temps de jeu, énergie de téléportation.
            list.Add($"SELECT * FROM experience_state WHERE entity_id = {e}");
            list.Add($"SELECT * FROM player_action_state WHERE entity_id = {e}");
            list.Add($"SELECT * FROM extract_outcome_state WHERE entity_id = {e}");
            // v0.4.24 : cible sélectionnée dans le jeu (table publique), pour la reprise automatique des récoltes.
            list.Add($"SELECT * FROM target_state WHERE entity_id = {e}");
            // v0.4.46 (P2) : personnage monté sur un véhicule (table publique, clé = le personnage), contrôle après M.
            if (withMounting)
            {
                list.Add($"SELECT * FROM mounting_state WHERE entity_id = {e}");
            }
            list.Add($"SELECT * FROM player_state WHERE entity_id = {e}");
            list.Add($"SELECT * FROM teleportation_energy_state WHERE entity_id = {e}");
            if (withTasks)
            {
                // Onglet Voyageurs (v0.4.11) : tâches de voyageur du personnage (table publique, lecture seule).
                list.Add($"SELECT * FROM traveler_task_state WHERE player_entity_id = {e}");
            }
            if (withExtras)
            {
                // Colonies de la région (v0.4.13, préparation de la ville) : tables publiques, lecture seule.
                list.Add("SELECT * FROM claim_state");
                list.Add("SELECT * FROM claim_local_state");
                // Barre d'action et capacités avec leur temps de recharge (v0.4.4 : sprint).
                list.Add($"SELECT * FROM action_bar_state WHERE player_entity_id = {e}");
                list.Add($"SELECT * FROM ability_state WHERE owner_entity_id = {e}");
            }
        }
        if (withInventory && withVehicles)
        {
            list.AddRange(Vehicles(entityId));
            // v0.5.11 (cycle) : déployables possédés (sortis ou rangés, « suivre ») et réglage « véhicule d'abord ».
            list.AddRange(Deployables.Queries(entityId));
        }
        // v0.4.45 : ordres de vente et d'achat des marchés de la région (onglet MARCHÉ).
        if (withExtras && withMarket)
        {
            list.AddRange(Market.Queries());
        }
        if (area is { } a)
        {
            list.AddRange(Resources(a, withHealth));
            if (withPlaceables)
            {
                list.AddRange(Placeables(a));
            }
            if (withExtras && withBags)
            {
                list.AddRange(GroundBags(a));
            }
            if (withTerrain)
            {
                list.AddRange(Terrain(a, entityId, terrainExtra, terrainSkip));
            }
        }
        return list;
    }

    // v0.4.41 (Julien, 29/11) : chariot et monture (chèvre) du personnage : objets déployables à lui (deployable_state_v2,
    // publique, index sur owner_id) et leurs stockages (inventory_state : owner_entity_id = le déployable, code serveur
    // deployable_helpers.rs). Ses récoltes vont d'abord dans le chariot : le bilan des objets doit les compter.
    public static IReadOnlyList<string> Vehicles(ulong entityId)
    {
        var e = entityId.ToString(CultureInfo.InvariantCulture);
        return
        [
            $"SELECT * FROM deployable_state_v2 WHERE owner_id = {e}",
            $"SELECT i.* FROM inventory_state i JOIN deployable_state_v2 d ON i.owner_entity_id = d.entity_id WHERE d.owner_id = {e}",
            // v0.4.43 (Julien, 02/12 : « c'est un piège, le chariot ») : position du chariot sorti (mobile_entity_state,
            // comme pour le personnage ; code serveur deployable_state.rs). Le premier coup ne vise jamais de ce côté.
            $"SELECT m.* FROM mobile_entity_state m JOIN deployable_state_v2 d ON m.entity_id = d.entity_id WHERE d.owner_id = {e}",
        ];
    }

    // Rayon couvert par le fond de carte, en cases du jeu (la carte montre 30 cases depuis la v0.4.22, un peu de marge).
    public const double TerrainRadius = 34; // v0.4.21 : zone lue de 25 cases ; v0.4.22 : 30 cases

    // Fond de carte (v0.4.18) : seulement les morceaux de terrain autour de la zone lue (4 à 9 morceaux, jamais toute
    // la région), un par requête sur la clé primaire ; et les zones découvertes du personnage.
    // v0.4.23 : extra = morceaux déjà découverts à garder en mémoire (lus une seule fois, en plus de ceux autour).
    // v0.4.27 : skip = morceaux à ne pas redemander (gardés depuis moins de 24 h, hors des 3 × 3 autour du personnage).
    public static IReadOnlyList<string> Terrain(Area a, ulong entityId, IReadOnlyList<ulong>? extra = null, Func<ulong, bool>? skip = null)
    {
        var (cx, cz) = TerrainChunk.ChunkOf(a.CenterX / 3.0, a.CenterZ / 3.0);
        var list = TerrainChunk.ChunksAround(a.CenterX / 3.0, a.CenterZ / 3.0, TerrainRadius)
            .Where(c => skip is null || Math.Abs(c.X - cx) <= 1 && Math.Abs(c.Z - cz) <= 1 || !skip(TerrainChunk.IndexOf(c.X, c.Z)))
            .Select(c => TerrainChunk.IndexOf(c.X, c.Z))
            .Concat(extra ?? [])
            .Distinct()
            .Select(i => string.Create(CultureInfo.InvariantCulture, $"SELECT * FROM terrain_chunk_state WHERE chunk_index = {i}"))
            .ToList();
        list.Add(string.Create(CultureInfo.InvariantCulture, $"SELECT * FROM exploration_chunks_state_v2 WHERE entity_id = {entityId}"));
        return list;
    }

    // Sacs tombés au sol dans la zone (v0.4.4) : le sac, sa position, son contenu, ses minuteries (propriétaire, disparition).
    public static IReadOnlyList<string> GroundBags(Area a)
    {
        var list = new List<string>();
        foreach (var where in AreaFilters(a))
        {
            list.Add($"SELECT d.* FROM dropped_inventory_state d JOIN location_state l ON d.entity_id = l.entity_id WHERE {where}");
            list.Add($"SELECT l.* FROM location_state l JOIN dropped_inventory_state d ON l.entity_id = d.entity_id WHERE {where}");
            list.Add($"SELECT t.* FROM dropped_inventory_ownership_timer t JOIN location_state l ON t.entity_id = l.entity_id WHERE {where}");
            list.Add($"SELECT t.* FROM dropped_inventory_despawn_timer t JOIN location_state l ON t.entity_id = l.entity_id WHERE {where}");
        }
        list.Add("SELECT i.* FROM inventory_state i JOIN dropped_inventory_state d ON i.owner_entity_id = d.entity_id");
        return list;
    }

    // Ressources (arbres, rochers, buissons…) autour du personnage : leur position, leur type et, si demandé, leur santé
    // actuelle (resource_health_state, une ligne par ressource dès son apparition).
    // v0.4.59 (P15, Julien 07/12) : morceaux de carte entiers, comme le jeu. Le bot reçoit toutes les ressources des
    // morceaux touchés par le carré (un peu plus loin que le rayon), triées ensuite par distance.
    // v0.5.0 (D-116) : positions des ressources seulement. La requête du jeu donne toutes les entités du morceau
    // (26 000 à 60 000 lignes au lieu de 5 000, journaux du 08/12) : inutile pour le bot.
    public static IReadOnlyList<string> Resources(Area a, bool withHealth = true) => ResourcesOf(a.ChunkIndexes(), withHealth);

    public static IReadOnlyList<string> ResourcesOf(IEnumerable<ulong> chunks, bool withHealth = true)
    {
        var list = new List<string>();
        foreach (var c in chunks)
        {
            var i = c.ToString(CultureInfo.InvariantCulture);
            list.Add($"SELECT location_state.* FROM location_state JOIN resource_state ON location_state.entity_id = resource_state.entity_id WHERE location_state.chunk_index = {i}");
            list.Add($"SELECT resource_state.* FROM resource_state JOIN location_state ON resource_state.entity_id = location_state.entity_id WHERE location_state.chunk_index = {i}");
            if (withHealth)
            {
                list.Add($"SELECT resource_health_state.* FROM resource_health_state JOIN location_state ON resource_health_state.entity_id = location_state.entity_id WHERE location_state.chunk_index = {i}");
            }
        }
        return list;
    }

    // v0.5.11 (Julien 21/12 : jamais un coup sur un arbre fertile) : objets posés des morceaux touchés (arbres fertiles,
    // plantations, pièges, collecteurs…), table publique placeable_state (code serveur, components.rs), et leur position.
    // Lecture seule. À VÉRIFIER en jeu : que le serveur accepte la requête (sinon l'abonnement entier peut être refusé).
    // Les morceaux voisins sont lus aussi : un arbre au bord d'un morceau peut avoir un arbre fertile juste derrière.
    public static IReadOnlyList<string> Placeables(Area a)
    {
        var list = new List<string>();
        var m = Area.ChunkSmallCells;
        foreach (var c in new Area(a.MinX - m, a.MaxX + m, a.MinZ - m, a.MaxZ + m).ChunkIndexes())
        {
            var i = c.ToString(CultureInfo.InvariantCulture);
            list.Add($"SELECT location_state.* FROM location_state JOIN placeable_state ON location_state.entity_id = placeable_state.entity_id WHERE location_state.chunk_index = {i}");
            list.Add($"SELECT placeable_state.* FROM placeable_state JOIN location_state ON placeable_state.entity_id = location_state.entity_id WHERE location_state.chunk_index = {i}");
        }
        return list;
    }

    // v0.4.19 : depuis le 26/11 au soir, le serveur refuse un carré de coordonnées seul (« Estimated cardinality …
    // exceeds limit »). On ajoute le numéro du morceau de carte (colonne indexée) : une requête par morceau touché
    // par le carré (1 à 4 en général). Mêmes lignes reçues qu'avant, estimation acceptée.
    public static IReadOnlyList<string> AreaFilters(Area a) =>
        a.ChunkIndexes()
            .Select(c => string.Create(CultureInfo.InvariantCulture,
                $"l.chunk_index = {c} AND l.x >= {a.MinX} AND l.x <= {a.MaxX} AND l.z >= {a.MinZ} AND l.z <= {a.MaxZ}"))
            .ToList();
}

// Carré de cases (petites cases hexagonales du serveur), bornes incluses.
public readonly record struct Area(int MinX, int MaxX, int MinZ, int MaxZ)
{
    public static Area Around(double x, double z, int radius) =>
        new((int)Math.Floor(x) - radius, (int)Math.Ceiling(x) + radius, (int)Math.Floor(z) - radius, (int)Math.Ceiling(z) + radius);

    public double CenterX => (MinX + MaxX) / 2.0;

    public double CenterZ => (MinZ + MaxZ) / 2.0;

    // Petites cases par côté d'un morceau de carte (32 grandes cases × 3).
    public const int ChunkSmallCells = TerrainChunk.Size * 3;

    // Morceau d'une ressource ou d'un objet (petite case).
    public static ulong ChunkIndexOf(ServerPosition p) => TerrainChunk.IndexOf(FloorDiv((int)Math.Floor(p.X)), FloorDiv((int)Math.Floor(p.Z)));

    // Numéros des morceaux de carte (chunk_index du serveur) touchés par le carré.
    public IReadOnlyList<ulong> ChunkIndexes()
    {
        var list = new List<ulong>();
        for (var z = FloorDiv(MinZ); z <= FloorDiv(MaxZ); z++)
        {
            for (var x = FloorDiv(MinX); x <= FloorDiv(MaxX); x++)
            {
                list.Add(TerrainChunk.IndexOf(x, z));
            }
        }
        return list;
    }

    private static int FloorDiv(int value) => (int)Math.Floor(value / (double)ChunkSmallCells);
}

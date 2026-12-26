using BitcraftBot.Server.Protocol;

namespace BitcraftBot.Server.World;

// Ce que le bot sait du personnage à un instant donné, d'après le serveur.
public sealed record PlayerSnapshot
{
    public ulong? EntityId { get; init; }
    public bool? SignedIn { get; init; }

    // Position en petites cases hexagonales du serveur (valeur brute / 1000).
    public ServerPosition? Position { get; init; }
    public ServerPosition? Destination { get; init; }

    // v0.4.40 : dimension du personnage (1 = monde ouvert ; autre = intérieur d'un bâtiment, position proche de N 0, E 0).
    public uint? Dimension { get; init; }
    public bool Indoors => Dimension is { } d && d != 1;

    // v0.5.0 (D-116) : en marche = position différente de la destination. La colonne is_walking du serveur dit seulement
    // « marche lente » (elle était prise pour « en marche » : presque toujours faux).
    public bool? Walking => Position is { } p && Destination is { } d ? !MoveStale && p.DistanceTo(d) > 0.01 : null;

    // Relecture du 24/12 : le pas en cours n'avance plus depuis longtemps (MoveSegment.IsStale) : marche interrompue sans message
    // de fin (prise du chariot). Sans cela, « marche encore » resterait vrai jusqu'au pas suivant et chaque arbre serait refusé.
    public bool MoveStale { get; init; }

    // Position pendant une marche : le serveur donne le DÉBUT du pas en cours (1,3 case de retard au plus) ; ici, la place atteinte
    // à cette heure du serveur, d'après la durée du pas. Arrêté, ou durée pas lue : la position lue.
    public ServerPosition? PositionAt(DateTimeOffset serverNow) =>
        Walking == true && Position is { } p && Destination is { } d && Action is { Type: "PlayerMove" or "DeployableMove", DurationMs: > 0 } a
            ? new ServerPosition(p.X + (d.X - p.X) * a.Progress(serverNow), p.Z + (d.Z - p.Z) * a.Progress(serverNow))
            : Position;

    // v0.5.1 : dernier pas vu dans les messages du serveur, même s'il est déjà fini (null si aucun depuis la connexion).
    public MoveSegment? LastMove { get; init; }

    // Marche lente choisie dans le jeu (is_walking).
    public bool? SlowWalk { get; init; }

    public double? Health { get; init; }

    // Vie perdue à cause du froid ou de la chaleur depuis le démarrage du lecteur (cumul, ClimateDamage). 0 : rien, ou pas lu.
    public double ClimateDamage { get; init; }
    public double? Stamina { get; init; }
    public double? Satiation { get; init; }

    // Faim maximale (character_stats_state) et bonus actifs (active_buff_state). null si non lus.
    public double? MaxSatiation { get; init; }

    public double? MaxHealth { get; init; }

    public double? MaxStamina { get; init; }

    public IReadOnlyList<ActiveBuffInfo>? Buffs { get; init; }

    // Tableau de bord (v0.3.17). null si non lus.
    public IReadOnlyList<SkillProgress>? Skills { get; init; }

    public ActionInfo? Action { get; init; }

    public ExtractInfo? LastExtract { get; init; }

    // v0.4.24 : cible sélectionnée dans le jeu (target_state), null si aucune ou pas lue.
    public ulong? Target { get; init; }

    // v0.4.46 (P2) : véhicule sur lequel le personnage est monté (mounting_state), null si à pied ou pas lu.
    public ulong? MountedOn { get; init; }

    public int? TimePlayedSeconds { get; init; }

    // v0.5.0 : temps en ligne compté par le serveur (sessions finies) et début de la session en cours (secondes Unix).
    public long? SignedInSecondsTotal { get; init; }

    public long? SignInUnix { get; init; }

    public double? TeleportEnergy { get; init; }

    public string? RegionName { get; init; }
    public int? RegionIndex { get; init; }

    public IReadOnlyList<NearbyResource> Resources { get; init; } = [];

    // v0.4.4 : barre d'action (null si pas lue), capacités avec leur recharge, sacs tombés au sol autour.
    public IReadOnlyList<ActionBarSlot>? ActionBar { get; init; }

    public IReadOnlyList<AbilityInfo> Abilities { get; init; } = [];

    public IReadOnlyList<GroundBag> GroundBags { get; init; } = [];

    // Cycle (21/12) : cases d'objets libres du sac et nombre de cases utilisables (poches non verrouillées). null : pas lu.
    public int? BagFreeSlots { get; init; }

    public int? BagSlots { get; init; }

    // v0.4.43 : position des véhicules sortis du personnage (chariot, chèvre) : pièges pour le premier coup.
    public IReadOnlyList<ServerPosition> Vehicles { get; init; } = [];

    // 22/12 : objets posés lus autour du personnage (arbres fertiles, plantations…) : jamais sous la souris au moment de M.
    public IReadOnlyList<ServerPosition> Placed { get; init; } = [];

    // 23/12 : petits objets apparus en frappant (HarvestDrops) : pas une plantation, mais jamais sous la souris non plus (M les ramasserait).
    public IReadOnlyList<ServerPosition> Dropped { get; init; } = [];

    // Chantier 7 (danger) : ennemis autour et menaces sur moi. null : pas lus (abonnement absent ou refusé).
    public IReadOnlyList<EnemyInfo>? NearbyEnemies { get; init; }
    public IReadOnlyDictionary<string, int> TableCounts { get; init; } = new Dictionary<string, int>();
}

// Un pas en ligne droite (un nouvel objet par pas).
public sealed record MoveSegment(ServerPosition From, ServerPosition To)
{
    // Un pas dure 1,2 s à pied, 2,2 s avec le véhicule le plus lent.
    public static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(4);

    public static bool IsStale(DateTimeOffset? heardAt, DateTimeOffset now) => heardAt is { } at && now - at >= StaleAfter;
}

public readonly record struct ServerPosition(double X, double Z)
{
    // Coordonnées continues en cases de l'écran (x ÷ 3, z ÷ 3) : pour les distances, les directions et la carte.
    public double ScreenEast => X / 3.0;

    public double ScreenNorth => Z / 3.0;

    // v0.4.55 (P9, D-111) : coordonnées N et E affichées par le jeu, avec sa formule exacte (MinimapArea.cs).
    public int RoundedEast => HudCoordinates.FromServer(X, Z).East;

    public int RoundedNorth => HudCoordinates.FromServer(X, Z).North;

    // Distance dans les unités de l'écran (celles des coordonnées N et E du HUD).
    public double ScreenDistanceTo(ServerPosition other)
    {
        var de = ScreenEast - other.ScreenEast;
        var dn = ScreenNorth - other.ScreenNorth;
        return Math.Sqrt(de * de + dn * dn);
    }

    public string ScreenText => $"N {RoundedNorth}, E {RoundedEast}";

    // Distance approchée en cases : les rangées d'hexagones sont espacées de √3/2.
    public double DistanceTo(ServerPosition other)
    {
        var dx = X - other.X;
        var dz = (Z - other.Z) * 0.8660254;
        return Math.Sqrt(dx * dx + dz * dz);
    }

    // Distance du jeu (client et serveur, HexCoordinates.DistanceTo) : en cases hexagonales, comme ses portées (5 pour Maj+B).
    // Égale à DistanceTo dans les 6 directions de la grille, jusqu'à 15 % plus longue entre deux.
    public double HexDistanceTo(ServerPosition other)
    {
        var dz = Math.Abs(Z - other.Z);
        return Math.Max(dz, Math.Abs(X - other.X) + dz / 2);
    }

    public override string ToString() => $"x {X:0.0}, z {Z:0.0}";
}

// Distance : en petites cases du serveur. ScreenDistance : en unités de l'écran (N, E).
// Health : santé actuelle lue sur le serveur (table resource_health_state) ; MaxHealth : données du jeu.
public sealed record NearbyResource(ulong EntityId, int ResourceId, string Name, int? Tier, string? Tag, ServerPosition Position, double Distance)
{
    public int? Health { get; init; }

    public int? MaxHealth { get; init; }

    public double ScreenDistance { get; init; }

    // Direction vue du personnage (N, NE, E, SE, S, SO, O, NO).
    public string Direction { get; init; } = "";

    // v0.5.0 : orientation du modèle (direction_index du serveur, 0 à 11 ; −1 ou null : au hasard).
    public int? Direction12 { get; init; }

    public bool IsTree => string.Equals(Tag, "Tree", StringComparison.OrdinalIgnoreCase);

    // v0.5.11 (Julien 21/12) : objet posé (arbre fertile, plantation…) à moins de WildTrees.PlantingClearCases cases ?
    // Unknown = objets posés pas lus (abonnement absent) : WildTrees refuse alors tout arbre près de la base.
    public PlantingCheck Planting { get; init; } = PlantingCheck.Unknown;

    public string Age => ResourceNames.Age(Name);

    public string Family => ResourceFamilies.Of(Tag);
}

// 27/12 : ressources de morceaux de carte relus en entier. Une ressource gardée de ces morceaux et absente d'ici n'existe plus.
public sealed record SweptResources(IReadOnlySet<ulong> Chunks, IReadOnlyList<NearbyResource> Resources)
{
    // Morceaux qui touchent le cercle (rayon en grandes cases), les plus proches d'abord.
    public static List<ulong> ChunksFor(ServerPosition center, double radius)
    {
        double e = center.ScreenEast, n = center.ScreenNorth;
        double Far((int X, int Z) c)
        {
            var de = e - Math.Clamp(e, c.X * TerrainChunk.Size, (c.X + 1) * TerrainChunk.Size);
            var dn = n - Math.Clamp(n, c.Z * TerrainChunk.Size, (c.Z + 1) * TerrainChunk.Size);
            return Math.Sqrt(de * de + dn * dn);
        }
        return TerrainChunk.ChunksAround(e, n, radius).Where(c => Far(c) <= radius).OrderBy(Far).Select(c => TerrainChunk.IndexOf(c.X, c.Z)).ToList();
    }
}

// Description d'une ressource d'après les données du jeu (BitCraft_GameData).
public sealed record ResourceLabel(string Name, int? Tier, string? Tag, int? MaxHealth = null);

public static class SnapshotBuilder
{
    public static PlayerSnapshot Build(TableCache cache, string? hexIdentity, Func<int, ResourceLabel?> describe, bool placeablesRead = false,
        IReadOnlySet<ulong>? hiddenChunks = null)
    {
        var id = Row.Normalize(hexIdentity);
        var user = cache.Rows("user_state").FirstOrDefault(r => id is not null && Row.Normalize(r.Identity("identity")) == id);
        var entity = user?.U64("entity_id");
        if (entity is null)
        {
            return new PlayerSnapshot { TableCounts = cache.Counts() };
        }

        Row? Of(string table) => cache.Rows(table).FirstOrDefault(r => r.U64("entity_id") == entity);
        var mobile = Of("mobile_entity_state");
        ServerPosition? position = mobile is null ? null : FromMilli(mobile.I64("location_x"), mobile.I64("location_z"));
        ServerPosition? destination = mobile is null ? null : FromMilli(mobile.I64("destination_x"), mobile.I64("destination_z"));

        var region = cache.Rows("world_region_state").FirstOrDefault();
        var regionIndex = region?.I32("region_index");
        var regionName = cache.Rows("world_region_name_state").FirstOrDefault(r => regionIndex is not null && r.I32("id") == regionIndex)
                         ?? cache.Rows("world_region_name_state").FirstOrDefault();

        var bagRoom = Inventories.BagRoom(cache, entity.Value);
        return new PlayerSnapshot
        {
            EntityId = entity,
            SignedIn = cache.Rows("signed_in_player_state").Any(r => r.U64("entity_id") == entity),
            Position = position,
            Dimension = mobile?.U64("dimension") is { } dim ? (uint)dim : null,
            Destination = destination,
            SlowWalk = mobile?.Bool("is_walking"),
            Health = Of("health_state")?.F64("health"),
            Stamina = Of("stamina_state")?.F64("stamina"),
            Satiation = Of("satiation_state")?.F64("satiation"),
            MaxSatiation = PlayerBuffs.MaxSatiation(cache, entity.Value),
            MaxHealth = PlayerBuffs.Stat(cache, entity.Value, PlayerBuffs.MaxHealthStat),
            MaxStamina = PlayerBuffs.Stat(cache, entity.Value, PlayerBuffs.MaxStaminaStat),
            Buffs = PlayerBuffs.Of(cache, entity.Value),
            Skills = PlayerActivity.Skills(cache, entity.Value),
            Action = PlayerActivity.CurrentAction(cache, entity.Value),
            LastExtract = PlayerActivity.LastExtract(cache, entity.Value),
            Target = Of("target_state")?.U64("target_entity_id") is { } target and > 0 ? target : null,
            MountedOn = Of("mounting_state")?.U64("deployable_entity_id") is { } mount and > 0 ? mount : null,
            TimePlayedSeconds = Of("player_state")?.I32("time_played"),
            SignedInSecondsTotal = Of("player_state")?.I64("time_signed_in"),
            SignInUnix = Of("player_state")?.I64("sign_in_timestamp"),
            TeleportEnergy = Of("teleportation_energy_state")?.F64("energy"),
            RegionIndex = regionIndex,
            RegionName = regionName?.Get("player_facing_name")?.ToString(),
            Resources = position is { } p ? NearbyResources(cache, p, describe, placeablesRead, hiddenChunks) : [],
            ActionBar = ActionBars.Of(cache, entity.Value),
            Abilities = ActionBars.Abilities(cache, entity.Value),
            GroundBags = position is { } gp ? World.GroundBags.Near(cache, entity.Value, gp) : [],
            BagFreeSlots = bagRoom?.Free,
            BagSlots = bagRoom?.Total,
            Vehicles = VehiclePositions(cache, entity.Value),
            Placed = placeablesRead ? PlacedObjects(cache, Locations(cache)) : [],
            Dropped = placeablesRead ? DroppedObjects(cache, Locations(cache)) : [],
            NearbyEnemies = Enemies.Read(cache, entity.Value),
            TableCounts = cache.Counts(),
        };
    }

    // v0.5.1 : dernier pas du personnage contenu dans ce message (départ et arrivée différents), sinon null.
    public static MoveSegment? MoveOf(TableChange change, ulong player) => change.Table != "mobile_entity_state" ? null
        : change.Inserts.Where(r => r.U64("entity_id") == player)
            .Select(r => FromMilli(r.I64("location_x"), r.I64("location_z")) is { } from && FromMilli(r.I64("destination_x"), r.I64("destination_z")) is { } to
                && from.DistanceTo(to) > 0.01 ? new MoveSegment(from, to) : null)
            .LastOrDefault(m => m is not null);

    // v0.5.0 : position et « dans un bâtiment », sans construire tout l'instantané.
    public static (ServerPosition? Position, bool Indoors) Whereabouts(TableCache cache, ulong player)
    {
        var mobile = cache.Rows("mobile_entity_state").FirstOrDefault(r => r.U64("entity_id") == player);
        return mobile is null
            ? (null, false)
            : (FromMilli(mobile.I64("location_x"), mobile.I64("location_z")), mobile.U64("dimension") is { } d && d != 1);
    }

    // Ressources connues autour du personnage, de la plus proche à la plus lointaine.
    // placeablesRead : vrai seulement si l'abonnement aux objets posés (Queries.Placeables) est actif.
    public static IReadOnlyList<NearbyResource> NearbyResources(TableCache cache, ServerPosition from, Func<int, ResourceLabel?> describe,
        bool placeablesRead = false, IReadOnlySet<ulong>? hiddenChunks = null)
    {
        var hides = hiddenChunks is { Count: > 0 };
        var locations = Locations(cache);
        var placed = placeablesRead ? PlacedObjects(cache, locations) : null;
        var health = new Dictionary<ulong, int>();
        foreach (var row in cache.Rows("resource_health_state"))
        {
            if (row.U64("entity_id") is { } e && row.I32("health") is { } h)
            {
                health[e] = h;
            }
        }
        var result = new List<NearbyResource>();
        foreach (var row in cache.Rows("resource_state"))
        {
            if (row.U64("entity_id") is not { } e || row.I32("resource_id") is not { } rid || !locations.TryGetValue(e, out var at))
            {
                continue;
            }
            // 27/12 : morceaux relus pour la carte Nuit : leurs objets posés ne sont pas lus, ils ne comptent pas comme lus en direct.
            if (hides && hiddenChunks!.Contains(Area.ChunkIndexOf(at)))
            {
                continue;
            }
            var label = describe(rid);
            result.Add(new NearbyResource(e, rid, label?.Name ?? $"ressource n° {rid}", label?.Tier, label?.Tag, at, at.DistanceTo(from))
            {
                Planting = placed is null ? PlantingCheck.Unknown : WildTrees.PlantingAround(at, placed),
                Health = health.TryGetValue(e, out var h) ? h : null,
                Direction12 = row.I32("direction_index"),
                MaxHealth = label?.MaxHealth,
                ScreenDistance = at.ScreenDistanceTo(from),
                Direction = ResourceNames.Direction(at.ScreenEast - from.ScreenEast, at.ScreenNorth - from.ScreenNorth),
            });
        }
        result.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        return result;
    }

    private static Dictionary<ulong, ServerPosition> Locations(TableCache cache)
    {
        var locations = new Dictionary<ulong, ServerPosition>();
        foreach (var row in cache.Rows("location_state"))
        {
            if (row.U64("entity_id") is { } e && row.I32("x") is { } x && row.I32("z") is { } z)
            {
                locations[e] = new ServerPosition(x, z);
            }
        }
        return locations;
    }

    // v0.5.11 : positions des objets posés (placeable_state, lecture seule) : arbres fertiles, plantations, pièges…
    // Sans les petits objets apparus en frappant (HarvestDrops) ; identifiant inconnu ou pas lu = posé par un joueur.
    public static IReadOnlyList<ServerPosition> PlacedObjects(TableCache cache, IReadOnlyDictionary<ulong, ServerPosition> locations) =>
        Placeables(cache, locations, dropped: false);

    public static IReadOnlyList<ServerPosition> DroppedObjects(TableCache cache, IReadOnlyDictionary<ulong, ServerPosition> locations) =>
        Placeables(cache, locations, dropped: true);

    private static IReadOnlyList<ServerPosition> Placeables(TableCache cache, IReadOnlyDictionary<ulong, ServerPosition> locations, bool dropped) =>
        cache.Rows("placeable_state").Where(r => HarvestDrops.IsDrop(r.I32("placeable_id")) == dropped)
            .Select(r => r.U64("entity_id") is { } e && locations.TryGetValue(e, out var p) ? p : (ServerPosition?)null)
            .Where(p => p is not null).Select(p => p!.Value).ToList();

    // v0.4.43 : véhicules sortis (non cachés) du personnage, avec leur position (mobile_entity_state du déployable).
    public static IReadOnlyList<ServerPosition> VehiclePositions(TableCache cache, ulong player)
    {
        var mine = cache.Rows("deployable_state_v2")
            .Where(r => r.U64("owner_id") == player && r.Bool("hidden") != true)
            .Select(r => r.U64("entity_id") ?? 0)
            .Where(id => id != 0)
            .ToHashSet();
        if (mine.Count == 0)
        {
            return [];
        }
        return cache.Rows("mobile_entity_state")
            .Where(r => r.U64("entity_id") is { } id && mine.Contains(id))
            .Select(r => FromMilli(r.I64("location_x"), r.I64("location_z")))
            .OfType<ServerPosition>()
            .ToList();
    }

    private static ServerPosition? FromMilli(long? x, long? z) =>
        x is null || z is null ? null : new ServerPosition(x.Value / 1000.0, z.Value / 1000.0);
}

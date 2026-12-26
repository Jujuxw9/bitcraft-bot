using System.Runtime.CompilerServices;
using System.Net.Http;
using BitcraftBot.Core.Logging;
using BitcraftBot.Server.Auth;
using BitcraftBot.Server.Protocol;
using BitcraftBot.Server.World;

namespace BitcraftBot.Server;

// Lecture du serveur en direct (livrable H1, D-039).
// Étapes : schéma public → liaison chiffrée avec la région → identité → personnage → suivi du personnage et des ressources.
// Aucune reconnexion automatique : si la liaison tombe pendant que le jeu tourne, se reconnecter ferait du bot
// la « connexion la plus récente » et sa fermeture pourrait déconnecter le personnage (constats H1).
// 24/12 (D-142) : la relance du cycle ouvre un NOUVEAU lecteur, seulement si le jeu n'est relié à rien (Engine/ReaderReconnect.cs).
// utcNow : horloge injectable (tests) ; par défaut l'heure du PC.
public sealed class ServerReader(SessionLog log, Func<int, ResourceLabel?> describe, Func<DateTimeOffset>? utcNow = null) : IAsyncDisposable
{
    private const string Category = "Serveur";

    private readonly Func<DateTimeOffset> _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);

    // Rayon de lecture des ressources, en petites cases du serveur (3 petites cases = 1 case du jeu).
    // v0.4.15 (D-066) : 40 → 60, soit environ 13 → 20 cases ; à augmenter petit à petit en surveillant la charge du PC.
    // v0.4.21 : 60 → 75, soit 25 cases (demande de Julien).
    // v0.4.22 : 75 → 90, soit 30 cases (demande de Julien).
    // v0.4.44 : 90 → 120, soit 40 cases (Julien, 02/12 : « je veux voir encore plus loin »). RAM du bot à surveiller.
    public const int ResourceRadius = 120;

    // On relance l'abonnement aux ressources quand le personnage s'est éloigné de plus de ce nombre de cases.
    private const double ResubscribeDistance = ResourceRadius / 2.0;
    private static readonly TimeSpan MinResubscribeInterval = TimeSpan.FromSeconds(5);

    // v0.4.22 : au-delà de cette taille de message, nettoyage de la mémoire juste après (au plus une fois par minute).
    private const int LargeMessageChars = 500_000;
    private static readonly TimeSpan MinCompactInterval = TimeSpan.FromMinutes(1);
    private DateTime _lastCompact = DateTime.MinValue;

    private void CompactMemory()
    {
        if (DateTime.Now - _lastCompact < MinCompactInterval)
        {
            return;
        }
        _lastCompact = DateTime.Now;
        System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
    }

    private readonly TableCache _cache = new();

    // v0.5.0 (D-116) : heure du serveur et retard de lecture, mesurés en continu.
    public ServerClock Clock { get; } = new();
    private DateTime _lateLoggedAt = DateTime.MinValue;

    // v0.5.0 : la zone à lire n'est revérifiée qu'une fois par seconde (avant : à chaque message, avec un instantané
    // complet ; la lecture prenait jusqu'à 8 minutes de retard, journaux du 08 et du 09/12).
    private static readonly TimeSpan FollowCheckInterval = TimeSpan.FromSeconds(1);
    private DateTime _followCheckedAt = DateTime.MinValue;

    // Un seul abonnement à la fois : le suivant attend la réponse du précédent (1 min au plus).
    private static readonly TimeSpan PendingSubscribeTimeout = TimeSpan.FromMinutes(1);
    private bool _subscribePending;
    private SpacetimeConnection? _connection;
    private Schema? _schema;
    private string? _identity;

    // Partagés entre la boucle de réception et le fil de l'interface : rangés dans une boîte échangée d'un coup
    // (un ulong? ou un Area? se lit en plusieurs morceaux, une lecture pouvait voir un mélange).
    private volatile StrongBox<ulong>? _entityBox;
    private volatile StrongBox<Area>? _areaBox;

    private ulong? _entityId
    {
        get => _entityBox?.Value;
        set => _entityBox = value is { } v ? new StrongBox<ulong>(v) : null;
    }

    private Area? _area
    {
        get => _areaBox?.Value;
        set => _areaBox = value is { } v ? new StrongBox<Area>(v) : null;
    }
    private string? _targetModule;
    private bool _resourcesRefused;
    private bool _healthRefused;

    // Chantier 7 (danger) : ennemis et menaces ; retirés en premier si le serveur refuse l'abonnement.
    private bool _enemiesRefused;
    // Dégâts du froid et de la chaleur (table du jeu 1.1), retirés avant tout le reste si le serveur refuse l'abonnement.
    private bool _climateRefused;
    private bool _defaultVehicleRefused;
    private double _climateDamage;
    private bool _inventoryRefused;
    private bool _tasksRefused;
    // v0.4.4 : barre d'action, capacités et sacs au sol (abandonnés en premier si le serveur refuse).
    private bool _extrasRefused;
    // v0.4.19 : sacs au sol, retirés à part (avant, ils partaient avec la barre d'action et le chat).
    private bool _bagsRefused;
    // v0.4.41 : chariot et monture (stockages des déployables du personnage), retirés en tout premier si refusés.
    private bool _vehiclesRefused;
    // v0.4.45 : ordres du marché de la région, retirés en tout premier si refusés.
    private bool _marketRefused;
    // v0.4.46 (P2) : état « monté » du personnage (mounting_state), nouvelle table : retirée avant toutes les autres.
    private bool _mountingRefused;
    // v0.4.52 (P5) : événements du personnage (messages du jeu, déconnexion, mort, téléportation), retirés en tout premier.
    private bool _eventsRefused;

    // v0.4.59 (P8, D-115) : données du jeu (resource_desc, tool_desc) lues une fois par connexion, puis retirées de l'abonnement.
    private bool _descRefused;
    private bool _descTaken;
    private readonly System.Collections.Concurrent.ConcurrentQueue<PlayerEvent> _events = new();
    public const int MaxPendingEvents = 200;
    // v0.4.18 : fond de carte (morceaux de terrain, zones découvertes), abandonné en tout premier si refusé.
    private bool _terrainRefused;
    // v0.5.12 (Julien 21/12 : jamais ses arbres plantés ou fertiles) : objets posés lus (placeable_state). Refusé : plus de coupe
    // près de la base (WildTrees refuse alors tout arbre à 60 cases du stash). Live : abonnement accepté avec eux.
    private bool _placeablesRefused;
    // 24/12 : carte de la base (onglet Nuit, affichage seulement) : premier retiré après un refus, jamais redemandé ensuite.
    private volatile bool _baseMapRefused;
    private volatile bool _baseNamesTaken;
    private volatile IReadOnlyDictionary<int, string> _buildingNames = new Dictionary<int, string>();
    private volatile IReadOnlyDictionary<int, string> _pavingNames = new Dictionary<int, string>();
    private volatile StrongBox<ServerPosition>? _baseCenter;
    // Carte de la base dans le dernier abonnement envoyé (un refus ne la vise que si elle y était) ; demandée pour la première fois.
    private volatile bool _baseMapSent;
    private volatile bool _baseWanted;
    private bool _placeablesLive;
    private int? _placeablesLogged;

    public bool PlaceablesRefused => _placeablesRefused;

    public bool PlaceablesLive => _placeablesLive;
    private bool _terrainLogged;
    private readonly Dictionary<ulong, (Row Row, TerrainChunk? Chunk)> _terrainChunks = [];
    private (Row? Row, ExploredChunks? Explored) _explored;
    private readonly object _terrainLock = new();

    // v0.4.23 : mémoire de la carte (donnée par l'application). Le lecteur y range les morceaux reçus et demande une fois
    // au serveur les morceaux déjà découverts par le personnage qu'elle n'a pas encore (zones visitées avant le bot).
    public TerrainStore? TerrainMemory { get; set; }

    // Rayon (grandes cases) où l'on va chercher les morceaux découverts : la vue la plus large (100 cases) et de la marge.
    // v0.4.27 : 130 → 230 (vue jusqu’à 200 cases).
    public const double DiscoveredRadius = 230;

    // Morceaux découverts demandés par abonnement (un peu à la fois : chaque abonnement renvoie aussi tout le reste).
    public const int DiscoveredPerSubscription = 24;

    private readonly HashSet<ulong> _terrainAsked = [];
    private IReadOnlyList<ulong> _terrainExtra = [];

    // 27/12 (Julien : « que la carte reflète bien le monde réel ») : relecture en direct de tous les morceaux de la carte Nuit. Sans
    // elle, seuls les arbres à 40 cases du personnage étaient relus ; 213 des 248 arbres choisis dataient de plus de 7 jours.
    // Quelques morceaux par abonnement (chacun renvoie aussi tout le reste), rendus à l'application puis oubliés : jamais dans les
    // ressources en direct (objets posés pas lus là-bas, un arbre près d'un planté y passerait pour sauvage).
    public const int SweepPerSubscription = 12;
    private readonly object _sweepLock = new();
    private List<ulong> _sweepLeft = [];
    private volatile IReadOnlyList<ulong> _sweepNow = [];
    private volatile IReadOnlySet<ulong> _sweepHidden = new HashSet<ulong>();
    private volatile bool _sweepRefused;
    private readonly System.Collections.Concurrent.ConcurrentQueue<SweptResources> _swept = new();

    // Vrai : aucun nouveau morceau demandé (le bot travaille, ses gestes passent d'abord).
    public volatile bool SweepPaused;

    public bool SweepRefused => _sweepRefused;

    // Morceaux encore à relire (0 : fini ou pas commencé).
    public int SweepLeft
    {
        get
        {
            lock (_sweepLock)
            {
                return _sweepLeft.Count;
            }
        }
    }

    // Demande la relecture des morceaux à « radius » grandes cases de « center ». Faux : pas connecté, refusée ou déjà en cours.
    public bool StartSweep(ServerPosition center, double radius)
    {
        lock (_sweepLock)
        {
            if (_sweepRefused || _resourcesRefused || _area is null || _sweepLeft.Count > 0)
            {
                return false;
            }
            _sweepLeft = SweptResources.ChunksFor(center, radius);
            return true;
        }
    }

    // Morceaux relus depuis le dernier appel.
    public IReadOnlyList<SweptResources> TakeSwept()
    {
        var list = new List<SweptResources>();
        while (_swept.TryDequeue(out var s))
        {
            list.Add(s);
        }
        return list;
    }

    // Prochains morceaux à demander ; ceux lus en direct sont déjà à jour.
    private IReadOnlyList<ulong> NextSweep(IReadOnlyCollection<ulong> live)
    {
        lock (_sweepLock)
        {
            if (SweepPaused || _sweepRefused || _retrying)
            {
                return [];
            }
            _sweepLeft.RemoveAll(live.Contains);
            return _sweepLeft.Take(SweepPerSubscription).ToList();
        }
    }

    // Réponse complète reçue : morceaux demandés et zone en direct rendus à l'application.
    private void CollectSweep()
    {
        if (_staleAnswer || _area is not { } area || _resourcesRefused)
        {
            return;
        }
        var asked = _sweepNow;
        var live = area.ChunkIndexes();
        _sweepHidden = asked.Except(live).ToHashSet();
        if (asked.Count == 0)
        {
            return;
        }
        var chunks = asked.Concat(live).ToHashSet();
        var resources = SnapshotBuilder.NearbyResources(_cache, new ServerPosition(area.CenterX, area.CenterZ), describe)
            .Where(r => chunks.Contains(Area.ChunkIndexOf(r.Position))).ToList();
        // Rien du tout sur une dizaine de morceaux : réponse douteuse, la carte gardée n'est pas effacée.
        if (resources.Count > 0)
        {
            _swept.Enqueue(new SweptResources(chunks, resources));
        }
        lock (_sweepLock)
        {
            _sweepLeft.RemoveAll(chunks.Contains);
        }
    }

    private void ResetSweep()
    {
        lock (_sweepLock)
        {
            _sweepLeft = [];
        }
        _sweepNow = [];
        _sweepHidden = new HashSet<ulong>();
        _swept.Clear();
    }
    private bool _inventoryLogged;
    private uint _requestId;
    private bool _staleAnswer;
    private DateTime _lastSubscribe = DateTime.MinValue;
    private long _messages;
    private int _appliedCount;
    private long _appliedChars;
    private DateTime? _firstApplied;
    private long _transactions;

    // État et détail changés ensemble, d'un coup (lus par l'interface pendant que la réception écrit).
    private sealed record Status(ReaderState State, string Detail);

    private volatile Status _status = new(ReaderState.Deconnecte, "Pas connecté.");

    public ReaderState State => _status.State;

    public string StateDetail => _status.Detail;

    private long _lastUpdateTicks;

    public DateTime? LastUpdate
    {
        get => Interlocked.Read(ref _lastUpdateTicks) is var t and > 0 ? new DateTime(t, DateTimeKind.Local) : null;
        private set => Interlocked.Exchange(ref _lastUpdateTicks, value?.Ticks ?? 0);
    }

    public long MessageCount => Interlocked.Read(ref _messages);

    public long TransactionCount => Interlocked.Read(ref _transactions);

    public string? Identity => _identity;

    public event Action? StateChanged;

    // Zone des ressources lues (centre = position du personnage au moment de la demande) et heure de la demande.
    public Area? ResourceArea => _area;

    private long _areaUpdatedTicks;

    public DateTime? ResourceAreaUpdated
    {
        get => Interlocked.Read(ref _areaUpdatedTicks) is var t and > 0 ? new DateTime(t, DateTimeKind.Local) : null;
        private set => Interlocked.Exchange(ref _areaUpdatedTicks, value?.Ticks ?? 0);
    }

    public bool HealthRefused => _healthRefused;

    public bool InventoryRefused => _inventoryRefused;

    // Tâches de voyageur (v0.4.11) : refusées par le serveur, ou du personnage (vide tant qu'il n'est pas trouvé).
    public bool TasksRefused => _tasksRefused;

    public IReadOnlyList<TravelerTaskInfo> TravelerTasks() => _entityId is { } e ? World.TravelerTasks.Of(_cache, e) : [];

    // Sac, ceinture et coffres de banque du personnage.
    public IReadOnlyList<InventoryInfo> Inventories() => _entityId is { } e ? World.Inventories.Of(_cache, e) : [];

    // Cycle (21/12, dépôt du sac) : poches du sac avec leur rang, vides comprises (null : pas lu).
    public World.BagLayout? BagPockets() => _entityId is { } e ? World.Inventories.Bag(_cache, e) : null;

    // Repas au stash (22/12) : poches d'un inventaire déjà lu, avec leur rang (null : pas lu).
    public World.BagLayout? PocketsOf(ulong inventory) => World.Inventories.Layout(_cache, inventory);

    // v0.4.41 : stockages du chariot et de la monture du personnage (vide si refusés par le serveur).
    public IReadOnlyList<InventoryInfo> VehicleInventories() => _entityId is { } e && !_vehiclesRefused ? World.Inventories.OfVehicles(_cache, e) : [];

    public bool VehiclesRefused => _vehiclesRefused;

    // v0.5.7 (moteur) : chariot sorti du joueur (Carts.Read). Lisible depuis n'importe quel fil : le cache est verrouillé
    // et l'entité du joueur est rangée dans une boîte échangée d'un coup. mountedOn : lu sur l'instantané.
    public CartInfo? Cart(ulong? mountedOn) => _entityId is { } e ? Carts.Read(_cache, e, mountedOn) : null;

    // v0.5.11 (cycle, module chariot et chèvre) : tous les déployables du joueur, sortis ou rangés (vide si refusés ou pas lus).
    public IReadOnlyList<VehicleInfo> Deployables(ulong? mountedOn) =>
        _entityId is { } e && !_vehiclesRefused ? World.Deployables.Read(_cache, e, mountedOn) : [];

    // Réglage « remplir d'abord le véhicule » (null : pas lu).
    public bool? FillVehicleFirst() => _entityId is { } e && !_vehiclesRefused ? World.Deployables.FillDeployableFirst(_cache, e) : null;

    // Numéro de collection d'un déployable (deployable_collectible_state.collectible_id) : c'est la valeur de la capacité
    // « DeployableToggle » rangée dans la barre d'action. null : pas lu.
    public int? CollectibleOf(ulong deployableId) =>
        _cache.Rows("deployable_collectible_state").FirstOrDefault(r => r.U64("deployable_entity_id") == deployableId)?.I32("collectible_id");

    // Numéro de collection du véhicule que Maj+V sort ou range. 0 : aucun ; null : pas lu.
    public int? DefaultVehicle() => _entityId is { } e ? World.Deployables.DefaultCollectible(_cache, e) : null;

    // Chantier 6 (dépôt) : véhicules sortis du personnage, position par identité.
    public IReadOnlyDictionary<ulong, ServerPosition> VehicleSpots() => _entityId is { } e ? World.VehicleSpots.Of(_cache, e) : new Dictionary<ulong, ServerPosition>();

    // v0.4.45 : ordres du marché de la région (vide si refusés ou pas encore lus).
    public IReadOnlyList<MarketOrder> MarketOrders() => _marketRefused ? [] : World.Market.Read(_cache);

    public bool MarketRefused => _marketRefused;

    // v0.4.46 (P2) : contrôle après M. Cible (target_state, lue avec le sac) et état « monté » lisibles ?
    public bool TargetReadable => !_inventoryRefused;

    public bool MountingReadable => !_inventoryRefused && !_mountingRefused;

    // v0.4.52 (P5) : événements reçus depuis le dernier appel (le plus ancien d'abord). Vide si refusés par le serveur.
    public bool EventsRefused => _eventsRefused;

    // v0.4.59 (P8) : données du jeu reçues du serveur (null tant qu'elles ne sont pas arrivées, ou si le serveur les a refusées).
    private volatile StrongBox<(IReadOnlyList<GameDataCheck.DescResource> Resources, IReadOnlyList<GameDataCheck.DescTool> Tools)>? _serverDesc;

    public (IReadOnlyList<GameDataCheck.DescResource> Resources, IReadOnlyList<GameDataCheck.DescTool> Tools)? ServerDesc
    {
        get => _serverDesc?.Value;
        private set => _serverDesc = value is { } v ? new(v) : null;
    }

    public bool DescRefused => _descRefused;

    public IReadOnlyList<PlayerEvent> TakeEvents()
    {
        var list = new List<PlayerEvent>();
        while (_events.TryDequeue(out var ev))
        {
            list.Add(ev);
        }
        return list;
    }

    public IReadOnlyDictionary<ulong, ServerPosition> BankPositions() => Banks.Positions(_cache);

    // Colonies de la région (v0.4.13) : lues pour préparer l'intégration de la ville (pas encore affichées).
    public IReadOnlyList<ClaimInfo> Claims() => World.Claims.Of(_cache);

    // 24/12 : centre de la carte de la base (le stash) ; null : pas lue. Compte au prochain abonnement.
    public ServerPosition? BaseCenter
    {
        get => _baseCenter?.Value;
        set
        {
            var first = _baseCenter is null && value is not null;
            _baseCenter = value is { } v ? new StrongBox<ServerPosition>(v) : null;
            _baseWanted |= first;
        }
    }

    public bool BaseMapRefused => _baseMapRefused;

    // Colonie, chemins et bâtiments autour du stash. Les noms sont gardés à leur première réception, puis plus redemandés.
    public BaseMapData BaseMapNow()
    {
        if (!_baseNamesTaken && _cache.Rows(BaseMap.BuildingDescTable).Count > 0)
        {
            _buildingNames = BaseMap.Names(_cache.Rows(BaseMap.BuildingDescTable));
            _pavingNames = BaseMap.Names(_cache.Rows(BaseMap.PavingDescTable));
            _baseNamesTaken = true;
        }
        return BaseMap.Of(_cache, _buildingNames, _pavingNames);
    }

    // Fond de carte (v0.4.18) : refusé par le serveur ?
    public bool TerrainRefused => _terrainRefused;

    // Morceaux de terrain reçus (chaque ligne n'est convertie qu'une fois, tant qu'elle ne change pas).
    public IReadOnlyList<TerrainChunk> TerrainChunks()
    {
        var rows = _cache.Rows("terrain_chunk_state");
        lock (_terrainLock)
        {
            var result = new List<TerrainChunk>();
            var seen = new HashSet<ulong>();
            foreach (var row in rows)
            {
                if (row.U64("chunk_index") is not { } index)
                {
                    continue;
                }
                seen.Add(index);
                if (!_terrainChunks.TryGetValue(index, out var known) || !ReferenceEquals(known.Row, row))
                {
                    known = (row, TerrainChunk.FromRow(row));
                    _terrainChunks[index] = known;
                }
                if (known.Chunk is { } chunk)
                {
                    result.Add(chunk);
                }
            }
            foreach (var gone in _terrainChunks.Keys.Where(k => !seen.Contains(k)).ToList())
            {
                _terrainChunks.Remove(gone);
            }
            return result;
        }
    }

    // Zones découvertes par le personnage (null si la table n'est pas lisible).
    public ExploredChunks? Explored()
    {
        var row = _entityId is { } e ? _cache.Rows("exploration_chunks_state_v2").FirstOrDefault(r => r.U64("entity_id") == e) : null;
        lock (_terrainLock)
        {
            if (!ReferenceEquals(_explored.Row, row))
            {
                _explored = (row, ExploredChunks.FromRow(row, ExploredChunks.WorldWidth(_cache.Rows("world_region_state").FirstOrDefault())));
            }
            return _explored.Explored;
        }
    }

    // Résultat de la dernière découverte par le module global (null si elle n'a pas été faite).
    public RegionDiscovery? Discovery { get; private set; }

    // discover = true seulement si le jeu est fermé (voir RegionFinder).
    public async Task ConnectAsync(string token, int region, bool discover, CancellationToken cancel)
    {
        if (_connection is not null)
        {
            return;
        }
        _cache.Clear();
        Clock.Reset();
        _lastMove = null;
        Volatile.Write(ref _lastMoveTicks, 0);
        _subscribePending = false;
        _entityId = null;
        _area = null;
        _resourcesRefused = false;
        _healthRefused = false;
        _inventoryRefused = false;
        _tasksRefused = false;
        _extrasRefused = false;
        _terrainRefused = false;
        _bagsRefused = false;
        _marketRefused = false;
        _mountingRefused = false;
        _eventsRefused = false;
        _climateRefused = false;
        _defaultVehicleRefused = false;
        // Nouvelle liaison : tout est redemandé (les ennemis et les objets posés étaient oubliés).
        _enemiesRefused = false;
        _placeablesRefused = false;
        _placeablesLive = false;
        _baseMapRefused = false;
        _descRefused = false;
        _descTaken = false;
        ServerDesc = null;
        _events.Clear();
        _vehiclesRefused = false;
        _terrainLogged = false;
        _terrainAsked.Clear();
        _terrainExtra = [];
        ResetSweep();
        lock (_terrainLock)
        {
            _terrainChunks.Clear();
            _explored = (null, null);
        }
        _inventoryLogged = false;
        ResourceAreaUpdated = null;
        Interlocked.Exchange(ref _messages, 0);
        Interlocked.Exchange(ref _transactions, 0);
        Interlocked.Exchange(ref _readErrors, 0);
        Interlocked.Exchange(ref _consecutiveReadErrors, 0);
        Interlocked.Exchange(ref _muteSignaled, 0);
        _retryAt = null;
        _retrying = false;
        _retryDone = false;
        _beforeRetry = null;
        _degraded = [];
        var tokenInfo = TokenInfo.TryRead(token);
        _identity = Row.Normalize(tokenInfo?.HexIdentity);
        log.Info(Category, DescribeToken(tokenInfo));
        var host = ServerEndpoints.Host;
        var module = ServerEndpoints.RegionModule(region);
        try
        {
            Discovery = null;
            if (discover)
            {
                SetState(ReaderState.Connexion, "Recherche du personnage (module global)…");
                Discovery = await RegionFinder.FindAsync(token, _identity, TimeSpan.FromSeconds(15), m => log.Info(Category, $"[liaison {RegionFinder.GlobalModule}] {m}"), cancel);
                if (Discovery.Success)
                {
                    log.Info(Category, $"Découverte : {RegionFinder.Describe(Discovery)}.");
                    host = Discovery.Host!;
                    module = Discovery.Module!;
                    if (Discovery.RegionId != region)
                    {
                        log.Alerte(Category, $"La région du personnage ({Discovery.RegionId}) n'est pas celle demandée (R{region}) : lecture de la région du personnage.");
                    }
                }
                else
                {
                    log.Info(Category, $"Découverte : {Discovery.Error}. Pas grave : lecture directe de la région R{region}.");
                }
            }
            _targetModule = module;

            SetState(ReaderState.Connexion, $"Lecture du schéma de {module}…");
            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) })
            {
                http.DefaultRequestHeaders.UserAgent.ParseAdd(ServerEndpoints.UserAgent);
                var json = await http.GetStringAsync(ServerEndpoints.SchemaUri(host, module), cancel);
                _schema = Schema.Parse(json);
            }
            log.Info(Category, $"Schéma de {module} lu : {_schema.TableCount} tables.");

            SetState(ReaderState.Connexion, $"Liaison avec {module}…");
            var connection = new SpacetimeConnection();
            connection.MessageReceived += OnMessage;
            connection.Closed += OnClosed;
            connection.Dispatch.Failed += OnReadError;
            connection.Diagnostic += m => log.Info(Category, $"[liaison {module}] {m}");
            _connection = connection;
            await connection.ConnectAsync(ServerEndpoints.SubscribeUri(host, module), token, cancel);
            log.Info(Category, $"Liaison ouverte avec {module} sur {host} (lecture seule). Identité du compte : {TokenInfo.ShortIdentity(_identity)}.");
            StartWatchdog();
            SetState(ReaderState.Connexion, "Liaison ouverte, attente de l'identité…");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.Erreur(Category, $"Connexion impossible : {ex.Message}");
            await DisconnectAsync("échec de connexion");
            SetState(ReaderState.Erreur, $"Connexion impossible : {ex.Message}");
        }
    }

    public async Task DisconnectAsync(string reason = "demandé")
    {
        var connection = _connection;
        _connection = null;
        if (connection is null)
        {
            return;
        }
        StopWatchdog();
        connection.Closed -= OnClosed;
        connection.MessageReceived -= OnMessage;
        connection.Dispatch.Failed -= OnReadError;
        await connection.DisposeAsync();
        log.Info(Category, $"Liaison fermée ({reason}).");
        SetState(ReaderState.Deconnecte, $"Déconnecté ({reason}).");
    }

    // Connexion qui n'aboutit pas dans le délai de l'appelant : fermée, et l'état dit qu'elle est morte (jamais « en connexion » pour toujours).
    public async Task AbandonAsync(string reason)
    {
        await DisconnectAsync(reason);
        SetState(ReaderState.Erreur, $"Connexion abandonnée : {reason}.");
    }

    // ClimateDamage est lu APRÈS la vie (Build), et compté avant elle (OnMessage) : une baisse visible a toujours sa cause.
    public PlayerSnapshot Snapshot()
    {
        var built = SnapshotBuilder.Build(_cache, _identity, describe, placeablesRead: _placeablesLive, hiddenChunks: _sweepHidden);
        var heard = Volatile.Read(ref _lastMoveTicks);
        return built with
        {
            LastMove = _lastMove,
            MoveStale = MoveSegment.IsStale(heard == 0 ? null : new DateTimeOffset(heard, TimeSpan.Zero), _utcNow()),
            ClimateDamage = Volatile.Read(ref _climateDamage),
        };
    }

    // v0.5.1 : dernier pas du personnage, pris dans chaque message. Un pas court commence et finit entre deux instantanés.
    private volatile MoveSegment? _lastMove;

    // Heure de réception de ce pas (UTC, 0 : aucun).
    private long _lastMoveTicks;

    // Copie lisible de toutes les lignes reçues, pour le diagnostic (le jeton n'y est jamais).
    public IReadOnlyDictionary<string, IReadOnlyList<Row>> DumpTables() =>
        _cache.Counts().Keys.ToDictionary(t => t, t => _cache.Rows(t));

    // internal : les tests y passent des messages fabriqués, sans réseau.
    internal void OnMessage(string json)
    {
        var now = _utcNow();
        Clock.Heard(now);
        if (Volatile.Read(ref _muteSignaled) == 1)
        {
            CheckHealth(now);
        }
        var count = Interlocked.Increment(ref _messages);
        LogRawMessage(count, json);
        ServerEvent message;
        try
        {
            message = ServerMessages.Parse(json, _schema);
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidOperationException or KeyNotFoundException)
        {
            log.Erreur(Category, $"Message illisible ({json.Length} caractères) : {ex.Message}");
            return;
        }

        switch (message)
        {
            case IdentityEvent identity:
                _identity ??= Row.Normalize(identity.HexIdentity);
                if (identity.HexIdentity is not null && Row.Normalize(identity.HexIdentity) != _identity)
                {
                    log.Alerte(Category, "L'identité donnée par le serveur ne correspond pas à celle du jeton.");
                    _identity = Row.Normalize(identity.HexIdentity);
                }
                log.Info(Category, $"Identité confirmée par le serveur : {TokenInfo.ShortIdentity(_identity)}.");
                Subscribe(Queries.FindPlayer(_identity!), "recherche du personnage");
                break;

            case SubscriptionEvent subscription:
                // Relecture du 22/12 : réponse en retard à un abonnement déjà remplacé. Elle ne prouve ni le nouvel essai ni la lecture des
                // objets posés (une liste vide passerait pour lue, un arbre planté pour sauvage) : la bonne réponse suit.
                _staleAnswer = subscription.RequestId < _requestId;
                if (!_staleAnswer)
                {
                    _subscribePending = false;
                    OnRetryAccepted();
                }
                // Les tables d'événements ne sont pas gardées : une ligne déjà là à l'abonnement est un vieil événement.
                _cache.Reset(subscription.Tables.Where(t => !PlayerEvents.IsEventTable(t.Table)));
                LastUpdate = DateTime.Now;
                _appliedCount++;
                _appliedChars += json.Length;
                _firstApplied ??= DateTime.Now;
                var minutes = Math.Max(1, (DateTime.Now - _firstApplied.Value).TotalMinutes);
                // v0.4.27 : mesure des échanges (taille de cet envoi, nombre d'abonnements par minute, total reçu).
                log.Info(Category, $"Abonnement accepté ({json.Length / 1024.0:0} Ko reçus ; {_appliedCount} abonnements en {minutes:0} min, " +
                    $"{_appliedCount / minutes:0.0} par minute, {_appliedChars / 1024.0 / 1024.0:0.0} Mo en tout) : " + DescribeCounts());
                LogFirstInventory();
                LogFirstTerrain();
                StoreTerrain();
                TakeServerDesc();
                OnSubscriptionApplied();
                // v0.4.22 : après un gros envoi (le texte reçu fait souvent plus d'1 Mo), on rend la mémoire de lecture tout de suite.
                if (json.Length > LargeMessageChars)
                {
                    CompactMemory();
                }
                break;

            case TransactionEvent transaction:
                Interlocked.Increment(ref _transactions);
                if (transaction.Failure is null)
                {
                    if (_entityId is { } self && ClimateDamage.Of(transaction.Tables, self) is > 0 and var hurt)
                    {
                        Volatile.Write(ref _climateDamage, _climateDamage + hurt);
                    }
                    foreach (var change in transaction.Tables)
                    {
                        if (PlayerEvents.IsEventTable(change.Table))
                        {
                            QueueEvents(change);
                            continue;
                        }
                        // Heure du pas écrite avant le pas : un pas neuf n'est jamais lu avec une vieille heure.
                        var move = _entityId is { } walker ? SnapshotBuilder.MoveOf(change, walker) : null;
                        if (move is not null)
                        {
                            Volatile.Write(ref _lastMoveTicks, now.UtcTicks);
                        }
                        _cache.Apply(change);
                        _lastMove = move ?? _lastMove;
                        if (_entityId is { } me && ServerStamps.Of(change, me) is { } written)
                        {
                            Clock.Observe(written, DateTimeOffset.UtcNow);
                            WarnIfLate();
                        }
                    }
                    LastUpdate = DateTime.Now;
                    MaybeFollowPlayer();
                    MaybeRetryRefused();
                }
                break;

            case SubscriptionErrorEvent error:
                _subscribePending = false;
                log.Erreur(Category, $"Abonnement refusé par le serveur : {error.Error}");
                OnSubscriptionRefused(error.Error);
                break;

            case UnknownEvent unknown:
                log.Detail(Category, $"Message « {unknown.Type} » ignoré.");
                break;
        }
        // Message traité jusqu'au bout : la série d'erreurs est finie.
        Volatile.Write(ref _consecutiveReadErrors, 0);
    }

    // Abonnement refusé (v0.4.19) : on retire une seule partie à la fois, en commençant par les plus lourdes
    // (celles qui dépendent de la zone autour du personnage). Le sac, les banques, la barre d'action et
    // les voyageurs ne demandent qu'une petite lecture : ils ne sont retirés qu'en tout dernier.
    // Avant la v0.4.19, l'ordre était inverse : le 26/11 au soir, un refus causé par les ressources a fait
    // retirer tout le reste (onglets vides).
    internal void OnSubscriptionRefused(string reason)
    {
        if (_entityId is not { } entity || _identity is null)
        {
            SetState(ReaderState.Erreur, $"Abonnement refusé : {reason}");
            return;
        }
        // 27/12 : la relecture des arbres de la carte est un supplément : retirée avant tout le reste, sans compter comme partie perdue.
        if (_sweepNow.Count > 0)
        {
            _sweepRefused = true;
            // Les arbres des lots déjà acceptés sont encore dans le cache : ils restent cachés jusqu'à la bonne réponse (CollectSweep).
            lock (_sweepLock)
            {
                _sweepLeft = [];
            }
            _sweepNow = [];
            log.Alerte(Category, $"Relecture des arbres de la carte Nuit abandonnée pour la session : refus du serveur : {reason}. Le reste continue.");
            Subscribe(FollowQueries(entity, _area), "suivi sans la relecture de la carte");
            return;
        }
        // 24/12 : la carte de la base ne sert qu'à l'affichage : retirée avant tout le reste (même pendant le nouvel essai complet), sans compter comme partie perdue.
        if (_baseMapSent && !_baseMapRefused)
        {
            _baseMapRefused = true;
            log.Alerte(Category, $"Carte de la base (colonie, chemins, bâtiments de l'onglet Nuit) retirée de la lecture : refus du serveur : {reason}. Le reste continue.");
            Subscribe(FollowQueries(entity, _area), "suivi sans la carte de la base");
            return;
        }
        if (_retrying && _beforeRetry is { } before)
        {
            // Le nouvel essai complet est refusé lui aussi : retour aux parties qui marchaient, pour toute la session.
            _retrying = false;
            _retryDone = true;
            RestoreRefusals(before);
            log.Alerte(Category, $"Nouvel essai complet refusé : parties abandonnées pour la session : {string.Join(" ; ", _degraded)}.");
            Subscribe(FollowQueries(entity, _area), "suivi sans les parties refusées");
            return;
        }
        string what;
        // Table du jeu 1.1, la plus récente : retirée d'abord, sans rien perdre d'autre (une vie qui baisse fait fuir, comme avant).
        if (!_climateRefused)
        {
            // Le véhicule par défaut part avec lui : sans lui, Maj+V n'est plus contrôlée, comme avant.
            _climateRefused = true;
            _defaultVehicleRefused = true;
            what = "les dégâts du froid et de la chaleur, et le véhicule par défaut (contrôle avant Maj+V)";
        }
        // v0.5.12 : les objets posés sont retirés ensuite ; sans eux, le bot ne coupe plus près de la base.
        else if (!_placeablesRefused && _area is not null)
        {
            _placeablesRefused = true;
            _placeablesLive = false;
            what = "les objets posés (arbres plantés et fertiles) : LE BOT NE COUPE PLUS PRÈS DE LA BASE (60 cases du stash)";
        }
        // v0.4.59 (P8) : les données du jeu (nouvelles) sont retirées en premier : le bot garde alors les données communautaires.
        else if (!_enemiesRefused && _area is not null)
        {
            _enemiesRefused = true;
            what = "les ennemis et les menaces (le moteur retombe sur la vie qui baisse)";
        }
        else if (!_descRefused && !_descTaken)
        {
            _descRefused = true;
            what = "les données du jeu du serveur (données communautaires gardées)";
        }
        else if (!_eventsRefused)
        {
            _eventsRefused = true;
            what = "les événements du personnage (raison des arrêts : messages du jeu, déconnexion, mort)";
        }
        else if (!_mountingRefused && !_inventoryRefused)
        {
            _mountingRefused = true;
            what = "l'état « monté » du personnage (contrôle après M réduit à la cible)";
        }
        else if (!_marketRefused && !_extrasRefused && !_inventoryRefused)
        {
            _marketRefused = true;
            what = "les ordres du marché";
        }
        else if (!_vehiclesRefused && !_inventoryRefused)
        {
            _vehiclesRefused = true;
            what = "le chariot ni la monture";
        }
        else if (_area is not null && !_terrainRefused)
        {
            _terrainRefused = true;
            what = "le fond de carte (terrain et zones découvertes)";
        }
        else if (_area is not null && !_bagsRefused)
        {
            _bagsRefused = true;
            what = "les sacs au sol";
        }
        else if (_area is not null && !_healthRefused)
        {
            _healthRefused = true;
            what = "la santé des ressources";
        }
        else if (_area is not null && !_resourcesRefused)
        {
            _resourcesRefused = true;
            _area = null;
            what = "la liste des ressources proches";
        }
        else if (!_tasksRefused)
        {
            _tasksRefused = true;
            what = "les tâches de voyageur";
        }
        else if (!_extrasRefused)
        {
            _extrasRefused = true;
            what = "la barre d'action ni les colonies";
        }
        else if (!_inventoryRefused)
        {
            _inventoryRefused = true;
            what = "le sac ni les banques";
        }
        else
        {
            SetState(ReaderState.Erreur, $"Abonnement refusé : {reason}");
            return;
        }
        _degraded = [.. _degraded, what];
        // Le climat seul ne vaut pas l'unique nouvel essai : il est gardé pour une partie qui compte (sans lui, le bot fuit).
        var retry = !_retryDone && _degraded.Count > 1;
        if (retry)
        {
            _retryAt = _utcNow() + RefusedRetryDelay;
        }
        log.Alerte(Category, $"Partie retirée de la lecture : {what} (refus du serveur : {reason}). Parties perdues : {string.Join(" ; ", _degraded)}. " +
            (!retry ? "Abandonnées pour la session." : $"Nouvel essai complet dans {RefusedRetryDelay.TotalSeconds:0} s."));
        log.Alerte(Category, $"Nouvel essai sans {what}.");
        Subscribe(FollowQueries(entity, _area), $"suivi sans {what}");
    }

    // Parties retirées après un refus d'abonnement (vide : tout est lu). Lisible depuis n'importe quel fil.
    public IReadOnlyList<string> Degraded => _degraded;

    private volatile IReadOnlyList<string> _degraded = [];

    // Après un refus, UN nouvel essai de la requête complète, une minute plus tard (le refus peut venir d'une charge
    // passagère du serveur). S'il est refusé aussi, les parties sont abandonnées pour la session.
    public static readonly TimeSpan RefusedRetryDelay = TimeSpan.FromSeconds(60);
    private DateTimeOffset? _retryAt;
    private bool _retrying;
    private bool _retryDone;
    private Refusals? _beforeRetry;

    private sealed record Refusals(bool Desc, bool Events, bool Mounting, bool Market, bool Vehicles, bool Terrain, bool Bags,
        bool Health, bool Resources, bool Tasks, bool Extras, bool Inventory, bool Climate, bool Enemies, bool Placeables);

    private Refusals SaveRefusals() => new(_descRefused, _eventsRefused, _mountingRefused, _marketRefused, _vehiclesRefused, _terrainRefused,
        _bagsRefused, _healthRefused, _resourcesRefused, _tasksRefused, _extrasRefused, _inventoryRefused, _climateRefused, _enemiesRefused, _placeablesRefused);

    private void RestoreRefusals(Refusals r)
    {
        (_descRefused, _eventsRefused, _mountingRefused, _marketRefused, _vehiclesRefused, _terrainRefused) =
            (r.Desc, r.Events, r.Mounting, r.Market, r.Vehicles, r.Terrain);
        (_bagsRefused, _healthRefused, _resourcesRefused, _tasksRefused, _extrasRefused, _inventoryRefused) =
            (r.Bags, r.Health, r.Resources, r.Tasks, r.Extras, r.Inventory);
        // Relecture du 22/12 : oubliés ici, les ennemis et les objets posés restaient perdus toute la session après un seul refus,
        // alors que le journal les disait « de nouveau lus ».
        (_climateRefused, _enemiesRefused, _placeablesRefused) = (r.Climate, r.Enemies, r.Placeables);
        if (_resourcesRefused)
        {
            _area = null;
        }
    }

    internal void MaybeRetryRefused()
    {
        if (_retryAt is not { } at || _utcNow() < at || _retryDone || _retrying || _subscribePending
            || _entityId is not { } entity || _identity is null)
        {
            return;
        }
        _retryAt = null;
        _retrying = true;
        _beforeRetry = SaveRefusals();
        // Le climat reste retiré : s'il est inconnu du serveur, il ferait échouer l'essai et perdre le reste.
        RestoreRefusals(new Refusals(false, false, false, false, false, false, false, false, false, false, false, false, Climate: true, Enemies: false, Placeables: false));
        log.Info(Category, $"Nouvel essai complet de la lecture (parties perdues : {string.Join(" ; ", _degraded)}).");
        Subscribe(FollowQueries(entity, _area), "nouvel essai complet après un refus");
    }

    // Réponse acceptée pendant le nouvel essai : toutes les parties sont de nouveau lues.
    internal void OnRetryAccepted()
    {
        if (!_retrying)
        {
            return;
        }
        _retrying = false;
        _retryDone = true;
        _beforeRetry = null;
        // La première partie perdue est toujours le climat, avec le véhicule par défaut (OnSubscriptionRefused) : pas redemandée,
        // donc encore perdue.
        log.Info(Category, $"Nouvel essai complet accepté : de nouveau lues : {string.Join(" ; ", _degraded.Skip(1))}.");
        _degraded = [.. _degraded.Take(1)];
    }

    // v0.4.52 (P5) : événements du personnage, mis en file pour la fenêtre (journal, bulle, arrêt). File bornée.
    private void QueueEvents(TableChange change)
    {
        if (_entityId is not { } entity || _eventsRefused)
        {
            return;
        }
        foreach (var ev in PlayerEvents.FromChange(change, entity, _identity))
        {
            if (_events.Count >= MaxPendingEvents)
            {
                _events.TryDequeue(out _);
            }
            _events.Enqueue(ev);
        }
    }

    // Requêtes de suivi du personnage, sans les parties déjà refusées par le serveur.
    internal IReadOnlyList<string> FollowQueries(ulong entity, Area? area) =>
        Queries.FollowPlayer(_identity!, entity, area, withHealth: !_healthRefused, withInventory: !_inventoryRefused,
            withExtras: !_extrasRefused, withTasks: !_tasksRefused, withTerrain: !_terrainRefused, withBags: !_bagsRefused, withVehicles: !_vehiclesRefused, withMarket: !_marketRefused, withMounting: !_mountingRefused, withEvents: !_eventsRefused, withPlaceables: !_placeablesRefused,
            terrainExtra: _terrainExtra, terrainSkip: TerrainMemory is { } store ? i => store.IsFresh(i, TerrainFreshFor) : null)
            .Concat(_descRefused || _descTaken ? [] : GameDataCheck.Queries())
            .Concat(_climateRefused ? [] : [ClimateDamage.Query(entity)])
            .Concat(_defaultVehicleRefused || _inventoryRefused || _vehiclesRefused ? [] : [World.Deployables.DefaultQuery(entity)])
            .Concat(area is { } a && !_enemiesRefused ? Enemies.Queries(entity, a) : [])
            .Concat(BaseQueries())
            .Concat(area is null || _resourcesRefused ? [] : Queries.ResourcesOf(_sweepNow))
            .ToList();

    private IReadOnlyList<string> BaseQueries()
    {
        var queries = !_baseMapRefused && BaseCenter is { } home ? BaseMap.Queries(home, withNames: !_baseNamesTaken) : [];
        _baseMapSent = queries.Count > 0;
        return queries;
    }

    // v0.4.59 (P8) : à la première réception, garde les données du jeu ; le prochain abonnement ne les redemande plus.
    private void TakeServerDesc()
    {
        if (_descTaken || _descRefused)
        {
            return;
        }
        var resources = GameDataCheck.ReadResources(_cache.Rows(GameDataCheck.ResourceTable));
        var tools = GameDataCheck.ReadTools(_cache.Rows(GameDataCheck.ToolTable));
        if (resources.Count == 0 && tools.Count == 0)
        {
            return;
        }
        _descTaken = true;
        ServerDesc = (resources, tools);
        log.Info(Category, $"Données du jeu reçues du serveur : {resources.Count} ressources, {tools.Count} outils.");
    }

    // v0.4.27 : un morceau de terrain gardé depuis moins de 24 h n'est pas redemandé (sauf les 3 × 3 autour du personnage).
    public static readonly TimeSpan TerrainFreshFor = TimeSpan.FromHours(24);

    // Range dans la mémoire de la carte les morceaux de terrain reçus (v0.4.23).
    private void StoreTerrain()
    {
        if (TerrainMemory is not { } store)
        {
            return;
        }
        var added = 0;
        foreach (var chunk in TerrainChunks())
        {
            if (store.Put(chunk))
            {
                added++;
            }
        }
        var unreadable = _cache.Rows("terrain_chunk_state").Count - TerrainChunks().Count;
        if (added > 0 && _terrainExtra.Count > 0 || unreadable > 0)
        {
            log.Info(Category, $"Mémoire de la carte : {added} morceau(x) ajouté(s), {store.Count} gardés en tout" +
                (unreadable > 0 ? $", {unreadable} morceau(x) illisible(s) rejeté(s)." : "."));
        }
    }

    // Morceaux découverts par le personnage autour de lui, absents de la mémoire et pas encore demandés (les plus proches d'abord).
    private List<ulong> MissingDiscovered(ServerPosition p)
    {
        if (TerrainMemory is not { } store || _terrainRefused || Explored() is not { } explored)
        {
            return [];
        }
        return TerrainChunk.ChunksAround(p.ScreenEast, p.ScreenNorth, DiscoveredRadius)
            .Where(c => explored.IsExplored(c.X, c.Z))
            .Select(c => (Index: TerrainChunk.IndexOf(c.X, c.Z),
                Distance: Math.Abs((c.X + 0.5) * TerrainChunk.Size - p.ScreenEast) + Math.Abs((c.Z + 0.5) * TerrainChunk.Size - p.ScreenNorth)))
            .Where(c => !store.Contains(c.Index) && !_terrainAsked.Contains(c.Index))
            .OrderBy(c => c.Distance)
            .Take(DiscoveredPerSubscription)
            .Select(c => c.Index)
            .ToList();
    }

    // Une fois par connexion : un extrait brut d'un inventaire, pour vérifier le format réel des poches (v0.3.14).
    private void LogFirstInventory()
    {
        if (_inventoryLogged || _entityId is not { } e)
        {
            return;
        }
        var rows = _cache.Rows("inventory_state").ToList();
        if (rows.Count == 0)
        {
            return;
        }
        _inventoryLogged = true;
        var inventories = World.Inventories.Of(_cache, e);
        var raw = rows[0].Get("pockets")?.GetRawText() ?? "?";
        log.Info(Category, $"Sac et banques : {inventories.Count} inventaires, {inventories.Sum(i => i.Stacks.Count)} piles d'objets. Exemple brut de poches : {(raw.Length > 400 ? raw[..400] + "…" : raw)}");

        // Tableau de bord (v0.3.17) : un extrait brut de chaque nouvelle table, pour vérifier le format réel.
        foreach (var table in new[] { "experience_state", "player_action_state", "extract_outcome_state", "player_state", "teleportation_energy_state" })
        {
            var row = _cache.Rows(table).FirstOrDefault(r => r.U64("entity_id") == e);
            var text = row?.ToString() ?? "aucune ligne";
            log.Info(Category, $"Exemple brut de {table} : {(text.Length > 300 ? text[..300] + "…" : text)}");
        }
        // v0.4.4 : un extrait brut de la barre d'action, d'une capacité et d'un sac au sol (format réel à vérifier).
        foreach (var table in new[] { "action_bar_state", "ability_state", "dropped_inventory_state", "dropped_inventory_ownership_timer", "traveler_task_state", "claim_state", "claim_local_state" })
        {
            var text = _cache.Rows(table).FirstOrDefault()?.ToString() ?? "aucune ligne";
            log.Info(Category, $"Exemple brut de {table} : {(text.Length > 300 ? text[..300] + "…" : text)}");
        }
        var snapshot = Snapshot();
        log.Info(Category, $"Tableau de bord : {snapshot.Skills?.Count.ToString() ?? "?"} métiers lus, action {snapshot.Action?.Type ?? "aucune"}, vie max {snapshot.MaxHealth?.ToString("0") ?? "?"}, endurance max {snapshot.MaxStamina?.ToString("0") ?? "?"}.");
    }

    // Une fois par connexion (v0.4.18) : un extrait brut d'un morceau de terrain et des zones découvertes, avec le poids.
    private void LogFirstTerrain()
    {
        var rows = _cache.Rows("terrain_chunk_state");
        if (_terrainLogged || rows.Count == 0)
        {
            return;
        }
        _terrainLogged = true;
        var raw = rows[0].ToString();
        var weight = rows.Sum(r => (long)r.ToString().Length);
        var chunks = TerrainChunks();
        var sample = chunks.FirstOrDefault();
        var detail = sample is null
            ? "format inattendu : aucun morceau lisible"
            : $"morceau ({sample.ChunkX}, {sample.ChunkZ}), hauteurs {sample.Elevations.Min()} à {sample.Elevations.Max()}, eau {sample.WaterLevels.Min()} à {sample.WaterLevels.Max()}, " +
              $"biome principal {TerrainColors.BiomeName(sample.Biomes[TerrainChunk.Cells / 2])}";
        log.Info(Category, $"Fond de carte : {rows.Count} morceaux reçus ({chunks.Count} lisibles, ≈ {weight / 1024.0:0} Ko en texte), {detail}. Exemple brut : {(raw.Length > 300 ? raw[..300] + "…" : raw)}");
        var explored = Explored();
        var exploredRaw = _cache.Rows("exploration_chunks_state_v2").FirstOrDefault()?.ToString() ?? "aucune ligne";
        log.Info(Category, explored is null
            ? $"Zones découvertes : pas lisibles ({(exploredRaw.Length > 200 ? exploredRaw[..200] + "…" : exploredRaw)})."
            : $"Zones découvertes : {explored.Count} morceaux découverts (monde de {explored.WorldWidthChunks} morceaux de large).");
    }

    private void OnSubscriptionApplied()
    {
        var snapshot = Snapshot();
        if (snapshot.EntityId is null)
        {
            log.Alerte(Category, "Aucun personnage de ce compte dans cette région. Vérifiez le numéro de région (R…).");
            SetState(ReaderState.Erreur, "Personnage introuvable dans cette région.");
            return;
        }
        if (_entityId is null)
        {
            _entityId = snapshot.EntityId;
            log.Info(Category, $"Personnage trouvé (entité {_entityId}).");
            Subscribe(FollowQueries(_entityId.Value, null), "suivi du personnage");
            return;
        }
        SetState(ReaderState.Connecte, "Lecture en direct.");
        CollectSweep();
        _placeablesLive = _area is not null && !_placeablesRefused && !_staleAnswer;
        if (_placeablesLive)
        {
            var locations = new Dictionary<ulong, ServerPosition>();
            foreach (var row in _cache.Rows("location_state"))
            {
                if (row.U64("entity_id") is { } e && row.I32("x") is { } x && row.I32("z") is { } z)
                {
                    locations[e] = new ServerPosition(x, z);
                }
            }
            var count = SnapshotBuilder.PlacedObjects(_cache, locations).Count;
            if (count != _placeablesLogged)
            {
                _placeablesLogged = count;
                log.Info(Category, $"Objets posés lus autour du personnage (arbres plantés et fertiles compris) : {count}. Aucun arbre à 3 cases ou moins d'eux ne sera coupé.");
            }
        }
        MaybeFollowPlayer();
    }

    // Lecture en retard : une alerte au plus par minute.
    private void WarnIfLate()
    {
        if (Clock.IsLateAt(DateTimeOffset.UtcNow) && DateTime.Now - _lateLoggedAt >= TimeSpan.FromMinutes(1))
        {
            _lateLoggedAt = DateTime.Now;
            log.Alerte(Category, $"Lecture du serveur en retard de {Clock.Lag.TotalSeconds:0} s : aucune action du bot tant qu'elle n'a pas rattrapé.");
        }
    }

    // Abonne (ou réabonne) les ressources autour du personnage quand il s'est assez déplacé.
    private void MaybeFollowPlayer()
    {
        if (_entityId is not { } entity || _resourcesRefused || _identity is null)
        {
            return;
        }
        var now = DateTime.Now;
        if (now - _followCheckedAt < FollowCheckInterval || now - _lastSubscribe < MinResubscribeInterval
            || (_subscribePending && now - _lastSubscribe < PendingSubscribeTimeout))
        {
            return;
        }
        _followCheckedAt = now;
        // v0.4.40 : dans un bâtiment (journal du 29/11 : « N 0, E 3 »), on garde la zone du dehors.
        if (SnapshotBuilder.Whereabouts(_cache, entity) is not ({ } p, false))
        {
            return;
        }
        var extraBase = "";
        var moved = _area is not { } a || new ServerPosition(a.CenterX, a.CenterZ).DistanceTo(p) > ResubscribeDistance;
        // v0.4.23 : morceaux déjà découverts à ranger dans la mémoire de la carte (demandés une seule fois chacun).
        var missing = MissingDiscovered(p);
        var sweep = NextSweep((moved ? Area.Around(p.X, p.Z, ResourceRadius) : _area!.Value).ChunkIndexes());
        // Plus rien à relire : un dernier abonnement retire les morceaux du précédent.
        if (!moved && missing.Count == 0 && !_baseWanted && sweep.Count == 0 && _sweepNow.Count == 0)
        {
            return;
        }
        if (_baseWanted && !moved)
        {
            extraBase = " ; carte de la base (onglet Nuit)";
        }
        _baseWanted = false;
        _terrainExtra = missing;
        _sweepHidden = _sweepHidden.Concat(sweep).ToHashSet();
        _sweepNow = sweep;
        if (sweep.Count > 0)
        {
            extraBase += $" ; {sweep.Count} morceau(x) d'arbres de la carte Nuit relu(s), {SweepLeft} à relire";
        }
        _terrainAsked.UnionWith(missing);
        var extra = (missing.Count > 0 ? $" ; {missing.Count} morceau(x) de carte déjà découvert(s) à garder en mémoire" : "") + extraBase;
        if (!moved)
        {
            Subscribe(FollowQueries(entity, _area), $"carte{extra}");
            return;
        }
        var previous = _area;
        _area = Area.Around(p.X, p.Z, ResourceRadius);
        ResourceAreaUpdated = DateTime.Now;
        var why = previous is { } old
            ? $"ressources autour de {p.ScreenText} : le personnage s'est éloigné de {new ServerPosition(old.CenterX, old.CenterZ).ScreenDistanceTo(p):0.0} cases écran du centre de l'ancienne zone"
            : $"ressources autour de {p.ScreenText}";
        Subscribe(FollowQueries(entity, _area), why + extra);
    }

    private void Subscribe(IReadOnlyList<string> queries, string why)
    {
        var connection = _connection;
        if (connection is null)
        {
            return;
        }
        _lastSubscribe = DateTime.Now;
        _subscribePending = true;
        var id = ++_requestId;
        log.Info(Category, $"Abonnement n° {id} ({why}) : {string.Join(" ; ", queries)}");
        _ = Task.Run(async () =>
        {
            try
            {
                await connection.SubscribeAsync(queries, id, CancellationToken.None);
            }
            catch (Exception ex) when (ex is System.Net.WebSockets.WebSocketException or InvalidOperationException or ObjectDisposedException)
            {
                log.Erreur(Category, $"Envoi de l'abonnement impossible : {ex.Message}");
            }
        });
    }

    internal void OnClosed(string reason)
    {
        _connection = null;
        StopWatchdog();
        if (MessageCount == 0)
        {
            // Fermée avant le moindre message : le serveur a refusé le compte à l'ouverture (code serveur :
            // personnage absent de cette région, ou compte pas authentifié depuis moins de 24 h).
            var hint = Discovery is { Success: false, AccountKnown: false } d && d.Error is not null
                ? $" Découverte : {d.Error}."
                : "";
            var detail = $"La région {_targetModule} a refusé la liaison dès l'ouverture. Causes possibles : personnage pas dans cette région, " +
                         $"ou connexion du compte trop ancienne (redemander un code juste avant).{hint}";
            log.Erreur(Category, detail + $" (détail technique : {reason})");
            SetState(ReaderState.Erreur, detail);
            return;
        }
        log.Alerte(Category, $"Liaison terminée : {reason}. Pas de reconnexion automatique (voir l'onglet Paramètres).");
        SetState(ReaderState.Perdu, $"Liaison terminée : {reason}.");
    }

    // Les 5 premiers messages d'une liaison sont notés avec un extrait (jeton masqué) ;
    // ensuite, un message sur RawMessageSample en « Détails » (v0.3.19 : avant, chaque message, relu une 2e fois).
    public const int RawMessageSample = 200;

    private void LogRawMessage(long index, string json)
    {
        if (index <= 5)
        {
            log.Info(Category, ServerMessages.Summarize(index, json, withExcerpt: true));
        }
        else if (index % RawMessageSample == 0)
        {
            log.Detail(Category, ServerMessages.Summarize(index, json, withExcerpt: false) + $" (1 message sur {RawMessageSample} noté)");
        }
    }

    // Ce que dit le jeton (sans le secret) : compte, date d'émission, âge, fin de validité.
    private static string DescribeToken(TokenInfo? info)
    {
        if (info is null)
        {
            return "Jeton illisible (format inattendu) : l'identité du compte sera demandée au serveur.";
        }
        var issued = info.IssuedAt is { } i ? $"émis le {i.ToLocalTime():dd/MM HH:mm:ss} (il y a {(DateTimeOffset.Now - i).TotalMinutes:0} min)" : "date d'émission inconnue";
        var expires = info.ExpiresAt is { } e ? $"valable jusqu'au {e.ToLocalTime():dd/MM/yyyy HH:mm}" : "sans date de fin";
        return $"Jeton : compte {TokenInfo.ShortIdentity(info.HexIdentity)}, {issued}, {expires}.";
    }

    private string DescribeCounts() =>
        string.Join(", ", _cache.Counts().OrderBy(c => c.Key).Select(c => $"{c.Key} {c.Value}"));

    internal void SetState(ReaderState state, string detail)
    {
        _status = new Status(state, detail);
        StateChanged?.Invoke();
    }

    // Santé du lecteur : UNE source de vérité. null = sain ; sinon la raison, courte, en français.
    // Toute action du bot est refusée tant qu'elle n'est pas null. Lisible depuis n'importe quel fil.
    public string? Trouble => TroubleAt(_utcNow());

    public string? TroubleAt(DateTimeOffset now)
    {
        var status = _status;
        switch (status.State)
        {
            case ReaderState.Perdu:
            case ReaderState.Erreur:
                return $"lecteur arrêté : {LowerFirst(status.Detail.TrimEnd('.'))}";
            case ReaderState.Connecte:
                var silence = Clock.SilenceAt(now);
                if (silence is null || silence.Value > ServerClock.SilenceLimit)
                {
                    return silence is { } s ? $"serveur muet depuis {s.TotalSeconds:0} s" : "serveur muet depuis la connexion";
                }
                if (Volatile.Read(ref _consecutiveReadErrors) is var errors and > 0)
                {
                    return $"erreur de lecture ({errors} de suite)";
                }
                return null;
            default:
                return null;
        }
    }

    private static string LowerFirst(string text) =>
        text.Length > 0 && char.IsUpper(text[0]) && (text.Length == 1 || !char.IsUpper(text[1])) ? char.ToLowerInvariant(text[0]) + text[1..] : text;

    // Erreurs de traitement des messages (depuis la connexion) ; celles de suite, remises à zéro au premier message bien lu.
    private int _readErrors;
    private int _consecutiveReadErrors;

    public int ReadErrors => Volatile.Read(ref _readErrors);

    internal void OnReadError(Exception ex, int consecutive)
    {
        Interlocked.Increment(ref _readErrors);
        Volatile.Write(ref _consecutiveReadErrors, consecutive);
        var where = ex.TargetSite is { } site ? $" (dans {site.DeclaringType?.Name}.{site.Name})" : "";
        log.Erreur(Category, $"Erreur de traitement d'un message du serveur, {consecutive} de suite sur {MessageDispatch.MaxConsecutiveErrors} permises : " +
            $"{MessageDispatch.Describe(ex)}{where}. Message ignoré, lecture continuée ; aucune action du bot tant qu'un message n'est pas bien lu.");
        StateChanged?.Invoke();
    }

    // Chien de garde : toutes les 5 s, vérifie que le serveur parle encore. Il signale, il ne reconnecte jamais.
    private static readonly TimeSpan WatchdogPeriod = TimeSpan.FromSeconds(5);
    private Timer? _watchdog;
    private int _muteSignaled;

    internal void CheckHealth(DateTimeOffset now)
    {
        var state = State;
        var silence = Clock.SilenceAt(now);
        var muted = state == ReaderState.Connecte && (silence is null || silence.Value > ServerClock.SilenceLimit);
        if (muted && Interlocked.Exchange(ref _muteSignaled, 1) == 0)
        {
            log.Alerte(Category, $"{TroubleAt(now)} : liaison gelée ou lecture bloquée. Aucune action du bot tant qu'il se tait. Pas de reconnexion automatique.");
            StateChanged?.Invoke();
        }
        else if (!muted && Volatile.Read(ref _muteSignaled) == 1 && Interlocked.Exchange(ref _muteSignaled, 0) == 1)
        {
            log.Info(Category, "Serveur de nouveau entendu : lecture reprise.");
            StateChanged?.Invoke();
        }
    }

    private void StartWatchdog()
    {
        StopWatchdog();
        _watchdog = new Timer(_ =>
        {
            try
            {
                CheckHealth(_utcNow());
            }
            catch (Exception ex)
            {
                log.Erreur(Category, $"Chien de garde : {MessageDispatch.Describe(ex)}");
            }
        }, null, WatchdogPeriod, WatchdogPeriod);
    }

    private void StopWatchdog()
    {
        Interlocked.Exchange(ref _watchdog, null)?.Dispose();
    }

    public async ValueTask DisposeAsync() => await DisconnectAsync("fermeture du bot");
}

public enum ReaderState
{
    Deconnecte,
    Connexion,
    Connecte,
    Perdu,
    Erreur,
}

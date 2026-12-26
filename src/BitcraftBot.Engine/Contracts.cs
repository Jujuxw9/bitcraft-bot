using BitcraftBot.Core.Logging;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Ce que le moteur voit du monde (spécification moteur.md, 3.1). L'application fournit l'adaptateur.
public interface IWorldView
{
    // Dernier instantané du serveur (null : pas encore lu).
    PlayerSnapshot? Snapshot { get; }

    // Santé du lecteur du serveur : null ou vide = sain, sinon la raison.
    string? Trouble { get; }

    // Horloge injectée : le moteur ne lit jamais l'heure du PC lui-même.
    DateTimeOffset Now { get; }

    // v0.5.9 : heure du serveur (pour comparer aux heures écrites par le serveur, ex. tas au sol). Par défaut : Now.
    DateTimeOffset ServerNow => Now;

    // Chariot sorti du joueur, null = aucun.
    CartInfo? Cart { get; }

    // D-139 : cargaison de la chèvre qui suit, assez près pour recevoir le butin (VehicleRule.WorldGoat). null = aucune : le chariot seul compte.
    CartInfo? Goat => null;

    // Le jeu a dit « inventory is full » depuis cette heure.
    bool InventoryFullSeen(DateTimeOffset since);

    // v0.5.11 (cycle, changement de zone) : ressources gardées en mémoire hors de la zone lue, et arbres abattus qui repoussent.
    IReadOnlyList<NearbyResource> Remembered => [];

    IReadOnlyList<(NearbyResource Resource, DateTime ReturnsAt)> Regrowing => [];

    // v0.5.12 (zones autour de la base) : relief gardé autour d'un point (PathCheck.FromChunks), null = inconnu.
    Func<int, int, (short Elevation, short Water)?>? TerrainAround(double east, double north, double radius) => null;
}

// Arrêt de sécurité des gestes (F8, M sans récolte…) : raison, ou null / vide s'il n'y en a pas.
public interface IActionGate
{
    string? SafetyHalt { get; }
}

// Ce que le moteur sait faire faire (3.2). Chaque savoir-faire s'arrête vite quand son jeton est annulé.
// Les savoir-faire des chantiers 5 à 7 (chariot, dépôt, fuite) s'ajouteront ici avec une implémentation par défaut,
// pour ne pas casser les adaptateurs existants.
public interface ISkills
{
    // Amène le personnage à portée de premier coup (adaptateur : trajet existant).
    Task<SkillResult> WalkNearAsync(NearbyResource resource, CancellationToken token);

    // Premier coup calculé existant. HitEntityId : ressource réellement frappée (un voisin est possible).
    Task<SkillResult> FirstHitAsync(NearbyResource resource, CancellationToken token);

    // Attente injectée (immédiate dans les tests). Lève OperationCanceledException si le jeton est annulé.
    Task WaitAsync(TimeSpan duration, CancellationToken token);

    // v0.5.8 (E-001) : clics au sol (« Move To Cursor ») pour se placer face à l'arbre, à bonne distance (arbre collé, derrière le
    // personnage ou sous l'interface). cart : position du chariot du joueur (tiré ou lâché). Par défaut : pas disponible.
    Task<SkillResult> RepositionAsync(NearbyResource resource, ServerPosition? cart, CancellationToken token) =>
        Task.FromResult(SkillResult.Failed("repositionnement pas disponible", canRetry: true));

    // v0.5.9 (E-002) : nom du geste encore en train de se dérouler côté application (null = aucun). Lu après un geste coupé
    // par son délai : un geste qui ne s'est pas arrêté est « figé » et la tâche s'arrête.
    string? BusyGesture => null;

    // 24/12 (pannes d'écran du simulateur) : raison pour laquelle l'écran refuse tout geste en ce moment (ScreenGate : écran mal lu,
    // carte restée ouverte, fenêtre…), null = permis. Ce temps-là ne compte pas dans le délai d'un geste (10 min au plus par geste).
    string? ScreenRefusal => null;

    // v0.5.9 (E-004) : demande un repas au repas automatique de la fenêtre (vrai aliment, jamais une potion, sans gaspiller).
    // Ok = repas fait (série finie ; la preuve, faim en hausse, est lue par le moteur) ; Failed réessayable = impossible, avec la
    // raison ; Failed NON réessayable = pas besoin (aucun aliment ne rentre dans le manque sans gaspiller).
    Task<SkillResult> EatAsync(CancellationToken token) =>
        Task.FromResult(SkillResult.Failed("repas pas disponible", canRetry: true));

    // v0.5.11 (cycle complet) : les savoir-faire du cycle. Chacun est fourni par un module (trajets, dépôt, chariot et chèvre) ;
    // par défaut : pas disponible, et le cycle s'arrête proprement en le disant.

    // Sort le chariot et la chèvre s'ils sont rangés, et vérifie sur le serveur qu'ils sont sortis près du personnage.
    Task<SkillResult> EnsureVehiclesOutAsync(CancellationToken token) =>
        Task.FromResult(SkillResult.Failed("sortie du chariot et de la chèvre pas disponible", canRetry: false));

    // Long trajet jusqu'au lieu demandé (chariot pris et lâché, chèvre qui suit, changement de zone : à la charge du module).
    // Ok = arrivé, lu sur le serveur.
    Task<SkillResult> TravelToAsync(TravelTarget target, CancellationToken token) =>
        Task.FromResult(SkillResult.Failed("long trajet pas disponible", canRetry: false));

    // Coins dangereux du moment : à contourner si possible par les marches sans TravelTarget.Avoid (retour à Riverwood, reprise du
    // chariot, dernier trajet en ville). Jamais un refus : sans autre chemin, la marche passe comme avant (LongTrip).
    void AvoidWhenPossible(Func<IReadOnlyList<AvoidSpot>> spots)
    {
    }

    // Dépôt à Riverwood : cargo (troncs) dans le Cargo Stockpile, le reste dans le Settlement Stash ; nourriture et outils
    // gardés dans le sac. Ok = dépôt prouvé sur le serveur (total avant = total après).
    Task<SkillResult> DepositAsync(CancellationToken token) =>
        Task.FromResult(SkillResult.Failed("dépôt pas disponible", canRetry: false));
}

// Endroit à contourner pendant un trajet.
public sealed record AvoidSpot(ServerPosition At, double Radius);

// v0.5.11 (cycle) : but d'un long trajet. Position null : le module connaît le lieu (Riverwood).
public sealed record TravelTarget(string Name, ServerPosition? Position)
{
    public static readonly TravelTarget Depot = new("Riverwood", null) { ParkAtStash = true };

    // Dépôt : le chariot n'est lâché qu'une fois assez près du Settlement Stash (LongTrip.ParkAsync).
    public bool ParkAtStash { get; init; }

    // Coins à ne pas traverser (rayon en cases de l'écran) : le chemin lui-même les contourne (LongTrip). Null : aucun.
    public IReadOnlyList<AvoidSpot>? Avoid { get; init; }

    // Arrivée plus précise que d'habitude (cases). Null : LongTripSettings.ArrivalCells.
    public double? Arrival { get; init; }
}

// v0.5.8 (E-001, D-134) : rapport d'essai écrit à la fin de chaque tâche (texte Markdown en français).
public interface ITrialReportSink
{
    void Write(string taskName, DateTimeOffset startedAt, string markdown);
}

public enum SkillOutcome
{
    Ok,
    Failed,
    Halted,
}

// Résultat d'un savoir-faire : réussi, raté (avec « peut-on réessayer »), ou arrêt de sécurité vu pendant le geste.
public sealed record SkillResult(SkillOutcome Outcome, string? Reason = null, bool CanRetry = false, ulong? HitEntityId = null)
{
    public bool IsOk => Outcome == SkillOutcome.Ok;

    // v0.5.9 (E-004) : échec qui dure (plus de nourriture, potion devant, repas automatique coupé), par opposition à un état
    // passager (pause après deux échecs, série pas finie). Seul un échec qui dure arrête la tâche AVANT la famine.
    public bool Lasting { get; init; }

    // 23/12 : dépôt refusé, et le serveur ne montre plus une seule case de cargo vide au stash : réessayer ne sert à rien.
    public bool StashFull { get; init; }

    // 24/12 : tronçon raté avant tout clic (personnage encore en marche, visée impossible, carte refusée) : rien ne prouve un
    // obstacle devant le personnage.
    public bool NotSent { get; init; }

    public static SkillResult Ok(ulong? hitEntityId = null) => new(SkillOutcome.Ok, HitEntityId: hitEntityId);

    public static SkillResult Failed(string reason, bool canRetry) => new(SkillOutcome.Failed, reason, canRetry);

    public static SkillResult Halted(string reason) => new(SkillOutcome.Halted, reason);
}

// Journal du moteur (catégorie « Moteur »). Messages en français.
public interface IEngineLog
{
    void Write(LogLevel level, string message);
}

// Adaptateur vers le journal de session de l'application.
public sealed class SessionEngineLog(SessionLog log) : IEngineLog
{
    public const string Category = "Moteur";

    public void Write(LogLevel level, string message) => log.Write(level, Category, message);
}

using BitcraftBot.Server.World;

namespace BitcraftBot.Engine.Deposit;

// Chantier 6 (21/12, Julien) : dépôt à Riverwood. Tout ce qui se range va dans le Settlement Stash de Julien (son inventaire
// personnel dans le bâtiment « Settlement Stash » de la colonie) ; nourriture et outils restent TOUJOURS dans le sac.
// Données du jeu (building_desc 985246037, vérifié le 21/12) : catégorie Bank, 64 cases d'objets + 16 cases de cargo
// (60 000 000 de volume chacune) : le stash accepte les troncs. Le « Cargo Stockpile » (cargo seulement) viendra plus tard :
// en cas de doute, tout va dans le stash (Julien, 21/12).
// Code serveur (inventory_helper.rs) : bâtiment à 2 cases au plus de son empreinte, véhicule à soi à 10 cases au plus.

// Où l'on dépose : le bâtiment et l'inventaire personnel du joueur dedans.
public sealed record StashSite(ulong BuildingId, ServerPosition Position, string Name = "Settlement Stash");

// D'où l'on prend : le sac (inventaire 0 du personnage) ou un véhicule à soi (chariot, chèvre).
public enum SourceKind
{
    Sac,
    Chariot,
    Chevre,
}

public sealed record DepositSource(SourceKind Kind, InventoryInfo Inventory)
{
    public string Label => Kind switch
    {
        SourceKind.Sac => "sac",
        SourceKind.Chariot => "chariot",
        _ => "chèvre",
    };
}

// Une pile à ranger : tel objet (ou cargo) de telle source, telle quantité.
// Keep (E-012) : quantité de cet objet à laisser dans la source ; 0 = tout ranger. Edible : aliment cueilli : le repas automatique
// peut en manger pendant le dépôt, ce n'est pas une perte.
public sealed record DepositMove(DepositSource Source, int ItemId, bool IsCargo, int Quantity, int Keep = 0, bool Edible = false);

// Dépôts de suite où la chèvre n'a pas pu être vidée (fenêtre cachée ou pas ouverte, chèvre partie), gardé entre deux dépôts.
// Le premier raté se réessaie ; ensuite le dépôt est accepté sans elle : une fenêtre mal placée ne finit pas la nuit.
public sealed class GoatDepositState
{
    public int Misses { get; set; }

    // Dépôts de suite où seul le sac n'a pas pu être vidé (véhicules vides). Même règle, tant qu'il lui reste de la place.
    public int BagMisses { get; set; }
}

// Ce que le dépôt voit du monde (l'application fournit l'adaptateur, comme IWorldView).
public interface IDepositWorld
{
    // Position du personnage, sacs au sol… (null : pas encore lu).
    PlayerSnapshot? Snapshot { get; }

    // Le Settlement Stash de Julien (null : pas trouvé). Voir SettlementStash.Pick.
    StashSite? Stash { get; }

    // Inventaire personnel de Julien dans le stash (null : pas lu, ou jamais ouvert : le jeu le crée à la première ouverture).
    InventoryInfo? StashInventory { get; }

    // Le sac et les véhicules à vider, relus à chaque appel.
    IReadOnlyList<DepositSource> Sources { get; }

    // Repas au stash (22/12) : poches du sac et du stash avec leur rang, vides comprises (null : pas lu).
    BagLayout? BagPockets => null;

    BagLayout? StashPockets => null;

    // Relecture du 22/12 : chariot sorti et chargé, tout près mais hors de portée du dépôt (M vers le stash a pu en éloigner le
    // personnage). Il n'est pas dans Sources : sans ce contrôle, le dépôt se croirait fini avec un chariot plein.
    bool LoadedCartOutOfReach => false;

    // Position du chariot sorti et chargé (null : aucun, ou pas lu).
    ServerPosition? LoadedCart => null;

    // Chèvre sortie et chargée, pas loin mais hors de portée du dépôt : elle suit le personnage, on l'attend un peu.
    bool LoadedGoatOutOfReach => false;
}

// Ce que le dépôt sait faire faire (gestes à l'écran, côté application). Chaque geste s'arrête vite si le jeton est annulé.
public interface IDepositSkills
{
    // Trajet jusqu'à « within » cases de la cible (module des trajets).
    Task<SkillResult> GoToAsync(ServerPosition target, double within, CancellationToken token);

    // Ramène le chariot près du personnage (module chariot et chèvre).
    Task<SkillResult> BringCartAsync(CancellationToken token) =>
        Task.FromResult(SkillResult.Failed("ramener le chariot : pas disponible", canRetry: false));

    // Ouvre le stash (clic sur le bâtiment, « Open Bank ») ; Ok = fenêtre du stash vue à l'écran.
    Task<SkillResult> OpenStashAsync(StashSite site, CancellationToken token);

    // Range UNE pile dans le stash ouvert (Maj + clic sur la pile dans la fenêtre du sac ou du véhicule). La preuve est lue par la tâche.
    Task<SkillResult> StoreAsync(DepositMove move, CancellationToken token);

    // Repas au stash : UN clic simple sur une pile de plats du stash ouvert, vers le sac. La preuve est lue par la tâche.
    Task<SkillResult> TakeMealAsync(MealTake take, CancellationToken token) =>
        Task.FromResult(SkillResult.Failed("reprendre un repas : pas disponible", canRetry: false));

    // Ferme les fenêtres ouvertes (Échap).
    Task<SkillResult> CloseAsync(CancellationToken token);
}

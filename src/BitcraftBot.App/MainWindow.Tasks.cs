using BitcraftBot.Core.Overlay;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// Journal des niveaux et des tâches (v0.3.19, demande de Julien) : d'après le serveur seulement (D-044).
// « [Métier] Forestry passe niveau 30 », « [Tâche] Début : récolte « Mature Oak Tree »… », « [Tâche] Fin : … ».
public partial class MainWindow
{
    private readonly TaskJournal _taskJournal = new();
    private PlayerSnapshot? _taskSnapshot;

    private void InitTaskJournal()
    {
        _taskJournal.SkillName = id => _gameData.Current?.Skills.GetValueOrDefault(id) ?? $"métier {id}";
        _taskJournal.ItemName = ItemName;
        _taskJournal.Subject = action => TargetResource(action)?.Name;
        _taskJournal.SkillOf = ActionSkill;
        _taskJournal.SkillAbilities = SkillAbilitiesOnBar;
    }

    // v0.4.31 : capacités spéciales de la première barre qui aident ce métier (pour le conseil de fin de tâche).
    private IReadOnlyList<(int Id, string Name)> SkillAbilitiesOnBar(int skill) =>
        _abilities is { } book && _taskSnapshot is { } s
            ? AbilityPlanner.Usable(s.ActionBar, book.Abilities).Where(x => x.Def.SkillId == skill).Select(x => (x.Def.Id, x.Def.Name)).ToList()
            : [];

    private string _vehiclesNoted = "";
    private readonly RecentGains _recentGains = new();
    private bool _overlayInventoryKnown;
    private (int Used, int Capacity) _overlayBag;
    private (int Used, int Capacity) _overlayVehicles;

    // Journal : une ligne quand les stockages du chariot ou de la monture apparaissent ou changent de nombre.
    private void NoteVehicles(IReadOnlyList<InventoryInfo> vehicles)
    {
        var key = string.Join(";", vehicles.Select(v => $"{v.Owner}:{v.Index}"));
        if (key == _vehiclesNoted)
        {
            return;
        }
        _vehiclesNoted = key;
        _log.Info("Inventaire", vehicles.Count == 0
            ? "Chariot et monture : aucun stockage lu (rangés, ou pas encore lus par le serveur)."
            : $"Chariot et monture : {vehicles.Select(v => v.Owner).Distinct().Count()} objet(s), {vehicles.Count} stockage(s), "
              + $"{vehicles.Sum(v => v.Stacks.Count)} case(s) pleine(s) sur {vehicles.Sum(v => v.PocketCount)} : comptés dans le bilan des récoltes.");
    }

    // Métier d'une récolte : celui de la ressource visée (extraction_recipe_desc). null si pas une récolte ou inconnu.
    private int? ActionSkill(ActionInfo action) => TargetResource(action) is { } r
        && _gameData.Current?.Extractions.GetValueOrDefault(r.ResourceId) is { } extraction ? extraction.SkillId : null;

    // Ressource visée par une récolte : d'après la cible de l'action, sinon le dernier coup donné.
    // Seulement pour une récolte (essai v0.3.19 : « DeployDeployable « Young Beech Tree » », faux).
    private NearbyResource? TargetResource(ActionInfo action)
    {
        var s = _taskSnapshot;
        if (action.Type != "Extract")
        {
            return null;
        }
        var target = action.Target ?? s?.LastExtract?.Target;
        return target is { } id && s is not null ? s.Resources.FirstOrDefault(r => r.EntityId == id) : null;
    }

    // Appelé toutes les 500 ms quand le serveur est lu. inventories : déjà calculés pour ce passage.
    private void TrackTasks(PlayerSnapshot s, IReadOnlyList<InventoryInfo> inventories, bool inventoriesKnown)
    {
        _taskSnapshot = s;
        // v0.4.41 (Julien, 29/11) : ses récoltes vont d'abord dans le chariot ; la chèvre a deux stockages de cargaison.
        // Le bilan compte donc le sac, la ceinture, le chariot et la monture.
        var vehicles = _serverReader?.VehicleInventories() ?? [];
        NoteVehicles(vehicles);
        var items = inventoriesKnown && s.EntityId is { } me
            ? inventories.Where(i => i.Owner == me).Concat(vehicles).SelectMany(i => i.Stacks).ToList()
            : null;
        WriteJournalEvents(_taskJournal.Update(new TaskInput(DateTime.Now, s.Skills, s.Action, items, s.Position, s.Abilities)));
        NoteOverlayInventory(s, inventories, inventoriesKnown, vehicles, items);
    }

    // Page « Inventaire » de l'overlay : remplissage du sac et des véhicules, derniers objets gagnés.
    private void NoteOverlayInventory(PlayerSnapshot s, IReadOnlyList<InventoryInfo> inventories, bool known,
        IReadOnlyList<InventoryInfo> vehicles, List<ItemStackInfo>? items)
    {
        if (!known || s.EntityId is not { } me || items is null)
        {
            _overlayInventoryKnown = false;
            _recentGains.Reset();
            return;
        }
        _overlayInventoryKnown = true;
        var mine = inventories.Where(i => i.Owner == me).ToList();
        _overlayBag = (mine.Sum(i => i.Stacks.Count), mine.Sum(i => i.PocketCount));
        _overlayVehicles = (vehicles.Sum(i => i.Stacks.Count), vehicles.Sum(i => i.PocketCount));
        var totals = new Dictionary<string, int>();
        foreach (var stack in items)
        {
            var name = ItemName(stack.ItemId, stack.IsCargo);
            totals[name] = totals.GetValueOrDefault(name) + stack.Quantity;
        }
        _recentGains.Update(totals);
    }

    // Liaison coupée : la tâche en cours est écrite telle quelle (sans le bilan des objets).
    private void FlushTasks()
    {
        if (_taskJournal.HasRunningTask)
        {
            WriteJournalEvents(_taskJournal.Flush(new TaskInput(DateTime.Now, null, null, null, null)));
        }
    }

    private void WriteJournalEvents(IReadOnlyList<JournalEvent> events)
    {
        foreach (var e in events)
        {
            _log.Info(e.Category, e.Message);
            if (e.Category == "Métier")
            {
                // Le bandeau « niveau gagné » du jeu recouvre la cible à l'écran quelques secondes.
                _hudLogger.NotifyLevelUp(DateTime.Now);
            }
        }
    }
}

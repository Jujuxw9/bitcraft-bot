using BitcraftBot.Core.Logging;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// v0.5.11 (cycle autonome, Julien 21/12) : chariot et chèvre.
// - Avant de couper : chariot sorti ET près de l'arbre, chèvre sortie ET près du joueur ; sinon les sortir / les amener.
// - Savoir quand tout est plein (sac, chariot, chèvre).
// - Départ : prendre le chariot (Maj+B). Arrivée : le lâcher (Maj+B). Vérifier que la chèvre suit.
// Tout se prouve par le serveur (deployable_state_v2, mounting_state, mobile_entity_state, inventaires). Aucune action
// envoyée au serveur : seulement des touches du jeu, par l'adaptateur de l'application.

// Ce que le module voit (l'application fournit l'adaptateur : Deployables.Read sur le cache du lecteur).
public interface IVehicleView
{
    // Déployables du joueur, sortis et rangés.
    IReadOnlyList<VehicleInfo> Vehicles { get; }

    // Réglage « remplir d'abord le véhicule » (player_settings_state). null : pas lu.
    bool? FillVehicleFirst { get; }

    // Relecture du 21/12 : positions des déployables (mobile_entity_state) et « tiré » (mounting_state) lisibles.
    // Faux (abonnement refusé ou pas encore lu) : aucune touche, sinon Maj+V / Maj+B pourraient ranger ou lâcher à tort.
    bool PositionsReadable => true;

    bool MountingReadable => true;
}

// Ce que le module fait faire. Touches (à débloquer dans GameKeys.Forbidden pour ces gestes seulement, D-137) :
// Maj+V sortir le chariot, Maj+B prendre / lâcher le chariot, 0 sortir la chèvre. « - » et « = » restent interdites.
// Par défaut : pas disponible (adaptateurs existants inchangés).
public interface IVehicleSkills
{
    Task<SkillResult> DeployCartAsync(CancellationToken token) => Unavailable("sortir le chariot");

    Task<SkillResult> DeployGoatAsync(CancellationToken token) => Unavailable("sortir la chèvre");

    // Maj+B : prend le chariot s'il est lâché à portée, le lâche s'il est tiré (même touche).
    Task<SkillResult> ToggleCartAsync(CancellationToken token) => Unavailable("prendre / lâcher le chariot");

    // Marche jusqu'à ce point (trajet court, adaptateur du trajet existant).
    Task<SkillResult> WalkToAsync(ServerPosition target, CancellationToken token) => Unavailable("marcher jusqu'au chariot");

    private static Task<SkillResult> Unavailable(string what) => Task.FromResult(SkillResult.Failed($"{what} : pas disponible", canRetry: false));
}

// Ce qui est plein. Full : il faut partir déposer.
public sealed record LoadState(bool Full, string Reason);

// Règles pures.
public static class VehicleRule
{
    // Le chariot doit être à moins de 5 unités d'écran du personnage pour que le butin y aille (même seuil que le premier coup,
    // MainWindow.FirstHit.CartReach ; serveur : 10 petites cases, fiche nuit/depot-sac-plein.md).
    // Relecture du 21/12 : 5 unités d'écran ≈ 15 petites cases, plus que la portée de dépôt du serveur (≈ 10, à vérifier :
    // parameters_desc.deposit_to_deployables_range). Le module ramène donc le chariot à moins de 3 unités (≈ 9 petites cases).
    public const double CartNear = 3;

    // La chèvre suit à quelques cases : au-delà de 6 unités d'écran, elle ne suit pas.
    public const double GoatNear = 6;

    // Délais des preuves serveur.
    public static readonly TimeSpan DeployProof = TimeSpan.FromSeconds(12);
    public static readonly TimeSpan HeldProof = TimeSpan.FromSeconds(6);
    public static readonly TimeSpan FollowProof = TimeSpan.FromSeconds(20);

    // Relecture du 22/12 : distance (petites cases du serveur) où Maj+B prend le chariot sans marcher avant. Dans le client,
    // Maj+B cherche son véhicule à 5 petites cases au plus et fait marcher le personnage jusqu'à lui tout seul.
    // Avant : 2, plus court que la marche la plus courte possible par la carte (2 à 3 cases de l'écran) : le chariot posé
    // entre les deux n'était jamais pris et le départ échouait. À vérifier en jeu.
    public const double BoardReach = 5;

    // Places essayées à côté du chariot avant Maj+B : à une case de l'écran (3 petites) du chariot, d'abord du côté opposé à la
    // chèvre, puis du côté du personnage, puis sur les deux côtés.
    public const double GrabSide = 3;

    // Raison de ne pas appuyer sur Maj+B (null = permis) : chariot hors de portée, ou un autre véhicule à soi plus proche (le client
    // prendrait celui-là : la chèvre serait montée).
    public static string? WhyNoBoard(IReadOnlyList<VehicleInfo> all, ServerPosition? me)
    {
        if (me is not { } here || Cart(all) is not { Deployed: true, Position: { } c })
        {
            return "position du personnage ou du chariot inconnue";
        }
        var d = c.DistanceTo(here);
        if (d > BoardReach)
        {
            return $"chariot à {d:0.0} petites cases, au-delà de la portée de Maj+B ({BoardReach:0})";
        }
        var closer = all.FirstOrDefault(v => v.Kind != VehicleKind.Cart && v is { Deployed: true, Position: { } p } && p.DistanceTo(here) <= d);
        return closer is null ? null
            : $"{(closer.Kind == VehicleKind.Goat ? "la chèvre" : "un autre véhicule")} est plus près que le chariot (Maj+B la prendrait)";
    }

    // Places à côté du chariot (voir GrabSide), la plus utile d'abord.
    public static IReadOnlyList<ServerPosition> GrabSpots(VehicleInfo cart, VehicleInfo? goat, ServerPosition? me)
    {
        if (cart.Position is not { } c)
        {
            return [];
        }
        (double X, double Z) Unit(double x, double z)
        {
            var l = Math.Sqrt(x * x + z * z);
            return l < 0.01 ? (1, 0) : (x / l, z / l);
        }
        var fromGoat = goat is { Deployed: true, Position: { } g } ? Unit(c.X - g.X, c.Z - g.Z) : (X: 0.0, Z: 0.0);
        var toMe = me is { } m ? Unit(m.X - c.X, m.Z - c.Z) : Unit(1, 0);
        var first = fromGoat is { X: 0, Z: 0 } ? toMe : fromGoat;
        var dirs = new[] { first, toMe, (X: -first.Z, Z: first.X), (X: first.Z, Z: -first.X) };
        return dirs.Distinct().Select(u => new ServerPosition(c.X + u.X * GrabSide, c.Z + u.Z * GrabSide)).ToList();
    }

    // Assemblage du 21/12 (IWorldView.Cart de l'application) : le chariot SORTI lu par ce module ; sinon l'ancienne lecture
    // (Carts.Read), sauf si elle a pris la chèvre (elle prend le déployable à cargaison le plus proche).
    public static CartInfo? WorldCart(IReadOnlyList<VehicleInfo> all, CartInfo? old)
    {
        if (Cart(all) is { Deployed: true, Position: not null, Cargo: { } cargo })
        {
            return cargo;
        }
        return old is not null && all.Any(v => v.EntityId == old.EntityId && v.Kind == VehicleKind.Goat) ? null : old;
    }

    public static string Describe(IReadOnlyList<VehicleInfo> all) =>
        all.Count == 0 ? "aucun déployable lu" : string.Join(" ; ", all.Select(v => v.Text));

    public static VehicleInfo? Cart(IReadOnlyList<VehicleInfo> all) => Pick(all, VehicleKind.Cart);

    public static VehicleInfo? Goat(IReadOnlyList<VehicleInfo> all) => Pick(all, VehicleKind.Goat);

    // Le sorti d'abord (un seul de chaque, vault_state.rs : « 1 deployable of a type per player »).
    private static VehicleInfo? Pick(IReadOnlyList<VehicleInfo> all, VehicleKind kind) =>
        all.Where(v => v.Kind == kind).OrderByDescending(v => v.Deployed).FirstOrDefault();

    public static bool IsNear(VehicleInfo? v, ServerPosition? at, double reach) =>
        v is { Deployed: true, Position: { } p } && at is { } a && p.ScreenDistanceTo(a) <= reach;

    // Tout est plein ?
    // - Le surplus tombe au sol (OverflowWatch, dropped_inventory_state) : plein, toujours (vrai signal du serveur).
    // - Sinon, chaque véhicule sorti à cargaison est plein (CartRule) :
    //   réglage « véhicule d'abord » éteint (défaut du jeu) → le sac s'est rempli AVANT → plein ;
    //   réglage allumé ou inconnu → le sac a peut-être encore de la place : on continue jusqu'au surplus au sol.
    public static LoadState Load(IReadOnlyList<VehicleInfo> all, IReadOnlySet<int> learned, bool overflowSeen, bool? fillVehicleFirst, bool inventoryFullSeen = false)
    {
        if (overflowSeen)
        {
            return new(true, "tout est plein : du butin tombe au sol");
        }
        var holders = all.Where(v => v.Deployed && v.Cargo is not null && v.Kind != VehicleKind.Unknown).ToList();
        if (holders.Count == 0)
        {
            return new(inventoryFullSeen, inventoryFullSeen ? "sac plein (le jeu a dit « inventory is full »)" : "aucun véhicule à cargaison sorti");
        }
        var full = holders.Where(v => CartRule.Room(v.Cargo, learned) == CartRoom.Full).ToList();
        var text = string.Join(", ", holders.Select(v => $"{v.KindText} {v.Cargo!.CargoText}"));
        if (full.Count < holders.Count)
        {
            return new(false, $"place restante ({text})");
        }
        if (fillVehicleFirst == false)
        {
            return new(true, $"tout est plein : sac rempli d'abord, puis {text}");
        }
        if (inventoryFullSeen)
        {
            return new(true, $"tout est plein : {text} et le jeu a dit « inventory is full »");
        }
        return new(false, $"véhicules pleins ({text}), le sac peut encore prendre (réglage « véhicule d'abord » {(fillVehicleFirst == true ? "allumé" : "pas lu")})");
    }
}

// Le module, sans TaskContext : l'adaptateur ISkills de l'application le crée une fois et appelle ses méthodes depuis
// EnsureVehiclesOutAsync (cycle) et depuis le module des trajets (prendre / lâcher le chariot, la chèvre suit).
// Fin : Ok seulement si c'est prouvé sur le serveur ; Halted si un geste a vu un arrêt de sécurité ; Failed(raison, canRetry).
// Le jeton annulé lève OperationCanceledException (le cycle le traite comme les autres gestes).
public sealed class VehicleKeeper(IVehicleView view, IVehicleSkills skills, Func<ServerPosition?> me,
    Func<TimeSpan, CancellationToken, Task> wait, Func<DateTimeOffset> now, Action<LogLevel, string> log)
{
    public static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(250);

    // Une chèvre absente ou qui ne suit pas fait échouer EnsureVehiclesOutAsync seulement si ce réglage est vrai.
    // Défaut faux : la coupe continue sans elle (le chariot suffit), c'est écrit au journal.
    public bool RequireGoat { get; init; }

    // Compteur pour le rapport : fois où la chèvre manquait ou ne suivait pas.
    public int GoatMisses { get; private set; }

    // Dernier état lu, en une ligne (journal, rapport d'essai).
    public string Describe() => VehicleRule.Describe(view.Vehicles);

    // Savoir-faire du cycle (ISkills.EnsureVehiclesOutAsync) : chariot sorti près du personnage (lâché s'il était tiré,
    // ramené s'il était loin), chèvre sortie et qui suit.
    public async Task<SkillResult> EnsureVehiclesOutAsync(CancellationToken token)
    {
        log(LogLevel.Info, $"Déployables : {Describe()} ; réglage « véhicule d'abord » : {Fill()}.");
        var cart = await EnsureCartNearAsync(token).ConfigureAwait(false);
        if (!cart.IsOk)
        {
            return cart;
        }
        var goat = await EnsureGoatNearAsync(token).ConfigureAwait(false);
        if (!goat.IsOk)
        {
            GoatMisses++;
            if (RequireGoat || goat.Outcome == SkillOutcome.Halted)
            {
                return goat;
            }
            log(LogLevel.Alerte, $"Chèvre : {goat.Reason} ; la coupe continue sans elle.");
        }
        log(LogLevel.Info, $"Prêt à couper : {Describe()}.");
        return SkillResult.Ok();
    }

    public async Task<SkillResult> EnsureCartNearAsync(CancellationToken token)
    {
        if (Unreadable() is { } no)
        {
            return no;
        }
        var cart = VehicleRule.Cart(view.Vehicles);
        if (cart is null || !cart.Deployed)
        {
            log(LogLevel.Info, cart is null ? "Aucun chariot lu : Maj+V pour en sortir un." : "Chariot rangé : Maj+V pour le sortir.");
            var r = await skills.DeployCartAsync(token).ConfigureAwait(false);
            if (!r.IsOk)
            {
                return r;
            }
            if (!await ProveAsync(() => VehicleRule.Cart(view.Vehicles) is { Deployed: true, Position: not null }, VehicleRule.DeployProof, token).ConfigureAwait(false))
            {
                return SkillResult.Failed($"chariot pas sorti {VehicleRule.DeployProof.TotalSeconds:0} s après Maj+V (serveur)", canRetry: true);
            }
            cart = VehicleRule.Cart(view.Vehicles)!;
            log(LogLevel.Info, $"Chariot sorti : {cart.Text}.");
        }
        if (cart.Held)
        {
            return await DropCartAsync(token).ConfigureAwait(false);
        }
        var here = me();
        if (VehicleRule.IsNear(cart, here, VehicleRule.CartNear))
        {
            return SkillResult.Ok();
        }
        if (cart.Position is null || here is not { } spot)
        {
            return SkillResult.Failed("position du chariot ou du personnage pas lue", canRetry: true);
        }
        log(LogLevel.Info, $"Chariot à {cart.Position.Value.ScreenDistanceTo(spot):0.0} de toi : je vais le chercher et je reviens ici ({spot.ScreenText}).");
        var take = await TakeCartAsync(token).ConfigureAwait(false);
        if (!take.IsOk)
        {
            return take;
        }
        var back = await skills.WalkToAsync(spot, token).ConfigureAwait(false);
        if (!back.IsOk)
        {
            return back;
        }
        var drop = await DropCartAsync(token).ConfigureAwait(false);
        if (!drop.IsOk)
        {
            return drop;
        }
        return VehicleRule.IsNear(VehicleRule.Cart(view.Vehicles), me(), VehicleRule.CartNear)
            ? SkillResult.Ok()
            : SkillResult.Failed("chariot ramené mais encore loin du personnage (serveur)", canRetry: true);
    }

    // Chèvre rangée : touche 0, une seule fois. Sortie : on attend qu'elle suive, sans retoucher 0 (0 sur une chèvre sortie
    // pourrait la ranger : à vérifier en jeu).
    public async Task<SkillResult> EnsureGoatNearAsync(CancellationToken token)
    {
        if (Unreadable() is { } no)
        {
            return no;
        }
        var goat = VehicleRule.Goat(view.Vehicles);
        if (goat is null)
        {
            return SkillResult.Failed("aucune chèvre lue sur le serveur (son modèle est à apprendre : voir « Déployables » au journal)", canRetry: false);
        }
        if (!goat.Deployed)
        {
            log(LogLevel.Info, "Chèvre rangée : touche 0 pour la sortir.");
            var r = await skills.DeployGoatAsync(token).ConfigureAwait(false);
            if (!r.IsOk)
            {
                return r;
            }
            if (!await ProveAsync(() => VehicleRule.Goat(view.Vehicles) is { Deployed: true }, VehicleRule.DeployProof, token).ConfigureAwait(false))
            {
                return SkillResult.Failed($"chèvre pas sortie {VehicleRule.DeployProof.TotalSeconds:0} s après la touche 0 (serveur)", canRetry: true);
            }
            log(LogLevel.Info, $"Chèvre sortie : {VehicleRule.Goat(view.Vehicles)!.Text}.");
        }
        return await GoatFollowsAsync(token).ConfigureAwait(false);
    }

    // La chèvre suit : sortie et à moins de GoatNear du personnage dans les 20 s (serveur).
    public async Task<SkillResult> GoatFollowsAsync(CancellationToken token)
    {
        if (VehicleRule.Goat(view.Vehicles) is not { Deployed: true })
        {
            return SkillResult.Failed("chèvre pas sortie", canRetry: false);
        }
        if (await ProveAsync(() => VehicleRule.IsNear(VehicleRule.Goat(view.Vehicles), me(), VehicleRule.GoatNear), VehicleRule.FollowProof, token).ConfigureAwait(false))
        {
            return SkillResult.Ok();
        }
        var g = VehicleRule.Goat(view.Vehicles);
        var auto = g?.AutoFollow == false ? " (« suivre » est éteint sur la chèvre)" : "";
        return SkillResult.Failed($"la chèvre ne suit pas{auto} : {g?.Text}", canRetry: true);
    }

    // Prendre le chariot (départ) : marcher jusqu'à lui s'il est hors de portée de Maj+B, Maj+B, preuve : tiré (mounting_state).
    public async Task<SkillResult> TakeCartAsync(CancellationToken token)
    {
        if (Unreadable() is { } no)
        {
            return no;
        }
        var cart = VehicleRule.Cart(view.Vehicles);
        if (cart is not { Deployed: true })
        {
            return SkillResult.Failed("pas de chariot sorti à prendre", canRetry: false);
        }
        if (cart.Held)
        {
            return SkillResult.Ok();
        }
        double? Away() => VehicleRule.Cart(view.Vehicles)?.Position is { } at && me() is { } here ? at.DistanceTo(here) : null;
        // Essai du 22/12 (v0.5.20) : marche vers la case du chariot refusée (le chariot et les ressources couvrent le sol), puis
        // Maj+B à 8 petites cases : rien. Le client (Player.QuickBoardDeployable) prend le véhicule à soi LE PLUS PROCHE à portée
        // (ParametersDesc.QuickBoardRange) : la chèvre sortie sous le personnage passe avant le chariot. Le bot marche donc à côté
        // du chariot, du côté opposé à la chèvre, et n'appuie que si le chariot est à portée ET le plus proche de ses véhicules.
        var spots = VehicleRule.GrabSpots(cart, VehicleRule.Goat(view.Vehicles), me());
        for (var i = 0; i < spots.Count && VehicleRule.WhyNoBoard(view.Vehicles, me()) is not null; i++)
        {
            var walk = await skills.WalkToAsync(spots[i], token).ConfigureAwait(false);
            if (walk.Outcome == SkillOutcome.Halted)
            {
                return walk;
            }
            if (!walk.IsOk)
            {
                log(LogLevel.Info, $"Marche à côté du chariot pas finie ({walk.Reason}) : autre côté du chariot.");
            }
        }
        if (VehicleRule.WhyNoBoard(view.Vehicles, me()) is { } notNow)
        {
            return SkillResult.Failed($"{notNow} : pas de Maj+B", canRetry: true);
        }
        var r = await skills.ToggleCartAsync(token).ConfigureAwait(false);
        if (!r.IsOk)
        {
            return r;
        }
        if (!await ProveAsync(() => VehicleRule.Cart(view.Vehicles)?.Held == true, VehicleRule.HeldProof, token).ConfigureAwait(false))
        {
            return SkillResult.Failed("chariot pas pris après Maj+B (le serveur ne le montre pas tiré)", canRetry: true);
        }
        log(LogLevel.Info, "Chariot pris.");
        return SkillResult.Ok();
    }

    // Lâcher le chariot (arrivée, ou à l'arbre) : Maj+B, preuve : plus tiré.
    public async Task<SkillResult> DropCartAsync(CancellationToken token)
    {
        if (Unreadable() is { } no)
        {
            return no;
        }
        if (VehicleRule.Cart(view.Vehicles)?.Held != true)
        {
            return SkillResult.Ok();
        }
        var r = await skills.ToggleCartAsync(token).ConfigureAwait(false);
        if (!r.IsOk)
        {
            return r;
        }
        if (!await ProveAsync(() => VehicleRule.Cart(view.Vehicles)?.Held != true, VehicleRule.HeldProof, token).ConfigureAwait(false))
        {
            return SkillResult.Failed("chariot pas lâché après Maj+B (le serveur le montre encore tiré)", canRetry: true);
        }
        log(LogLevel.Info, "Chariot lâché.");
        return SkillResult.Ok();
    }

    // Tout est plein (sac, chariot, chèvre) ? learned : cargaisons vues entrer (CartRule) ; overflowSeen : butin tombé au sol.
    public LoadState Load(IReadOnlySet<int> learned, bool overflowSeen, bool inventoryFullSeen = false) =>
        VehicleRule.Load(view.Vehicles, learned, overflowSeen, view.FillVehicleFirst, inventoryFullSeen);

    // Le vrai chariot (pas la chèvre) pour IWorldView.Cart : Carts.Read prend le déployable à cargaison le plus proche,
    // qui peut être la chèvre.
    // Assemblage du 21/12 : seulement le chariot SORTI. Rangé, sa ligne deployable_state_v2 et son inventaire restent lus
    // (position inconnue) : le rendre ici ferait croire à un chariot sorti, posé en (0, 0).
    public CartInfo? CartCargo => VehicleRule.Cart(view.Vehicles) is { Deployed: true, Position: not null } cart ? cart.Cargo : null;

    private SkillResult? Unreadable() =>
        !view.PositionsReadable ? SkillResult.Failed("positions du chariot et de la chèvre pas lisibles sur le serveur : aucune touche", canRetry: true)
        : !view.MountingReadable ? SkillResult.Failed("état « tiré » du chariot pas lisible sur le serveur : Maj+B pas tentée", canRetry: false)
        : null;

    private string Fill() => view.FillVehicleFirst switch
    {
        true => "allumé",
        false => "éteint (le sac se remplit avant les véhicules)",
        null => "pas lu",
    };

    private async Task<bool> ProveAsync(Func<bool> proof, TimeSpan timeout, CancellationToken token)
    {
        var deadline = now() + timeout;
        while (true)
        {
            if (proof())
            {
                return true;
            }
            if (now() >= deadline)
            {
                return false;
            }
            await wait(Poll, token).ConfigureAwait(false);
        }
    }
}

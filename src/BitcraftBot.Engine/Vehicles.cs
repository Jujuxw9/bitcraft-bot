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
    // Déjà sorti, la même touche le range : whyNot, comme ci-dessous.
    Task<SkillResult> DeployCartAsync(Func<string?> whyNot, CancellationToken token) => Unavailable("sortir le chariot");

    Task<SkillResult> DeployGoatAsync(CancellationToken token) => Unavailable("sortir la chèvre");

    // whyNot : dernier contrôle, à refaire JUSTE AVANT la touche (raison = pas envoyée) ; le geste a pu attendre jusqu'à une minute.
    // Ok : touche envoyée, ou peut-être envoyée ; Failed : pas envoyée.
    // 0 sur la chèvre sortie : la range. Seulement VIDE (chargée, le jeu demande confirmation et ses troncs tombent au sol).
    Task<SkillResult> StoreGoatAsync(Func<string?> whyNot, CancellationToken token) => Unavailable("ranger la chèvre");

    // Maj+V sur le chariot sorti : le range. Seulement VIDE, même raison. Il se range dans le coffre, où que soit le personnage ensuite.
    Task<SkillResult> StoreCartAsync(Func<string?> whyNot, CancellationToken token) => Unavailable("ranger le chariot");

    // Maj+B : prend le chariot s'il est lâché à portée, le lâche s'il est tiré (même touche).
    Task<SkillResult> ToggleCartAsync(Func<string?> whyNot, CancellationToken token) => Unavailable("prendre / lâcher le chariot");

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
    // Lâcher : plus long. Sans preuve, une 2e Maj+B trop tôt monterait le véhicule le plus proche.
    public static readonly TimeSpan DropProof = TimeSpan.FromSeconds(15);
    // Pendant un danger : une touche et sa preuve, pas plus.
    public static readonly TimeSpan QuickMax = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan FollowProof = TimeSpan.FromSeconds(20);

    // Relecture du 22/12 : distance (petites cases du serveur) où Maj+B prend le chariot sans marcher avant. Dans le client,
    // Maj+B cherche son véhicule à 5 petites cases au plus et fait marcher le personnage jusqu'à lui tout seul.
    // Avant : 2, plus court que la marche la plus courte possible par la carte (2 à 3 cases de l'écran) : le chariot posé
    // entre les deux n'était jamais pris et le départ échouait. À vérifier en jeu.
    // Valeur du jeu : 5 (parameters_desc.quick_board_range), en distance hexagonale (HexDistanceTo) ; un peu moins, par marge.
    public const double BoardReach = 4.5;

    // Places essayées à côté du chariot avant Maj+B : à une petite case du chariot (la chèvre qui suit s'arrête à 2 : il est alors le
    // plus proche, marge comprise), d'abord du côté opposé à la chèvre, puis du côté du personnage, puis sur les deux côtés.
    public const double GrabSide = 1;
    // Déjà à côté, chèvre plus proche : un pas de moins d'une case ne se marche pas. Le personnage s'éloigne d'abord d'autant (petites
    // cases), puis revient : la chèvre reste en arrière.
    public const double GrabAway = 7.5;
    // Le chariot ressorti par Maj+V arrive sur la case du personnage : chèvre plus près que cela, on s'en écarte avant.
    public const double FeetClear = 1.5;
    public const int FreshTries = 3;
    // Essai du 27/12 (v0.5.33) : le seul pas essayé, vers l'est, butait sur une marche du terrain ; le chariot sortait quand même, sur la
    // même case que la chèvre, et Maj+B ne pouvait plus choisir. Pas pour s'écarter d'elle, l'un après l'autre : direction (degrés),
    // longueur (petites cases). Un pas d'une case suffit : elle ne bouge pas avant 3 petites cases et s'arrête à 2.
    public static readonly IReadOnlyList<(double Turn, double Length)> ClearSteps = [(0, GrabAway), (120, GrabAway), (240, 4.5), (60, 4.5)];
    // Tours « marcher à côté, attendre la chèvre, revérifier » avant d'abandonner (réessayable).
    public const int GrabTries = 4;
    public static readonly TimeSpan GoatSettle = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan GoatSettleMax = TimeSpan.FromSeconds(4);
    // Marge exigée entre le chariot et la chèvre (positions lues sur le serveur, un peu en retard sur l'écran).
    public const double BoardMargin = 0.5;

    // Raison de ne pas appuyer sur Maj+B (null = permis) : chariot hors de portée, ou un autre véhicule à soi plus proche. Le client
    // (Player.QuickBoardDeployable) prend le véhicule à soi le plus proche ayant une place, à 5 cases hexagonales au plus : la
    // chèvre compte (vu le 22/12 : le premier Maj+B l'a montée, le deuxième en est descendu).
    public static string? WhyNoBoard(IReadOnlyList<VehicleInfo> all, ServerPosition? me)
    {
        if (me is not { } here || Cart(all) is not { Deployed: true, Position: { } c })
        {
            return "position du personnage ou du chariot inconnue";
        }
        var d = c.HexDistanceTo(here);
        if (d > BoardReach)
        {
            return $"chariot à {d:0.0} petites cases, au-delà de la portée de Maj+B ({BoardReach:0.0})";
        }
        // Un véhicule sorti dont la position n'est pas lue pourrait être le plus proche pour le client : pas de touche.
        if (all.Any(v => v.Kind != VehicleKind.Cart && v.CanBoard && (v is { Deployed: true, Position: null }
            // Une chèvre sortie dont la position manque peut être sous le personnage. Un autre véhicule resté ailleurs (radeau) : non.
            || v is { Kind: VehicleKind.Goat, Elsewhere: true })))
        {
            return "un véhicule sorti sans position lue (la chèvre ?)";
        }
        return Closer(all, here) is not { } closer ? null
            : $"{(closer.Kind == VehicleKind.Goat ? "la chèvre" : "un autre véhicule")} est à {closer.Position!.Value.HexDistanceTo(here):0.0} petites cases, "
                + $"le chariot à {d:0.0} (Maj+B prend le plus proche)";
    }

    // Le véhicule à soi, autre que le chariot, que Maj+B prendrait à sa place (le plus proche, marge comprise). null : aucun.
    public static VehicleInfo? Closer(IReadOnlyList<VehicleInfo> all, ServerPosition? me)
    {
        if (me is not { } here || Cart(all) is not { Deployed: true, Position: { } c })
        {
            return null;
        }
        var limit = c.HexDistanceTo(here) + BoardMargin;
        return all.Where(v => v.Kind != VehicleKind.Cart && v is { CanBoard: true, Deployed: true, Position: { } p } && p.HexDistanceTo(here) <= limit)
            .MinBy(v => v.Position!.Value.HexDistanceTo(here));
    }

    // Raison de ne pas appuyer sur Maj+V (null = permis) : cette touche ne sort que le véhicule par défaut du coffre, et range
    // celui-ci s'il est déjà sorti. Pas lu : permis, comme avant.
    // goatCollectible : sert quand aucun chariot n'est lu.
    public static string? WhyNoDeploy(int? defaultCollectible, int? cartCollectible, int? goatCollectible = null) =>
        defaultCollectible is not { } d || (d != 0 && (cartCollectible is { } c ? d == c : d != goatCollectible)) ? null
        : d == 0 ? "aucun véhicule par défaut dans le jeu : choisir le chariot dans le coffre (Vault)"
        : "le véhicule par défaut du jeu n'est pas le chariot (Maj+V sortirait ou rangerait l'autre) : le changer dans le coffre (Vault)";

    // La chèvre que les trajets attendent : sortie, et « suivre » pas éteint. Éteint, elle reste sur place : l'attendre ferait
    // échouer chaque trajet.
    public static VehicleInfo? Follower(IReadOnlyList<VehicleInfo> all) =>
        Goat(all) is { Deployed: true, Position: not null, AutoFollow: not false } g ? g : null;

    // Vide d'après le serveur (inventaire lu) : le jeu la range sans question. Pas lu ou chargée : non.
    public static bool IsEmpty(VehicleInfo v) => v.Cargo is { CargoTotal: > 0, CargoUsed: 0, ProvenEmpty: true };

    // La touche 0 ne range la chèvre que tout près : à plus de 100 petites cases, le jeu ouvre « Recover » ; entre les deux, il y marche
    // seul, sans nos contrôles de trajet. Plus loin que StoreReach, elle ne gêne pas Maj+B : on la laisse.
    public const double StoreReach = 10;

    public static bool CanStore(VehicleInfo goat, ServerPosition? me) =>
        goat.Position is { } p && me is { } here && p.HexDistanceTo(here) <= StoreReach;

    // Raison de ne pas sortir le chariot par Maj+V (null = permis). Déjà sorti (preuve en retard) : la touche le rangerait.
    public static string? WhyNoCartDeploy(IReadOnlyList<VehicleInfo> all) =>
        all.Any(v => v.Held) ? "monté sur un véhicule" : Cart(all) is { Deployed: true } or { Elsewhere: true } ? "chariot déjà sorti" : null;

    // Chèvre qui suit, à portée du butin des arbres d'à côté : sa cargaison compte avec celle du chariot (IWorldView.Goat).
    public static CartInfo? WorldGoat(IReadOnlyList<VehicleInfo> all, ServerPosition? me) =>
        Follower(all) is { Position: { } p } goat && me is { } here && p.HexDistanceTo(here) <= LootReach && goat.Cargo is { Slots.Count: > 0 } cargo ? cargo : null;

    // Raison de ne pas ranger le chariot par Maj+V (null = permis) : tiré, pas prouvé vide (son contenu tomberait au sol) ou trop loin.
    public static string? WhyNoCartStore(IReadOnlyList<VehicleInfo> all, ServerPosition? me) =>
        Cart(all) is not { Deployed: true, Position: { } p } cart || me is not { } here ? "chariot pas sorti ou position inconnue"
        : cart.Held ? "chariot tiré"
        : !IsEmpty(cart) ? "chariot pas prouvé vide"
        : p.HexDistanceTo(here) > StoreReach ? $"chariot à {p.HexDistanceTo(here):0.0} petites cases"
        : null;

    // Place à GrabAway du véhicule ou du point « from », dans la direction du personnage tournée de « turn » degrés.
    public static ServerPosition StepAway(ServerPosition from, ServerPosition me, double turn, double length = GrabAway)
    {
        var (dx, dz) = (me.X - from.X, me.Z - from.Z);
        var angle = (Math.Sqrt(dx * dx + dz * dz) < 0.01 ? 0 : Math.Atan2(dz, dx)) + turn * Math.PI / 180;
        return new ServerPosition(from.X + length * Math.Cos(angle), from.Z + length * Math.Sin(angle));
    }

    // Chèvre sortie trop près du personnage pour ressortir le chariot à ses pieds.
    public static bool GoatAtFeet(IReadOnlyList<VehicleInfo> all, ServerPosition? me) =>
        me is { } here && Goat(all) is { Deployed: true, Position: { } g } && g.HexDistanceTo(here) < FeetClear;

    // Nuit simulée « toutes » dur 74015 (25/12) : chariot lâché au bord d'une végétation absente du relief, personnage de l'autre côté.
    // Chaque marche droite vers une place à côté du chariot butait dans la végétation (113 fois dans la nuit). Après DetourAfter marches ratées,
    // le personnage tourne autour du chariot à GrabAway, par pas de DetourTurn degrés (corde de 2,5 cases : clic au sol), et revient
    // vers la place la plus proche de lui. Un pas raté : l'autre sens. DetourSteps tours au plus, en plus des GrabTries tours.
    public const double DetourTurn = 60;
    public const int DetourSteps = 6;
    // Marches ratées vers les places à côté du chariot avant le détour : deux, comptées sur toute la prise (une seule est souvent un
    // clic au sol perdu ; avec 1, cinq nuits simulées changeaient sans raison).
    public const int DetourAfter = 2;

    // Angle (radians) du point « at » vu du chariot.
    public static double AngleAround(ServerPosition cart, ServerPosition at) =>
        Math.Sqrt((at.X - cart.X) * (at.X - cart.X) + (at.Z - cart.Z) * (at.Z - cart.Z)) < 0.01 ? 0 : Math.Atan2(at.Z - cart.Z, at.X - cart.X);

    // Point à GrabAway du chariot, à l'angle « start » (radians) tourné de « turn » degrés.
    public static ServerPosition Around(ServerPosition cart, double start, double turn)
    {
        var a = start + turn * Math.PI / 180;
        return new ServerPosition(cart.X + GrabAway * Math.Cos(a), cart.Z + GrabAway * Math.Sin(a));
    }

    // Place à côté du chariot la plus proche du personnage (après un détour, celle de son côté).
    public static ServerPosition? NearestSpot(IReadOnlyList<ServerPosition> spots, ServerPosition? me) =>
        spots.Count == 0 ? null : me is { } m ? spots.MinBy(s => s.DistanceTo(m)) : spots[0];

    // Le butin entre dans un véhicule à 15 petites cases au plus de la ressource (parameters_desc.deposit_to_deployables_range).
    public const double LootReach = 15;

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
    public static LoadState Load(IReadOnlyList<VehicleInfo> all, IReadOnlySet<int> learned, bool overflowSeen, bool? fillVehicleFirst, bool inventoryFullSeen = false,
        ServerPosition? me = null)
    {
        if (overflowSeen)
        {
            return new(true, "tout est plein : du butin tombe au sol");
        }
        var holders = all.Where(v => v.Deployed && v.Cargo is not null && v.Kind != VehicleKind.Unknown
            // Une chèvre restée au loin ne reçoit rien : sa place ne compte pas.
            && !(v.Kind == VehicleKind.Goat && v.Position is { } p && me is { } here && p.DistanceTo(here) > LootReach)).ToList();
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

    // Réglage « Sortir la chèvre » (allumé par défaut, Julien 23/12 : elle stocke du bois, toujours sortie et qui suit).
    // Allumé : le chariot reste TIRÉ pendant la coupe (le jeu le permet), donc pas de Maj+B chèvre chargée à côté.
    // Éteint : elle reste rangée, le chariot est lâché près des arbres ; sortie et vide au départ, elle est rangée.
    public Func<bool> UseGoat { get; init; } = () => true;

    // Compteur pour le rapport : fois où la chèvre manquait ou ne suivait pas.
    public int GoatMisses { get; private set; }

    // Dernier état lu, en une ligne (journal, rapport d'essai).
    public string Describe() => VehicleRule.Describe(view.Vehicles);

    // Savoir-faire du cycle (ISkills.EnsureVehiclesOutAsync). Avec la chèvre : elle sortie et qui suit, chariot tiré. Sans elle :
    // chariot sorti près du personnage (lâché s'il était tiré, ramené s'il était loin).
    public async Task<SkillResult> EnsureVehiclesOutAsync(CancellationToken token)
    {
        log(LogLevel.Info, $"Déployables : {Describe()} ; réglage « véhicule d'abord » : {Fill()}.");
        var cannotFollow = VehicleRule.Goat(view.Vehicles) is { AutoFollow: false };
        if (UseGoat() && cannotFollow)
        {
            GoatMisses++;
            log(LogLevel.Alerte, "Chèvre : « Auto-Follow » est éteint, elle resterait sur place au premier trajet : la nuit se fait sans elle (à allumer dans le jeu : menu de la chèvre, « Enable Auto-Follow »).");
        }
        if (!UseGoat() || cannotFollow)
        {
            return await EnsureCartAloneAsync(token).ConfigureAwait(false);
        }
        return await EnsureConvoyAsync(token).ConfigureAwait(false);
    }

    // Essai du 24/12 : F3 avec un chariot déjà chargé, la chèvre restait rangée jusqu'au dépôt ; Julien la veut toujours dehors. Chariot
    // chargé, il ne peut pas être ressorti aux pieds du personnage : le bot s'écarte et revient à côté de lui, la chèvre reste derrière
    // (TakeCartAsync). Sans risque : rangée, elle est vide ; si elle gêne encore, elle est rangée de nouveau et rien ne tombe.
    // LoadedTries essais par LoadedRetry (une touche peut se perdre), un seul si elle a gêné. Chariot plein : le dépôt vient, elle sortira là-bas.
    public static readonly TimeSpan LoadedRetry = TimeSpan.FromMinutes(30);
    public const int LoadedTries = 2;
    private DateTimeOffset? _loadedTryAt;
    private int _loadedTries;

    // Raison d'attendre le dépôt, chariot chargé (null : la sortir maintenant).
    private string? WhyGoatWaits(VehicleInfo cart)
    {
        if (_goatBlocks)
        {
            return "elle empêchait de prendre le chariot";
        }
        if (cart.Cargo is not { CargoFree: > 0 })
        {
            return cart.Cargo is null ? "cargaison du chariot pas lue" : "chariot plein";
        }
        if (_loadedTryAt is not { } at || now() - at >= LoadedRetry)
        {
            (_loadedTryAt, _loadedTries) = (now(), 0);
        }
        return ++_loadedTries > LoadedTries ? "déjà essayé avec ce chargement" : null;
    }

    // Chèvre dehors et qui suit, chariot tiré. Le serveur refuse de sortir un véhicule quand on est monté : la chèvre d'abord. Chariot
    // vide ou rangé : il est ressorti aux pieds du personnage (FreshCartAsync) ; chargé : voir WhyGoatWaits.
    private async Task<SkillResult> EnsureConvoyAsync(CancellationToken token)
    {
        if (Unreadable() is { } no)
        {
            return no;
        }
        if (await LeaveOtherAsync(token).ConfigureAwait(false) is { IsOk: false } stuck)
        {
            return stuck;
        }
        var cart = VehicleRule.Cart(view.Vehicles);
        if (cart is { Elsewhere: true })
        {
            return SkillResult.Failed("chariot sorti d'après le serveur, mais position pas lue : pas de Maj+V", canRetry: true);
        }
        var goat = VehicleRule.Goat(view.Vehicles);
        if (goat is not ({ Deployed: true } or { Elsewhere: true }))
        {
            var loaded = cart is { Deployed: true } && !VehicleRule.IsEmpty(cart);
            if (goat is not null && loaded && WhyGoatWaits(cart!) is { } waits)
            {
                log(LogLevel.Info, $"Chèvre rangée et chariot chargé : {waits}, elle sortira après le prochain dépôt.");
                var near = await EnsureCartNearAsync(token).ConfigureAwait(false);
                // Lâcher refusé (pente) : il est en main, la nuit ne finit pas là.
                return near is { IsOk: false, Outcome: not SkillOutcome.Halted } && cart!.Held && VehicleRule.Cart(view.Vehicles) is { Held: true }
                    ? SkillResult.Ok() : near;
            }
            if (goat is not null && loaded)
            {
                log(LogLevel.Info, "Chariot déjà chargé : la chèvre sort quand même, puis le bot reprend le chariot en la laissant derrière lui.");
                // Pris (elle est rangée : rien ne gêne) puis lâché juste après : le personnage se retrouve tout contre lui, à la place d'où il
                // le reprendra (essai du 24/12 : 1,1 petite case).
                if (!cart!.Held && await TakeAndReturnAsync(token).ConfigureAwait(false) is { IsOk: false } notTaken)
                {
                    return notTaken;
                }
            }
            if (goat is not null && !_goatBlocks && await DropCartAsync(token).ConfigureAwait(false) is { IsOk: false } held)
            {
                if (loaded && held.Outcome != SkillOutcome.Halted && VehicleRule.Cart(view.Vehicles) is { Held: true })
                {
                    // Lâcher refusé (pente, place encombrée) : le chariot est en main, la nuit commence sans elle.
                    log(LogLevel.Alerte, $"Chèvre : chariot pas lâché ici ({held.Reason}) ; départ sans elle, elle sortira après le prochain dépôt.");
                    return SkillResult.Ok();
                }
                return held;
            }
        }
        var ready = await EnsureGoatNearAsync(token).ConfigureAwait(false);
        if (!ready.IsOk)
        {
            GoatMisses++;
            if (RequireGoat || ready.Outcome == SkillOutcome.Halted)
            {
                return ready;
            }
            log(LogLevel.Alerte, $"Chèvre : {ready.Reason} ; la coupe continue sans elle.");
            if (VehicleRule.Goat(view.Vehicles) is not { Deployed: true })
            {
                var alone = await EnsureCartNearAsync(token).ConfigureAwait(false);
                if (alone.IsOk)
                {
                    log(LogLevel.Info, $"Prêt à couper, sans la chèvre : {Describe()}.");
                }
                return alone;
            }
        }
        if (VehicleRule.Cart(view.Vehicles) is not { Held: true })
        {
            if (VehicleRule.Cart(view.Vehicles) is not { Deployed: true }
                && await FreshCartAsync(token).ConfigureAwait(false) is { IsOk: false } notOut)
            {
                return notOut;
            }
            var take = await TakeAndReturnAsync(token).ConfigureAwait(false);
            var full = VehicleRule.Cart(view.Vehicles) is { } c && !VehicleRule.IsEmpty(c);
            if (take is { IsOk: false, Outcome: not SkillOutcome.Halted } && full && VehicleRule.Cart(view.Vehicles) is { Held: false })
            {
                // Une touche a pu se perdre : encore une fois.
                take = await TakeCartAsync(token).ConfigureAwait(false);
            }
            if (!take.IsOk)
            {
                // Couper avec le chariot chargé lâché remplirait aussi la chèvre : les deux chargés, plus rien ne pourrait être rangé. Encore
                // vide, elle rentre.
                if (take.Outcome != SkillOutcome.Halted && full && VehicleRule.Cart(view.Vehicles) is { Held: false }
                    && VehicleRule.Goat(view.Vehicles) is { Deployed: true, Held: false } empty && VehicleRule.IsEmpty(empty) && VehicleRule.CanStore(empty, me()))
                {
                    await StoreGoatAsync("Chariot chargé pas repris", token).ConfigureAwait(false);
                }
                if (take.Outcome == SkillOutcome.Halted || _cartKeyUnproven || VehicleRule.Cart(view.Vehicles) is { Held: true }
                    || !VehicleRule.IsNear(VehicleRule.Cart(view.Vehicles), me(), VehicleRule.CartNear))
                {
                    return take;
                }
                // Il est à côté : son bois y entre. Nouvel essai au départ.
                log(LogLevel.Alerte, $"Chariot pas pris ({take.Reason}) : la coupe commence avec le chariot lâché à côté.");
                return SkillResult.Ok();
            }
        }
        if (VehicleRule.Goat(view.Vehicles) is { Deployed: true })
        {
            // Réussi : le prochain F3 aura de nouveau tous ses essais.
            (_loadedTryAt, _loadedTries) = (null, 0);
        }
        log(LogLevel.Info, $"Prêt à couper, chariot tiré : {Describe()}.");
        return SkillResult.Ok();
    }

    // Prend le chariot ; il était loin : revient avec lui à la place de départ.
    private async Task<SkillResult> TakeAndReturnAsync(CancellationToken token)
    {
        var spot = me();
        var far = !VehicleRule.IsNear(VehicleRule.Cart(view.Vehicles), spot, VehicleRule.CartNear);
        var take = await TakeCartAsync(token).ConfigureAwait(false);
        return take.IsOk && far && spot is { } back ? await skills.WalkToAsync(back, token).ConfigureAwait(false) : take;
    }

    // S'écarter de la chèvre AVANT de toucher au chariot, prouvé par les positions du serveur (une marche « ratée » a pu suffire).
    // La direction qui a marché est gardée pour la fois suivante.
    private async Task<SkillResult> ClearGoatAsync(CancellationToken token)
    {
        for (var i = 0; i < VehicleRule.ClearSteps.Count && VehicleRule.GoatAtFeet(view.Vehicles, me()); i++)
        {
            if (me() is not { } here)
            {
                break;
            }
            var (turn, length) = VehicleRule.ClearSteps[_clearStep % VehicleRule.ClearSteps.Count];
            // Chariot sorti : d'abord vers lui (à l'opposé, il serait trop loin pour être rangé).
            if (VehicleRule.Cart(view.Vehicles) is { Deployed: true, Position: { } parked })
            {
                turn += VehicleRule.AngleAround(here, parked) * 180 / Math.PI;
            }
            var walk = await skills.WalkToAsync(VehicleRule.StepAway(here, here, turn, length), token).ConfigureAwait(false);
            if (walk.Outcome == SkillOutcome.Halted)
            {
                return walk;
            }
            await SettleAsync(token).ConfigureAwait(false);
            if (VehicleRule.GoatAtFeet(view.Vehicles, me()))
            {
                log(LogLevel.Info, $"Toujours sur la case de la chèvre ({walk.Reason ?? "elle a suivi"}) : autre direction.");
                _clearStep++;
            }
        }
        return me() is null ? SkillResult.Failed("position du personnage pas lue", canRetry: true)
            : VehicleRule.GoatAtFeet(view.Vehicles, me())
            ? SkillResult.Failed("impossible de s'écarter de la chèvre ici", canRetry: true) : SkillResult.Ok();
    }

    private int _clearStep;

    // Chariot vide aux pieds du personnage, ordre fixe : s'écarter de la chèvre, puis seulement Maj+V (deux fois s'il est déjà sorti). La
    // chèvre qui suit, arrêtée à 2 petites cases, est alors plus loin que lui, et Maj+B prend bien le chariot. Pas écarté : le chariot sorti
    // n'est pas touché ; le chariot rangé sort après la chèvre vide rangée.
    private async Task<SkillResult> FreshCartAsync(CancellationToken token)
    {
        _cartKeyUnproven = false;
        var clear = await ClearGoatAsync(token).ConfigureAwait(false);
        if (clear.Outcome == SkillOutcome.Halted)
        {
            return clear;
        }
        if (VehicleRule.Cart(view.Vehicles) is { Deployed: true })
        {
            if (VehicleRule.WhyNoBoard(view.Vehicles, me()) is null)
            {
                return SkillResult.Ok(); // le pas a suffi : aucune touche
            }
            if (!clear.IsOk)
            {
                return clear;
            }
            if (VehicleRule.WhyNoCartStore(view.Vehicles, me()) is { } why)
            {
                return SkillResult.Failed($"{why} : pas rangé", canRetry: true);
            }
            log(LogLevel.Info, "La chèvre est plus près que le chariot vide : Maj+V pour le ranger, puis le ressortir ici.");
            var store = await skills.StoreCartAsync(() => VehicleRule.WhyNoCartStore(view.Vehicles, me()), token).ConfigureAwait(false);
            if (!store.IsOk)
            {
                return store;
            }
            if (!await ProveAsync(() => VehicleRule.Cart(view.Vehicles) is null or { Deployed: false, Elsewhere: false }, VehicleRule.DeployProof, token).ConfigureAwait(false))
            {
                _cartKeyUnproven = true;
                return SkillResult.Failed($"chariot pas rangé {VehicleRule.DeployProof.TotalSeconds:0} s après Maj+V (serveur)", canRetry: true);
            }
        }
        var last = SkillResult.Failed("chariot pas sorti", canRetry: true);
        for (var i = 0; i < VehicleRule.FreshTries; i++)
        {
            await SettleAsync(token).ConfigureAwait(false);
            // La preuve du tour d'avant est arrivée en retard.
            if (VehicleRule.Cart(view.Vehicles) is { Deployed: true, Position: not null })
            {
                return SkillResult.Ok();
            }
            // Place refusée au tour d'avant : quelques pas, la chèvre suit et s'arrête à 2.
            if (i > 0 && me() is { } here)
            {
                var walk = await skills.WalkToAsync(VehicleRule.StepAway(here, here, 120 * i), token).ConfigureAwait(false);
                if (walk.Outcome == SkillOutcome.Halted)
                {
                    return walk;
                }
                await SettleAsync(token).ConfigureAwait(false);
            }
            // Vérifié juste avant de sortir le chariot : pour le ranger, le jeu a pu ramener le personnage sur la chèvre.
            clear = await ClearGoatAsync(token).ConfigureAwait(false);
            if (clear.IsOk is false)
            {
                // Aucun pas possible : elle rentre (vide seulement) AVANT que le chariot sorte. Sinon rien : il sortirait sur elle.
                if (clear.Outcome == SkillOutcome.Halted || VehicleRule.Goat(view.Vehicles) is not { Deployed: true, Held: false } stuck || !VehicleRule.IsEmpty(stuck))
                {
                    return clear;
                }
                var away = await StoreGoatAsync(clear.Reason!, token).ConfigureAwait(false);
                if (!away.IsOk)
                {
                    return away;
                }
                _goatBlockedAt = now();
            }
            last = await skills.DeployCartAsync(() => VehicleRule.WhyNoCartDeploy(view.Vehicles), token).ConfigureAwait(false);
            if (last.Outcome == SkillOutcome.Halted || last is { IsOk: false, CanRetry: false })
            {
                return last;
            }
            if (last.IsOk && await ProveAsync(() => VehicleRule.Cart(view.Vehicles) is { Deployed: true, Position: not null }, VehicleRule.DeployProof, token).ConfigureAwait(false))
            {
                log(LogLevel.Info, $"Chariot sorti ici : {VehicleRule.Cart(view.Vehicles)!.Text}.");
                return SkillResult.Ok();
            }
            if (VehicleRule.Cart(view.Vehicles) is { Elsewhere: true })
            {
                return SkillResult.Failed("chariot sorti d'après le serveur, mais position pas lue", canRetry: true);
            }
            if (last.IsOk)
            {
                last = SkillResult.Failed($"chariot pas sorti {VehicleRule.DeployProof.TotalSeconds:0} s après Maj+V (serveur)", canRetry: true);
            }
        }
        return last;
    }

    // Sans la chèvre : rangée d'abord si elle est sortie et vide (chargée, le jeu ferait tomber ses troncs), puis le chariot.
    private async Task<SkillResult> EnsureCartAloneAsync(CancellationToken token)
    {
        if (Unreadable() is { } no)
        {
            return no;
        }
        if (await LeaveOtherAsync(token).ConfigureAwait(false) is { IsOk: false } stuck)
        {
            return stuck;
        }
        if (VehicleRule.Goat(view.Vehicles) is { Elsewhere: true })
        {
            log(LogLevel.Alerte, "Chèvre sortie d'après le serveur, position pas lue : pas rangée ; Maj+B ne sera pas envoyée tant que sa position manque.");
        }
        // Loin mais elle suit : elle revient, l'attendre pour la ranger.
        if (VehicleRule.Goat(view.Vehicles) is { Deployed: true, AutoFollow: not false } coming && VehicleRule.IsEmpty(coming) && !VehicleRule.CanStore(coming, me()))
        {
            await ProveAsync(() => VehicleRule.Goat(view.Vehicles) is { } g && VehicleRule.CanStore(g, me()), VehicleRule.FollowProof, token).ConfigureAwait(false);
        }
        if (VehicleRule.Goat(view.Vehicles) is { Deployed: true } goat)
        {
            if (goat.AutoFollow == false && !VehicleRule.IsEmpty(goat))
            {
                // Partir la laisserait là avec ses troncs.
                return SkillResult.Failed($"chèvre sortie {(goat.Cargo is null ? "dont la cargaison n'est pas lue" : "et chargée")}, « Auto-Follow » éteint : elle resterait sur place avec son contenu. La vider et la ranger, ou allumer « Enable Auto-Follow » dans son menu, puis relancer", canRetry: goat.Cargo is null);
            }
            if (!VehicleRule.IsEmpty(goat))
            {
                log(LogLevel.Alerte, $"Chèvre sortie et {(goat.Cargo is null ? "cargaison pas lue" : "chargée")} : pas rangée. Elle peut empêcher de prendre le chariot : la vider et la ranger dans le jeu.");
            }
            else if (!VehicleRule.CanStore(goat, me()))
            {
                log(LogLevel.Alerte, $"Chèvre sortie loin du personnage ({goat.Text}) : laissée là-bas.");
            }
            else if (await StoreGoatAsync(UseGoat() ? "« Auto-Follow » éteint" : "Réglage « Sortir la chèvre » éteint", token).ConfigureAwait(false) is { Outcome: SkillOutcome.Halted } halted)
            {
                return halted;
            }
        }
        var cart = await EnsureCartNearAsync(token).ConfigureAwait(false);
        if (cart.IsOk)
        {
            log(LogLevel.Info, $"Prêt à couper, sans la chèvre : {Describe()}.");
        }
        return cart;
    }

    public async Task<SkillResult> EnsureCartNearAsync(CancellationToken token)
    {
        if (Unreadable() is { } no)
        {
            return no;
        }
        // Monté sur la chèvre : le serveur refuse de sortir un véhicule, et Maj+B ferait descendre au lieu de prendre le chariot.
        if (await LeaveOtherAsync(token).ConfigureAwait(false) is { IsOk: false } stuck)
        {
            return stuck;
        }
        var cart = VehicleRule.Cart(view.Vehicles);
        if (cart is { Elsewhere: true })
        {
            return SkillResult.Failed("chariot sorti d'après le serveur, mais position pas lue : pas de Maj+V", canRetry: true);
        }
        if (cart is null || !cart.Deployed)
        {
            log(LogLevel.Info, cart is null ? "Aucun chariot lu : Maj+V pour en sortir un." : "Chariot rangé : Maj+V pour le sortir.");
            var r = await skills.DeployCartAsync(() => VehicleRule.WhyNoCartDeploy(view.Vehicles), token).ConfigureAwait(false);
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
        if (VehicleRule.IsNear(cart, here, VehicleRule.CartNear)
            // En biais, 9 petites cases en ligne droite en font plus de 10 pour le jeu : sa fenêtre ne servirait plus au dépôt.
            && Deposit.SettlementStash.GameDistance(cart.Position!.Value, here!.Value) <= Deposit.SettlementStash.VehicleReach)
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
        if (_goatBlocks)
        {
            return SkillResult.Failed("elle empêche de prendre le chariot (Maj+B prend le plus proche) : laissée rangée une demi-heure", canRetry: false);
        }
        if (goat.Elsewhere)
        {
            return SkillResult.Failed("chèvre sortie d'après le serveur, mais position pas lue : pas de touche 0", canRetry: true);
        }
        if (goat.AutoFollow == false)
        {
            return SkillResult.Failed($"« Auto-Follow » est éteint sur la chèvre : elle resterait sur place au premier trajet{(goat.Deployed ? "" : ", elle reste rangée")} (à allumer dans le jeu : menu de la chèvre, « Enable Auto-Follow »)", canRetry: false);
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
        _cartKeyUnproven = false;
        _walkedAround = false;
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
        double? Away() => VehicleRule.Cart(view.Vehicles)?.Position is { } at && me() is { } here ? at.HexDistanceTo(here) : null;
        // Essai du 22/12 (v0.5.20) : marche vers la case du chariot refusée (le chariot et les ressources couvrent le sol), puis
        // Maj+B à 8 petites cases : rien. Le client (Player.QuickBoardDeployable) prend le véhicule à soi LE PLUS PROCHE à portée
        // (ParametersDesc.QuickBoardRange) : la chèvre sortie sous le personnage passe avant le chariot. Le bot marche donc à côté
        // du chariot, du côté opposé à la chèvre, et n'appuie que si le chariot est à portée ET le plus proche de ses véhicules.
        if (await LeaveOtherAsync(token).ConfigureAwait(false) is { IsOk: false } stuck)
        {
            return stuck;
        }
        // Chèvre plus proche, chariot vide : d'abord marcher à côté de lui (aucune touche) ; pas suffi, ou déjà tout contre : il est
        // rangé et ressorti aux pieds du personnage. Une seule fois.
        var fresh = false;
        // Tout contre le chariot (il vient d'être lâché) : cette place est libre, c'est là qu'il faut revenir. Les autres sont souvent
        // couvertes par le chariot lui-même, et le personnage s'arrête alors trop loin.
        var stood = me() is { } feet && cart.Position is { } parked && parked.HexDistanceTo(feet) <= VehicleRule.FeetClear ? me() : null;
        // Détour autour du chariot après une marche ratée (voir VehicleRule.DetourTurn) : angle de départ, pas faits, sens.
        double? orbit = null;
        var (orbitStep, orbitSign, missed) = (0, 1, 0);
        // Places recalculées à chaque tour (la chèvre suit le personnage) ; avant de juger, la chèvre doit s'être posée.
        for (var i = 0; i < VehicleRule.GrabTries + (orbit is null ? 0 : VehicleRule.DetourSteps); i++)
        {
            await SettleAsync(token).ConfigureAwait(false);
            if (VehicleRule.Cart(view.Vehicles) is { Held: true })
            {
                return SkillResult.Ok();
            }
            if (VehicleRule.WhyNoBoard(view.Vehicles, me()) is null)
            {
                break;
            }
            if (!fresh && VehicleRule.Closer(view.Vehicles, me()) is { Kind: VehicleKind.Goat } && VehicleRule.WhyNoCartStore(view.Vehicles, me()) is null
                && (i > 0 || VehicleRule.GrabSpots(VehicleRule.Cart(view.Vehicles)!, VehicleRule.Goat(view.Vehicles), me()) is not [var beside, ..]
                    || me() is not { } from || from.ScreenDistanceTo(beside) < WalkRule.HereCases))
            {
                (fresh, stood) = (true, null);
                var again = await FreshCartAsync(token).ConfigureAwait(false);
                if (again.Outcome == SkillOutcome.Halted)
                {
                    return again;
                }
                if (!again.IsOk)
                {
                    log(LogLevel.Alerte, $"Chariot pas ressorti aux pieds du personnage ({again.Reason}).");
                    // Touche partie sans preuve : ce qui est lu est peut-être ancien, aucune autre touche.
                    if (_cartKeyUnproven || VehicleRule.Cart(view.Vehicles) is not { Deployed: true })
                    {
                        return again;
                    }
                }
                continue;
            }
            var spots = VehicleRule.GrabSpots(VehicleRule.Cart(view.Vehicles) ?? cart, VehicleRule.Goat(view.Vehicles), me());
            if (spots.Count == 0)
            {
                break;
            }
            var side = stood is { } known && i % 2 == 0 ? known : spots[i % spots.Count];
            if (orbit is { } start && VehicleRule.Cart(view.Vehicles)?.Position is { } parkedAt)
            {
                if ((orbitStep + 1) * VehicleRule.DetourTurn >= 360)
                {
                    break;
                }
                orbitStep++;
                var hop = await skills.WalkToAsync(VehicleRule.Around(parkedAt, start, orbitSign * orbitStep * VehicleRule.DetourTurn), token).ConfigureAwait(false);
                if (hop.Outcome == SkillOutcome.Halted)
                {
                    return hop;
                }
                if (!hop.IsOk)
                {
                    log(LogLevel.Info, $"Détour autour du chariot pas fini ({hop.Reason})" + (orbitSign > 0 ? " : dans l'autre sens." : "."));
                    // Ce sens bute aussi : l'autre sens (une fois). Les deux : le détour s'arrête là.
                    if (orbitSign < 0)
                    {
                        break;
                    }
                    // Repart d'où est le personnage : le premier pas reste une corde de 2,5 cases (clic au sol, pas le long trajet).
                    (orbitSign, orbitStep, orbit) = (-1, 0, me() is { } at ? VehicleRule.AngleAround(parkedAt, at) : start);
                    continue;
                }
                await SettleAsync(token).ConfigureAwait(false);
                if (VehicleRule.WhyNoBoard(view.Vehicles, me()) is null)
                {
                    break;
                }
                spots = VehicleRule.GrabSpots(VehicleRule.Cart(view.Vehicles) ?? cart, VehicleRule.Goat(view.Vehicles), me());
                if (VehicleRule.NearestSpot(spots, me()) is not { } mine)
                {
                    break;
                }
                side = mine;
            }
            // Trop près pour marcher jusque-là : s'éloigner d'abord, la chèvre suit ; au retour elle reste derrière.
            if (me() is { } near && near.ScreenDistanceTo(side) < WalkRule.HereCases && VehicleRule.Cart(view.Vehicles)?.Position is { } around
                && await skills.WalkToAsync(VehicleRule.StepAway(around, side, 45 * i), token).ConfigureAwait(false) is { Outcome: SkillOutcome.Halted } halted)
            {
                return halted;
            }
            var walk = await skills.WalkToAsync(side, token).ConfigureAwait(false);
            if (walk.Outcome == SkillOutcome.Halted)
            {
                return walk;
            }
            _walkedAround |= walk.IsOk;
            if (!walk.IsOk)
            {
                missed++;
                if (orbit is null && missed >= VehicleRule.DetourAfter && VehicleRule.Cart(view.Vehicles)?.Position is { } c0 && me() is { } m1)
                {
                    // Deux places pas atteintes (pas forcément de suite) : quelque chose d'absent du relief est sans doute entre le personnage et le
                    // chariot ; le contourner. Une seule marche ratée (clic au sol perdu…) : l'autre côté, comme avant.
                    (orbit, stood) = (VehicleRule.AngleAround(c0, m1), null);
                }
                log(LogLevel.Info, $"Marche à côté du chariot pas finie ({walk.Reason}) : " + (orbit is null ? "autre côté du chariot." : "détour autour du chariot."));
            }
        }
        await SettleAsync(token).ConfigureAwait(false);
        if (VehicleRule.Cart(view.Vehicles) is { Held: true })
        {
            return SkillResult.Ok();
        }
        if (VehicleRule.WhyNoBoard(view.Vehicles, me()) is { } notNow)
        {
            // Elle suit le personnage (le client l'arrête à 2 ou 3 petites cases) : aucune place à côté du chariot n'en sort. Vide, on la range.
            var away = await PutGoatAwayAsync(notNow, token).ConfigureAwait(false);
            if (away.Outcome == SkillOutcome.Halted)
            {
                return away;
            }
            if (!away.IsOk || VehicleRule.WhyNoBoard(view.Vehicles, me()) is not null)
            {
                return SkillResult.Failed($"{VehicleRule.WhyNoBoard(view.Vehicles, me()) ?? notNow} : pas de Maj+B", canRetry: true);
            }
        }
        log(LogLevel.Info, $"Maj+B : chariot à {Away():0.0} petites cases" + (VehicleRule.Goat(view.Vehicles) is { Position: { } gp } && me() is { } m0
            ? $", chèvre à {gp.HexDistanceTo(m0):0.0}." : "."));
        var r = await skills.ToggleCartAsync(() => view.Vehicles.Any(v => v.Held) ? "déjà monté" : VehicleRule.WhyNoBoard(view.Vehicles, me()), token).ConfigureAwait(false);
        if (!r.IsOk)
        {
            return r;
        }
        if (!await ProveAsync(() => VehicleRule.Cart(view.Vehicles)?.Held == true || Other() is not null, VehicleRule.HeldProof, token).ConfigureAwait(false))
        {
            return SkillResult.Failed("chariot pas pris après Maj+B (le serveur ne le montre pas tiré)", canRetry: true);
        }
        if (VehicleRule.Cart(view.Vehicles)?.Held != true)
        {
            log(LogLevel.Alerte, "Maj+B a pris un autre véhicule au lieu du chariot.");
            var off = await LeaveOtherAsync(token).ConfigureAwait(false);
            return off.IsOk ? SkillResult.Failed("Maj+B a pris un autre véhicule que le chariot ; redescendu", canRetry: true) : off;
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
        var r = await skills.ToggleCartAsync(() => VehicleRule.Cart(view.Vehicles)?.Held == true ? null : "chariot déjà lâché", token).ConfigureAwait(false);
        if (!r.IsOk)
        {
            return r;
        }
        if (!await ProveAsync(() => VehicleRule.Cart(view.Vehicles)?.Held != true, VehicleRule.DropProof, token).ConfigureAwait(false))
        {
            return SkillResult.Failed("chariot pas lâché après Maj+B (le serveur le montre encore tiré)", canRetry: true);
        }
        log(LogLevel.Info, "Chariot lâché.");
        return SkillResult.Ok();
    }

    // Avant une fuite, chariot tiré avec la chèvre : lâché seulement si Maj+B pourra le reprendre ensuite : lui vide (ressorti aux pieds
    // du personnage) ou elle vide (rangée si elle gêne). Les deux chargés : gardé, sinon la nuit pourrait finir là.
    public Task LetGoToFleeAsync(CancellationToken token) =>
        VehicleRule.Cart(view.Vehicles) is { Held: true } cart && VehicleRule.Goat(view.Vehicles) is { Deployed: true } goat
            && (VehicleRule.IsEmpty(cart) || VehicleRule.IsEmpty(goat))
            ? QuickToggleAsync("lâché avant de fuir", held: false, () => VehicleRule.Cart(view.Vehicles)?.Held == true ? null : "chariot déjà lâché", token)
            : Task.CompletedTask;

    // Après une mort (le serveur fait descendre) : chariot aux pieds, repris tout de suite s'il est bien le plus proche.
    public Task RegrabAfterDeathAsync(CancellationToken token) =>
        VehicleRule.Cart(view.Vehicles) is { Deployed: true, Held: false } && VehicleRule.Goat(view.Vehicles) is { Deployed: true }
            && VehicleRule.WhyNoBoard(view.Vehicles, me()) is null
            ? QuickToggleAsync("repris après la mort", held: true, () => view.Vehicles.Any(v => v.Held) ? "déjà monté" : VehicleRule.WhyNoBoard(view.Vehicles, me()), token)
            : Task.CompletedTask;

    // Une seule Maj+B, QuickMax au plus en tout : un danger est là.
    private async Task QuickToggleAsync(string what, bool held, Func<string?> whyNot, CancellationToken token)
    {
        if (Unreadable() is not null)
        {
            return;
        }
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(VehicleRule.QuickMax);
        try
        {
            var r = await skills.ToggleCartAsync(whyNot, limit.Token).ConfigureAwait(false);
            if (r.IsOk && await ProveAsync(() => (VehicleRule.Cart(view.Vehicles)?.Held == true) == held, VehicleRule.QuickMax, limit.Token).ConfigureAwait(false))
            {
                log(LogLevel.Info, $"Chariot {what}.");
                return;
            }
            log(LogLevel.Alerte, $"Chariot pas {what} ({r.Reason ?? "pas prouvé par le serveur"}).");
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            log(LogLevel.Alerte, $"Chariot pas {what} ({VehicleRule.QuickMax.TotalSeconds:0} s passées).");
        }
    }

    // Tout est plein (sac, chariot, chèvre) ? learned : cargaisons vues entrer (CartRule) ; overflowSeen : butin tombé au sol.
    public LoadState Load(IReadOnlySet<int> learned, bool overflowSeen, bool inventoryFullSeen = false) =>
        VehicleRule.Load(view.Vehicles, learned, overflowSeen, view.FillVehicleFirst, inventoryFullSeen, me());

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

    // Chèvre rangée parce qu'elle gênait et que le chariot vide n'a pas pu être ressorti (terrain, véhicule par défaut…) : nouvel essai après
    // LoadedRetry (avant la v0.5.34, un seul raté la laissait rangée toute la session).
    private DateTimeOffset? _goatBlockedAt;

    private bool _goatBlocks => _goatBlockedAt is { } at && now() - at < LoadedRetry;

    // Le dernier Maj+V pour ranger le chariot est parti, sans preuve du serveur.
    private bool _cartKeyUnproven;

    // Une marche autour du chariot a réussi pendant la dernière prise (TakeCartAsync).
    private bool _walkedAround;

    // Le véhicule monté qui n'est pas le chariot.
    private VehicleInfo? Other() => view.Vehicles.FirstOrDefault(v => v.Kind != VehicleKind.Cart && v.Held);

    // Monté sur un autre véhicule : Maj+B en fait descendre (client : monté, cette touche descend toujours), preuve du serveur.
    private async Task<SkillResult> LeaveOtherAsync(CancellationToken token)
    {
        if (Other() is not { } mounted)
        {
            return SkillResult.Ok();
        }
        log(LogLevel.Alerte, $"Monté sur {(mounted.Kind == VehicleKind.Goat ? "la chèvre" : "un autre véhicule")} : Maj+B pour en descendre.");
        var off = await skills.ToggleCartAsync(() => Other() is null ? "déjà descendu" : null, token).ConfigureAwait(false);
        // Une 2e touche à l'aveugle le ferait remonter : pas de preuve = arrêt.
        if (!off.IsOk)
        {
            return Other() is null ? SkillResult.Ok() : off; // pas envoyée
        }
        return await ProveAsync(() => Other() is null, VehicleRule.HeldProof, token).ConfigureAwait(false)
            ? SkillResult.Ok()
            : SkillResult.Halted("descente de l'autre véhicule pas prouvée (serveur) : arrêt, pas d'autre Maj+B");
    }

    // La chèvre vide qui empêche de prendre le chariot est rangée (touche 0). Chariot chargé : elle ressortira après le dépôt. Chariot vide :
    // le ressortir a échoué, elle reste rangée une demi-heure.
    private async Task<SkillResult> PutGoatAwayAsync(string why, CancellationToken token)
    {
        if (VehicleRule.Closer(view.Vehicles, me()) is not { Kind: VehicleKind.Goat } goat || !VehicleRule.IsEmpty(goat) || !VehicleRule.CanStore(goat, me()))
        {
            return SkillResult.Failed("chèvre pas rangeable", canRetry: true);
        }
        var r = await StoreGoatAsync(why, token).ConfigureAwait(false);
        // Chariot chargé : pas d'autre essai tout de suite (WhyGoatWaits), sauf si aucune marche n'a pu se faire ici.
        if (_walkedAround)
        {
            (_loadedTryAt, _loadedTries) = (now(), LoadedTries);
        }
        if (r.IsOk && VehicleRule.Cart(view.Vehicles) is { } c && VehicleRule.IsEmpty(c))
        {
            _goatBlockedAt = now();
        }
        return r;
    }

    // Touche 0 sur la chèvre vide, prouvée par le serveur.
    private async Task<SkillResult> StoreGoatAsync(string why, CancellationToken token)
    {
        log(LogLevel.Alerte, $"{why} : chèvre vide rangée (touche 0), la coupe continue sans elle.");
        var r = await skills.StoreGoatAsync(() => VehicleRule.Goat(view.Vehicles) is { Deployed: true, Held: false } g && VehicleRule.IsEmpty(g) && VehicleRule.CanStore(g, me())
            ? null : "la chèvre n'est plus sortie, vide et tout près", token).ConfigureAwait(false);
        if (r.IsOk && !await ProveAsync(() => VehicleRule.Goat(view.Vehicles) is { Deployed: false, Elsewhere: false }, VehicleRule.DeployProof, token).ConfigureAwait(false))
        {
            r = SkillResult.Failed("le serveur la montre encore sortie", canRetry: true);
        }
        if (!r.IsOk)
        {
            log(LogLevel.Alerte, $"Chèvre pas rangée ({r.Reason}).");
        }
        return r;
    }

    // La chèvre qui suit doit être posée (même position deux lectures de suite, GoatSettle d'écart) avant de juger qui est le plus
    // proche ; au plus GoatSettleMax d'attente.
    private async Task SettleAsync(CancellationToken token)
    {
        var until = now() + VehicleRule.GoatSettleMax;
        var last = VehicleRule.Goat(view.Vehicles)?.Position;
        while (now() < until)
        {
            await wait(VehicleRule.GoatSettle, token).ConfigureAwait(false);
            var at = VehicleRule.Goat(view.Vehicles)?.Position;
            if (at is null || last is { } l && at.Value.DistanceTo(l) < 0.3)
            {
                return;
            }
            last = at;
        }
    }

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

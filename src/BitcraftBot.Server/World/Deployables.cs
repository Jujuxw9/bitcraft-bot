using System.Text.Json;
using BitcraftBot.Server.Protocol;

namespace BitcraftBot.Server.World;

// v0.5.11 (cycle autonome, module chariot et chèvre) : tous les déployables du joueur, sortis ou rangés (lecture seule).
//
// Code serveur officiel (references/BitCraftPublic/BitCraftServer/packages/game/src/messages/components.rs) :
// - deployable_state_v2 (owner_id, deployable_description_id, nickname, hidden) : déployable SORTI dans le monde ;
// - deployable_collectible_state (owner_entity_id, deployable_desc_id, auto_follow) : le déployable possédé, sorti ou rangé
//   (game/entities/vault_state.rs) ; auto_follow = la monture suit le joueur toute seule (handlers/player/deployable_follow.rs :
//   refus « This deployable is not set to auto-follow » sinon) ;
// - mounting_state (deployable_entity_id) : le joueur tire / monte ce déployable ;
// - player_settings_state.fill_deployable_inventory_first : le butin va au véhicule AVANT le sac (entities/inventory_state.rs:1388).
//
// Chariot ou chèvre : le type exact est dans deployable_desc (pas lu par le bot). Le classement se fait donc par :
// numéro de modèle connu (réglage), puis nom (« cart », « chariot », « goat », « chèvre »), puis « suit le joueur » = chèvre.
// À VÉRIFIER EN JEU : les numéros de modèle du chariot et de la chèvre de Julien (écrits au journal à chaque lecture).
public enum VehicleKind
{
    Unknown,
    Cart,
    Goat,
}

// Un déployable du joueur. Deployed : sorti dans le monde (ligne deployable_state_v2 pas cachée). Position : null si rangé
// ou pas lue. Cargo : ses cases de cargaison (null si son inventaire n'est pas lu).
public sealed record VehicleInfo(ulong EntityId, int DescId, string Nickname, VehicleKind Kind, bool Deployed, ServerPosition? Position, bool Held, bool? AutoFollow)
{
    public CartInfo? Cargo { get; init; }

    public string Text => $"{KindText} n° {EntityId} (modèle {DescId}{(Nickname.Length > 0 ? $", « {Nickname} »" : "")}) : "
        + (Deployed ? $"sorti{(Position is { } p ? $" à {p.ScreenText}" : "")}{(Held ? ", tiré" : "")}" : "rangé")
        + (Cargo is { } c ? $", cargaison {c.CargoText}" : "");

    public string KindText => Kind switch
    {
        VehicleKind.Cart => "chariot",
        VehicleKind.Goat => "chèvre",
        _ => "déployable",
    };
}

public static class Deployables
{
    // Requêtes en plus de Queries.Vehicles (lecture seule, tables publiques). À brancher dans l'abonnement par le fil qui
    // assemble la boucle (refus du serveur : le bot garde les autres parties).
    public static IReadOnlyList<string> Queries(ulong entityId)
    {
        var e = entityId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return
        [
            $"SELECT * FROM deployable_collectible_state WHERE owner_entity_id = {e}",
            $"SELECT * FROM player_settings_state WHERE entity_id = {e}",
        ];
    }

    // Réglage « remplir d'abord le véhicule » de Julien. null : pas lu.
    public static bool? FillDeployableFirst(TableCache cache, ulong player) =>
        cache.Rows("player_settings_state").FirstOrDefault(r => r.U64("entity_id") == player)?.Bool("fill_deployable_inventory_first");

    // Classement d'un déployable (fonction pure).
    public static VehicleKind Classify(int descId, string nickname, bool? autoFollow, IReadOnlySet<int>? cartModels = null, IReadOnlySet<int>? goatModels = null)
    {
        if (cartModels?.Contains(descId) == true)
        {
            return VehicleKind.Cart;
        }
        if (goatModels?.Contains(descId) == true)
        {
            return VehicleKind.Goat;
        }
        var name = nickname.ToLowerInvariant();
        if (name.Contains("goat") || name.Contains("chèvre") || name.Contains("chevre"))
        {
            return VehicleKind.Goat;
        }
        if (name.Contains("cart") || name.Contains("chariot"))
        {
            return VehicleKind.Cart;
        }
        // Le chariot ne suit pas tout seul ; la chèvre, oui (réglage auto_follow, chèvre de Julien : à vérifier).
        return autoFollow == true ? VehicleKind.Goat : VehicleKind.Unknown;
    }

    // Tous les déployables du joueur. Un déployable sorti sans classement, seul avec des cases de cargaison et pas suiveur,
    // est pris pour le chariot (comportement des versions d'avant, Carts.Read).
    public static IReadOnlyList<VehicleInfo> Read(TableCache cache, ulong player, ulong? mountedOn, IReadOnlySet<int>? cartModels = null, IReadOnlySet<int>? goatModels = null)
    {
        var follow = new Dictionary<ulong, (int Desc, bool? Auto)>();
        foreach (var row in cache.Rows("deployable_collectible_state"))
        {
            if (row.U64("owner_entity_id") == player && row.U64("deployable_entity_id") is { } id and > 0)
            {
                follow[id] = (row.I32("deployable_desc_id") ?? 0, row.Bool("auto_follow"));
            }
        }
        var deployed = new Dictionary<ulong, (int Desc, string Nick)>();
        foreach (var row in cache.Rows("deployable_state_v2"))
        {
            if (row.U64("owner_id") == player && row.Bool("hidden") != true && row.U64("entity_id") is { } id and > 0)
            {
                deployed[id] = (row.I32("deployable_description_id") ?? 0, Text(row.Get("nickname")));
            }
        }
        var positions = new Dictionary<ulong, ServerPosition>();
        foreach (var row in cache.Rows("mobile_entity_state"))
        {
            if (row.U64("entity_id") is { } id && deployed.ContainsKey(id) && row.I64("location_x") is { } x && row.I64("location_z") is { } z)
            {
                positions[id] = new ServerPosition(x / 1000.0, z / 1000.0);
            }
        }
        var cargo = new Dictionary<ulong, CartInfo>();
        foreach (var row in cache.Rows("inventory_state"))
        {
            var owner = row.U64("owner_entity_id") ?? 0;
            if (!deployed.ContainsKey(owner) || row.Get("pockets") is not { ValueKind: JsonValueKind.Array } pockets)
            {
                continue;
            }
            var at = positions.TryGetValue(owner, out var p) ? p : default;
            var c = Carts.Summarize(owner, at, mountedOn == owner, Inventories.ParsePocketDetails(pockets), row.I32("cargo_index") ?? 0);
            if (c.CargoTotal > 0)
            {
                cargo[owner] = c;
            }
        }
        var list = new List<VehicleInfo>();
        foreach (var (id, (desc, nick)) in deployed)
        {
            bool? auto = follow.TryGetValue(id, out var f) ? f.Auto : null;
            // Rangé au coffre : la ligne deployable_state_v2 RESTE (pas cachée), seule mobile_entity_state est effacée
            // (deployable_helpers.rs despawn ; inventory_state.rs:1207 « collected to the Vault will have a DeployableState
            // but no MobileEntityState »). Sorti = position lue.
            var isOut = positions.TryGetValue(id, out var at);
            list.Add(new VehicleInfo(id, desc, nick, Classify(desc, nick, auto, cartModels, goatModels), isOut,
                isOut ? at : null, isOut && mountedOn == id, auto)
            {
                Cargo = cargo.TryGetValue(id, out var c) ? c : null,
            });
        }
        foreach (var (id, (desc, auto)) in follow)
        {
            if (!deployed.ContainsKey(id))
            {
                list.Add(new VehicleInfo(id, desc, "", Classify(desc, "", auto, cartModels, goatModels), false, null, false, auto));
            }
        }
        // Repli : un seul déployable sorti, inconnu, avec de la cargaison et qui ne suit pas = le chariot (comme Carts.Read).
        if (!list.Any(v => v.Kind == VehicleKind.Cart))
        {
            var guess = list.Where(v => v.Kind == VehicleKind.Unknown && v.Deployed && v.Cargo is not null && v.AutoFollow != true).ToList();
            if (guess.Count == 1)
            {
                list[list.IndexOf(guess[0])] = guess[0] with { Kind = VehicleKind.Cart };
            }
        }
        return list;
    }

    private static string Text(JsonElement? v) => v is { ValueKind: JsonValueKind.String } s ? s.GetString() ?? "" : "";
}

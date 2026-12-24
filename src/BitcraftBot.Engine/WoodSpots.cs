using System.Text.Json;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// 24/12 (Julien) : coins à bois choisis à la main avant la nuit. Julien se place au milieu d'un coin, l'enregistre (nom, rayon),
// en coche un ou plusieurs ; la nuit, le bot ne coupe que dans les coins cochés (ZoneSettings.Spots). Trajets vers le stash et
// fuite : pas limités. Aucun coin coché : choix automatique autour de la base, comme avant.
public sealed record WoodSpot(string Name, ServerPosition Center, double RadiusCases, bool Chosen = true)
{
    public const double DefaultRadius = 25;
    public const double MinRadius = 5;
    public const double MaxRadius = 80;

    public bool Contains(ServerPosition p) => p.ScreenDistanceTo(Center) <= RadiusCases;
}

// Liste des coins enregistrés, gardée sur le disque par l'application (texte JSON).
public sealed class WoodSpotList
{
    private readonly List<WoodSpot> _spots = [];

    public IReadOnlyList<WoodSpot> All => _spots;

    public IReadOnlyList<WoodSpot> Chosen => _spots.Where(s => s.Chosen).ToList();

    // Nouveau coin à la position du personnage. Nom tout fait d'après la base (« Nord, 40 cases du stash »), sinon « Zone N ».
    public WoodSpot Add(ServerPosition at, ServerPosition? home = null, string? name = null, double radius = WoodSpot.DefaultRadius)
    {
        var spot = new WoodSpot(UniqueName(string.IsNullOrWhiteSpace(name) ? AutoName(at, home) : name.Trim()), at, Clamp(radius));
        _spots.Add(spot);
        return spot;
    }

    public bool Remove(int index)
    {
        if (index < 0 || index >= _spots.Count)
        {
            return false;
        }
        _spots.RemoveAt(index);
        return true;
    }

    public void Toggle(int index) => Change(index, s => s with { Chosen = !s.Chosen });

    public void Rename(int index, string name) => Change(index, s => string.IsNullOrWhiteSpace(name) ? s : s with { Name = name.Trim() });

    public void Resize(int index, double radius) => Change(index, s => s with { RadiusCases = Clamp(radius) });

    private void Change(int index, Func<WoodSpot, WoodSpot> change)
    {
        if (index >= 0 && index < _spots.Count)
        {
            _spots[index] = change(_spots[index]);
        }
    }

    private static double Clamp(double r) => double.IsFinite(r) ? Math.Clamp(r, WoodSpot.MinRadius, WoodSpot.MaxRadius) : WoodSpot.DefaultRadius;

    private string UniqueName(string name)
    {
        var result = name;
        for (var i = 2; _spots.Any(s => s.Name == result); i++)
        {
            result = $"{name} ({i})";
        }
        return result;
    }

    public string AutoName(ServerPosition at, ServerPosition? home)
    {
        if (home is not { } h || at.ScreenDistanceTo(h) < 3)
        {
            return $"Zone {_spots.Count + 1}";
        }
        var dir = Direction(at.ScreenEast - h.ScreenEast, at.ScreenNorth - h.ScreenNorth);
        return $"{char.ToUpperInvariant(dir[0])}{dir[1..]}, {at.ScreenDistanceTo(h):0} cases du stash";
    }

    // Huit directions, le nord en haut (ScreenNorth croissant = nord).
    public static string Direction(double east, double north)
    {
        string[] names = ["est", "nord-est", "nord", "nord-ouest", "ouest", "sud-ouest", "sud", "sud-est"];
        var angle = Math.Atan2(north, east) * 180 / Math.PI;
        var k = (int)Math.Round(((angle % 360) + 360) % 360 / 45) % 8;
        return names[k];
    }

    public string Save() => JsonSerializer.Serialize(new Saved(1, _spots.Select(s => new SavedSpot(s.Name, s.Center.X, s.Center.Z, s.RadiusCases, s.Chosen)).ToList()));

    // Texte illisible ou d'un autre format : ignoré (false), la liste reste vide.
    public bool Load(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }
        try
        {
            var s = JsonSerializer.Deserialize<Saved>(json);
            if (s is null || s.Version != 1 || s.Spots is null)
            {
                return false;
            }
            _spots.Clear();
            foreach (var p in s.Spots.Where(p => p is not null && !string.IsNullOrWhiteSpace(p.Name) && double.IsFinite(p.X) && double.IsFinite(p.Z)))
            {
                _spots.Add(new WoodSpot(p.Name, new ServerPosition(p.X, p.Z), Clamp(p.Radius), p.Chosen));
            }
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private sealed record Saved(int Version, List<SavedSpot>? Spots);

    private sealed record SavedSpot(string Name, double X, double Z, double Radius, bool Chosen);
}

// Décompte d'un coin avant la nuit : arbres du palier dans le coin, ceux que le bot peut couper, ceux qu'il écarte et pourquoi.
// Ce que le bot a déjà lu du serveur (direct + ressources gardées en mémoire) : un coin jamais approché compte peu d'arbres.
// Le chemin n'est pas vérifié ici : il l'est au trajet, avec le relief lu à ce moment.
public sealed record WoodSpotCount(WoodSpot Spot, int Tier, int Total, int Kept, int NotWild, int NearPlanted, int Steep, int DeepWater,
    int UnreadGround, int Dangerous, int WithPlantNear)
{
    // Une autre ressource (buisson, fougère, roche…) à cette distance d'un arbre gardé : compté pour information (clic au sol, pose du chariot).
    public const double PlantNearCases = 1.5;

    public int Refused => Total - Kept;

    public static WoodSpotCount Of(WoodSpot spot, IEnumerable<NearbyResource> resources, int tier, ZoneCircuit zones, DateTime nowUtc)
    {
        var all = resources.DistinctBy(r => r.EntityId).ToList();
        var inside = all.Where(r => spot.Contains(r.Position)).ToList();
        var guard = new PlantedGuard();
        int total = 0, kept = 0, notWild = 0, planted = 0, steep = 0, water = 0, unread = 0, danger = 0, plants = 0;
        var keptTrees = new List<NearbyResource>();
        foreach (var r in inside.Where(r => r.IsTree && r.Tier == tier && r.Health is not <= 0))
        {
            total++;
            if (!HarvestTargets.IsTarget(zones.Kind, r))
            {
                notWild++;
                continue;
            }
            if (guard.Near(all, r) is not null)
            {
                planted++;
                continue;
            }
            if (zones.IsDangerous(r.Position, nowUtc))
            {
                danger++;
                continue;
            }
            var m = zones.Measure(r.Position);
            if (m.DeepWater)
            {
                water++;
                continue;
            }
            if (m.Rise >= zones.Settings.FlatMaxRise)
            {
                steep++;
                continue;
            }
            if (!m.Read)
            {
                unread++;
            }
            kept++;
            keptTrees.Add(r);
        }
        var others = all.Where(r => !r.IsTree && r.Health is not <= 0 && r.Position.ScreenDistanceTo(spot.Center) <= spot.RadiusCases + PlantNearCases).ToList();
        plants = keptTrees.Count(t => others.Any(o => o.Position.ScreenDistanceTo(t.Position) <= PlantNearCases));
        return new WoodSpotCount(spot, tier, total, kept, notWild, planted, steep, water, unread, danger, plants);
    }

    public string Text
    {
        get
        {
            if (Total == 0)
            {
                return $"{Spot.Name} : aucun arbre T{Tier} connu (approche-toi pour que le bot les lise)";
            }
            var why = new List<string>();
            void Say(int n, string what)
            {
                if (n > 0)
                {
                    why.Add($"{n} {what}");
                }
            }
            Say(Steep, "pente");
            Say(NearPlanted, "près d'un planté");
            Say(NotWild, "plantés ou pas sauvages");
            Say(DeepWater, "eau profonde");
            Say(Dangerous, "coin dangereux");
            var extra = new List<string>();
            if (UnreadGround > 0)
            {
                extra.Add($"{UnreadGround} au relief pas encore lu");
            }
            if (WithPlantNear > 0)
            {
                extra.Add($"{WithPlantNear} avec une plante ou une roche collée");
            }
            return $"{Spot.Name} : T{Tier} : {Kept} coupable(s), {Refused} écarté(s){(why.Count > 0 ? $" ({string.Join(", ", why)})" : "")}"
                + (extra.Count > 0 ? $" ; dont {string.Join(", ", extra)}" : "");
        }
    }
}

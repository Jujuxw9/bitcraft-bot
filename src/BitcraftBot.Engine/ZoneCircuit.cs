using System.Text.Json;
using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// v0.5.11 (tickets #11 et #20, Julien 21/12 : « circuit de zones automatique », « coins dangereux ») :
// quand il n'y a plus d'arbre à couper autour du chariot, le moteur demande ici OÙ aller ensuite.
// Pas de zone enregistrée à la main : le monde est découpé en carrés de CellCases cases (cases de l'écran, N/E du HUD)
// et chaque carré est noté d'après les arbres connus (lecture en direct + ressources déjà vues, ResourceMemory).
// Cette classe ne fait que choisir : elle ne bouge pas, ne touche ni clavier ni souris (le trajet est codé ailleurs).
// Jamais un arbre planté ou fertile : seuls les arbres sauvages de la liste blanche WildTrees (identifiant + nom exact ;
// pas « Planted »/« Fully Grown », pas le « Maker's Tree ») sont comptés.
// À vérifier en jeu : délai de repousse réel par palier (RegrowDefault), taille de carré, portée des trajets.
public sealed class ZoneCircuit(ZoneSettings? settings = null)
{
    public ZoneSettings Settings { get; } = settings ?? new ZoneSettings();

    // E-011 : ce que les zones comptent (arbres par défaut, ou roches sauvages).
    public HarvestKind Kind { get; init; } = HarvestKind.Bois;

    // Carré vidé → heure (UTC) où il redevient intéressant.
    private readonly Dictionary<ZoneKey, DateTime> _emptied = [];
    private readonly List<DangerSpot> _dangers = [];

    public IReadOnlyDictionary<ZoneKey, DateTime> Emptied => _emptied;

    // Relief lu sur le serveur (PathCheck.FromChunks) : (sol, eau) d'une grande case (E, N de l'écran), null si inconnu.
    // Sans relief, aucun arbre n'est écarté pour la pente (le relief autour du personnage est toujours lu, rayon 34).
    public Func<int, int, (short Elevation, short Water)?>? Terrain { get; set; }

    // Julien 21/12 22h : « les arbres sur des surfaces plutôt plates ». Faux si, dans un carré de ± FlatRadius cases autour
    // du tronc, deux cases ont un écart de hauteur ≥ FlatMaxRise (falaise, pente, le chariot ne passe pas) ou s'il y a de
    // l'eau profonde (nage). Relief inconnu = permis. À VÉRIFIER en jeu : seuils.
    // 24/12 : aussi pour la pierre et la cueillette (choix réversible, Q-047) : sans elle, le premier coup sur une roche en pente faisait grimper.
    public bool IsFlat(ServerPosition p) => Measure(p) is { DeepWater: false } m && !(m.Rise >= Settings.FlatMaxRise);

    // Écart de hauteur et eau profonde dans le carré de ± FlatRadius cases autour du point (cases pas lues ignorées).
    public GroundMeasure Measure(ServerPosition p)
    {
        if (Terrain is null)
        {
            return default;
        }
        // Grande case de l'arbre avec l'arrondi du jeu (ressource : petite case entière), comme la visée ; avant le 22/12, partie entière.
        var (ce, cn) = WorldGeometry.CellOfFixed(p);
        int? min = null, max = null;
        var deep = false;
        var r = Settings.FlatRadius;
        for (var dn = -r; dn <= r; dn++)
        {
            for (var de = -r; de <= r; de++)
            {
                if (Terrain(ce + de, cn + dn) is not { } c)
                {
                    continue;
                }
                deep |= c.Water - c.Elevation >= PathCheck.SwimDepth;
                min = min is null ? c.Elevation : Math.Min(min.Value, c.Elevation);
                max = max is null ? c.Elevation : Math.Max(max.Value, c.Elevation);
            }
        }
        return new GroundMeasure(max - min, deep);
    }

    // Arbres permis pour le choix de l'arbre (TreeChooser) : hors coins dangereux et sur terrain plat.
    public IEnumerable<NearbyResource> Allowed(IEnumerable<NearbyResource> resources, DateTime nowUtc) =>
        resources.Where(r => !IsDangerous(r.Position, nowUtc) && IsFlat(r.Position));

    public IReadOnlyList<DangerSpot> Dangers => _dangers;

    // 24/12 : dans une case de coupe choisie (toujours vrai sans case choisie).
    public bool InCutArea(ServerPosition p) => Settings.Cells.Count == 0 || Settings.Cells.Contains(CutArea.CellOf(p));

    // Point dans la zone de coupe : une case choisie (à margin cases près), sinon le rayon de la base (sans base : partout).
    private bool InArea(ServerPosition p, double margin = 0) => Settings.Cells.Count > 0
        ? margin <= 0 ? Settings.Cells.Contains(CutArea.CellOf(p)) : Settings.Cells.Any(c => Distance(c, p) <= margin + 1)
        : Settings.Home is not { } home || p.ScreenDistanceTo(home) <= Settings.HomeRadiusCases + margin;

    public ZoneKey KeyOf(ServerPosition p) => ZoneKey.Of(p, Settings.CellCases);

    // Le moteur n'a plus d'arbre autour : le carré est noté vide. where = position du DERNIER ARBRE COUPÉ (pas celle du
    // personnage, qui peut être au bord d'un carré voisin encore plein). Il redevient bon à l'heure de repousse
    // la plus proche connue (ResourceMemory.Regrowing) ou, sans information, après RegrowDefault.
    public void NoteEmpty(ServerPosition where, DateTime nowUtc,
        IEnumerable<(NearbyResource Resource, DateTime ReturnsAt)>? regrowing = null, int? tier = null)
    {
        var key = KeyOf(where);
        var back = nowUtc + Settings.RegrowDefault;
        if (regrowing is not null)
        {
            var known = regrowing
                .Where(g => KeyOf(g.Resource.Position) == key && g.ReturnsAt > nowUtc && (tier is null || g.Resource.Tier == tier))
                .Select(g => g.ReturnsAt)
                .DefaultIfEmpty(DateTime.MaxValue)
                .Min();
            if (known < back)
            {
                back = known;
            }
        }
        _emptied[key] = back;
    }

    // Zone refusée sur place (trajet raté, arrivé sans arbre permis, relief lu trop pentu) : mise de côté RegrowDefault,
    // sinon la zone la plus proche de la base gagnerait à chaque décision et le bot y retournerait sans fin.
    public void NoteUnreachable(ServerPosition target, DateTime nowUtc) => _emptied[KeyOf(target)] = nowUtc + Settings.RegrowDefault;

    // #20 : le bot a été attaqué (ou tué) ici. Le coin est évité pendant DangerAttackFor (DangerDeathFor après une mort).
    // Une nouvelle attaque près d'un coin déjà noté prolonge ce coin au lieu d'en ajouter un.
    public void NoteDanger(ServerPosition at, DateTime nowUtc, bool death = false)
    {
        var until = nowUtc + (death ? Settings.DangerDeathFor : Settings.DangerAttackFor);
        var i = _dangers.FindIndex(d => d.At.ScreenDistanceTo(at) <= Settings.DangerRadius / 2);
        if (i >= 0)
        {
            var old = _dangers[i];
            _dangers[i] = new DangerSpot(old.At, until > old.Until ? until : old.Until, old.Death || death) { Noted = nowUtc };
            return;
        }
        _dangers.Add(new DangerSpot(at, until, death) { Noted = nowUtc });
    }

    // Plus aucune zone prête : rouvre les coins dangereux notés depuis au moins DangerRetryAfter (DangerRetryAfterDeath après une mort)
    // qui cachent au moins un arbre connu (trees) ; les autres restent évités, l'exploration aussi. Rend le nombre de coins rouverts.
    // Un coin prolongé par une nouvelle attaque compte depuis cette attaque.
    public int RetryOldDangers(DateTime nowUtc, IEnumerable<ServerPosition> trees)
    {
        var known = trees.ToList();
        return _dangers.RemoveAll(d => d.Until > nowUtc && known.Any(t => d.At.ScreenDistanceTo(t) <= Settings.DangerRadius)
            && nowUtc - (d.Noted ?? d.Until - (d.Death ? Settings.DangerDeathFor : Settings.DangerAttackFor))
                >= (d.Death ? Settings.DangerRetryAfterDeath : Settings.DangerRetryAfter));
    }

    // Coins dangereux encore actifs, à contourner pendant un trajet.
    public IReadOnlyList<AvoidSpot> ActiveDangers(DateTime nowUtc) =>
        _dangers.Where(d => d.Until > nowUtc).Select(d => new AvoidSpot(d.At, Settings.DangerRadius)).ToList();

    // Fin du premier coin dangereux encore actif, null s'il n'y en a pas.
    public DateTime? FirstDangerEnd(DateTime nowUtc) => _dangers.Where(d => d.Until > nowUtc).Select(d => (DateTime?)d.Until).Min();

    // Vrai si le point est dans un coin dangereux encore actif.
    public bool IsDangerous(ServerPosition p, DateTime nowUtc) =>
        _dangers.Any(d => d.Until > nowUtc && d.At.ScreenDistanceTo(p) <= Settings.DangerRadius);

    // Vrai si la ligne droite de a à b passe dans un coin dangereux actif. Un coin qui contient déjà le départ a est
    // ignoré (le bot vient d'y être attaqué : il doit pouvoir en sortir) ; l'arrivée b, elle, ne doit pas y être.
    public bool PathCrossesDanger(ServerPosition a, ServerPosition b, DateTime nowUtc) =>
        _dangers.Any(d => d.Until > nowUtc
            && (d.At.ScreenDistanceTo(a) > Settings.DangerRadius
                ? SegmentDistance(d.At, a, b) <= Settings.DangerRadius
                : d.At.ScreenDistanceTo(b) <= Settings.DangerRadius));

    // Arbres hors des coins dangereux : à passer au choix de l'arbre (TreeChooser) pour ne pas couper dans un coin noté.
    public IEnumerable<NearbyResource> Safe(IEnumerable<NearbyResource> resources, DateTime nowUtc) =>
        resources.Where(r => !IsDangerous(r.Position, nowUtc));

    // Où aller ensuite. known = lecture en direct PUIS ressources déjà vues (un doublon garde la première : le direct).
    // regrowing = ResourceMemory.Regrowing : un arbre coupé loin du bot n'est plus « connu » ; s'il doit avoir repoussé
    // (ReturnsAt passé), il compte comme présumé, sinon une zone vidée ne reviendrait jamais.
    // lastCut (après un dépôt) : la zone où le bot coupait est reprise en priorité si elle a encore des arbres.
    public ZoneDecision Next(IEnumerable<NearbyResource> known, int tier, ServerPosition player, DateTime nowUtc,
        IReadOnlySet<ulong>? blacklist = null, ServerPosition? lastCut = null,
        IEnumerable<(NearbyResource Resource, DateTime ReturnsAt)>? regrowing = null)
    {
        // Pas de reprise dans un coin dangereux (ex. le bot y est mort juste avant le dépôt).
        var resume = lastCut is { } lc && !IsDangerous(lc, nowUtc) ? KeyOf(lc) : (ZoneKey?)null;
        if (regrowing is not null)
        {
            known = known.Concat(regrowing.Where(g => g.ReturnsAt <= nowUtc).Select(g => g.Resource));
        }
        Forget(nowUtc);
        var here = KeyOf(player);
        var seen = new HashSet<ulong>();
        var cells = new Dictionary<ZoneKey, List<NearbyResource>>();
        foreach (var r in known)
        {
            if (!seen.Add(r.EntityId) || !HarvestTargets.IsTarget(Kind, r) || r.Tier != tier || r.Health is <= 0)
            {
                continue;
            }
            if (blacklist?.Contains(r.EntityId) == true || IsDangerous(r.Position, nowUtc) || !IsFlat(r.Position))
            {
                continue;
            }
            if (!InArea(r.Position))
            {
                continue;
            }
            var key = KeyOf(r.Position);
            if (_emptied.TryGetValue(key, out var back) && back > nowUtc)
            {
                continue;
            }
            if (!cells.TryGetValue(key, out var list))
            {
                cells[key] = list = [];
            }
            list.Add(r);
        }

        ZoneDecision? best = null;
        var bestScore = double.MinValue;
        foreach (var (key, trees) in cells)
        {
            // Point d'arrivée : l'arbre du carré le plus proche du centre du groupe (on se pose au milieu des arbres).
            var ce = trees.Average(t => t.Position.ScreenEast);
            var cn = trees.Average(t => t.Position.ScreenNorth);
            var anchor = trees.OrderBy(t => Math.Abs(t.Position.ScreenEast - ce) + Math.Abs(t.Position.ScreenNorth - cn))
                .ThenBy(t => t.EntityId).First();
            var dist = anchor.Position.ScreenDistanceTo(player);
            // Simulateur 22/12 (graine 2320) : après une fuite, le coin dangereux était entre le bot et toutes les zones : la
            // ligne droite le traversait, aucune zone n'était prise et le bot attendait 6 h. Un point de passage à côté du coin
            // (Via) dit qu'on peut le contourner ; sans détour possible, la zone reste écartée comme avant.
            ServerPosition? via = null;
            if (dist <= Settings.MaxTravelCases && PathCrossesDanger(player, anchor.Position, nowUtc))
            {
                via = Detour(player, anchor.Position, nowUtc);
                dist = via is { } w ? w.ScreenDistanceTo(player) + anchor.Position.ScreenDistanceTo(w) : double.MaxValue;
            }
            if (dist > Settings.MaxTravelCases)
            {
                continue;
            }
            // Autour de la base : anneaux de CellCases cases autour de la base, le plus proche d'abord ; dans un anneau,
            // la zone la plus proche du personnage (pas d'allers-retours à travers la base).
            var ring = Settings.Home is { } h ? Math.Floor(anchor.Position.ScreenDistanceTo(h) / Settings.CellCases) : 0;
            var mature = trees.Count(t => t.Age == "Mûr");
            // Plus d'arbres (mûrs comptent double, plafonné) et plus près = mieux. Un carré qui revient (repoussé) n'a pas de bonus :
            // il passe seulement de nouveau dans la liste.
            var worth = Math.Min(trees.Count + mature, Settings.WorthCap);
            if (worth < (Settings.Home is not null ? 1 : Settings.MinWorth))
            {
                continue;
            }
            // Avec une base (Home) : on vide de la plus proche de la base à la plus lointaine (un arbre suffit) ;
            // sans base : le groupe le plus riche et le plus proche du personnage.
            var score = (Settings.Home is not null ? 100_000 - ring * 1_000 - dist : worth / (1 + dist / Settings.DistanceScale))
                + (key == resume ? 1_000_000 : 0);
            if (score > bestScore || (score == bestScore && best is not null && key.CompareTo(best.Zone!.Value) < 0))
            {
                bestScore = score;
                var kind = key == here ? ZoneDecisionKind.StayHere
                    : _emptied.ContainsKey(key) ? ZoneDecisionKind.Revisit : ZoneDecisionKind.Move;
                best = new ZoneDecision(kind, anchor.Position, key, trees.Count, mature, dist, null,
                    $"{Label(kind)} : {trees.Count} {(Kind != HarvestKind.Bois ? $"{HarvestTargets.Noun(Kind)}(s) T{tier}" : $"arbre(s) T{tier} ({mature} mûr(s))")} à {dist:0} cases, {anchor.Position.ScreenText}{(via is { } v ? $", par {v.ScreenText} (coin dangereux contourné)" : "")}") { Harvest = Kind, Via = via };
            }
        }
        if (best is not null)
        {
            return best;
        }

        // Rien de bon connu : attendre la première repousse notée, sinon rien (le moteur s'arrête proprement avec la raison).
        // Seulement les zones atteignables (centre à portée, hors coin dangereux).
        var next = _emptied
            .Where(e => e.Value > nowUtc)
            .Where(e => Center(e.Key).ScreenDistanceTo(player) <= Settings.MaxTravelCases && !IsDangerous(Center(e.Key), nowUtc))
            .Where(e => InArea(Center(e.Key), Settings.CellCases))
            .Select(e => e.Value)
            .DefaultIfEmpty(DateTime.MinValue).Min();
        if (next != DateTime.MinValue)
        {
            return new ZoneDecision(ZoneDecisionKind.Wait, null, null, 0, 0, 0, next,
                $"aucune zone prête : première repousse vers {next.ToLocalTime():HH:mm}");
        }
        return new ZoneDecision(ZoneDecisionKind.Nothing, null, null, 0, 0, 0, null,
            $"{HarvestTargets.None(Kind)} T{tier} connu{(Kind == HarvestKind.Bois ? "" : "e")} à moins de {Settings.MaxTravelCases:0} cases (hors coins dangereux){(Settings.Cells.Count > 0 ? $" dans les {Settings.Cells.Count} case(s) choisie(s)" : "")}");
    }

    // E-011 : point où le bot accepterait d'aller (mêmes distances que Next : rayon de la base, portée d'un trajet).
    public bool InReach(ServerPosition p, ServerPosition player) =>
        p.ScreenDistanceTo(player) <= Settings.MaxTravelCases && InArea(p);

    private static double Distance((int E, int N) c, ServerPosition p)
    {
        var (e, n) = PathCheck.CenterOf(c.E, c.N);
        return Math.Sqrt((e - p.ScreenEast) * (e - p.ScreenEast) + (n - p.ScreenNorth) * (n - p.ScreenNorth));
    }

    private ServerPosition Center(ZoneKey k) =>
        new((k.East + 0.5) * Settings.CellCases * 3, (k.North + 0.5) * Settings.CellCases * 3);

    // 22/12 (demande du coordinateur) : endroits d'où les arbres ont été lus (ou qu'on n'a pas pu atteindre), et heure. Sert à aller
    // voir plus loin quand aucun arbre connu ne convient, sans repasser deux fois au même endroit avant ScoutAgainAfter.
    private readonly List<(ServerPosition At, DateTime On)> _seen = [];

    public void NoteSeen(ServerPosition at, DateTime nowUtc)
    {
        _seen.RemoveAll(s => s.On <= nowUtc - Settings.ScoutAgainAfter || s.At.ScreenDistanceTo(at) <= 1);
        _seen.Add((at, nowUtc));
    }

    // Endroit pas encore vu le plus proche du personnage : points d'une grille de ScoutStep cases, à HomeRadiusCases au plus de la
    // base, à portée d'un trajet, hors coin dangereux, sur du terrain plat ou pas encore lu (jamais dans l'eau profonde ni une
    // falaise connue). Null : tout est vu, ou pas de base. Le trajet garde ses propres sécurités.
    // 24/12 : avec des cases choisies, les centres des cases choisies pas encore vues, sans base.
    public ServerPosition? ScoutPoint(ServerPosition player, DateTime nowUtc)
    {
        if (Settings.Cells.Count > 0)
        {
            return Settings.Cells.Select(c => PathCheck.CenterOf(c.E, c.N)).Select(c => new ServerPosition(c.East * 3, c.North * 3))
                .Where(c => !Seen(c)).OrderBy(c => c.ScreenDistanceTo(player)).ThenBy(c => c.X).ThenBy(c => c.Z)
                .Select(Around).FirstOrDefault(p => p is not null);
        }
        if (Settings.Home is not { } home)
        {
            return null;
        }
        var n = (int)Math.Floor(Settings.HomeRadiusCases / Settings.ScoutStep);
        return (from i in Enumerable.Range(-n, 2 * n + 1)
                from j in Enumerable.Range(-n, 2 * n + 1)
                let center = Shift(home, i * Settings.ScoutStep, j * Settings.ScoutStep)
                where !Seen(center)
                orderby center.ScreenDistanceTo(player), i, j
                select Around(center)).FirstOrDefault(p => p is not null);

        bool Seen(ServerPosition p) => _seen.Any(s => s.On > nowUtc - Settings.ScoutAgainAfter && s.At.ScreenDistanceTo(p) <= Settings.ScoutSight);

        // Le point, sinon un point à 6 ou 12 cases (le centre peut être un lac ou une pente).
        ServerPosition? Around(ServerPosition c) =>
            new[] { 0.0, 6, 12 }.SelectMany(r => Enumerable.Range(0, r == 0 ? 1 : 8).Select(k => Shift(c, r * Math.Cos(k * Math.PI / 4), r * Math.Sin(k * Math.PI / 4))))
                .Where(p => InReach(p, player) && !IsDangerous(p, nowUtc) && !Seen(p) && Measure(p) is { DeepWater: false } m && !(m.Rise >= Settings.FlatMaxRise))
                .Select(p => (ServerPosition?)p).FirstOrDefault();

        static ServerPosition Shift(ServerPosition p, double east, double north) => new(p.X + east * 3, p.Z + north * 3);
    }

    // Retire les entrées passées (carrés repoussés, coins dangereux expirés).
    public void Forget(DateTime nowUtc)
    {
        foreach (var k in _emptied.Where(e => e.Value <= nowUtc - Settings.KeepEmptiedAfter).Select(e => e.Key).ToList())
        {
            _emptied.Remove(k);
        }
        _dangers.RemoveAll(d => d.Until <= nowUtc);
    }

    // Sauvegarde (texte JSON) : à écrire sur le disque par l'application, pour garder carrés et coins entre deux F3.
    public string Save() => JsonSerializer.Serialize(new Saved(1, Settings.CellCases,
        _emptied.Select(e => new SavedCell(e.Key.East, e.Key.North, e.Value)).ToList(),
        _dangers.Select(d => new SavedDanger(d.At.X, d.At.Z, d.Until, d.Death)).ToList(),
        _seen.Select(s => new SavedSeen(s.At.X, s.At.Z, s.On)).ToList()));

    // Recharge une sauvegarde ; un texte illisible ou d'un autre format est ignoré (false), l'état reste vide.
    public bool Load(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }
        try
        {
            var s = JsonSerializer.Deserialize<Saved>(json);
            // Taille de carré changée : les anciens carrés ne correspondent plus, la sauvegarde est ignorée.
            if (s is null || s.Version != 1 || s.CellCases != Settings.CellCases)
            {
                return false;
            }
            _emptied.Clear();
            _dangers.Clear();
            _seen.Clear();
            foreach (var p in s.Seen ?? [])
            {
                _seen.Add((new ServerPosition(p.X, p.Z), DateTime.SpecifyKind(p.On, DateTimeKind.Utc)));
            }
            foreach (var c in s.Cells ?? [])
            {
                _emptied[new ZoneKey(c.East, c.North)] = DateTime.SpecifyKind(c.Back, DateTimeKind.Utc);
            }
            foreach (var d in s.Dangers ?? [])
            {
                _dangers.Add(new DangerSpot(new ServerPosition(d.X, d.Z), DateTime.SpecifyKind(d.Until, DateTimeKind.Utc), d.Death));
            }
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string Label(ZoneDecisionKind k) => k switch
    {
        ZoneDecisionKind.StayHere => "rester ici",
        ZoneDecisionKind.Move => "nouvelle zone",
        ZoneDecisionKind.Revisit => "retour dans une zone repoussée",
        ZoneDecisionKind.Wait => "attente",
        ZoneDecisionKind.Nothing => "rien",
        _ => k.ToString(),
    };

    // Point de passage pour aller de a à b sans traverser un coin dangereux actif : autour de chaque coin traversé, des points à
    // 1,6 et 2,2 fois le rayon du coin ; le plus court des points d'où a et b se joignent sans coin. Null : pas de détour simple.
    public ServerPosition? Detour(ServerPosition a, ServerPosition b, DateTime nowUtc)
    {
        ServerPosition? best = null;
        var bestLength = double.MaxValue;
        foreach (var d in _dangers.Where(d => d.Until > nowUtc))
        {
            foreach (var factor in new[] { 1.6, 2.2 })
            {
                for (var k = 0; k < 16; k++)
                {
                    var angle = k * Math.PI / 8;
                    var r = Settings.DangerRadius * factor;
                    var w = new ServerPosition((d.At.ScreenEast + r * Math.Cos(angle)) * 3, (d.At.ScreenNorth + r * Math.Sin(angle)) * 3);
                    if (IsDangerous(w, nowUtc) || PathCrossesDanger(a, w, nowUtc) || PathCrossesDanger(w, b, nowUtc))
                    {
                        continue;
                    }
                    var length = a.ScreenDistanceTo(w) + w.ScreenDistanceTo(b);
                    if (length < bestLength)
                    {
                        (best, bestLength) = (w, length);
                    }
                }
            }
        }
        return best;
    }

    // Distance (cases de l'écran) du point p au segment [a, b].
    private static double SegmentDistance(ServerPosition p, ServerPosition a, ServerPosition b)
    {
        double ax = a.ScreenEast, ay = a.ScreenNorth, bx = b.ScreenEast, by = b.ScreenNorth, px = p.ScreenEast, py = p.ScreenNorth;
        double dx = bx - ax, dy = by - ay;
        var len2 = dx * dx + dy * dy;
        var t = len2 == 0 ? 0 : Math.Clamp(((px - ax) * dx + (py - ay) * dy) / len2, 0, 1);
        double qx = ax + t * dx - px, qy = ay + t * dy - py;
        return Math.Sqrt(qx * qx + qy * qy);
    }

    private sealed record Saved(int Version, double CellCases, List<SavedCell>? Cells, List<SavedDanger>? Dangers, List<SavedSeen>? Seen = null);

    private sealed record SavedSeen(double X, double Z, DateTime On);

    private sealed record SavedCell(int East, int North, DateTime Back);

    private sealed record SavedDanger(double X, double Z, DateTime Until, bool Death);
}

// Réglages. Valeurs de départ, À VÉRIFIER en jeu.
public sealed record ZoneSettings
{
    // Julien 21/12 22h : stash de Riverwood, affiché N 9376, E 6800 dans le jeu (position serveur ≈ E × 3, N × 3).
    public static readonly ServerPosition RiverwoodStash = new(6800 * 3, 9376 * 3);

    // Nuit du 21/12 : vider les arbres autour de la base, de la plus proche à la plus lointaine.
    public static ZoneSettings AroundRiverwood => new() { Home = RiverwoodStash };

    // Base : si donnée, les zones sont vidées de la plus proche de la base à la plus lointaine, dans HomeRadiusCases.
    public ServerPosition? Home { get; init; }
    public double HomeRadiusCases { get; init; } = 150;

    // 24/12 (Julien) : cases de coupe choisies dans l'onglet Nuit (CutArea). Non vide : le bot ne coupe que dedans (le rayon de la
    // base ne compte plus pour la coupe ; la portée d'un trajet, si). Vide : choix automatique autour de la base.
    public IReadOnlySet<(int E, int N)> Cells { get; init; } = new HashSet<(int E, int N)>();
    // Aller voir plus loin : pas de la grille, distance à laquelle un endroit est vu (les arbres sont lus à 40 cases, ServerReader),
    // et délai avant d'y retourner (repousse d'un arbre mûr T4 : 3 h). À vérifier en jeu.
    public double ScoutStep { get; init; } = 40;
    public double ScoutSight { get; init; } = 30;
    public TimeSpan ScoutAgainAfter { get; init; } = TimeSpan.FromHours(3);
    // Terrain plat : rayon (cases) regardé autour du tronc et écart de hauteur refusé (PathCheck.ClimbStep = 5 : escalade).
    public int FlatRadius { get; init; } = 2;
    public int FlatMaxRise { get; init; } = 5;
    // Côté d'un carré de zone, en cases de l'écran.
    public double CellCases { get; init; } = 16;
    // Distance maximale d'un trajet vers une nouvelle zone (cases). Le trajet lui-même est fait par le module des trajets.
    public double MaxTravelCases { get; init; } = 150;
    // Sans heure de repousse connue, un carré vidé est retenté après ce délai.
    public TimeSpan RegrowDefault { get; init; } = TimeSpan.FromHours(2);
    // Un carré vidé est oublié ce temps après son heure de retour.
    public TimeSpan KeepEmptiedAfter { get; init; } = TimeSpan.FromDays(2);
    // Note minimale d'un carré (arbres + mûrs) pour valoir un trajet, et plafond de la note.
    public int MinWorth { get; init; } = 2;
    public int WorthCap { get; init; } = 20;
    // Distance (cases) qui divise la note par deux.
    public double DistanceScale { get; init; } = 40;
    // #20 : rayon d'un coin dangereux et durée d'évitement.
    public double DangerRadius { get; init; } = 15;
    public TimeSpan DangerAttackFor { get; init; } = TimeSpan.FromHours(3);
    public TimeSpan DangerDeathFor { get; init; } = TimeSpan.FromHours(6);
    // Tests corsés « dangers » (24/12) : plus aucune zone prête, des coins notés depuis au moins ce temps sont rouverts plutôt que
    // d'attendre des heures sans couper (une nouvelle attaque les note de nouveau).
    public TimeSpan DangerRetryAfter { get; init; } = TimeSpan.FromMinutes(30);
    public TimeSpan DangerRetryAfterDeath { get; init; } = TimeSpan.FromHours(1);
}

// Carré de zone : indices entiers (est, nord) en carrés de CellCases cases de l'écran.
public readonly record struct ZoneKey(int East, int North) : IComparable<ZoneKey>
{
    public static ZoneKey Of(ServerPosition p, double cell) =>
        new((int)Math.Floor(p.ScreenEast / cell), (int)Math.Floor(p.ScreenNorth / cell));

    public int CompareTo(ZoneKey other) => East != other.East ? East.CompareTo(other.East) : North.CompareTo(other.North);

    public override string ToString() => $"zone ({East}, {North})";
}

public sealed record DangerSpot(ServerPosition At, DateTime Until, bool Death)
{
    // Dernière attaque ou mort notée ici (null : coin relu d'un point de reprise d'avant le 24/12).
    public DateTime? Noted { get; init; }
}

public enum ZoneDecisionKind
{
    // Le carré du personnage a encore des arbres (le chariot doit peut-être juste être rapproché).
    StayHere,
    // Aller dans un carré jamais vidé.
    Move,
    // Revenir dans un carré vidé dont l'heure de repousse est passée.
    Revisit,
    // Rien de prêt : attendre jusqu'à WaitUntil (ou laisser le moteur s'arrêter proprement).
    Wait,
    // Aucun arbre connu, aucune repousse attendue.
    Nothing,
}

// Target : point où aller (position d'un arbre au milieu du groupe). Raison en français pour le journal et l'overlay.
public sealed record ZoneDecision(ZoneDecisionKind Kind, ServerPosition? Target, ZoneKey? Zone, int Trees, int Mature,
    double DistanceCases, DateTime? WaitUntil, string Reason)
{
    public bool ShouldTravel => Target is not null && Kind is ZoneDecisionKind.Move or ZoneDecisionKind.Revisit or ZoneDecisionKind.StayHere;

    // La ligne droite traverse un coin dangereux : point par où le contourner (null : aller droit). Sert à choisir la zone et à
    // compter la distance ; le vrai chemin est calculé par le trajet (TravelTarget.Avoid), avec le relief.
    public ServerPosition? Via { get; init; }

    // E-011 : le groupe compte des roches (texte seulement).
    public HarvestKind Harvest { get; init; } = HarvestKind.Bois;

    // Nom du lieu pour le trajet : new TravelTarget(d.TravelName, d.Target) (TravelTarget est dans Contracts.cs, branche du cycle).
    public string TravelName => Zone is { } z ? $"{z} ({Trees} {HarvestTargets.Noun(Harvest)}s)" : "aucune zone";
}

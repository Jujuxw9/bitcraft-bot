using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// Règle « jamais près d'un arbre planté » (v0.5.12) : une ressource plantée, fertile ou pas permise, à PlantedGuardCases cases ou
// moins, interdit l'arbre. Les ressources à protéger sont triées une seule fois par liste lue (reconnue à sa référence) et rangées
// par carrés de PlantedGuardCases cases : seuls les carrés voisins sont regardés (26/12 : autour de la base, des milliers d'arbres
// sont à protéger ; tout comparer figeait la fenêtre du bot plusieurs secondes).
// Pas sûr entre fils : un exemplaire par tâche.
public sealed class PlantedGuard
{
    private IReadOnlyList<NearbyResource>? _for;
    private readonly Dictionary<(int E, int N), List<(NearbyResource Resource, int Order)>> _guarded = [];

    public static bool IsGuarded(NearbyResource o) => o.IsTree && WildTrees.Refusal(o) is not null || HarvestTargets.LooksPlanted(o);

    // Distance d'abord : le reste compare des textes.
    public static bool Blocks(NearbyResource o, NearbyResource r) =>
        o.EntityId != r.EntityId && o.Position.ScreenDistanceTo(r.Position) <= HarvestWoodLoop.PlantedGuardCases && IsGuarded(o);

    // La ressource protégée la plus proche qui interdit « r » (null : aucune).
    public NearbyResource? Near(IReadOnlyList<NearbyResource> resources, NearbyResource r)
    {
        if (!ReferenceEquals(_for, resources))
        {
            _guarded.Clear();
            for (var i = 0; i < resources.Count; i++)
            {
                if (IsGuarded(resources[i]))
                {
                    var key = SquareOf(resources[i].Position);
                    if (!_guarded.TryGetValue(key, out var list))
                    {
                        _guarded[key] = list = [];
                    }
                    list.Add((resources[i], i));
                }
            }
            _for = resources;
        }
        var (e, n) = SquareOf(r.Position);
        (NearbyResource Resource, int Order, double Distance)? best = null;
        for (var dn = -1; dn <= 1; dn++)
        {
            for (var de = -1; de <= 1; de++)
            {
                if (!_guarded.TryGetValue((e + de, n + dn), out var list))
                {
                    continue;
                }
                foreach (var (o, order) in list)
                {
                    var d = o.Position.ScreenDistanceTo(r.Position);
                    // À égalité : la première de la liste lue.
                    if (o.EntityId != r.EntityId && d <= HarvestWoodLoop.PlantedGuardCases
                        && (best is not { } b || d < b.Distance || d == b.Distance && order < b.Order))
                    {
                        best = (o, order, d);
                    }
                }
            }
        }
        return best?.Resource;
    }

    private static (int E, int N) SquareOf(ServerPosition p) =>
        ((int)Math.Floor(p.ScreenEast / HarvestWoodLoop.PlantedGuardCases), (int)Math.Floor(p.ScreenNorth / HarvestWoodLoop.PlantedGuardCases));
}

// Arbres du palier, vivants, à portée du chariot : ceux que le bot peut prendre, et combien chaque règle en écarte (journal).
public sealed class TreeSift
{
    private const int MaxNames = 3;

    private readonly List<string> _why = [];

    public IReadOnlyList<NearbyResource> Kept { get; private init; } = [];

    // Du palier et à portée du chariot, avant les règles.
    public int InReach { get; private init; }

    public int Refused => InReach - Kept.Count;

    public static TreeSift Of(IReadOnlyList<NearbyResource> resources, int tier, ServerPosition cart, IReadOnlySet<ulong> skip,
        HarvestKind kind, Func<NearbyResource, bool>? allowed, Func<NearbyResource, bool>? wanted, PlantedGuard guard)
    {
        // Les règles bon marché d'abord ; « sauvage » est vérifié ici à part pour pouvoir dire combien il en écarte.
        var near = resources.Where(r => r.Tier == tier && r.Health is not <= 0 && TreeChooser.InCartReach(r.Position, cart)
            && (HarvestTargets.IsTarget(kind, r) || kind == HarvestKind.Bois && r.IsTree)).ToList();
        var kept = new List<NearbyResource>();
        int notWild = 0, missed = 0, zone = 0, ground = 0;
        var planted = new List<string>();
        foreach (var r in near)
        {
            if (!HarvestTargets.IsTarget(kind, r))
            {
                notWild++;
            }
            else if (skip.Contains(r.EntityId))
            {
                missed++;
            }
            else if (guard.Near(resources, r) is { } o)
            {
                planted.Add(o.Name);
            }
            else if (allowed?.Invoke(r) == false)
            {
                zone++;
            }
            else if (wanted?.Invoke(r) == false)
            {
                ground++;
            }
            else
            {
                kept.Add(r);
            }
        }
        var sift = new TreeSift { Kept = kept, InReach = near.Count };
        void Say(int n, string why)
        {
            if (n > 0)
            {
                sift._why.Add($"{n} {why}");
            }
        }
        Say(notWild, "planté(s), fertile(s), près d'un objet posé ou hors de la liste sauvage");
        Say(planted.Count, $"à {HarvestWoodLoop.PlantedGuardCases:0} cases ou moins d'un arbre interdit ({string.Join(", ", planted.Distinct().Take(MaxNames).Select(n => $"« {n} »"))})");
        Say(zone, "dans un coin dangereux ou une zone interdite");
        Say(ground, "pour le terrain (pente ou eau profonde)");
        Say(missed, "raté(s) il y a peu");
        return sift;
    }

    public string Text(HarvestKind kind) => InReach == 0
        ? $"{HarvestTargets.None(kind)} du palier à portée du chariot"
        : $"{InReach} à portée du chariot, {Kept.Count} permis{(_why.Count > 0 ? $", écarté(s) : {string.Join(" ; ", _why)}" : "")}";
}

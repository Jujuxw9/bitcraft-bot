using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BitcraftBot.Sim.Corses;

// Une nuit des tests corsés, réduite à ce qui se compare d'une version à l'autre (resultats.json).
public sealed record NuitCorsee(
    string Familles, string Profil, int Graine, bool Reussie, bool AuBout, int Troncs, int Arbres, int Depots, int PannesInjectees,
    string Fin, IReadOnlyList<string> Arrets, IReadOnlyList<string> Ecarts, string Rejouer);

public sealed record RapportCorse(string Version, string Commit, DateTimeOffset Date, IReadOnlyList<NuitCorsee> Nuits);

public static class Campagne
{
    public static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public static string Version => typeof(NightRunner).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "?";

    public static SimConfig Config(IReadOnlyList<IFamillePannes> familles, Profil profil, int graine, double? heures = null)
    {
        var cfg = NuitCalme.Pour(graine);
        foreach (var f in familles)
        {
            cfg = f.Allumer(cfg, profil);
        }
        return heures is { } h ? cfg with { Duration = TimeSpan.FromHours(h) } : cfg;
    }

    // Joue une nuit : bot sans aide du simulateur (relances comme le vrai bot), Échap permise (D-138). Une nuit à la fois par processus
    // (mémoire du danger partagée) : le parallèle se fait par machines (GitHub Actions) ou par processus.
    public static async Task<(NuitCorsee Nuit, NightResult Brut)> JouerAsync(IReadOnlyList<IFamillePannes> familles, Profil profil, int graine, double? heures = null)
    {
        var cle = Registre.Cle(familles);
        var cfg = Config(familles, profil, graine, heures);
        var night = new NightRunner(cfg, assist: false) { EscapeAfter5Min = true };
        foreach (var f in familles)
        {
            f.Brancher(night.World, new Random(Profils.GrainePour(graine, f.Nom)), profil);
        }
        await night.RunAsync().ConfigureAwait(false);
        var brut = new NightResult(cle, cfg, night);
        var ecarts = new List<string>();
        foreach (var regle in Regles.Communes.Concat(familles.SelectMany(f => f.Regles)))
        {
            ecarts.AddRange(regle.Ecarts(brut).Select(e => $"{regle.Nom} — {e}"));
        }
        var prefixes = familles.SelectMany(f => f.Evenements).ToList();
        var pannes = night.World.Tally.Events.Count(e => prefixes.Count == 0 || prefixes.Any(p => e.Kind.StartsWith(p, StringComparison.Ordinal)));
        var auBout = night.LostKind is null && night.EndReason == "fin de la nuit simulée";
        var t = night.World.Tally;
        var nuit = new NuitCorsee(cle, profil.Nom(), graine, auBout && ecarts.Count == 0, auBout, t.LogsDeposited, t.TreesFelled, t.Deposits, pannes,
            SimReport.Shape(night.EndReason), night.Stops.Select(s => SimReport.Shape(s.Reason)).ToList(), ecarts,
            $"simulateur-nuit corses --familles {cle} --profil {profil.Nom()} --graine {graine} --nuits 1{(heures is { } h ? $" --heures {h.ToString(System.Globalization.CultureInfo.InvariantCulture)}" : "")} --journal");
        return (nuit, brut);
    }

    public static string Markdown(RapportCorse r)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Tests corsés — v{r.Version} ({r.Commit}), {r.Nuits.Count} nuits");
        sb.AppendLine();
        sb.AppendLine("Réussie = nuit au bout, sans arrêt définitif, aucune règle violée. Troncs = déposés au stash (médiane).");
        sb.AppendLine();
        sb.AppendLine("| Familles | Profil | Réussies | Au bout | Troncs (médiane) | Pannes injectées |");
        sb.AppendLine("|---|---|---|---|---|---|");
        foreach (var g in r.Nuits.GroupBy(n => (n.Familles, n.Profil)).OrderBy(g => g.Key.Familles).ThenBy(g => g.Key.Profil))
        {
            var l = g.ToList();
            sb.AppendLine($"| {g.Key.Familles} | {g.Key.Profil} | {l.Count(n => n.Reussie)}/{l.Count} | {l.Count(n => n.AuBout)}/{l.Count} | {Mediane(l.Select(n => n.Troncs))} | {l.Sum(n => n.PannesInjectees)} |");
        }
        sb.AppendLine();
        sb.AppendLine("## Règles violées");
        sb.AppendLine();
        var regles = r.Nuits.SelectMany(n => n.Ecarts.Select(e => (n, regle: e.Split(" — ")[0]))).GroupBy(x => x.regle).ToList();
        sb.AppendLine(regles.Count == 0 ? "Aucune." : string.Join("\n", regles.Select(g => $"- **{g.Key}** : {g.Select(x => x.n.Graine).Distinct().Count()} nuit(s), ex. graine {g.First().n.Graine} ({g.First().n.Familles}, {g.First().n.Profil})")));
        sb.AppendLine();
        sb.AppendLine("## Causes des arrêts (toutes nuits, regroupées)");
        sb.AppendLine();
        foreach (var g in r.Nuits.SelectMany(n => n.Arrets).GroupBy(a => a).OrderByDescending(g => g.Count()).Take(15))
        {
            sb.AppendLine($"- {g.Count()} × {g.Key}");
        }
        sb.AppendLine();
        sb.AppendLine("## Nuits ratées à rejouer");
        sb.AppendLine();
        var ratees = r.Nuits.Where(n => !n.Reussie).ToList();
        sb.AppendLine(ratees.Count == 0 ? "Aucune." : string.Join("\n", ratees.Take(40).Select(n => $"- `{n.Rejouer}` — {(n.Ecarts.Count > 0 ? n.Ecarts[0] : n.Fin)}")));
        if (ratees.Count > 40)
        {
            sb.AppendLine($"- … et {ratees.Count - 40} autres (resultats.json)");
        }
        return sb.ToString();
    }

    public static int Mediane(IEnumerable<int> v)
    {
        var s = v.OrderBy(x => x).ToList();
        return s.Count == 0 ? 0 : s[s.Count / 2];
    }

    // Ligne de commande : simulateur-nuit corses [--familles ecran|ecran+serveur|chacune|toutes] [--profil realiste|dur|extreme]
    //   [--nuits N] [--graine G] [--heures H] [--sortie dossier] [--journal] [--lister]
    // « chacune » = chaque famille seule, l'une après l'autre. Code 1 = au moins une nuit ratée ; 2 = mauvais arguments.
    public static async Task<int> MainAsync(string[] args)
    {
        string familles = "chacune", profil = "realiste", sortie = "rapports-corses";
        int nuits = 3, graine = 1;
        double? heures = null;
        var journal = false;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--familles": familles = args[++i]; break;
                case "--profil": profil = args[++i]; break;
                case "--nuits": nuits = int.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); break;
                case "--graine": graine = int.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); break;
                case "--heures": heures = double.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); break;
                case "--sortie": sortie = args[++i]; break;
                case "--journal": journal = true; break;
                case "--lister":
                    // Pour GitHub Actions (matrice) : les noms des familles, en JSON.
                    Console.WriteLine(JsonSerializer.Serialize(Registre.Familles.Select(f => f.Nom)));
                    return 0;
                default:
                    Console.Error.WriteLine($"argument inconnu : {args[i]}");
                    return 2;
            }
        }
        var p = Profils.Lire(profil);
        var melanges = familles == "chacune" ? Registre.Familles.Select(f => (IReadOnlyList<IFamillePannes>)[f]).ToList() : [Registre.Lire(familles)];
        Directory.CreateDirectory(sortie);
        var list = new List<NuitCorsee>();
        foreach (var m in melanges)
        {
            for (var n = 0; n < nuits; n++)
            {
                var (nuit, brut) = await JouerAsync(m, p, graine + n, heures).ConfigureAwait(false);
                list.Add(nuit);
                Console.WriteLine($"{nuit.Familles,-20} {nuit.Profil,-8} graine {nuit.Graine,6} : {(nuit.Reussie ? "réussie" : "RATÉE  ")} {nuit.Troncs,5} troncs, {nuit.PannesInjectees,4} pannes. {(nuit.Ecarts.Count > 0 ? nuit.Ecarts[0] : nuit.Fin)}");
                if (journal)
                {
                    File.WriteAllLines(Path.Combine(sortie, $"journal-{nuit.Familles}-{nuit.Profil}-{nuit.Graine}.log"), brut.Night.Log.Lines);
                }
            }
        }
        var rapport = new RapportCorse(Version, Environment.GetEnvironmentVariable("GITHUB_SHA")?[..8] ?? "local", DateTimeOffset.Now, list);
        var nom = $"{(familles == "chacune" ? "chacune" : Registre.Cle(melanges[0]))}-{p.Nom()}-{graine}";
        await File.WriteAllTextAsync(Path.Combine(sortie, $"resultats-{nom}.json"), JsonSerializer.Serialize(rapport, Json)).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(sortie, $"rapport-{nom}.md"), Markdown(rapport)).ConfigureAwait(false);
        Console.WriteLine($"Rapport : {Path.GetFullPath(Path.Combine(sortie, $"rapport-{nom}.md"))}");
        return list.All(n => n.Reussie) ? 0 : 1;
    }
}

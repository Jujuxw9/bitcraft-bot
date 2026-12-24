using System.Reflection;

namespace BitcraftBot.Sim.Corses;

// Tests corsés (24/12, fiche memory/technique/tests-corses.md) : une FAMILLE de pannes = un fichier dans Corses/Familles/.
// Ajouter une famille = écrire une classe qui implémente IFamillePannes : le registre la trouve tout seul (aucune liste à tenir),
// la ligne de commande, le rapport et GitHub Actions la prennent sans autre changement.
public interface IFamillePannes
{
    // Nom court, unique, en minuscules sans espace ni accent (« ecran », « serveur ») : sert sur la ligne de commande et dans les rapports.
    string Nom { get; }

    // Une phrase : ce que la famille imite du jeu.
    string Imite { get; }

    // Une phrase : ce que le bot doit faire face à ces pannes (sert de critère de réussite à la relecture).
    string AttenduDuBot { get; }

    // Allume les pannes de la famille sur la nuit calme, à l'intensité du profil. Fréquences et chances lues par le monde simulé,
    // tirées avec la graine de la nuit : même graine = même nuit. Ne touche qu'aux réglages de SA famille.
    SimConfig Allumer(SimConfig cfg, Profil profil);

    // Facultatif : pannes qui n'existent pas encore dans SimWorld. Ajouter un crochet (world.FaultHooks, appelé à chaque pas de temps
    // quand le bot tourne) avec le tirage donné, propre à la famille et à la graine. Rien par défaut.
    void Brancher(SimWorld world, Random tirage, Profil profil) { }

    // Noms EXACTS des réglages de SimConfig que la famille allume (nameof). Héritage ne les touche plus, et un test vérifie que la famille
    // ne change rien d'autre et que deux familles ne prennent pas le même réglage : c'est ce qui évite les conflits entre fils.
    IReadOnlyList<string> Reprend { get; }

    // Début des noms d'événements (Tally.Events) que la famille injecte, pour compter ses pannes dans le rapport (« écran : »).
    IReadOnlyList<string> Evenements => [];

    // Règles propres à la famille, vérifiées en plus des règles communes (Regles.Communes).
    IReadOnlyList<Regle> Regles => [];
}

// Intensité des pannes. Réaliste : ce qu'on croit vrai (estimé). Dur : bien plus souvent qu'en vrai, pour chercher les défauts.
// Extrême : au-delà du dur, pour voir où ça casse (une nuit ratée en extrême n'est pas forcément un défaut).
public enum Profil
{
    Realiste,
    Dur,
    Extreme,
}

// Une règle vérifiée à chaque nuit : renvoie la liste des écarts (vide = respectée).
public sealed record Regle(string Nom, string Pourquoi, Func<NightResult, IEnumerable<string>> Ecarts);

public static class Registre
{
    private static readonly Lazy<IReadOnlyList<IFamillePannes>> All = new(() =>
    {
        var list = typeof(IFamillePannes).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IFamillePannes).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) is not null)
            .Select(t => (IFamillePannes)Activator.CreateInstance(t)!)
            .OrderBy(f => f.Nom == Heritage.NomFixe ? 1 : 0).ThenBy(f => f.Nom, StringComparer.Ordinal)
            .ToList();
        var dup = list.GroupBy(f => f.Nom).FirstOrDefault(g => g.Count() > 1);
        if (dup is not null)
        {
            throw new InvalidOperationException($"deux familles portent le nom « {dup.Key} »");
        }
        return list;
    });

    public static IReadOnlyList<IFamillePannes> Familles => All.Value;

    public static IFamillePannes Trouver(string nom) => Familles.FirstOrDefault(f => f.Nom == nom)
        ?? throw new ArgumentException($"famille inconnue : {nom} (connues : {string.Join(", ", Familles.Select(f => f.Nom))})");

    // « ecran », « ecran+serveur », « toutes » (toutes les familles ensemble, héritage compris).
    public static IReadOnlyList<IFamillePannes> Lire(string melange) => melange == "toutes"
        ? Familles
        : melange.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Trouver).Distinct().ToList();

    public static string Cle(IEnumerable<IFamillePannes> familles) => string.Join('+', familles.Select(f => f.Nom));
}

public static class Profils
{
    public static Profil Lire(string s) => s switch
    {
        "realiste" => Profil.Realiste,
        "dur" => Profil.Dur,
        "extreme" => Profil.Extreme,
        _ => throw new ArgumentException($"profil inconnu : {s} (realiste, dur, extreme)"),
    };

    public static string Nom(this Profil p) => p switch { Profil.Realiste => "realiste", Profil.Dur => "dur", _ => "extreme" };

    // Aide pour une famille : valeur réaliste, valeur dure ; l'extrême vaut le dur fois 2 (chances plafonnées à 0,9).
    public static double Choisir(this Profil p, double realiste, double dur, bool chance = false) => p switch
    {
        Profil.Realiste => realiste,
        Profil.Dur => dur,
        _ => chance ? Math.Min(0.9, dur * 2) : dur * 2,
    };

    // Graine propre à une famille, stable d'une machine à l'autre (string.GetHashCode change à chaque lancement).
    public static int GrainePour(int graine, string nom)
    {
        unchecked
        {
            var h = (int)2166136261;
            foreach (var c in nom)
            {
                h = (h ^ c) * 16777619;
            }
            return h ^ (graine * 104_729);
        }
    }
}

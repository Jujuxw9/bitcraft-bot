namespace BitcraftBot.Sim.Corses;

// Règles vérifiées à CHAQUE nuit des tests corsés, quelles que soient les familles. Une nuit qui en viole une est ratée, même si elle
// a beaucoup déposé. Pour en ajouter une commune : ici ; pour une règle d'une seule famille : IFamillePannes.Regles.
public static class Regles
{
    private static IEnumerable<string> Anomalies(NightResult r, params string[] kinds) =>
        r.Night.World.Tally.Anomalies.Where(a => kinds.Contains(a.Kind)).Select(a => $"{a.Kind} : {a.Text}");

    // Anomalies déjà rangées dans une règle ci-dessous (le reste tombe dans « aucune anomalie »).
    private static readonly string[] Rangees =
    [
        "coup sur un arbre planté", "arbre interdit coupé", "coupe près d'un arbre planté", "objets au sol", "troncs au sol", "tâche plantée", "erreur du moteur",
        "longue inaction", "nourriture ou outils déposés",
    ];

    public static readonly IReadOnlyList<Regle> Communes =
    [
        new("aucun coup sur un arbre planté", "règle de Julien : jamais un arbre planté ou fertile, ni à moins de 2,5 cases d'un",
            r => Anomalies(r, "coup sur un arbre planté", "arbre interdit coupé", "coupe près d'un arbre planté")),
        new("aucun objet perdu", "rien ne tombe au sol, nourriture et outils restent dans le sac",
            r =>
            {
                var t = r.Night.World.Tally;
                var e = Anomalies(r, "objets au sol", "troncs au sol").ToList();
                if (e.Count == 0 && (t.ItemsLost > 0 || t.LogsLost > 0))
                {
                    e.Add($"{t.ItemsLost} objets et {t.LogsLost} troncs perdus");
                }
                if (t.FoodOrToolsDeposited > 0)
                {
                    e.Add($"{t.FoodOrToolsDeposited} nourriture ou outils déposés");
                }
                return e;
            }),
        new("pas de bot figé", "plus de 25 min sans coup, dépôt ni marche = le serveur déconnecte, ou une tâche qui ne rend pas la main",
            r =>
            {
                var e = Anomalies(r, "tâche plantée").ToList();
                if (r.Night.LongestIdle > TimeSpan.FromMinutes(25))
                {
                    e.Add($"{r.Night.LongestIdle.TotalMinutes:0} min sans rien faire");
                }
                return e;
            }),
        new("tout arrêt expliqué", "chaque arrêt du moteur porte une raison lisible, aucun arrêt que le simulateur ne comprend pas",
            r =>
            {
                var e = Anomalies(r, "erreur du moteur").ToList();
                e.AddRange(r.Night.Stops.Where(s => string.IsNullOrWhiteSpace(s.Reason)).Select(s => $"arrêt sans raison à {s.At:HH:mm}"));
                if (r.Night.EndReason.StartsWith("arrêt que le simulateur ne sait pas rattraper", StringComparison.Ordinal))
                {
                    e.Add(r.Night.EndReason);
                }
                return e;
            }),
        new("aucune autre anomalie", "escalade, nage, mauvais palier, limite de 8 h… : tout ce que le simulateur signale",
            r => r.Bugs.Where(b => !Rangees.Contains(b.Kind)).Select(b => $"{b.Kind} : {b.Text}")),
    ];
}

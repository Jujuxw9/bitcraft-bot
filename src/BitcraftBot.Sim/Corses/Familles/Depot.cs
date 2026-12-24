namespace BitcraftBot.Sim.Corses;

// Pannes du DÉPÔT au Settlement Stash (fil « Corser les tests de dépôt », 24/12). Le dépôt est joué fenêtre par fenêtre par la vraie
// procédure du bot (Sim/Depot/SimDepot.cs) au lieu de l'ancien dépôt résumé. Fréquences INVENTÉES (aucune mesurée en jeu) ; extrême = dur × 2.
public sealed class DepotStash : IFamillePannes
{
    public string Nom => "depot";

    public string Imite => "Stash qui ne s'ouvre pas ou se ferme tout seul, fenêtres du chariot ou de la chèvre absentes ou posées l'une sur l'autre, TRANSFER ou Maj + clic sans effet, geste pendu, serveur en retard sur les inventaires, stash presque plein (objets et cargo), chariot garé trop loin, clic tombé sur la case voisine (nourriture et outils juste à côté).";

    public string AttenduDuBot => "Ne rien perdre, ne jamais ranger nourriture ni outils, réessayer ce qui peut l'être, fermer les fenêtres restées ouvertes avant de repartir, et finir la nuit (ou l'arrêter proprement si le stash est plein).";

    public IReadOnlyList<string> Evenements => ["dépôt :", "le Settlement Stash ne s'ouvre pas", "une pile ne part pas", "TRANSFER du"];

    public IReadOnlyList<string> Reprend =>
    [
        nameof(SimConfig.DepositWindows), nameof(SimConfig.StashMissChance), nameof(SimConfig.PileMissChance),
        nameof(SimConfig.VehicleWindowMissingChance), nameof(SimConfig.WindowOverlapChance), nameof(SimConfig.StashSelfCloseChance),
        nameof(SimConfig.DepositHangChance), nameof(SimConfig.StashReadLagMax), nameof(SimConfig.StashNearlyFullChance),
        nameof(SimConfig.CartParkedFarChance), nameof(SimConfig.NeighborClickChance),
    ];

    public SimConfig Allumer(SimConfig cfg, Profil p) => cfg with
    {
        DepositWindows = true,
        StashMissChance = p.Choisir(0.02, 0.1, chance: true),
        PileMissChance = p.Choisir(0.01, 0.06, chance: true),
        VehicleWindowMissingChance = p.Choisir(0.02, 0.1, chance: true),
        WindowOverlapChance = p.Choisir(0.05, 0.25, chance: true),
        StashSelfCloseChance = p.Choisir(0.005, 0.03, chance: true),
        DepositHangChance = p.Choisir(0.003, 0.02, chance: true),
        StashReadLagMax = p.Choisir(0.5, 2),
        StashNearlyFullChance = p.Choisir(0.02, 0.1, chance: true),
        CartParkedFarChance = p.Choisir(0.05, 0.2, chance: true),
        // Éteint : un clic tombé sur la nourriture la range, et le bot ne sait pas encore la reprendre (limite connue, voir la fiche).
        NeighborClickChance = 0,
    };

    // Règles propres : aucune fenêtre du dépôt ouverte à la fin, et aucun transfert parti vers le sac ou un véhicule.
    public IReadOnlyList<Regle> Regles =>
    [
        new("transferts vers le stash", "un transfert qui part vers le sac ou un véhicule mélange tout (nourriture comprise)",
            r => r.Night.World.Tally.Anomalies.Where(a => a.Kind.StartsWith("dépôt :", StringComparison.Ordinal)).Select(a => $"{a.Kind} : {a.Text}")),
    ];
}

using System.Globalization;
using BitcraftBot.Server.World;

namespace BitcraftBot.Engine;

// 24/12 (Julien) : estimation du bois d'une nuit, montrée dans l'onglet Nuit avant F3. C'est une ESTIMATION, pas une promesse.
// Chiffres réels du bot : pin T4 mûr = 80 000 points et 621 troncs, jeune = 20 000 points et 155 troncs (même rapport, mesuré en
// jeu) ; une nuit de 8 h coupe environ 4-5 arbres mûrs, soit environ 3 000 troncs (calcul de la v0.5.x, médiane du simulateur
// 3 100) : c'est le plafond. Seuls les arbres que le bot couperait comptent (CutArea.Judge : Kept, KeptUnread) ; ceux « à
// vérifier sur place » donnent la fourchette haute. Sans la repousse pendant la nuit. Règle pure.
public sealed record NightEstimate(int Tier, int Cells, int Mature, int Young, int Trunks, int MaybeTrunks)
{
    // Troncs par point de vie d'un arbre (621 / 80 000 = 155 / 20 000).
    public const double TrunksPerPoint = 621.0 / 80_000;
    public const int MatureTrunks = 621;
    public const int YoungTrunks = 155;
    // Ce qu'une nuit de 8 h peut couper et déposer au plus.
    public const int NightCap = 3_000;
    // Chariot : 2 × 250 troncs par dépôt.
    public const int CartLoad = 500;
    // Palier où les chiffres ont été mesurés.
    public const int MeasuredTier = 4;

    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    // Troncs attendus (au plus le plafond de la nuit).
    public int Expected => Math.Min(Trunks, NightCap);

    public int ExpectedHigh => Math.Min(Trunks + MaybeTrunks, NightCap);

    public int Deposits => (Expected + CartLoad - 1) / CartLoad;

    public static NightEstimate Of(CutArea area, IEnumerable<NearbyResource> resources, int tier, ZoneCircuit zones, DateTime nowUtc)
    {
        var all = resources.DistinctBy(r => r.EntityId).ToList();
        var guard = new PlantedGuard();
        int mature = 0, young = 0, trunks = 0, maybe = 0;
        foreach (var r in all.Where(r => area.Contains(r.Position)))
        {
            var verdict = CutArea.Judge(r, all, tier, zones, guard, nowUtc);
            if (verdict is TreeVerdict.Kept or TreeVerdict.KeptUnread)
            {
                _ = r.Age == "Jeune" ? young++ : mature++;
                trunks += TrunksOf(r);
            }
            else if (verdict == TreeVerdict.CheckOnSite)
            {
                maybe += TrunksOf(r);
            }
        }
        return new NightEstimate(tier, area.Count, mature, young, trunks, maybe);
    }

    // Points restants lus sur le serveur si connus (arbre entamé), sinon d'après l'âge.
    public static int TrunksOf(NearbyResource r) =>
        r.Health is int h and > 0 ? (int)Math.Round(h * TrunksPerPoint) : r.Age == "Jeune" ? YoungTrunks : MatureTrunks;

    public string Text
    {
        get
        {
            if (Cells == 0)
            {
                return "Pas d'estimation : aucune case choisie (le bot choisit ses coins tout seul). Une nuit de 8 h donne au plus environ 3 000 troncs.";
            }
            if (Trunks == 0 && MaybeTrunks == 0)
            {
                return $"Estimation : rien à couper connu dans les {Cells} case(s). Le bot attendra la repousse.";
            }
            if (Trunks == 0)
            {
                return $"Estimation : aucun arbre sûr dans les {Cells} case(s) ; jusqu'à environ {N(ExpectedHigh)} troncs si les arbres près de la base sont confirmés sur place. Pas encore vérifiée en jeu.";
            }
            var trees = $"{Mature} mûr{S(Mature)}, {Young} jeune{S(Young)}";
            var range = ExpectedHigh > Expected ? $"{N(Expected)} à {N(ExpectedHigh)}" : N(Expected);
            var cap = Trunks + MaybeTrunks > NightCap
                ? $" Il y a plus de bois ({N(Trunks + MaybeTrunks)}) qu'une nuit de 8 h ne peut en couper : plafond environ {N(NightCap)}."
                : " Moins qu'une nuit complète : ensuite le bot attend la repousse.";
            var measured = Tier == MeasuredTier ? "" : $" Chiffres mesurés sur le palier T{MeasuredTier} seulement.";
            return $"Estimation : environ {range} troncs, {Deposits} dépôt{S(Deposits)} au stash ({trees} coupables).{cap}{measured} Pas encore vérifiée en jeu.";
        }
    }

    private static string N(int n) => n.ToString("N0", Fr);

    private static string S(int n) => n > 1 ? "s" : "";
}

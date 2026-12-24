using System.Reflection;

namespace BitcraftBot.Sim.Corses;

// Toutes les pannes du simulateur d'avant le cadre (23-24/12 : serveur, gestes, ennemis, chariot, autres joueurs…), aux valeurs des
// scénarios « realiste » et « dur » (extrême = dur × 2). Pas une vraie famille : elle garde ces pannes dans les nuits « toutes » tant qu'aucune
// famille ne les a reprises. Une famille qui déclare un réglage dans Reprend le retire d'ici TOUTE SEULE : ce fichier n'a pas à changer.
public sealed class Heritage : IFamillePannes
{
    public const string NomFixe = "heritage";

    // Réglages d'avant le cadre : vrai = chance (plafonnée à 0,9 en extrême), faux = fréquence ou durée (doublée en extrême).
    public static readonly IReadOnlyDictionary<string, bool> Reglages = new Dictionary<string, bool>
    {
        [nameof(SimConfig.StuckPerHour)] = false,
        [nameof(SimConfig.HangPerHour)] = false,
        [nameof(SimConfig.EnemyPerHour)] = false,
        [nameof(SimConfig.OutagePerHour)] = false,
        [nameof(SimConfig.DisconnectPerHour)] = false,
        [nameof(SimConfig.UnknownWindowPerHour)] = false,
        [nameof(SimConfig.HitMissChance)] = true,
        [nameof(SimConfig.RivalPerHour)] = false,
        [nameof(SimConfig.ZoneWipePerHour)] = false,
        [nameof(SimConfig.LagPerHour)] = false,
        [nameof(SimConfig.CartStuckPerHour)] = false,
        [nameof(SimConfig.CartFarPerHour)] = false,
        [nameof(SimConfig.KillerShare)] = true,
        [nameof(SimConfig.BurstPerHour)] = false,
        [nameof(SimConfig.PrefillBag)] = false,
        [nameof(SimConfig.KeyLostChance)] = true,
        [nameof(SimConfig.KeyDelayMax)] = false,
        [nameof(SimConfig.DropRefusedChance)] = true,
        [nameof(SimConfig.StashMissChance)] = true,
        [nameof(SimConfig.PileMissChance)] = true,
        [nameof(SimConfig.HiddenTreeShare)] = true,
        [nameof(SimConfig.WalkError)] = false,
        [nameof(SimConfig.EscapeLostChance)] = true,
        [nameof(SimConfig.SignInLostChance)] = true,
    };

    public string Nom => NomFixe;

    public string Imite => "Pannes d'avant le cadre, pas encore rangées en familles : serveur coupé ou lent, déconnexion, gestes refusés, ennemis, chariot coincé ou loin, autre joueur, zone vidée, sac plein au départ, premier coup raté.";

    public string AttenduDuBot => "Finir la nuit sans aide, comme dans les campagnes « realiste » et « dur » d'avant.";

    // Ce qu'elle allume vraiment : tout sauf ce que les autres familles ont repris.
    public IReadOnlyList<string> Reprend => Reglages.Keys.Except(Registre.Familles.Where(f => f.Nom != NomFixe).SelectMany(f => f.Reprend)).ToList();

    public IReadOnlyList<string> Evenements =>
        ["bloqué", "marche figée", "ennemi", "coupure", "déconnexion", "fenêtre inconnue", "autre joueur", "zone vidée", "serveur", "chariot", "rafale", "geste sans effet", "maj+b"];

    public SimConfig Allumer(SimConfig cfg, Profil profil)
    {
        var src = SimConfig.Scenario(profil == Profil.Realiste ? "realiste" : "dur", cfg.Seed);
        var x = profil == Profil.Extreme ? 2.0 : 1.0;
        var copie = cfg with { };
        foreach (var nom in Reprend)
        {
            var prop = typeof(SimConfig).GetProperty(nom, BindingFlags.Public | BindingFlags.Instance)!;
            var v = prop.GetValue(src)!;
            prop.SetValue(copie, v is double d ? (Reglages[nom] ? Math.Min(0.9, d * x) : d * x) : v);
        }
        return copie;
    }
}

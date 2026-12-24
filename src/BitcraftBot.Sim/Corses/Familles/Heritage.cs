namespace BitcraftBot.Sim.Corses;

// Toutes les pannes du simulateur d'avant le cadre (23-24/12 : serveur, gestes, ennemis, chariot, autres joueurs…), aux valeurs des
// scénarios « realiste » et « dur ». Pas une vraie famille : elle garde ces pannes dans les nuits « toutes » tant qu'aucune famille ne les a
// reprises. QUAND UNE FAMILLE REPREND DES RÉGLAGES, LES RETIRER D'ICI (seul fichier partagé à toucher en ajoutant une famille).
public sealed class Heritage : IFamillePannes
{
    public const string NomFixe = "heritage";

    public string Nom => NomFixe;

    public string Imite => "Pannes d'avant le cadre, pas encore rangées en familles : serveur coupé ou lent, déconnexion, maintenance absente, gestes refusés, ennemis, chariot coincé ou loin, autre joueur, zone vidée, sac plein au départ, premier coup raté.";

    public string AttenduDuBot => "Finir la nuit sans aide, comme dans les campagnes « realiste » et « dur » d'avant.";

    public SimConfig Allumer(SimConfig cfg, Profil profil)
    {
        var src = SimConfig.Scenario(profil == Profil.Realiste ? "realiste" : "dur", cfg.Seed);
        var x = profil == Profil.Extreme ? 2.0 : 1.0;
        double C(double v) => Math.Min(0.9, v * x);
        return cfg with
        {
            StuckPerHour = src.StuckPerHour * x, HangPerHour = src.HangPerHour * x, EnemyPerHour = src.EnemyPerHour * x,
            OutagePerHour = src.OutagePerHour * x, DisconnectPerHour = src.DisconnectPerHour * x, UnknownWindowPerHour = src.UnknownWindowPerHour * x,
            HitMissChance = C(src.HitMissChance),
            RivalPerHour = src.RivalPerHour * x, ZoneWipePerHour = src.ZoneWipePerHour * x, LagPerHour = src.LagPerHour * x,
            CartStuckPerHour = src.CartStuckPerHour * x, CartFarPerHour = src.CartFarPerHour * x, KillerShare = C(src.KillerShare),
            BurstPerHour = src.BurstPerHour * x, PrefillBag = src.PrefillBag,
            KeyLostChance = C(src.KeyLostChance), KeyDelayMax = src.KeyDelayMax * x, DropRefusedChance = C(src.DropRefusedChance),
            StashMissChance = C(src.StashMissChance), PileMissChance = C(src.PileMissChance), HiddenTreeShare = C(src.HiddenTreeShare),
            WalkError = src.WalkError * x, EscapeLostChance = C(src.EscapeLostChance), SignInLostChance = C(src.SignInLostChance),
        };
    }
}

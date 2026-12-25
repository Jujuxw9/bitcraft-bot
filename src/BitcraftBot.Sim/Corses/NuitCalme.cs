namespace BitcraftBot.Sim.Corses;

// La nuit de base des tests corsés : l'objectif de Julien (8 h, T4, relief, forêts autour du stash, arbres plantés à côté) SANS AUCUNE panne.
// Chaque famille allumée y ajoute les siennes : une famille seule montre ce qu'ELLE casse. Garde ce qui n'est pas une panne mais le jeu
// lui-même (temps de choix d'un arbre, petits objets qui apparaissent en frappant).
public static class NuitCalme
{
    public static SimConfig Pour(int graine) => SimConfig.Scenario("objectif", graine).PerfectGestures() with
    {
        StuckPerHour = 0, HangPerHour = 0, EnemyPerHour = 0, OutagePerHour = 0, DisconnectPerHour = 0, UnknownWindowPerHour = 0,
        HitMissChance = 0, MenuSignOut = false, ChooseSeconds = 11, SpawnPerDamage = 0.0045, GoatSlotCapacity = 100,
        // 25/12 : la VRAIE procédure du dépôt (DepositProcedure sur fenêtres simulées), sans panne de fenêtre (famille « depot » pour elles).
        DepositWindows = true,
    };
}

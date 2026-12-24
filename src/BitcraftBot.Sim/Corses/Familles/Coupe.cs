namespace BitcraftBot.Sim.Corses;

// Famille « coupe » (fil « Corser les tests de coupe », 24/12) : ce qui arrive entre l'arrivée près d'un arbre et sa chute.
// Gestes du jeu suivis (memory/technique/visee-et-coupe-2026-12-22.md, code officiel extract.rs) : M touche la PREMIÈRE forme sous
// la souris, quel que soit son type ; un arbre mûr fait apparaître de petits objets autour de lui ; le bois va au véhicule à
// 15 petites cases de l'arbre, sinon au sol ; l'endurance vide arrête les coups (repos ≈ 35 s) ; la repousse suit les données du jeu.
// Fréquences et durées : TOUTES INVENTÉES (marquées « inventé »), aucune mesurée en jeu. Extrême = dur × 2.
// Le chariot plein au milieu d'un arbre et les troncs tombés au sol arrivent d'eux-mêmes (sac et chariot qui se remplissent) :
// la règle commune « aucun objet perdu » les surveille déjà.
public sealed class Coupe : IFamillePannes
{
    public string Nom => "coupe";

    public string Imite => "Premier coup raté ou arbre jamais frappable, mauvais arbre touché par M (voisin ou arbre devant sur la ligne de visée), arbre pris ou abattu par un autre joueur, zone vidée, arbre planté par un joueur tout près pendant la nuit, repousse plus lente que l'heure annoncée, endurance vidée d'un coup, petits objets autour d'un arbre mûr.";

    public string AttenduDuBot => "Jamais un coup sur un arbre planté, arrêter tout de suite une coupe qui n'est pas permise, changer d'arbre sans s'acharner, attendre l'endurance et ne pas attendre sans fin une repousse en retard.";

    public IReadOnlyList<string> Evenements => ["coupe :", "autre joueur", "zone vidée"];

    public IReadOnlyList<string> Reprend =>
    [
        nameof(SimConfig.HitMissChance), nameof(SimConfig.HiddenTreeShare), nameof(SimConfig.RivalPerHour), nameof(SimConfig.ZoneWipePerHour),
        nameof(SimConfig.SpawnPerDamage),
    ];

    // Réaliste et dur : valeurs des scénarios « realiste » et « dur » d'avant (déjà estimées). Petits objets : 0,45 % par point
    // (annoncé pour Mature Pine T4) ; dur = 3 fois plus (inventé).
    public SimConfig Allumer(SimConfig cfg, Profil p) => cfg with
    {
        HitMissChance = p.Choisir(0.5, 0.67, chance: true),
        HiddenTreeShare = p.Choisir(0.05, 0.15, chance: true),
        RivalPerHour = p.Choisir(0.05, 0.3),
        ZoneWipePerHour = p.Choisir(0.02, 0.1),
        SpawnPerDamage = p.Choisir(0.0045, 0.0135),
    };

    // Chances et fréquences des pannes nouvelles (toutes inventées).
    public sealed record Reglage(double MauvaisArbre, double PlanteParHeure, double RepousseLente, double RetardMaxMin, double EnduranceParHeure, double OutilParHeure);

    public static Reglage Pour(Profil p) => new(
        MauvaisArbre: p.Choisir(0.05, 0.2, chance: true),       // inventé : M touche une autre forme que l'arbre visé
        PlanteParHeure: p.Choisir(0.1, 0.5),                    // inventé : un joueur plante un arbre près d'un arbre sauvage
        RepousseLente: p.Choisir(0.2, 0.6, chance: true),       // inventé : part des arbres qui repoussent en retard
        RetardMaxMin: p.Choisir(45, 120),                       // inventé : retard de 10 min à ce maximum
        EnduranceParHeure: p.Choisir(0.3, 1.5),                 // inventé : endurance vidée d'un coup (course, effet)
        // 24/12 (PR 100) : remis à 0 dans TOUS les profils. Données du jeu 1.1 : aucune recette n'use l'outil (tool_durability_lost = 0)
        // et aucun objet n'a d'usure (item_desc.durability = 0) : une hache ne casse pas. Réglage gardé si le jeu change.
        OutilParHeure: 0);

    public void Brancher(SimWorld world, Random tirage, Profil profil)
    {
        var r = Pour(profil);
        world.AimRedirect = tree => MauvaisArbre(world, tirage, r, tree);
        var vus = new HashSet<ulong>();
        world.FaultHooks.Add(sec =>
        {
            if (Tire(tirage, r.PlanteParHeure, sec))
            {
                PlanterPres(world, tirage);
            }
            // Repousse : décidée une fois, au moment où l'arbre devait revenir.
            foreach (var t in world.Trees)
            {
                if (!t.Alive && t.RegrowAt is { } at && t.AnnouncedAt == at && at <= world.Now + TimeSpan.FromSeconds(sec) && vus.Add(t.Id ^ (ulong)at.Ticks))
                {
                    if (tirage.NextDouble() < r.RepousseLente)
                    {
                        var retard = TimeSpan.FromMinutes(10 + tirage.NextDouble() * (r.RetardMaxMin - 10));
                        t.Delay(retard);
                        world.Tally.Events.Add((world.Now, "coupe : repousse lente", $"« {t.Name} » revient {retard.TotalMinutes:0} min après l'heure annoncée"));
                    }
                }
            }
            if (Tire(tirage, r.EnduranceParHeure, sec))
            {
                world.DrainStamina();
                world.Tally.Events.Add((world.Now, "coupe : endurance vide", world.Cutting is { } c ? $"pendant la coupe de « {c.Name} »" : "hors coupe"));
            }
            if (!world.ToolBroken && Tire(tirage, r.OutilParHeure, sec))
            {
                world.ToolBroken = true;
                world.Tally.Events.Add((world.Now, "coupe : outil cassé", "hache cassée, aucune rechange : plus aucun coup ne porte"));
            }
        });
    }

    private static bool Tire(Random tirage, double parHeure, double sec) => parHeure > 0 && tirage.NextDouble() < parHeure * sec / 3600;

    // M touche la première forme sous la souris : un arbre DEVANT sur la ligne personnage → arbre (à 0,8 case de la ligne), sinon un
    // voisin à 1,5 case de l'arbre visé. Plantés compris : c'est le danger que le bot doit écarter AVANT le coup.
    public static SimTree MauvaisArbre(SimWorld world, Random tirage, Reglage r, SimTree vise)
    {
        if (tirage.NextDouble() >= r.MauvaisArbre)
        {
            return vise;
        }
        var me = world.Me;
        var ligne = vise.Pos - me;
        var longueur = ligne.Length;
        var devant = world.Trees.Where(t => t.Alive && t != vise && longueur > 0.5).Select(t =>
        {
            var v = t.Pos - me;
            var along = (v.E * ligne.E + v.N * ligne.N) / longueur;
            var cote = Math.Abs(v.E * ligne.N - v.N * ligne.E) / longueur;
            return (t, along, cote);
        }).Where(x => x.along > 0.3 && x.along < longueur - 0.3 && x.cote <= 0.8).OrderBy(x => x.along).Select(x => x.t).FirstOrDefault();
        var voisins = world.Trees.Where(t => t.Alive && t != vise && t.Pos.DistanceTo(vise.Pos) <= 1.5).ToList();
        var touche = devant ?? (voisins.Count > 0 ? voisins[tirage.Next(voisins.Count)] : null);
        if (touche is null)
        {
            return vise;
        }
        world.Tally.Events.Add((world.Now, "coupe : mauvais arbre", $"M touche « {touche.Name} »{(touche.Planted ? " (PLANTÉ)" : "")} au lieu de « {vise.Name} »{(devant is not null ? ", devant sur la ligne" : "")}"));
        return touche;
    }

    // Un joueur plante un arbre à 1 à 2,5 cases d'un arbre sauvage du palier proche du bot (une fois sur deux, celui qu'il coupe).
    public static void PlanterPres(SimWorld world, Random tirage)
    {
        var proches = world.Trees.Where(t => t.Alive && !t.Planted && t.Pos.DistanceTo(world.Me) <= 25).ToList();
        var pres = world.Cutting is { Planted: false } c && tirage.NextDouble() < 0.5 ? c : proches.Count > 0 ? proches[tirage.Next(proches.Count)] : null;
        if (pres is null)
        {
            return;
        }
        var a = tirage.NextDouble() * Math.PI * 2;
        var d = 1 + tirage.NextDouble() * 1.5;
        var t = world.AddTree(pres.Tier, pres.Pos + new P(Math.Cos(a) * d, Math.Sin(a) * d), 3090, "Planted Pine Tree");
        world.Tally.Events.Add((world.Now, "coupe : arbre planté", $"« {t.Name} » planté à {d:0.0} cases de « {pres.Name} »{(pres == world.Cutting ? " (celui du bot)" : "")}"));
    }
}

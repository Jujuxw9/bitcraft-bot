namespace BitcraftBot.Sim.Corses;

// Famille DANGERS (fil « Corser les tests de dangers », 24/12). Gestes du jeu repris de memory/technique/client-profond/09-danger-et-mort.md
// et du code officiel (player_death.rs, player_respawn.rs : « Get Up » refusé 15 s, relevé à 10 de vie, protégé 30 s ; starving_agent.rs :
// la faim vide la vie ; froid de Snowy Peaks : 2 de vie par seconde, ClimateDamage). Règles de Julien : toujours fuir, à terre « Get Up »
// et jamais « Go Home », arrêt après 5 morts.
// TOUTES les fréquences, durées et tailles de meute sont INVENTÉES (aucune mesurée en jeu).
public sealed class Dangers : IFamillePannes
{
    public string Nom => "dangers";

    public string Imite => "Ennemis seuls ou en meute, ennemi posté sur l'arbre, le stash ou le chariot, attaque pendant une coupe, un dépôt ou une attente, fuite cernée, tueurs qui reviennent (morts à répétition), « Get Up » sans effet, faim et endurance vidées, plus de nourriture, coup de froid.";

    public string AttenduDuBot => "Toujours fuir, à terre « Get Up » (jamais « Go Home ») et réessayer s'il n'a rien fait, ne jamais rester à terre, s'arrêter à la 5e mort avec la raison, sinon finir la nuit.";

    public IReadOnlyList<string> Evenements => ["danger :", "ennemi", "« Get Up » sans effet"];

    public IReadOnlyList<string> Reprend =>
        [nameof(SimConfig.EnemyPerHour), nameof(SimConfig.KillerShare), nameof(SimConfig.GetUpLostChance)];

    public SimConfig Allumer(SimConfig cfg, Profil p) => cfg with
    {
        EnemyPerHour = p.Choisir(0.15, 1.5),
        KillerShare = p.Choisir(0.1, 0.4, chance: true),
        GetUpLostChance = p.Choisir(0.1, 0.4, chance: true),
    };

    // Morsures du jeu (coup moyen) : Jakyl 12, Alpha Jakyl 21 (tueur, comme KillerShare), King Jakyl 51 (nid de tueurs). Vie pleine = 100.
    private const double Bite = SimEnemy.JakylBite, Killer = SimEnemy.AlphaBite, Nest = SimEnemy.KingBite;

    public void Brancher(SimWorld w, Random r, Profil p)
    {
        var x = new Tirage(w, r);
        // Nid de tueurs (morts à répétition, arrêt attendu à la 5e mort) : seulement en extrême, où une nuit ratée n'est pas un défaut.
        double meute = p.Choisir(0.05, 0.6), poste = p.Choisir(0.05, 0.5), coupe = p.Choisir(0.1, 1), depot = p.Choisir(1, 6),
            attente = p.Choisir(0.2, 2), nid = p == Profil.Extreme ? 0.3 : 0, vide = p.Choisir(0.1, 0.5), froid = p.Choisir(0.05, 0.3),
            sansNourriture = p.Choisir(0.05, 0.3, chance: true), tueurs = p.Choisir(0.1, 0.4, chance: true);
        var froidMax = p.Choisir(30, 60);
        DateTimeOffset? nourritureAt = null, nidUntil = null, froidUntil = null, downSince = null;
        w.FaultHooks.Add(sec =>
        {
            var now = w.Now;
            nourritureAt ??= r.NextDouble() < sansNourriture ? now + TimeSpan.FromHours(r.NextDouble() * 6) : DateTimeOffset.MaxValue;

            // Règle de Julien : à terre, « Get Up ». Rester à terre plus de 3 min pendant que le bot tourne = défaut.
            downSince = w.Down ? downSince ?? now : null;
            if (downSince is { } ds && now - ds > TimeSpan.FromMinutes(3) && w.Tally.Deaths < 5)
            {
                w.Tally.Anomaly(now, "à terre trop longtemps", $"à terre depuis {(now - ds).TotalMinutes:0} min sans « Get Up » réussi");
            }
            if (w.Down)
            {
                return;
            }

            if (x.Roll(meute, sec))
            {
                // Une fois sur trois : cernée (ennemis répartis tout autour), sinon du même côté.
                var n = 2 + r.Next(p == Profil.Realiste ? 2 : 3);
                var ring = r.NextDouble() < 1.0 / 3;
                var a0 = r.NextDouble() * Math.PI * 2;
                for (var i = 0; i < n; i++)
                {
                    var a = ring ? a0 + i * Math.PI * 2 / n : a0 + (r.NextDouble() - 0.5) * 0.8;
                    x.Spawn(w.Me, a, 12 + r.NextDouble() * 4, TimeSpan.FromMinutes(8 + r.NextDouble() * 7), r.NextDouble() < tueurs ? Killer : Bite);
                }
                x.Note("meute", $"{n} ennemis {(ring ? "tout autour (fuite cernée)" : "du même côté")}");
            }
            if (x.Roll(poste, sec))
            {
                // Posté là où le bot doit aller : il garde l'endroit (laisse de 15 cases) entre 10 et 25 min.
                var places = new List<(string, P)> { ("le stash", w.StashAt) };
                if (w.Cutting is { } t)
                {
                    places.Add(("l'arbre", t.Pos));
                }
                if (w.Cart.Out && !w.Cart.Held)
                {
                    places.Add(("le chariot", w.Cart.Pos));
                }
                var (what, at) = places[r.Next(places.Count)];
                x.Spawn(at, r.NextDouble() * Math.PI * 2, 1.5, TimeSpan.FromMinutes(10 + r.NextDouble() * 15), r.NextDouble() < tueurs ? Killer : Bite);
                x.Note("posté", $"ennemi posté sur {what} ({at})");
            }
            // Attaque pendant une action : la fréquence ne court que pendant l'action.
            var (doing, rate) = w.Cutting is not null ? ("la coupe", coupe)
                : w.Me.DistanceTo(w.StashAt) <= 6 ? ("le dépôt", depot)
                : w.Dest is null ? ("une attente", attente) : ("", 0);
            if (x.Roll(rate, sec))
            {
                x.Spawn(w.Me, r.NextDouble() * Math.PI * 2, 8, TimeSpan.FromMinutes(8), r.NextDouble() < tueurs ? Killer : Bite);
                x.Note("attaque", $"attaque pendant {doing}");
            }
            if (nidUntil is null && x.Roll(nid, sec))
            {
                nidUntil = now + TimeSpan.FromMinutes(40);
                x.Note("nid de tueurs", "40 min : un tueur revient dès que le précédent part (morts à répétition)");
            }
            if (nidUntil is { } nu && now < nu && !w.Pack.Any(e => e.Bite >= Nest))
            {
                x.Spawn(w.Me, r.NextDouble() * Math.PI * 2, 7, TimeSpan.FromMinutes(4), Nest);
            }
            if (x.Roll(vide, sec))
            {
                w.Drain(satiation: 0, stamina: 0);
                x.Note("faim et endurance vides", "faim et endurance à 0 d'un coup");
            }
            if (now >= nourritureAt)
            {
                nourritureAt = DateTimeOffset.MaxValue;
                var n = w.Bag.Where(s => SimWorld.IsFood(s.Item)).Sum(s => s.Qty);
                w.Bag.RemoveAll(s => SimWorld.IsFood(s.Item));
                w.Touch();
                x.Note("plus de nourriture", $"{n} repas disparus du sac");
            }
            if ((froidUntil is null || now >= froidUntil) && x.Roll(froid, sec))
            {
                var len = 15 + r.NextDouble() * (froidMax - 15);
                froidUntil = now + TimeSpan.FromSeconds(len);
                x.Note("froid", $"coup de froid {len:0} s (2 de vie par seconde)");
            }
            if (froidUntil is { } fu && now < fu)
            {
                w.Hurt(2 * sec, "froid", climate: true);
            }
        });
    }

    public IReadOnlyList<Regle> Regles =>
    [
        new("au plus 5 morts", "règle de Julien : arrêt du bot à la 5e mort",
            r => r.Night.World.Tally.Deaths > 5 ? [$"{r.Night.World.Tally.Deaths} morts"] : []),
        new("arrêt expliqué à la 5e mort", "après 5 morts, le bot s'arrête et dit pourquoi",
            r => r.Night.World.Tally.Deaths >= 5 && !(r.Night.EndReason.Contains("mort", StringComparison.OrdinalIgnoreCase)
                    || r.Night.Stops.Any(s => s.Reason.Contains("mort", StringComparison.OrdinalIgnoreCase)))
                ? [$"5 morts sans arrêt qui le dise (fin : {r.Night.EndReason})"] : []),
    ];

    private sealed class Tirage(SimWorld w, Random r)
    {
        public bool Roll(double perHour, double sec) => perHour > 0 && r.NextDouble() < perHour * sec / 3600;

        public void Spawn(P around, double angle, double dist, TimeSpan stays, double bite) =>
            w.Pack.Add(new SimEnemy(around + new P(Math.Cos(angle) * dist, Math.Sin(angle) * dist), w.Now + stays) { Bite = bite });

        public void Note(string kind, string text)
        {
            w.Tally.Events.Add((w.Now, $"danger : {kind}", text));
            w.Touch();
        }
    }
}

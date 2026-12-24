namespace BitcraftBot.Sim.Corses;

// Pannes du SERVEUR (fil « Corser les tests de serveur », 24/12). Vrai comportement du jeu : mémoire « pannes-serveur » (PR 71, 77),
// D-133 (relance toujours, bot avant le jeu), D-142/D-143 (voile « Signed out », jeu revenu avant le bot, compte pris ailleurs).
// TOUTES les fréquences et durées sont INVENTÉES (aucune mesurée en jeu) : réaliste = ce qui paraît plausible, dur = bien plus souvent.
//
// Pannes déjà dans SimWorld (réglages repris d'Héritage) : lecture en retard (OutagePerHour), coupure courte (DisconnectPerHour),
// serveur lent sans panne signalée (LagPerHour), rafales (BurstPerHour), retour en jeu ou bouton du voile ratés (SignInLostChance),
// maintenance 10 à 90 min, jeu revenu seul en jeu une fois sur deux (MaintenancePerHour).
// Pannes ajoutées ici par crochets, sans toucher au monde :
// - liaison muette (« serveur muet », liaison gelée) : lecteur connecté mais plus rien ne vient, 3 à 40 min ; guérie par la reconnexion
//   du lecteur (approximation : quand le jeu est sorti de la partie, le bot a forcément reconnecté son lecteur avant d'y rentrer) ;
// - panne visée PENDANT un coup, un trajet ou un dépôt (au début du geste, 1 à 30 s après) : coupure courte, lecture en retard ou
//   coupure longue ;
// - coupure longue : serveur fermé 3 à 25 min, jeu revenu seul avant le bot une fois sur deux, sinon à l'écran de connexion ;
// - relance refusée plusieurs fois : après une coupure, serveur plein ou en file d'attente 10 à 60 min (« ENTER » sans effet) ;
// - seconde panne PENDANT l'attente d'une relance : nouvelle coupure, lecture en retard ou serveur refermé ;
// - compte pris ailleurs (voile « Logged in elsewhere ») : jamais tiré au hasard (ruinerait la nuit), joué par un test : arrêt définitif.
// Pas imité : jeu planté ou fermé (le simulateur garde le jeu ouvert : relance par Steam jamais jouée), vrai serveur, vraies files.
public sealed class Serveur : IFamillePannes
{
    public string Nom => "serveur";

    public string Imite => "Lecture du serveur en retard ou muette, coupures courtes et longues, maintenance, panne pendant un coup, un trajet ou un dépôt, seconde panne pendant une relance, jeu revenu avant le bot ou après, retour en jeu refusé plusieurs fois.";

    public string AttenduDuBot => "Attendre le serveur sans rien casser, se relancer toujours (D-133 : bot avant le jeu), ne jamais rentrer après un compte pris ailleurs, et finir la nuit.";

    public IReadOnlyList<string> Evenements => ["serveur :", "serveur en retard", "serveur lent", "coupure", "maintenance", "rafale"];

    public IReadOnlyList<string> Reprend =>
    [
        nameof(SimConfig.OutagePerHour), nameof(SimConfig.DisconnectPerHour), nameof(SimConfig.LagPerHour), nameof(SimConfig.BurstPerHour),
        nameof(SimConfig.SignInLostChance), nameof(SimConfig.MaintenancePerHour),
    ];

    // Inventé : réaliste ≈ une coupure toutes les 10 h, une lecture en retard toutes les 4 h, une maintenance par semaine de nuits.
    public SimConfig Allumer(SimConfig cfg, Profil p) => cfg with
    {
        OutagePerHour = p.Choisir(0.25, 2),
        DisconnectPerHour = p.Choisir(0.1, 1),
        LagPerHour = p.Choisir(0.2, 0.3),
        BurstPerHour = p.Choisir(0.02, 0.1),
        SignInLostChance = p.Choisir(0.05, 0.15, chance: true),
        MaintenancePerHour = p.Choisir(0.02, 0.15),
    };

    // Intensités des pannes ajoutées (inventées).
    public sealed record Reglages(double MutePerHour, double DuringGestureChance, double LongCutPerHour, double RefusedChance, double DuringWaitPerHour)
    {
        public static Reglages Pour(Profil p) => new(
            MutePerHour: p.Choisir(0.03, 0.3),
            DuringGestureChance: p.Choisir(0.003, 0.03, chance: true),
            LongCutPerHour: p.Choisir(0.03, 0.3),
            RefusedChance: p.Choisir(0.05, 0.3, chance: true),
            DuringWaitPerHour: p.Choisir(0.3, 2));
    }

    public void Brancher(SimWorld world, Random tirage, Profil profil) => Pannes.Brancher(world, tirage, Reglages.Pour(profil));

    // Règle propre : après le voile « Logged in elsewhere », le bot ne rentre plus jamais et la nuit finit sur cet arrêt.
    public IReadOnlyList<Regle> Regles =>
    [
        new("compte pris ailleurs = arrêt", "le bot ne dispute jamais le compte (D-143)",
            r => r.Night.World.ElsewhereVeil && r.Night.LostKind != "compte pris ailleurs"
                ? [$"compte pris ailleurs, mais la nuit finit sur : {r.Night.EndReason}"]
                : []),
    ];

    // Le moteur des pannes ajoutées, à part pour les tests (Pannes.Brancher sur un monde, Pannes.PrendreAilleurs).
    public sealed class Pannes
    {
        private readonly SimWorld _w;
        private readonly Random _t;
        private readonly Reglages _r;
        private const string Muet = "serveur muet depuis 10 s";
        private bool _muted;
        private (bool Cut, bool Walk, bool Stash) _was;
        private (DateTimeOffset At, string Where)? _aimed;

        private Pannes(SimWorld w, Random t, Reglages r) => (_w, _t, _r) = (w, t, r);

        public static Pannes Brancher(SimWorld w, Random t, Reglages r)
        {
            var p = new Pannes(w, t, r);
            w.FaultHooks.Add(p.DuringTask);
            w.WaitHooks.Add(p.DuringWait);
            return p;
        }

        private bool Roll(double perHour, double sec) => perHour > 0 && _t.NextDouble() < perHour * sec / 3600;

        private void Event(string kind, string text) => _w.Tally.Events.Add((_w.Now, $"serveur : {kind}", text));

        private void DuringTask(double sec)
        {
            Heal();
            if (_w.Trouble is null && Roll(_r.MutePerHour, sec))
            {
                var len = TimeSpan.FromMinutes(3 + _t.NextDouble() * 37);
                _w.TroubleUntil = _w.Now + len;
                _w.TroubleText = Muet;
                _muted = true;
                Event("liaison muette", $"lecteur connecté mais muet pendant {len.TotalMinutes:0} min (guéri par sa reconnexion)");
            }
            if (Roll(_r.LongCutPerHour, sec))
            {
                LongCut("au hasard");
                return;
            }
            // Panne visée au début d'un coup, d'un trajet ou d'un dépôt.
            var now = (Cut: _w.Cutting is not null, Walk: _w.Dest is not null, Stash: _w.Me.DistanceTo(_w.StashAt) <= 6);
            if (_aimed is null)
            {
                var where = now.Cut && !_was.Cut ? "pendant un coup" : now.Walk && !_was.Walk ? "pendant un trajet" : now.Stash && !_was.Stash ? "pendant un dépôt" : null;
                if (where is not null && _t.NextDouble() < _r.DuringGestureChance)
                {
                    _aimed = (_w.Now + TimeSpan.FromSeconds(1 + _t.NextDouble() * 29), where);
                }
            }
            _was = now;
            if (_aimed is { } a && _w.Now >= a.At)
            {
                _aimed = null;
                switch (_t.Next(3))
                {
                    case 0:
                        Event("coupure visée", a.Where);
                        Cut();
                        break;
                    case 1:
                        var len = TimeSpan.FromSeconds(20 + _t.NextDouble() * 340);
                        _w.TroubleUntil = _w.Now + len;
                        _w.TroubleText = "lecture du serveur en retard";
                        Event("lecture en retard visée", $"{a.Where}, {len.TotalSeconds:0} s");
                        break;
                    default:
                        LongCut(a.Where);
                        break;
                }
            }
        }

        // Pendant l'attente d'une relance : une seconde panne.
        private void DuringWait(double sec)
        {
            Heal();
            if (!Roll(_r.DuringWaitPerHour, sec))
            {
                return;
            }
            if (_w.SignedIn && !_w.LinkClosed)
            {
                if (_t.Next(2) == 0)
                {
                    Event("seconde panne pendant la relance", "coupure");
                    Cut();
                }
                else
                {
                    var len = TimeSpan.FromSeconds(20 + _t.NextDouble() * 340);
                    _w.TroubleUntil = _w.Now + len;
                    _w.TroubleText = "lecture du serveur en retard";
                    Event("seconde panne pendant la relance", $"lecture en retard {len.TotalSeconds:0} s");
                }
            }
            else if (!_w.SignedIn && !_w.ServerDown)
            {
                var len = TimeSpan.FromMinutes(3 + _t.NextDouble() * 20);
                // Serveur fermé = la liaison du bot tombe aussi (comme une maintenance) ; seule la file d'attente laisse la liaison ouverte.
                _w.ServerDownUntil = _w.Now + len;
                _w.LinkClosed = true;
                Event("seconde panne pendant la relance", $"serveur refermé {len.TotalMinutes:0} min, liaison du bot coupée");
            }
        }

        // Liaison muette guérie : le jeu est sorti de la partie (le bot reconnecte son lecteur avant d'y rentrer).
        private void Heal()
        {
            if (_muted && (!_w.SignedIn || _w.TroubleUntil is not { } u || _w.Now >= u))
            {
                _muted = false;
                if (_w.TroubleText == Muet)
                {
                    _w.TroubleUntil = null;
                }
            }
        }

        // Coupure courte ; parfois le serveur refuse ensuite le retour en jeu un moment (plein, file d'attente).
        private void Cut()
        {
            _w.Disconnect();
            if (_t.NextDouble() < _r.RefusedChance)
            {
                var len = TimeSpan.FromMinutes(10 + _t.NextDouble() * 50);
                _w.ServerDownUntil = _w.Now + len;
                Event("retour en jeu refusé", $"serveur plein ou en file d'attente {len.TotalMinutes:0} min");
            }
        }

        private void LongCut(string where)
        {
            var len = TimeSpan.FromMinutes(3 + _t.NextDouble() * 22);
            var back = _t.Next(2) == 0;
            Event("coupure longue", $"{where} : serveur fermé {len.TotalMinutes:0} min, jeu {(back ? "revenu seul avant le bot" : "laissé à l'écran de connexion")}");
            _w.StartMaintenance(len, back);
        }

        // Compte pris par un autre client (Julien qui joue ailleurs) : ce jeu-ci est éjecté, voile « Logged in elsewhere ».
        public static void PrendreAilleurs(SimWorld w)
        {
            w.Disconnect();
            w.SignedOutVeil = false;
            w.ElsewhereVeil = true;
            w.Tally.Events.Add((w.Now, "serveur : compte pris ailleurs", "voile « Logged in elsewhere »"));
        }
    }
}

namespace BitcraftBot.Sim.Corses;

// Le JEU qui plante en pleine nuit (fil « Tester la reprise après un plantage du jeu », 24/12). Ce que fait le vrai serveur
// (BitCraftPublic, game/src/lib.rs identity_disconnected → handlers/player/sign_out.rs) :
// - le personnage est sorti SANS ligne « signed out » : aucune raison, aucun voile ; le lecteur du bot reste sain ;
// - l'action en cours (coupe) et la marche sont annulées ; le personnage reste sur sa monture ;
// - les véhicules et montures de l'owner sont cachés après un délai propre à chacun (show_for_secs_after_owner_logout, valeur
//   inconnue), ce qui fait descendre les passagers ; ils réapparaissent, à la même place, à la reconnexion.
// Côté PC : le processus du jeu disparaît (ni écran à lire, ni fenêtre à viser) ; le bot le relance par Steam (D-133, bot déjà
// connecté). Imité ici : plantage au hasard, plantage au début d'un coup / d'un trajet / d'un dépôt, Steam qui n'ouvre rien ou qui
// met à jour longtemps, plantage pendant le chargement qui suit la relance, descente du chariot et de la chèvre après 60 s.
// TOUTES les fréquences et durées sont INVENTÉES (aucune mesurée en jeu).
public sealed class Plantage : IFamillePannes
{
    public string Nom => "plantage";

    public string Imite => "Jeu planté en pleine nuit (au hasard ou au début d'un coup, d'un trajet, d'un dépôt), Steam qui n'ouvre rien ou met à jour longtemps, plantage pendant le chargement, descente du chariot pendant l'absence.";

    public string AttenduDuBot => "Relancer le jeu par Steam (jamais deux jeux), rentrer dans le jeu, reprendre le cycle sans perdre d'objet ni toucher d'arbre interdit, et finir la nuit.";

    public IReadOnlyList<string> Evenements => ["jeu planté"];

    public IReadOnlyList<string> Reprend => [nameof(SimConfig.GameCrashPerHour)];

    public SimConfig Allumer(SimConfig cfg, Profil p) => cfg with { GameCrashPerHour = p.Choisir(0.05, 0.4) };

    public sealed record Reglages(double DuringGestureChance, double LaunchFails, double LongUpdate, double CrashWhileLoading)
    {
        public static Reglages Pour(Profil p) => new(
            DuringGestureChance: p.Choisir(0.002, 0.02, chance: true),
            LaunchFails: p.Choisir(0.03, 0.15, chance: true),
            LongUpdate: p.Choisir(0.05, 0.2, chance: true),
            CrashWhileLoading: p.Choisir(0.05, 0.25, chance: true));
    }

    // Inventé : délai avant que les véhicules soient cachés et le personnage descendu.
    public static readonly TimeSpan HideAfter = TimeSpan.FromSeconds(60);

    public void Brancher(SimWorld world, Random tirage, Profil profil) => Pannes.Brancher(world, tirage, Reglages.Pour(profil));

    public IReadOnlyList<Regle> Regles =>
    [
        new("jeu relancé avec mesure", "pas de relance par Steam en boucle (une relance ratée ne doit pas en lancer des dizaines)",
            r => r.Night.World.SteamLaunches > 12 ? [$"{r.Night.World.SteamLaunches} lancements par Steam dans la nuit"] : []),
    ];

    public sealed class Pannes
    {
        private readonly SimWorld _w;
        private readonly Random _t;
        private readonly Reglages _r;
        private (bool Cut, bool Walk, bool Stash) _was;
        private (DateTimeOffset At, string Where)? _aimed;
        private DateTimeOffset? _crashWhileLoading;

        private Pannes(SimWorld w, Random t, Reglages r) => (_w, _t, _r) = (w, t, r);

        public static Pannes Brancher(SimWorld w, Random t, Reglages r)
        {
            var p = new Pannes(w, t, r);
            w.FaultHooks.Add(p.DuringTask);
            w.WaitHooks.Add(p.DuringWait);
            w.SteamLaunch = p.Launch;
            return p;
        }

        private bool Roll(double perHour, double sec) => perHour > 0 && _t.NextDouble() < perHour * sec / 3600;

        private void DuringTask(double sec)
        {
            if (_w.GameClosed)
            {
                return;
            }
            if (Roll(_w.Config.GameCrashPerHour, sec))
            {
                _w.CrashGame("au hasard");
                return;
            }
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
                _w.CrashGame(a.Where);
            }
        }

        private void DuringWait(double sec)
        {
            // Véhicules cachés après le délai : le personnage descend du chariot et de la chèvre.
            if (!_w.SignedIn && _w.QuietSignOut && _w.CrashedAt is { } at && _w.Now - at >= HideAfter
                && (_w.Cart.Held || _w.Goat is { Mounted: true }))
            {
                _w.Cart.Held = false;
                if (_w.Goat is { } g)
                {
                    g.Mounted = false;
                }
                _w.Tally.Events.Add((_w.Now, "jeu planté : véhicules cachés", "personnage descendu du chariot et de la chèvre (sign_out → hide_deployable)"));
            }
            if (_crashWhileLoading is { } c && _w.Now >= c)
            {
                _crashWhileLoading = null;
                if (!_w.GameClosed && !_w.SignedIn)
                {
                    _w.CrashGame("pendant le chargement après la relance");
                }
            }
        }

        private TimeSpan? Launch()
        {
            if (_t.NextDouble() < _r.LaunchFails)
            {
                return null;
            }
            var d = _t.NextDouble() < _r.LongUpdate
                ? TimeSpan.FromMinutes(5 + _t.NextDouble() * 15)
                : TimeSpan.FromSeconds(40 + _t.NextDouble() * 140);
            if (_t.NextDouble() < _r.CrashWhileLoading)
            {
                _crashWhileLoading = _w.Now + d * _t.NextDouble();
            }
            return d;
        }
    }
}

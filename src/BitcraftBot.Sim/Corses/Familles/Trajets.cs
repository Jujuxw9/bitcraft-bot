namespace BitcraftBot.Sim.Corses;

// Famille TRAJETS (fil « Corser les tests de trajets », 24/12). Imite ce qui gêne un déplacement dans le jeu, d'après les fiches
// memory/technique/ (trajets, chariot, chèvre) et l'essai raté du 24/12 (arrêt au premier trajet). TOUTES les fréquences, tailles et
// durées sont INVENTÉES (aucune mesurée en jeu) : réaliste = ce qu'on croit plausible, dur = bien plus souvent, extrême = dur × 2.
// Reprend les réglages d'Heritage qui touchent la marche ; le reste passe par Brancher (PannesTrajets) et trois petits appels dans
// SimSkills (tronçon, marche vers l'arbre, clic au sol) et SimWorld (chèvre retenue).
public sealed class Trajets : IFamillePannes
{
    public string Nom => "trajets";

    public string Imite => "Végétation serrée ou obstacle absent du relief (le personnage bute), passage trop étroit pour le chariot, chemin coupé "
        + "au retour (bâtiment, chantier), relief relu en retard en pleine nuit, chèvre qui ne suit plus ou qui se met devant le chariot, "
        + "clic au sol sans effet, chariot coincé, lâcher refusé, chariot laissé loin, marche figée, arrivée à côté du point visé.";

    public string AttenduDuBot => "Contourner ce qui bloque (cases bloquées retenues), ne pas buter sans fin au même endroit, retrouver chariot et "
        + "chèvre, ne jamais nager ni grimper, et finir la nuit sans arrêt définitif.";

    public IReadOnlyList<string> Reprend =>
    [
        nameof(SimConfig.StuckPerHour), nameof(SimConfig.HangPerHour), nameof(SimConfig.CartStuckPerHour), nameof(SimConfig.CartFarPerHour),
        nameof(SimConfig.WalkError), nameof(SimConfig.DropRefusedChance),
    ];

    public IReadOnlyList<string> Evenements => ["trajets :", "bloqué", "marche figée", "chariot coincé", "chariot loin", "lâcher refusé"];

    public SimConfig Allumer(SimConfig cfg, Profil p) => cfg with
    {
        // Valeurs « realiste » et « dur » d'avant le cadre (SimConfig.Scenario), un peu plus fortes en dur.
        StuckPerHour = p.Choisir(0.4, 1.5),
        HangPerHour = p.Choisir(0.1, 0.4),
        CartStuckPerHour = p.Choisir(0.05, 0.3),
        CartFarPerHour = p.Choisir(0.02, 0.15),
        WalkError = p.Choisir(0.5, 1.2),
        DropRefusedChance = p.Choisir(0.02, 0.1, chance: true),
    };

    public void Brancher(SimWorld world, Random tirage, Profil profil)
    {
        var pannes = new PannesTrajets(world, tirage, profil);
        world.Trajets = pannes;
        world.FaultHooks.Add(pannes.Tick);
    }

    public IReadOnlyList<Regle> Regles =>
    [
        new("chariot retrouvé", "un chariot abandonné loin du personnage, c'est la cargaison perdue pour la nuit suivante",
            r => r.Night.World is { Cart: { Out: true, Held: false } c } w && c.Pos.DistanceTo(w.Me) > 80
                ? [$"chariot laissé à {c.Pos.DistanceTo(w.Me):0} cases du personnage à la fin de la nuit"] : []),
        new("pas de butée sans fin", "buter 40 fois ou plus contre les obstacles cachés, c'est tourner en rond au même endroit",
            r => r.Night.World.Trajets is { Butees: >= 40 } t ? [$"{t.Butees} butées contre un obstacle caché ({t.ButeesMax} au même endroit)"] : []),
    ];
}

// Pannes de trajet qui n'existent pas dans SimWorld. Tirées avec la graine de la famille : même graine = même nuit.
public sealed class PannesTrajets
{
    // Obstacle absent du relief lu par le bot : cercle où le personnage bute. ChariotSeulement = passage étroit (à pied on passe).
    // Fin = null : obstacle qui reste toute la nuit. Deux obstacles laissent toujours un passage d'au moins Passage cases entre eux
    // (des obstacles soudés en mur enfermaient le personnage, graine extrême 75003 : impossible dans le jeu, défaut du simulateur).
    public sealed record Obstacle(P Centre, double Rayon, bool ChariotSeulement, string Quoi, DateTimeOffset? Fin = null);

    public const double Passage = 3;

    private bool Place(P c, double r) => Obstacles.All(o => o.Centre.DistanceTo(c) >= o.Rayon + r + Passage);

    private readonly SimWorld _w;
    private readonly Random _rng;
    private readonly Profil _p;
    private readonly Dictionary<Obstacle, int> _butees = [];
    private DateTimeOffset? _chevreRetenueJusqua;
    private P _chevreRetenueA;

    public List<Obstacle> Obstacles { get; } = [];
    public int Butees { get; private set; }
    public int ButeesMax => _butees.Count == 0 ? 0 : _butees.Values.Max();

    public PannesTrajets(SimWorld world, Random rng, Profil p)
    {
        (_w, _rng, _p) = (world, rng, p);
        // Végétation serrée, rochers, souches : entre les forêts et la colonie, jamais sur le personnage ni à 25 cases du stash.
        // Graine extrême 75102 : un passage étroit posé sur le seul accès au plateau de Riverwood fermait le stash au chariot toute
        // la nuit ; Julien y va avec son chariot, ce passage existe donc dans le jeu (défaut du simulateur). Nombre et tailles INVENTÉS.
        var n = (int)_p.Choisir(8, 18);
        var pts = world.Forests.Append(world.Riverwood).ToList();
        double e1 = pts.Min(x => x.E) - 15, e2 = pts.Max(x => x.E) + 15, n1 = pts.Min(x => x.N) - 15, n2 = pts.Max(x => x.N) + 15;
        for (var i = 0; i < n * 3 && Obstacles.Count < n; i++)
        {
            var c = new P(e1 + _rng.NextDouble() * (e2 - e1), n1 + _rng.NextDouble() * (n2 - n1));
            if (c.DistanceTo(world.Me) < 5 || c.DistanceTo(world.StashAt) < 25 || c.DistanceTo(world.Cart.Pos) < 4)
            {
                continue;
            }
            var etroit = _rng.NextDouble() < 0.4;
            var rayon = 1 + _rng.NextDouble() * 2.5;
            if (!Place(c, rayon))
            {
                continue;
            }
            Obstacles.Add(new Obstacle(c, rayon, etroit, etroit ? "passage trop étroit pour le chariot" : "végétation serrée"));
        }
        world.GoatHeld = () => _chevreRetenueJusqua is { } t && _w.Now < t;
    }

    // Point où la marche bute (un peu avant l'obstacle), ou null. Départ déjà dans l'obstacle : il en sort (jamais pris au piège).
    public P? Bute(P from, P to, bool chariot)
    {
        Obstacle? premier = null;
        var tMin = double.MaxValue;
        var d = to - from;
        var len = d.Length;
        if (len < 0.01)
        {
            return null;
        }
        foreach (var o in Obstacles)
        {
            if ((o.ChariotSeulement && !chariot) || from.DistanceTo(o.Centre) <= o.Rayon)
            {
                continue;
            }
            // Entrée du segment dans le cercle.
            var f = from - o.Centre;
            var a = len * len;
            var b = 2 * (f.E * d.E + f.N * d.N);
            var c = f.E * f.E + f.N * f.N - o.Rayon * o.Rayon;
            var disc = b * b - 4 * a * c;
            if (disc < 0)
            {
                continue;
            }
            var t = (-b - Math.Sqrt(disc)) / (2 * a);
            if (t >= 0 && t <= 1 && t < tMin)
            {
                (tMin, premier) = (t, o);
            }
        }
        if (premier is null)
        {
            return null;
        }
        Butees++;
        _butees[premier] = _butees.GetValueOrDefault(premier) + 1;
        _w.Tally.Events.Add((_w.Now, "trajets : butée", $"{premier.Quoi} à N {premier.Centre.N:0}, E {premier.Centre.E:0} (absent du relief lu)"));
        var arret = Math.Max(0, tMin - 0.3 / len);
        return from + d * arret;
    }

    // Clic au sol sans effet (sol couvert, curseur sur un objet, geste avalé). Chance INVENTÉE.
    public bool ClicPerdu()
    {
        if (_rng.NextDouble() >= _p.Choisir(0.03, 0.12, chance: true))
        {
            return false;
        }
        _w.Tally.Events.Add((_w.Now, "trajets : clic au sol perdu", "le personnage ne part pas"));
        return true;
    }

    private bool Tire(double parHeure, double sec) => parHeure > 0 && _rng.NextDouble() < parHeure * sec / 3600;

    public void Tick(double sec)
    {
        Obstacles.RemoveAll(o => o.Fin is { } f && _w.Now >= f);
        // Chemin coupé au retour : un obstacle apparaît sur la ligne entre le personnage et le stash (chantier, objets posés par un autre
        // joueur), pour 10 à 40 min. Jamais à 10 cases du stash.
        if (_w.Me.DistanceTo(_w.StashAt) > 25 && Tire(_p.Choisir(0.3, 1.2), sec))
        {
            var k = 0.3 + _rng.NextDouble() * 0.4;
            var c = _w.Me + (_w.StashAt - _w.Me) * k;
            var r = 2 + _rng.NextDouble() * 2;
            if (c.DistanceTo(_w.StashAt) >= 10 && c.DistanceTo(_w.Me) >= 6 && Place(c, r))
            {
                Obstacles.Add(new Obstacle(c, r, false, "chemin coupé (chantier ou objets posés)", _w.Now + TimeSpan.FromMinutes(10 + _rng.NextDouble() * 30)));
                _w.Tally.Events.Add((_w.Now, "trajets : chemin coupé", $"obstacle nouveau à N {c.N:0}, E {c.E:0}, entre le personnage et le stash"));
            }
        }
        // Relief relu en retard (lecteur relancé, zone pas encore chargée) : inconnu pendant 20 s à 1 ou 3 min.
        if (_w.Now >= _w.ReliefReadAt && Tire(_p.Choisir(0.2, 0.6), sec))
        {
            var s = 20 + _rng.NextDouble() * _p.Choisir(60, 180);
            _w.ReliefReadAt = _w.Now + TimeSpan.FromSeconds(s);
            _w.Tally.Events.Add((_w.Now, "trajets : relief relu", $"relief inconnu pendant {s:0} s"));
        }
        if (_w.Goat is { Out: true, Mounted: false } g)
        {
            // Chèvre qui ne suit plus (accrochée à un buisson) : elle reste sur place 1 à 4 min.
            if (_chevreRetenueJusqua is null && Tire(_p.Choisir(0.2, 0.8), sec))
            {
                _chevreRetenueJusqua = _w.Now + TimeSpan.FromSeconds(60 + _rng.NextDouble() * 180);
                _chevreRetenueA = g.Pos;
                _w.Tally.Events.Add((_w.Now, "trajets : chèvre retenue", $"la chèvre ne suit plus jusqu'à {_chevreRetenueJusqua:HH:mm:ss}"));
            }
            if (_chevreRetenueJusqua is { } fin)
            {
                if (_w.Now >= fin)
                {
                    _chevreRetenueJusqua = null;
                }
                else
                {
                    g.Pos = _chevreRetenueA;
                }
            }
            // Chèvre qui gêne : elle vient se mettre entre le personnage et le chariot posé (Maj+B la monterait au lieu du chariot).
            if (_w.Cart is { Out: true, Held: false } cart && _w.Dest is null && cart.Pos.DistanceTo(_w.Me) is > 0.8 and < 5
                && Tire(_p.Choisir(0.3, 1.2), sec))
            {
                g.Pos = _w.Me + (cart.Pos - _w.Me) * 0.3;
                _w.Touch();
                _w.Tally.Events.Add((_w.Now, "trajets : chèvre devant", "la chèvre se met entre le personnage et le chariot"));
            }
        }
    }
}

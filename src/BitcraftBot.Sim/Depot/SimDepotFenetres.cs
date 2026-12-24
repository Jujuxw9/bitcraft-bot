using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;

namespace BitcraftBot.Sim.Depot;

// Fenêtres du dépôt imitées (24/12, famille « depot »). Ce que le jeu fait, d'après le code du client lu le 22/12 (fiche
// memory/technique/depot-stash.md) :
// - M sur le stash ouvre « SETTLEMENT STASH » et le sac « INVENTORY » ; les fenêtres du chariot et de la chèvre s'ouvrent avec le sac
//   si « Open nearby deploy storage » est coché et le véhicule à 15 petites cases au plus.
// - UIState.FocusInventory : le jeu garde la liste des inventaires touchés ; les DEUX DERNIERS ont le cadre jaune, et un transfert
//   (TRANSFER, Maj + clic) va de la source vers celui des deux qui n'est pas elle. Cliquer un titre met la fenêtre devant et en dernier.
// - Fermer le stash ferme les autres. Pile refusée (stash plein) : elle reste dans la source, rien ne tombe au sol.
// À vérifier en jeu (marqué comme tel dans la fiche) : quels cadres sont jaunes juste après l'ouverture (capture du 21/12 : sac et stash),
// titre exact de la fenêtre de la chèvre. Places des fenêtres : inventées (1920 × 1080), proches des captures de Julien.
public sealed class SimDepotFenetres
{
    public const string Stash = "SETTLEMENT STASH", Bag = "INVENTORY", Cart = "CHATGPT CART (I)", Goat = "CHATGPT GOAT (I)";

    // Fenêtres ouvertes, de la plus en arrière à la plus en avant.
    private readonly List<(string Title, ScreenRect Area)> _z = [];

    // Inventaires touchés, du plus ancien au plus récent (les deux derniers sont jaunes).
    private readonly List<string> _focus = [];

    public bool Any => _z.Count > 0;

    public bool IsOpen(string title) => _z.Any(w => w.Title == title);

    public IReadOnlyList<string> Titles => _z.Select(w => w.Title).ToList();

    // Places mesurées sur la capture de Julien du 24/12 (1920 × 1080, fenêtres à leur place d'origine) : sac à gauche, stash au centre
    // (64 cases d'objets, 16 de cargo « 0/10000 »), chariot à droite (4 cases + 2 de cargo « 0/250 »), chèvre dessous (2 de cargo « 0/100 »).
    // Zone = partie sous le bandeau du titre (le bandeau fait environ 110 px).
    public static ScreenRect Home(string title) => title switch
    {
        Bag => new ScreenRect(25, 130, 305, 645),
        Stash => new ScreenRect(485, 280, 900, 480),
        Cart => new ScreenRect(1505, 500, 360, 210),
        _ => new ScreenRect(1505, 850, 360, 140),
    };

    // Ouverture par M : stash et sac, puis les véhicules à portée. overlap : une fenêtre de véhicule posée sur une autre.
    public void Open(bool cart, bool goat, Random rng, bool overlap)
    {
        Clear();
        Add(Bag, Home(Bag));
        if (cart)
        {
            Add(Cart, Home(Cart));
        }
        if (goat)
        {
            Add(Goat, Home(Goat));
        }
        Add(Stash, Home(Stash));
        if (overlap && _z.Count > 2)
        {
            // Une fenêtre de véhicule (ou le sac) se pose à moitié sur sa voisine, devant ou derrière elle.
            var i = rng.Next(_z.Count);
            var (title, area) = _z[i];
            var shift = title == Bag ? 300 + rng.Next(200) : -(300 + rng.Next(400));
            _z[i] = (title, area with { X = Math.Clamp(area.X + shift, 0, 1920 - area.Width), Y = Math.Clamp(area.Y + rng.Next(-80, 200), 120, 1080 - area.Height) });
            if (rng.Next(2) == 0)
            {
                var w = _z[i];
                _z.RemoveAt(i);
                _z.Add(w);
            }
        }
        // Cadres jaunes juste après l'ouverture : sac et stash sur la capture du 21/12, chariot et stash sur celle du 24/12 (le sac gris).
        // Les deux arrivent : tiré au sort. Le bot ne doit jamais supposer l'un ou l'autre.
        _focus.Clear();
        var vehicles = _z.Select(w => w.Title).Where(t => t != Bag && t != Stash).ToList();
        if (vehicles.Count > 0 && rng.Next(2) == 0)
        {
            _focus.Add(Bag);
            _focus.AddRange(vehicles);
        }
        else
        {
            _focus.AddRange(vehicles);
            _focus.Add(Bag);
        }
        _focus.Add(Stash);
    }

    private void Add(string title, ScreenRect area) => _z.Add((title, area));

    public void Clear()
    {
        _z.Clear();
        _focus.Clear();
    }

    // Ce que le bot voit : fenêtres sombres, titre lu, cadre jaune pour les deux derniers inventaires touchés.
    public IReadOnlyList<OpenWindow> Windows()
    {
        var yellow = _focus.TakeLast(2).ToHashSet();
        return _z.Select(w => new OpenWindow(WindowKind.Fenetre, w.Area, w.Title, Dark: true, Active: yellow.Contains(w.Title))).ToList();
    }

    public OpenWindow? Window(string title) => Windows().FirstOrDefault(w => w.Title == title);

    // Le point (x, y) tombe dans quelle fenêtre (la plus en avant) ; null : dans le monde.
    public string? At(int x, int y)
    {
        for (var i = _z.Count - 1; i >= 0; i--)
        {
            var a = _z[i].Area;
            // Bandeau du titre compris (110 px au-dessus du cadre).
            if (x >= a.X && x < a.X + a.Width && y >= a.Y - 110 && y < a.Y + a.Height)
            {
                return _z[i].Title;
            }
        }
        return null;
    }

    // Clic dans une fenêtre : elle passe devant et devient le dernier inventaire touché.
    public void Touch(string title)
    {
        var i = _z.FindIndex(w => w.Title == title);
        if (i < 0)
        {
            return;
        }
        var w = _z[i];
        _z.RemoveAt(i);
        _z.Add(w);
        _focus.Remove(title);
        _focus.Add(title);
    }

    // Croix : fermer le stash ferme tout ; un véhicule seul se ferme seul. Fermer le sac ferme aussi le stash : À VÉRIFIER en jeu.
    public void Close(string title)
    {
        if (title is Stash or Bag)
        {
            Clear();
            return;
        }
        _z.RemoveAll(w => w.Title == title);
        _focus.Remove(title);
    }

    // Où va un transfert depuis « source » : celui des deux derniers inventaires touchés qui n'est pas elle (null : aucun).
    public string? Target(string source)
    {
        var last = _focus.TakeLast(2).ToList();
        return last.Contains(source) ? last.FirstOrDefault(t => t != source) : null;
    }

    // Fenêtre d'« owner » cachée à cet endroit par une fenêtre posée DEVANT elle (le bot le prouve sur l'image par les bords).
    public bool HiddenAt(string owner, ScreenRect r) => At(r.X + r.Width / 2, r.Y + r.Height / 2) is { } top && top != owner;

    public bool InFront(string owner, string other)
    {
        var a = _z.FindIndex(w => w.Title == owner);
        var b = _z.FindIndex(w => w.Title == other);
        return a >= 0 && b >= 0 && a > b;
    }

    // Case n° « pocket » de la fenêtre du sac : grille de 5 colonnes, cases de 50 px tous les 54 px (capture du 24/12), sous la case de
    // l'outil ; cargo : rangée du bas. Au-delà de 25 cases, rangées suivantes (pas vu en jeu).
    public const int BagColumns = 5;

    public static ScreenRect BagCell(OpenWindow inventory, int pocket, int itemPockets, bool cargo) => cargo
        ? new ScreenRect(inventory.Area.X + 22, inventory.Area.Y + inventory.Area.Height - 140, 260, 50)
        : new ScreenRect(inventory.Area.X + 20 + pocket % BagColumns * 54, inventory.Area.Y + 105 + pocket / BagColumns * 54, 50, 50);

    // Bouton TRANSFER, en bas de la fenêtre d'un véhicule.
    public static ScreenRect TransferButton(OpenWindow w) => new(w.Area.X + w.Area.Width - 150, w.Area.Y + w.Area.Height - 50, 120, 34);

    // Titre lu dans le bandeau (début du bandeau, comme le fait la lecture de texte).
    public static ScreenRect TitleBox(OpenWindow w) => new(w.Area.X + 24, w.Area.Y - 80, 220, 30);
}

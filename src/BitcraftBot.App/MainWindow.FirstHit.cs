using BitcraftBot.Input.Actions;
using BitcraftBot.Input.Human;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// v0.4.38 (Julien, 28/11 : « le bot doit donner lui-même le premier coup sur l'arbre ») : à l'arrivée près de l'arbre,
// le bot lit la direction de la caméra (cône de la mini-carte), calcule où est l'arbre par rapport à elle (serveur),
// survole quelques points de l'écran de ce côté (sans cliquer), s'arrête dès qu'un contour vert apparaît, appuie sur M,
// puis attend que le serveur confirme que c'est bien CET arbre qui est frappé. Au moindre doute : rien n'est envoyé
// et Julien est invité à cliquer lui-même (comme avant).
public partial class MainWindow
{
    private const string FirstHitLog = "Premier coup";
    private const int MaxInteractTries = 2;
    private static readonly TimeSpan HoverSettle = TimeSpan.FromMilliseconds(180);
    private static readonly TimeSpan ConfirmWait = TimeSpan.FromSeconds(4);
    private readonly HumanMouse _firstHitMouse = new(new Random());

    // Vrai si le serveur a confirmé que le bot frappe l'arbre.
    private async Task<bool> FirstHitAsync(NearbyResource tree)
    {
        if (await ActionReadiness.WaitAsync(_actions.WhyNot, TimeSpan.FromSeconds(20), TimeSpan.FromMilliseconds(500), () => _stopping) is { } notReady)
        {
            _log.Info(FirstHitLog, $"Pas de premier coup : {notReady}.");
            return false;
        }
        // Personnage arrêté (le serveur dit « en marche » encore un instant après l'arrivée).
        for (var i = 0; i < 6 && _serverReader?.Snapshot()?.Walking == true; i++)
        {
            await Task.Delay(500);
        }
        await Task.Delay(400);
        if (CurrentGame() is not { } game || _serverReader?.Snapshot()?.Position is not { } me)
        {
            _log.Info(FirstHitLog, "Pas de premier coup : jeu ou position introuvable.");
            return false;
        }
        var client = GameWindowLocator.GetClientArea(game.Handle);
        var area = new SafeArea(client.X, client.Y, client.X + client.Width - 1, client.Y + client.Height - 1);
        var treeBearing = HoverOutline.Bearing(tree.Position.ScreenEast - me.ScreenEast, tree.Position.ScreenNorth - me.ScreenNorth);
        var view = await ReadViewAsync(treeBearing);
        if (view is null)
        {
            // Arbre hors de vue : W remet la caméra derrière le personnage, qui regarde l'arbre après le trajet.
            var w = await _actions.PressAsync("Premier coup : caméra derrière le personnage", GameKeys.W);
            if (!w.Done)
            {
                _log.Info(FirstHitLog, $"Pas de premier coup : W pas envoyée ({w.Detail}).");
                return false;
            }
            await Task.Delay(1200);
            view = await ReadViewAsync(treeBearing);
            if (view is null)
            {
                _log.Info(FirstHitLog, "Pas de premier coup : l'arbre reste hors de la vue de la caméra.");
                return false;
            }
        }
        var (frame, offset) = view.Value;
        var points = HoverOutline.Points(offset, frame.Width, frame.Height);
        _log.Info(FirstHitLog, $"Recherche de « {tree.Name} » à l'écran : cap {treeBearing:0}°, {Math.Abs(offset):0}° {(offset >= 0 ? "à droite" : "à gauche")} de la caméra, {points.Count} points à survoler.");
        var low = HoverOutline.Count(frame);
        var high = (Count: low, Point: ((int X, int Y)?)null);
        var tries = 0;
        var startExtract = _serverReader?.Snapshot()?.LastExtract;
        foreach (var (px, py) in points)
        {
            if (_stopping)
            {
                return false;
            }
            var (x, y) = (client.X + px, client.Y + py);
            var moved = await _actions.MoveAsync("Premier coup : survol", x, y, area, _firstHitMouse, counted: false);
            if (!moved.Done)
            {
                _log.Info(FirstHitLog, $"Recherche arrêtée : souris pas déplacée ({moved.Detail}).");
                return false;
            }
            await Task.Delay(HoverSettle);
            if (await Task.Run(CaptureGameNow) is not { } look)
            {
                return false;
            }
            var count = HoverOutline.Count(look);
            if (count > high.Count)
            {
                high = (count, (x, y));
            }
            if (count - low < HoverOutline.AppearThreshold)
            {
                low = Math.Min(low, count);
                continue;
            }
            _log.Detail(FirstHitLog, $"Contour vert vu en ({x}, {y}) : {count} pixels (plus bas : {low}).");
            tries++;
            var result = await InteractAndConfirmAsync(tree, x, y, startExtract);
            if (result is true)
            {
                return true;
            }
            if (result is null || tries >= MaxInteractTries)
            {
                return false;
            }
            low = Math.Min(low, count);
        }
        _log.Info(FirstHitLog, $"Pas de contour vert trouvé sur « {tree.Name} » ({points.Count} points survolés ; plus haut {high.Count}, plus bas {low} pixels).");
        return false;
    }

    // Image du jeu et écart de l'arbre avec la caméra, si l'arbre est dans le champ. null sinon.
    private async Task<(Frame Frame, double Offset)?> ReadViewAsync(double treeBearing)
    {
        if (await Task.Run(CaptureGameNow) is not { } frame)
        {
            return null;
        }
        if (MinimapCone.Read(frame, out var why) is not { } heading)
        {
            _log.Info(FirstHitLog, $"Direction de la caméra illisible ({why}).");
            return null;
        }
        var offset = HoverOutline.Offset(treeBearing, heading.Bearing);
        _log.Detail(FirstHitLog, $"Caméra {heading.Toward}, arbre à {treeBearing:0}° : écart {offset:0}°{(HoverOutline.InView(offset) ? "" : " (hors de la vue)")}.");
        return HoverOutline.InView(offset) ? (frame, offset) : null;
    }

    // M sur le point survolé, puis confirmation par le serveur. true = cet arbre frappé ; false = rien, on peut chercher
    // plus loin ; null = autre chose frappé ou geste impossible : on arrête.
    private async Task<bool?> InteractAndConfirmAsync(NearbyResource tree, int x, int y, ExtractInfo? before)
    {
        var (cx, cy) = _inputSender.CursorPosition();
        if (Math.Abs(cx - x) > 4 || Math.Abs(cy - y) > 4)
        {
            _log.Info(FirstHitLog, "Souris bougée avant M : touche pas envoyée.");
            return null;
        }
        // Le point sert ensuite à la reprise des récoltes (comme un clic de Julien).
        _lastGameClick = new ClickPoint(x, y, DateTimeOffset.UtcNow, _serverReader?.Snapshot()?.Position, _cameraMoves);
        var pressed = await _actions.PressAsync("Premier coup : Interact (M)", GameKeys.Interact);
        if (!pressed.Done)
        {
            _log.Info(FirstHitLog, $"M pas envoyée : {pressed.Detail}.");
            return null;
        }
        var deadline = DateTime.Now + ConfirmWait;
        while (DateTime.Now < deadline)
        {
            await Task.Delay(250);
            var s = _serverReader?.Snapshot();
            var target = s?.Action?.Type == "Extract" ? s.Action.Target ?? s.LastExtract?.Target : null;
            if (target is null && s?.LastExtract is { } last && !Equals(last, before))
            {
                target = last.Target;
            }
            if (target == tree.EntityId)
            {
                _log.Info(FirstHitLog, $"Premier coup donné par le bot sur « {tree.Name} » (confirmé par le serveur).");
                return true;
            }
            if (target is { } other && other != 0)
            {
                var name = s!.Resources.FirstOrDefault(r => r.EntityId == other)?.Name ?? $"entité {other}";
                _log.Alerte(FirstHitLog, $"M a lancé la récolte d'autre chose (« {name} ») au lieu de « {tree.Name} » : arrêt.");
                _actions.Halt("premier coup sur une autre ressource que l'arbre visé : vérifier le jeu");
                return null;
            }
        }
        _log.Info(FirstHitLog, $"M sans récolte confirmée en {ConfirmWait.TotalSeconds:0} s : point suivant.");
        return false;
    }
}

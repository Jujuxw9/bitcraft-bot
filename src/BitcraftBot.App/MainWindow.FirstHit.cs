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
// v0.4.41 (essais du 29/11 : la recherche n'avait encore jamais tourné, toujours arrêtée avant) : plus d'abandon
// si la mini-carte est illisible ou l'arbre hors de vue (recherche sur tout l'écran), attente de la limite
// d'actions au lieu d'abandonner, arbre éloigné accepté (le personnage marche seul jusqu'à lui), garde-fou si M
// lance autre chose qu'une récolte (chariot, chèvre…), capture gardée quand rien n'est trouvé.
public partial class MainWindow
{
    private const string FirstHitLog = "Premier coup";
    private const int MaxInteractTries = 2;
    private const int MaxCameraTurns = 2;
    private const int StepHoldMs = 160;
    // Forêt sombre du 28/11 : cône bien visible mais 69 pixels clairs comptés (80 demandés d'habitude).
    private const int ConeMinPixels = 60;
    private static readonly TimeSpan HoverSettle = TimeSpan.FromMilliseconds(180);
    private static readonly TimeSpan ConfirmWait = TimeSpan.FromSeconds(4);
    // Arbre éloigné : le personnage marche jusqu'à lui avant le premier coup (attente prolongée tant qu'il marche).
    private static readonly TimeSpan WalkConfirmWait = TimeSpan.FromSeconds(20);
    // Limite de 20 actions par minute (trajet, caméra) : on attend qu'elle se libère au lieu d'abandonner.
    private static readonly TimeSpan GestureWait = TimeSpan.FromSeconds(60);
    private readonly HumanMouse _firstHitMouse = new(new Random());

    private bool _firstHitBusy;

    // Vrai si le serveur a confirmé que le bot frappe l'arbre.
    private async Task<bool> FirstHitAsync(NearbyResource tree)
    {
        if (_firstHitBusy)
        {
            return false;
        }
        _firstHitBusy = true;
        try
        {
            return await FirstHitCoreAsync(tree);
        }
        finally
        {
            _firstHitBusy = false;
        }
    }

    // v0.4.39 : reprise bloquée (caméra tournée, personnage déplacé) pendant une tâche du bot : il recherche l'arbre
    // lui-même au lieu de demander un clic à Julien.
    private async Task RetryFirstHitAsync(NearbyResource tree)
    {
        _log.Info(FirstHitLog, $"Reprise bloquée sur « {tree.Name} » : le bot recherche l'arbre à l'écran.");
        if (await FirstHitAsync(tree))
        {
            _taskStatus = $"Récolte de « {tree.Name} » reprise par le bot.";
        }
    }

    private async Task<bool> FirstHitCoreAsync(NearbyResource tree)
    {
        if (await ActionReadiness.WaitAsync(_actions.WhyNot, GestureWait, TimeSpan.FromMilliseconds(500), () => _stopping) is { } notReady)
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
        if (CurrentGame() is not { } game || _serverReader?.Snapshot()?.Position is null)
        {
            _log.Info(FirstHitLog, "Pas de premier coup : jeu ou position introuvable.");
            return false;
        }
        var client = GameWindowLocator.GetClientArea(game.Handle);
        var area = new SafeArea(client.X, client.Y, client.X + client.Width - 1, client.Y + client.Height - 1);
        // v0.4.39 (Julien, 28/11) : le cône de la mini-carte ne se met pas à jour après W seul. Séquence S, Z, W faite
        // deux fois : le personnage bouge un peu (le cône se met à jour), puis la caméra se remet derrière lui.
        if (!await RecenterCameraAsync())
        {
            return false;
        }
        (Frame Frame, double Offset)? view = null;
        var treeBearing = 0.0;
        for (var turn = 0; turn <= MaxCameraTurns; turn++)
        {
            if (_serverReader?.Snapshot()?.Position is not { } me)
            {
                _log.Info(FirstHitLog, "Pas de premier coup : position introuvable.");
                return false;
            }
            treeBearing = HoverOutline.Bearing(tree.Position.ScreenEast - me.ScreenEast, tree.Position.ScreenNorth - me.ScreenNorth);
            var read = await ReadOffsetAsync(treeBearing);
            if (read is null)
            {
                _log.Info(FirstHitLog, "Direction de la caméra illisible sur la mini-carte : recherche sur tout l'écran.");
                break;
            }
            if (HoverOutline.InView(read.Value.Offset))
            {
                view = read;
                break;
            }
            if (turn == MaxCameraTurns)
            {
                break;
            }
            // Arbre hors de vue : un petit pas vers lui (D à droite, Q à gauche, S derrière), puis W.
            var off = read.Value.Offset;
            var (key, side) = Math.Abs(off) > 135 ? (GameKeys.S, "derrière") : off > 0 ? (GameKeys.D, "à droite") : (GameKeys.Q, "à gauche");
            _log.Info(FirstHitLog, $"Arbre {side} de la caméra ({off:0}°) : petit pas {GameKeys.Name(key)} puis W pour tourner la caméra.");
            if (!await StepAsync(key) || !await PressCameraAsync())
            {
                return false;
            }
            await Task.Delay(800);
        }
        double? offset = view?.Offset;
        var frame = view?.Frame ?? await Task.Run(CaptureGameNow);
        if (frame is null)
        {
            _log.Info(FirstHitLog, "Pas de premier coup : image du jeu impossible.");
            return false;
        }
        var points = HoverOutline.SearchPoints(offset, frame.Width, frame.Height);
        _log.Info(FirstHitLog, offset is { } o
            ? $"Recherche de « {tree.Name} » à l'écran : cap {treeBearing:0}°, {Math.Abs(o):0}° {(o >= 0 ? "à droite" : "à gauche")} de la caméra, {points.Count} points à survoler (ce côté d'abord)."
            : $"Recherche de « {tree.Name} » sur tout l'écran (caméra inconnue ou arbre hors de vue) : {points.Count} points à survoler ; un arbre voisin du même palier est accepté.");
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
            // v0.4.40 : écart entre le point prévu et le contour trouvé, pour régler l'angle de vue sur des mesures.
            if (offset is { } off2)
            {
                var predictedX = client.X + (int)Math.Round(HoverOutline.PredictedFraction(off2) * frame.Width);
                _log.Info(FirstHitLog, $"Contour vert vu en ({x}, {y}) : {count} pixels (plus bas : {low}) ; prévu x = {predictedX} pour un écart de {off2:0}° (décalage {x - predictedX:+0;-0} px).");
            }
            else
            {
                _log.Info(FirstHitLog, $"Contour vert vu en ({x}, {y}) : {count} pixels (plus bas : {low}), caméra inconnue.");
            }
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
        _log.Info(FirstHitLog, $"Pas de contour vert trouvé sur « {tree.Name} » ({points.Count} points survolés ; plus haut {high.Count}"
                               + $"{(high.Point is { } hp ? $" en ({hp.X}, {hp.Y})" : "")}, plus bas {low} pixels).");
        await KeepSearchCaptureAsync();
        return false;
    }

    // Image du jeu et écart de l'arbre avec la caméra (deux lectures du cône à 10° près). null = cône illisible.
    private async Task<(Frame Frame, double Offset)?> ReadOffsetAsync(double treeBearing)
    {
        double? previous = null;
        for (var i = 0; i < 4; i++)
        {
            if (i > 0)
            {
                await Task.Delay(300);
            }
            if (await Task.Run(CaptureGameNow) is not { } frame)
            {
                return null;
            }
            if (MinimapCone.Read(frame, out var why, ConeMinPixels) is not { } heading)
            {
                _log.Detail(FirstHitLog, $"Cône pas lu ({why}).");
                previous = null;
                continue;
            }
            if (previous is { } p && CameraHeading.Gap(p, heading.Bearing) <= 10)
            {
                var offset = HoverOutline.Offset(treeBearing, heading.Bearing);
                _log.Detail(FirstHitLog, $"Caméra {heading.Toward}, arbre à {treeBearing:0}° : écart {offset:0}°{(HoverOutline.InView(offset) ? "" : " (hors de la vue)")}.");
                return (frame, offset);
            }
            previous = heading.Bearing;
        }
        return null;
    }

    // Séquence de Julien : S, Z, W, deux fois. Faux = geste refusé (déjà écrit au journal).
    private async Task<bool> RecenterCameraAsync()
    {
        _log.Info(FirstHitLog, "Caméra remise derrière le personnage : S, Z, W (deux fois).");
        for (var round = 0; round < 2; round++)
        {
            if (!await StepAsync(GameKeys.S) || !await StepAsync(GameKeys.Z) || !await PressCameraAsync())
            {
                return false;
            }
            await Task.Delay(400);
        }
        await Task.Delay(600);
        return true;
    }

    // Attend que le contrôleur d'actions permette un geste (limite par minute, Julien qui tape…), 60 s au plus.
    private async Task<string?> WaitGestureAsync() =>
        await ActionReadiness.WaitAsync(_actions.WhyNot, GestureWait, TimeSpan.FromMilliseconds(500), () => _stopping);

    private async Task<bool> StepAsync(ushort key)
    {
        if (await WaitGestureAsync() is { } notReady)
        {
            _log.Info(FirstHitLog, $"Pas de premier coup : {GameKeys.Name(key)} pas envoyée ({notReady}).");
            return false;
        }
        var done = await _actions.HoldAsync($"Premier coup : petit pas {GameKeys.Name(key)}", key, StepHoldMs);
        if (!done.Done)
        {
            _log.Info(FirstHitLog, $"Pas de premier coup : {GameKeys.Name(key)} pas envoyée ({done.Detail}).");
        }
        await Task.Delay(150);
        return done.Done;
    }

    private async Task<bool> PressCameraAsync()
    {
        if (await WaitGestureAsync() is { } notReady)
        {
            _log.Info(FirstHitLog, $"Pas de premier coup : W pas envoyée ({notReady}).");
            return false;
        }
        var w = await _actions.PressAsync("Premier coup : caméra derrière le personnage (W)", GameKeys.W);
        if (!w.Done)
        {
            _log.Info(FirstHitLog, $"Pas de premier coup : W pas envoyée ({w.Detail}).");
        }
        return w.Done;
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
        var sentAtMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - 500;
        var pressed = await _actions.PressAsync("Premier coup : Interact (M)", GameKeys.Interact);
        if (!pressed.Done)
        {
            _log.Info(FirstHitLog, $"M pas envoyée : {pressed.Detail}.");
            return null;
        }
        var started = DateTime.Now;
        var deadline = started + ConfirmWait;
        var walked = false;
        while (DateTime.Now < deadline)
        {
            await Task.Delay(250);
            var s = _serverReader?.Snapshot();
            // v0.4.41 : le personnage marche vers un arbre éloigné : attente prolongée (20 s au plus).
            if (s?.Walking == true && DateTime.Now - started < WalkConfirmWait)
            {
                if (!walked)
                {
                    walked = true;
                    _log.Info(FirstHitLog, "Le personnage marche après M (arbre éloigné ?) : attente de son arrivée.");
                }
                deadline = DateTime.Now + ConfirmWait;
            }
            // v0.4.41 : M a lancé autre chose qu'une récolte (chariot, chèvre, objet posé…) : arrêt immédiat.
            if (s?.Action is { } act && act.StartMs >= sentAtMs && act.Type is not ("Extract" or "PlayerMove"))
            {
                _log.Alerte(FirstHitLog, $"M a lancé « {act.French} » au lieu d'une récolte : arrêt (le point survolé n'était pas un arbre).");
                _actions.Halt("premier coup : M a lancé autre chose qu'une récolte, vérifier le jeu");
                return null;
            }
            var target = s?.Action?.Type == "Extract" ? s.Action.Target ?? s.LastExtract?.Target : null;
            if (target is null && s?.LastExtract is { } last && !Equals(last, before))
            {
                target = last.Target;
            }
            if (target == tree.EntityId)
            {
                _log.Info(FirstHitLog, $"Premier coup donné par le bot sur « {tree.Name} » (confirmé par le serveur).");
                NotifyOverlay(BitcraftBot.Core.Overlay.OverlayEventKind.Success, $"Premier coup donné sur « {tree.Name} »");
                return true;
            }
            if (target is { } other && other != 0)
            {
                // v0.4.40 : forêt dense : un arbre voisin du même palier est accepté (la tâche continue sur lui).
                // v0.4.41 : jeune ou mûr (Julien, 29/11).
                if (s!.Resources.FirstOrDefault(r => r.EntityId == other) is { } neighbour && TreeAccept(tree.Tier)(neighbour))
                {
                    _log.Info(FirstHitLog, $"M a lancé la récolte d'un arbre voisin, « {neighbour.Name} » ({neighbour.Position.ScreenText}), du même palier : accepté, la tâche continue sur lui.");
                    _harvestWatch = new HarvestWatch(neighbour.EntityId, neighbour.Name, DateTimeOffset.UtcNow) { AcceptOther = TreeAccept(tree.Tier) };
                    _harvestLastHealth = s.Health;
                    return true;
                }
                var name = s.Resources.FirstOrDefault(r => r.EntityId == other)?.Name ?? $"entité {other}";
                _log.Alerte(FirstHitLog, $"M a lancé la récolte d'autre chose (« {name} ») au lieu de « {tree.Name} » : arrêt.");
                _actions.Halt("premier coup sur une autre ressource que l'arbre visé : vérifier le jeu");
                return null;
            }
        }
        _log.Info(FirstHitLog, $"M sans récolte confirmée{(walked ? " après la marche" : $" en {ConfirmWait.TotalSeconds:0} s")} : point suivant.");
        return false;
    }

    // Image gardée quand aucun contour n'est trouvé : sert à régler la recherche (dossier images\analyse).
    private async Task KeepSearchCaptureAsync()
    {
        try
        {
            if (await Task.Run(CaptureGameNow) is not { } frame)
            {
                return;
            }
            var folder = FindAnalysisFolder() ?? System.IO.Path.Combine(AppContext.BaseDirectory, "captures");
            var path = System.IO.Path.Combine(folder, $"{DateTime.Now:yyyyMMdd}_analyse_premier-coup_{DateTime.Now:HHmmss}.png");
            await FrameSaver.SavePngAsync(frame, path);
            _log.Info(FirstHitLog, $"Capture gardée pour l'analyse : {path}");
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.IO.IOException)
        {
            _log.Detail(FirstHitLog, $"Capture impossible : {ex.Message}");
        }
    }
}

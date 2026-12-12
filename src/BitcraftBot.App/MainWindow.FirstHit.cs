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
// v0.4.43 (Julien, 02/12 : « il clique dès qu'il voit un truc vert », cuisines et chariot ouverts) : tout l'écran est
// survolé SANS appuyer, chaque contour est comparé aux objets connus du serveur (arbres acceptés, autres ressources,
// chariot toujours sorti), M seulement sur un contour sûr, une seule tentative puis arrêt.
public partial class MainWindow
{
    private const string FirstHitLog = "Premier coup";
    // Forêt sombre du 28/11 : cône bien visible mais 69 pixels clairs comptés (80 demandés d'habitude).
    private const int ConeMinPixels = 60;
    // v0.4.50 (P3) : le jeu recalcule le survol toutes les 0,1 s : 100 ms d'attente, puis deux images d'accord.
    private static readonly TimeSpan HoverSettle = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan SecondImage = TimeSpan.FromMilliseconds(50);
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
        // v0.4.48 (P4, D-104) : W seul (code du jeu), plus de S et Z ; la direction de la caméra est ensuite celle du
        // personnage (dernier déplacement lu sur le serveur), le cône n'étant jamais mis à jour par W.
        if (!await RecenterCameraAsync())
        {
            return false;
        }
        if (_serverReader?.Snapshot() is not { Position: { } me } snap)
        {
            _log.Info(FirstHitLog, "Pas de premier coup : position introuvable.");
            return false;
        }
        // v0.4.46 (P2) : déjà monté sur le chariot ou la monture : aucun geste, arrêt.
        if (_serverReader.MountingReadable && snap.MountedOn is not null)
        {
            StopMounted();
            return false;
        }
        var treeBearing = HoverOutline.Bearing(tree.Position.ScreenEast - me.ScreenEast, tree.Position.ScreenNorth - me.ScreenNorth);
        // v0.4.43 : sans direction de la caméra, le bot ne sait pas où est le chariot à l'écran : pas de M à l'aveugle.
        if (await CameraAfterResetAsync() is not { } view)
        {
            _log.Info(FirstHitLog, "Direction de la caméra inconnue (personnage et cône) : pas de M à l'aveugle (le chariot pourrait être visé). Clique toi-même sur l'arbre.");
            await KeepSearchCaptureAsync();
            return false;
        }
        var offset = HoverOutline.Offset(treeBearing, view.Camera);
        var objects = KnownObjects(snap, me, view.Camera, tree);
        _log.Detail(FirstHitLog, $"Caméra à {view.Camera:0}°, arbre à {treeBearing:0}° : écart {offset:0}°{(HoverOutline.InView(offset) ? "" : " (hors de la vue)")} ; "
                                 + $"{objects.Count(o => o.Kind == KnownKind.Tree)} arbre(s) accepté(s), "
                                 + $"{objects.Count(o => o.Kind == KnownKind.Vehicle)} véhicule(s) à moins de {KnownRange:0} cases.");
        var frame = view.Frame;
        // v0.4.44 : souris envoyée seulement vers les arbres acceptés devant la caméra (plus de survol de tout l'écran).
        var points = OutlinePick.TreePoints(objects, frame.Width, frame.Height);
        if (points.Count == 0)
        {
            _log.Info(FirstHitLog, $"Aucun arbre T{tree.Tier} devant la caméra (l'arbre visé est à {offset:0}° de la caméra) : pas de M. Clique toi-même sur l'arbre.");
            NotifyOverlay(BitcraftBot.Core.Overlay.OverlayEventKind.Info, "Aucun arbre devant la caméra : clique toi-même");
            return false;
        }
        var inView = objects.Count(o => o.Kind == KnownKind.Tree && HoverOutline.InView(o.Offset));
        _log.Info(FirstHitLog, $"Recherche de « {tree.Name} » : {inView} arbre(s) accepté(s) devant la caméra, {points.Count} points survolés sans appuyer dans leur direction (jamais du côté du chariot).");
        var candidates = new List<OutlineCandidate>();
        OutlineCandidate? chosen = null;
        foreach (var (px, py) in points)
        {
            if (_stopping)
            {
                return false;
            }
            var moved = await _actions.MoveAsync("Premier coup : survol", client.X + px, client.Y + py, area, _firstHitMouse, counted: false);
            if (!moved.Done)
            {
                _log.Info(FirstHitLog, $"Recherche arrêtée : souris pas déplacée ({moved.Detail}).");
                return false;
            }
            // v0.4.50 (P3) : taches vertes séparées ; seule celle sous la souris compte (le chariot s'allume aussi).
            if (await LookUnderMouseAsync(px, py, frame) is not { } look)
            {
                return false;
            }
            if (look.Box is not { } box)
            {
                continue;
            }
            var found = new OutlineCandidate(px, py, box);
            var same = candidates.FindIndex(c => OutlinePick.SameObject(c.Box, box));
            if (same >= 0)
            {
                // Même objet : on garde le point qui l'éclaire le plus.
                if (box.Count > candidates[same].Box.Count)
                {
                    candidates[same] = found;
                }
                continue;
            }
            candidates.Add(found);
            // Contour sûr (arbre accepté, loin du chariot) : les points suivants sont moins probables, on s'arrête.
            if (OutlinePick.Choose([found], frame.Width, objects).Best is not null)
            {
                chosen = found;
                break;
            }
        }
        if (candidates.Count == 0)
        {
            _log.Info(FirstHitLog, $"Pas de contour vert trouvé ({points.Count} points survolés{LightNote()}). Clique toi-même sur l'arbre.");
            await KeepSearchCaptureAsync();
            return false;
        }
        var (best, reasons) = OutlinePick.Choose(candidates, frame.Width, objects);
        foreach (var why in reasons)
        {
            _log.Info(FirstHitLog, $"{why}.");
        }
        chosen ??= best;
        if (chosen is null)
        {
            _log.Info(FirstHitLog, $"{candidates.Count} contour(s) vu(s), aucun sûr : pas de M. Clique toi-même sur l'arbre.");
            NotifyOverlay(BitcraftBot.Core.Overlay.OverlayEventKind.Info, "Aucun arbre sûr à l'écran : clique toi-même");
            await KeepSearchCaptureAsync();
            return false;
        }
        // v0.4.50 (P3) : M visé sur le bas du tronc (seul collider de l'arbre) ; sinon le point qui a allumé le contour.
        var trunk = OutlineScan.TrunkPoint(chosen, frame.Width, frame.Height);
        (int X, int Y)[] aims = trunk == (chosen.HoverX, chosen.HoverY) ? [trunk] : [trunk, (chosen.HoverX, chosen.HoverY)];
        int x = 0, y = 0;
        HoverLook? kept = null;
        foreach (var (ax, ay) in aims)
        {
            (x, y) = (client.X + ax, client.Y + ay);
            var back = await _actions.MoveAsync("Premier coup : souris sur le contour choisi", x, y, area, _firstHitMouse, counted: false);
            if (!back.Done)
            {
                break;
            }
            if (await LookUnderMouseAsync(ax, ay, frame) is { Box: { } b } seen && OutlinePick.SameObject(b, chosen.Box))
            {
                kept = seen;
                break;
            }
            _log.Detail(FirstHitLog, $"Contour choisi pas vu en ({x}, {y}).");
        }
        if (kept?.Box is not { } now || kept.Frame is not { } check)
        {
            _log.Info(FirstHitLog, "Le contour choisi n'est plus sous la souris (caméra ou personnage bougé) : pas de M.");
            return false;
        }
        _log.Info(FirstHitLog, $"Contour choisi en ({x}, {y}){((x - client.X, y - client.Y) == trunk ? " (bas du tronc)" : "")} : {now.Width}×{now.Height} px, {now.Count} pixels.");
        // v0.4.45 : image du contour gardée (forme et couleurs des arbres, pour apprendre à les reconnaître).
        _ = SaveAnalysisAsync(check, $"contour_{now.MinX}-{now.MinY}-{now.Width}x{now.Height}");
        var result = await InteractAndConfirmAsync(tree, x, y, snap.LastExtract);
        if (result is false)
        {
            // v0.4.43 (Julien, 02/12 : le bot ouvrait cuisines et chariot) : une seule tentative, puis arrêt.
            _log.Alerte(FirstHitLog, "M n'a pas lancé de récolte : arrêt par sécurité (un objet a peut-être été ouvert, vérifie le jeu).");
            _actions.Halt("premier coup : M sans récolte, vérifier le jeu");
            NotifyOverlay(BitcraftBot.Core.Overlay.OverlayEventKind.Alert, "Premier coup raté : vérifie le jeu");
        }
        return result is true;
    }

    // Rayon (cases) des objets connus pris en compte pour choisir le contour.
    private const double KnownRange = 20;

    // Objets connus par le serveur autour du personnage, avec leur écart à la caméra : arbres acceptés (palier de la
    // tâche) et véhicules du personnage (pièges). v0.4.44 (essai du 02/12) : les autres ressources ne comptent plus
    // (772 fougères et lichens autour : chaque direction en avait une, tous les contours étaient refusés).
    private IReadOnlyList<KnownObject> KnownObjects(PlayerSnapshot snap, ServerPosition me, double camera, NearbyResource tree)
    {
        double OffsetOf(ServerPosition p) =>
            HoverOutline.Offset(HoverOutline.Bearing(p.ScreenEast - me.ScreenEast, p.ScreenNorth - me.ScreenNorth), camera);
        var accept = TreeAccept(tree.Tier);
        var list = new List<KnownObject>();
        foreach (var r in snap.Resources.Where(r => r.ScreenDistance <= KnownRange))
        {
            var isTarget = r.EntityId == tree.EntityId;
            if (isTarget || accept(r))
            {
                list.Add(new KnownObject(r.Name, OffsetOf(r.Position), KnownKind.Tree, isTarget, r.ScreenDistance));
            }
        }
        if (!list.Any(o => o.IsTarget))
        {
            list.Add(new KnownObject(tree.Name, OffsetOf(tree.Position), KnownKind.Tree, true, tree.Position.ScreenDistanceTo(me)));
        }
        // v0.4.50 (P3) : petites ressources proches (fougères…) : seulement pour la règle de taille de la tache.
        foreach (var r in snap.Resources.Where(r => !r.IsTree && r.ScreenDistance <= KnownRange))
        {
            list.Add(new KnownObject(r.Name, OffsetOf(r.Position), KnownKind.Small, false, r.ScreenDistance));
        }
        foreach (var v in snap.Vehicles.Where(v => v.ScreenDistanceTo(me) <= KnownRange))
        {
            list.Add(new KnownObject("chariot ou monture", OffsetOf(v), KnownKind.Vehicle));
        }
        return list;
    }

    // Image du jeu et direction de la caméra (deux lectures du cône à 10° près). null = cône illisible.
    private async Task<(Frame Frame, double Camera)?> ReadCameraAsync()
    {
        double? previous = null;
        for (var i = 0; i < 6; i++)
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
                return (frame, heading.Bearing);
            }
            previous = heading.Bearing;
        }
        return null;
    }

    // v0.4.48 (P4, D-104) : W seul, puis 0,5 s d'attente (le jeu met 0,3 s). Faux = geste refusé (déjà écrit au journal).
    private async Task<bool> RecenterCameraAsync()
    {
        _log.Info(FirstHitLog, "Caméra remise derrière le personnage : W seul.");
        foreach (var _ in GameKeys.CameraReset)
        {
            if (!await PressCameraAsync())
            {
                return false;
            }
        }
        await Task.Delay(GameKeys.CameraResetSettle);
        return true;
    }

    // v0.4.48 (P4) : après W, la caméra regarde dans la direction du personnage. Direction connue (dernier
    // déplacement lu sur le serveur) : on la prend. Sinon, lecture du cône comme avant (il peut être en retard après W).
    private async Task<(Frame Frame, double Camera)?> CameraAfterResetAsync()
    {
        if (_facing.Heading is { } facing)
        {
            if (await Task.Run(CaptureGameNow) is not { } frame)
            {
                return null;
            }
            var cone = MinimapCone.Read(frame, out _, ConeMinPixels) is { } h ? $" (cône : {h.Bearing:0}°)" : "";
            _log.Info(FirstHitLog, $"Caméra prise dans la direction du personnage (dernier déplacement) : {facing:0}°{cone}.");
            return (frame, facing);
        }
        _log.Info(FirstHitLog, $"Direction du personnage inconnue ({_facing.Why}) : lecture du cône de la mini-carte (peut être en retard après W).");
        return await ReadCameraAsync();
    }

    // v0.4.50 (P3) : image sous la souris, 100 ms après le geste. Contour rouge, orange ou bleu = refusé (journal).
    // Tache verte sous la souris : vue sur deux images de suite (le jeu recalcule le survol toutes les 0,1 s).
    // null = image impossible ; Box null = rien d'utilisable sous la souris.
    private async Task<HoverLook?> LookUnderMouseAsync(int px, int py, Frame baseline)
    {
        await Task.Delay(HoverSettle);
        if (await Task.Run(CaptureGameNow) is not { } first)
        {
            return null;
        }
        var scan = OutlineScan.Analyze(first, baseline);
        if (OutlineScan.RefusedColor(scan) is { } refused)
        {
            _log.Info(FirstHitLog, $"Survol en ({px}, {py}) : {refused}, pas de M ici.");
            return new HoverLook(null, first);
        }
        if (OutlineScan.Near(scan, px, py) is not { } blob)
        {
            if (scan.Blobs.Count > 0 && scan.Blobs[0].Count >= OutlineScan.MinBlobCount)
            {
                _log.Detail(FirstHitLog, $"Survol en ({px}, {py}) : tache verte loin de la souris ({scan.Blobs[0].Width}×{scan.Blobs[0].Height} px, chariot ?), ignorée.");
            }
            return new HoverLook(null, first);
        }
        await Task.Delay(SecondImage);
        if (await Task.Run(CaptureGameNow) is not { } second)
        {
            return null;
        }
        var again = OutlineScan.Analyze(second, baseline);
        if (OutlineScan.RefusedColor(again) is not null || OutlineScan.Near(again, px, py) is not { } blob2 || !OutlinePick.SameObject(blob, blob2))
        {
            _log.Detail(FirstHitLog, $"Survol en ({px}, {py}) : contour pas confirmé sur la deuxième image.");
            return new HoverLook(null, second);
        }
        if (scan.Blobs.Count > 1)
        {
            _log.Detail(FirstHitLog, $"Survol en ({px}, {py}) : {scan.Blobs.Count} taches vertes, celle sous la souris gardée ({blob2.Width}×{blob2.Height} px).");
        }
        return new HoverLook(blob2, second);
    }

    private sealed record HoverLook(OutlineBox? Box, Frame Frame);

    // Attend que le contrôleur d'actions permette un geste (limite par minute, Julien qui tape…), 60 s au plus.
    private async Task<string?> WaitGestureAsync() =>
        await ActionReadiness.WaitAsync(_actions.WhyNot, GestureWait, TimeSpan.FromMilliseconds(500), () => _stopping);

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
        var beforeM = _serverReader?.Snapshot();
        _lastGameClick = new ClickPoint(x, y, DateTimeOffset.UtcNow, beforeM?.Position, _cameraMoves);
        // v0.4.46 (P2) : cible lue juste avant M (une cible inchangée après M = M n'a rien visé).
        var targetBefore = beforeM?.Target;
        var sentAtMs = (_serverReader?.Clock.ToServer(DateTimeOffset.UtcNow) ?? DateTimeOffset.UtcNow).ToUnixTimeMilliseconds() - 500;
        var pressed = await _actions.PressAsync("Premier coup : Interact (M)", GameKeys.Interact);
        if (!pressed.Done)
        {
            _log.Info(FirstHitLog, $"M pas envoyée : {pressed.Detail}.");
            return null;
        }
        var started = DateTime.Now;
        var deadline = started + ConfirmWait;
        var walked = false;
        var targetChecked = false;
        while (DateTime.Now < deadline)
        {
            // Contrôle de la cible : lectures rapprochées pendant la fenêtre de contrôle (1,5 s), puis comme avant.
            await Task.Delay(targetChecked ? 250 : 100);
            var s = _serverReader?.Snapshot();
            if (s is not null && _serverReader is { } reader)
            {
                var verdict = InteractCheck.Judge(tree.EntityId, targetBefore, s.Target, reader.TargetReadable,
                    s.MountedOn, reader.MountingReadable, DateTime.Now - started >= InteractCheck.Window);
                if (verdict == InteractVerdict.Mounted)
                {
                    StopMounted();
                    return null;
                }
                if (!targetChecked && verdict != InteractVerdict.Pending)
                {
                    targetChecked = true;
                    if (StopOnTarget(verdict, tree, s, sentAtMs))
                    {
                        return null;
                    }
                }
            }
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
                    // v0.4.59 (Julien, 07/12) : accepté, mais noté clairement : ce n'était pas l'arbre prévu.
                    _log.Info(FirstHitLog, $"Pas l'arbre prévu : M a lancé la récolte d'un arbre voisin, « {neighbour.Name} » ({neighbour.Position.ScreenText}), au lieu de « {tree.Name} » ({tree.Position.ScreenText}). Même palier : accepté, la tâche continue sur lui.");
                    NotifyOverlay(BitcraftBot.Core.Overlay.OverlayEventKind.Info, $"Pas l'arbre prévu : voisin « {neighbour.Name} » accepté");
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

    // Image donnée gardée dans imagesnalyse (nom : date, sujet, heure).
    // v0.4.46 (P2) : personnage monté (M sur le chariot = « Monter ») : alerte et arrêt. Jamais de Maj + B.
    private void StopMounted()
    {
        _log.Alerte(FirstHitLog, $"{InteractCheck.Explain(InteractVerdict.Mounted, "")}.");
        _actions.Halt("premier coup : personnage monté sur le chariot ou la monture, Julien descend lui-même");
        NotifyOverlay(BitcraftBot.Core.Overlay.OverlayEventKind.Alert, "Monté sur le chariot : bot arrêté, descends toi-même");
    }

    // v0.4.46 (P2) : verdict de la cible lue après M. Vrai = premier coup abandonné (une seule tentative, D-097) ;
    // faux = on continue d'attendre la récolte comme avant. Le bot n'est arrêté que si M a visé autre chose.
    private bool StopOnTarget(InteractVerdict verdict, NearbyResource tree, PlayerSnapshot s, long sentAtMs)
    {
        switch (verdict)
        {
            case InteractVerdict.Confirmed:
                _log.Detail(FirstHitLog, $"Cible confirmée par le serveur : « {tree.Name} ».");
                return false;
            case InteractVerdict.Unchecked:
                _log.Detail(FirstHitLog, $"{InteractCheck.Explain(verdict, tree.Name)}.");
                return false;
            case InteractVerdict.OtherTarget:
                {
                    var other = s.Target ?? 0;
                    var resource = s.Resources.FirstOrDefault(r => r.EntityId == other);
                    // Arbre voisin du même palier : accepté comme avant (v0.4.40), la récolte le confirmera.
                    if (resource is not null && TreeAccept(tree.Tier)(resource))
                    {
                        _log.Info(FirstHitLog, $"Pas l'arbre prévu : M a visé un arbre voisin du même palier, « {resource.Name} », au lieu de « {tree.Name} » : accepté, attente de la récolte.");
                        return false;
                    }
                    var name = resource?.Name ?? $"entité {other}";
                    _log.Alerte(FirstHitLog, $"{InteractCheck.Explain(verdict, tree.Name, name)}.");
                    _actions.Halt("premier coup : M a visé autre chose que l'arbre (serveur), vérifier le jeu");
                    NotifyOverlay(BitcraftBot.Core.Overlay.OverlayEventKind.Alert, "M a visé autre chose que l'arbre : bot arrêté");
                    return true;
                }
            case InteractVerdict.NoTarget:
                // Récolte, marche ou autre action lancées : le serveur a peut-être juste tardé, la confirmation d'avant décide
                // (v0.4.47 : une action autre qu'une récolte lancée après M mène à l'arrêt habituel, pas à un simple abandon).
                if (InteractCheck.InteractHadEffect(s.Action?.Type, s.Action?.StartMs, s.Walking == true, sentAtMs))
                {
                    return false;
                }
                _log.Info(FirstHitLog, $"{InteractCheck.Explain(verdict, tree.Name)}. Clique toi-même sur l'arbre.");
                NotifyOverlay(BitcraftBot.Core.Overlay.OverlayEventKind.Info, "M n'a rien visé : clique toi-même");
                return true;
            default:
                return false;
        }
    }

    private async Task SaveAnalysisAsync(Frame frame, string subject)
    {
        try
        {
            var folder = FindAnalysisFolder() ?? System.IO.Path.Combine(AppContext.BaseDirectory, "captures");
            var path = System.IO.Path.Combine(folder, $"{DateTime.Now:yyyyMMdd}_analyse_{subject}_{DateTime.Now:HHmmss}.png");
            await FrameSaver.SavePngAsync(frame, path);
            _log.Detail(FirstHitLog, $"Image du contour gardée : {path}");
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.IO.IOException)
        {
            _log.Detail(FirstHitLog, $"Image impossible : {ex.Message}");
        }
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

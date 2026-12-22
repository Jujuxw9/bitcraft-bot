using BitcraftBot.Engine;
using BitcraftBot.Input.Actions;
using BitcraftBot.Input.Human;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server;
using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// v0.5.8 (E-001) : se placer face à un arbre avant un second premier coup.
// Essai du 18/12 : arbre collé (cime cachée, contour court refusé) et arbres derrière le personnage ou sous la barre
// d'action, jamais visés. Chez Julien, Z Q S D tournent la caméra (réglages du jeu lus le 18/12) : le personnage se
// déplace par clic gauche au sol (« Move To Cursor = Left Button »), comme Julien le fait.
// 1. W : caméra derrière le personnage ; place choisie à 3,1 cases de l'arbre (StepPlanner), projetée à l'écran
//    (GameCamera), cliquée seulement sur du sol libre : hors de l'interface, du personnage, du chariot, des ressources,
//    de l'eau profonde, et rien sous la souris (aucun contour vert, rouge, orange ni bleu au survol : arbre, coffre,
//    animal…). Position relue sur le serveur après la marche ; trois clics au plus.
// 2. W de nouveau (direction lue sur la goutte de la mini-carte), puis un clic juste devant le personnage, vers l'arbre :
//    il se tourne vers lui. Le premier coup relira la direction, remettra la caméra et visera.
// Gardes : chariot pris ou lâché, ou action autre qu'une marche lancée par le clic = arrêt ; chariot lâché trop loin,
// trajet trop long, personnage qui ne bouge pas = abandon propre (l'arbre part en liste noire).
public partial class MainWindow
{
    private const string RepositionLog = "Replacement";
    private const int MaxRepositionClicks = 3;
    // Aucun clic à moins de ce nombre de pixels d'une ressource (arbre, souche, rocher) : un clic sur elle pourrait la viser.
    private const double ClearOfResourcePx = 55;
    // Ni trop près du bord de l'image.
    private const int EdgePx = 30;
    // Places survolées au plus avant d'abandonner (chaque survol coûte environ 0,3 s).
    private const int MaxHoverTries = 4;
    // Couleurs du contour comptées seulement autour de la souris (demi-côté, pixels) : ailleurs, l'ombre d'une forêt passe pour du bleu.
    private const int HoverColourPx = 90;
    private static readonly TimeSpan WalkSettleLimit = TimeSpan.FromSeconds(8);

    private async Task<SkillResult> EngineRepositionAsync(NearbyResource tree, ServerPosition? cart, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (CurrentGame() is null)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), "jeu introuvable", durable: true);
        }
        if (_serverReader is not { } reader || reader.Snapshot()?.Position is null)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), "position du personnage inconnue", durable: true);
        }
        if (_firstHitBusy)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), "un premier coup est en cours", durable: false);
        }
        _firstHitBusy = true;
        // Aucun suivi de récolte pendant le replacement : la reprise ne doit pas relancer un premier coup par-dessus.
        _harvestWatch = null;
        var live = true;
        // Comme le premier coup : un arrêt du moteur pose un blocage du contrôleur, qui annule le geste en cours.
        using var stop = token.Register(() => OnUi(() =>
        {
            if (live && !_actions.IsHalted)
            {
                _actions.Halt(EngineInterruptReason);
            }
        }));
        try
        {
            var why = await RepositionCoreAsync(reader, tree, cart, token);
            token.ThrowIfCancellationRequested();
            if (why is not null)
            {
                _log.Info(RepositionLog, $"Pas de replacement face à « {tree.Name} » : {why}.");
            }
            return SkillTranslation.FromGesture(why is null, HaltNow(), why ?? "", durable: false);
        }
        finally
        {
            live = false;
            _firstHitBusy = false;
            if (_actions.IsHalted && !_actions.IsSafetyHalt && _actions.HaltReason == EngineInterruptReason)
            {
                _actions.Resume("replacement interrompu par le moteur : geste fini");
            }
        }
    }

    // null = placé face à l'arbre ; sinon la raison.
    private async Task<string?> RepositionCoreAsync(ServerReader reader, NearbyResource tree, ServerPosition? cart, CancellationToken token)
    {
        if (!await WaitStandingAsync())
        {
            return "le personnage marche encore";
        }
        var snap = reader.Snapshot();
        if (snap.Position is not { } start)
        {
            return "position du personnage inconnue";
        }
        if (!snap.Resources.Any(r => r.EntityId == tree.EntityId && r.Health is not <= 0))
        {
            return "arbre plus vivant sur le serveur";
        }
        var mountedBefore = snap.MountedOn;
        var towing = mountedBefore is not null;
        // Chariot tiré : il suit le personnage, la limite ne compte pas. Chariot lâché : le personnage reste près de lui.
        var cartFixed = towing ? null : cart;
        _log.Info(RepositionLog, $"Replacement face à « {tree.Name} » ({tree.Position.ScreenText}) : arbre à {start.ScreenDistanceTo(tree.Position):0.0} cases, "
            + $"{(towing ? "chariot tiré" : "chariot lâché")}.");

        if (!StepPlanner.Placed(start, tree.Position, cartFixed, towing))
        {
            for (var i = 0; i < MaxRepositionClicks; i++)
            {
                token.ThrowIfCancellationRequested();
                var me = reader.Snapshot().Position ?? start;
                if (StepPlanner.Placed(me, tree.Position, cartFixed, towing))
                {
                    break;
                }
                var goals = StepPlanner.Goals(me, tree.Position, cartFixed, towing).Where(g => g.ScreenDistanceTo(start) <= StepPlanner.MaxTravel).ToList();
                if (goals.Count == 0)
                {
                    return $"aucune place à {StepPlanner.MinGap:0.0} à {StepPlanner.IdealGap:0.0} cases de l'arbre, à {StepPlanner.CartLimit:0.0} cases au plus du chariot";
                }
                if (await ClickGroundAsync(reader, goals, $"clic n° {i + 1} vers une place à {StepPlanner.IdealGap:0.0} cases de l'arbre", mountedBefore, cartFixed, start, token) is { } clickWhy)
                {
                    return clickWhy;
                }
            }
            var end = reader.Snapshot().Position ?? start;
            if (!StepPlanner.Placed(end, tree.Position, cartFixed, towing))
            {
                return $"pas arrivé à la bonne place (à {end.ScreenDistanceTo(tree.Position):0.0} cases de l'arbre)";
            }
        }

        // Se tourner vers l'arbre : un clic juste devant le personnage, dans sa direction.
        token.ThrowIfCancellationRequested();
        var here = reader.Snapshot().Position ?? start;
        var face = StepPlanner.FaceSteps.Select(d => StepPlanner.Toward(here, tree.Position, d)).ToList();
        if (await ClickGroundAsync(reader, face, "clic pour se tourner vers l'arbre", mountedBefore, cartFixed, start, token) is { } faceWhy)
        {
            return faceWhy;
        }
        var final = reader.Snapshot().Position ?? here;
        if (final.ScreenDistanceTo(here) < 0.05)
        {
            return "le clic pour se tourner vers l'arbre n'a pas fait bouger le personnage (serveur)";
        }
        _log.Info(RepositionLog, $"Placé face à « {tree.Name} » : à {final.ScreenDistanceTo(tree.Position):0.0} cases, {final.ScreenDistanceTo(start):0.0} case(s) parcourue(s).");
        return null;
    }

    // Caméra remise derrière le personnage, puis clic gauche sur la première place de « targets » qui tombe sur du sol libre
    // à l'écran ; attente de la fin de la marche, gardes. null = fait ; sinon la raison.
    private async Task<string?> ClickGroundAsync(ServerReader reader, IReadOnlyList<ServerPosition> targets, string what,
        ulong? mountedBefore, ServerPosition? cartFixed, ServerPosition start, CancellationToken token)
    {
        if (CurrentGame() is not { } game)
        {
            return "jeu introuvable";
        }
        var snap = reader.Snapshot();
        // Simulateur 22/12 : jamais de clic dont la ligne droite passe par une eau où l'on nage ou une marche à escalader. Contrôlé
        // avant toute lecture de l'écran : un refus rend la main tout de suite (la fuite essaie l'angle suivant).
        if (_terrainStore is not { } store)
        {
            return $"{what} : relief pas encore lu";
        }
        var from = snap.Position ?? start;
        var dry = WalkRule.DryTargets(from, targets, PathCheck.FromChunks(store.Around(from.ScreenEast, from.ScreenNorth, PathCheck.MaxDistance)));
        if (dry.Count == 0)
        {
            return $"{what} : nage ou escalade sur le chemin (ou relief pas lu)";
        }
        _heading.Update(snap);
        var (cap, capWhy, _) = await ReadHeadingAsync();
        if (cap is null && await Task.Run(CaptureGameNow) is { } map)
        {
            cap = await Task.Run(() => MinimapDrop.Read(map, out _));
        }
        if (cap is null)
        {
            return $"direction du personnage inconnue ({capWhy})";
        }
        if (!await RecenterCameraAsync())
        {
            return "caméra pas remise derrière le personnage (W)";
        }
        token.ThrowIfCancellationRequested();
        snap = reader.Snapshot();
        if (BuildSight(snap, cap, capWhy, out var sightWhy) is not { } sight)
        {
            return sightWhy.Length > 0 ? sightWhy : "caméra impossible à calculer";
        }
        var client = GameWindowLocator.GetClientArea(game.Handle);
        int width = client.Width, height = client.Height;
        var (camera, ground) = sight;
        var forbidden = TrunkAim.Forbidden(camera, ground, snap.Vehicles, width, height);
        var resourcePixels = snap.Resources
            .Where(r => r.ScreenDistance <= SightRange)
            .Select(r =>
            {
                var (x, z) = WorldGeometry.OfFixed(r.Position);
                var y = ground.PlayerHeight(WorldGeometry.CellOfFixed(r.Position)) ?? camera.Feet.Y;
                return camera.Project(new WorldPoint(x, y, z), width, height);
            })
            .Where(p => p is not null)
            .Select(p => p!.Value)
            .ToList();
        var places = new List<((int X, int Y, ServerPosition Target) Place, GroundSpot Spot)>();
        var resourceSpots = snap.Resources.Select(r => r.Position).ToList();
        foreach (var target in dry)
        {
            var (x, z) = WorldGeometry.OfMoving(target);
            var cell = WorldGeometry.CellOfMoving(target);
            if (ground.At(cell) is not { } level)
            {
                continue;
            }
            // Jamais vers l'eau où l'on nage (D-118) ; terrain inconnu : pas de clic.
            if (level.Water - level.Ground >= WorldGeometry.SwimDepth)
            {
                continue;
            }
            if (camera.Project(new WorldPoint(x, level.Ground, z), width, height) is not { } p)
            {
                continue;
            }
            if (p.X < EdgePx || p.Y < EdgePx || p.X > width - EdgePx || p.Y > height - EdgePx
                || HoverOutline.IsInterface(p.X / width, p.Y / height)
                || forbidden.Any(zone => zone.Contains(p.X, p.Y)))
            {
                continue;
            }
            var near = resourcePixels.Any(r => Math.Abs(r.X - p.X) + Math.Abs(r.Y - p.Y) < ClearOfResourcePx);
            places.Add((((int)Math.Round(p.X), (int)Math.Round(p.Y), target), GroundClick.Judge(target, near, resourceSpots)));
        }
        var clickable = GroundClick.Order(places, MaxHoverTries);
        if (clickable.Count == 0)
        {
            return $"{what} : aucune place sur du sol libre à l'écran (interface, chariot, ressource ou eau)";
        }
        var area = new SafeArea(client.X, client.Y, client.X + client.Width - 1, client.Y + client.Height - 1);
        // Survol avant le clic (2e relecture) : souris d'abord sur l'heure (rien survolé), image de départ, puis chaque place ;
        // un contour sous la souris = un objet (tronc, cime, coffre, animal…) : place suivante.
        if (!await PointAsync(client.X + 1752 * width / 1920, client.Y + 22 * height / 1080, area))
        {
            return $"{what} : souris pas déplacée";
        }
        await Task.Delay(250);
        if (await Task.Run(CaptureGameNow) is not { } baseline)
        {
            return $"{what} : image du jeu impossible";
        }
        (int X, int Y, ServerPosition Target)? pick = null;
        // Première place où un arbre, une roche ou une plante couvre le sol : gardée si aucune n'est dégagée (GroundClick : le clic
        // gauche les traverse et ne fait que marcher).
        (int X, int Y, ServerPosition Target)? covered = null;
        foreach (var c in clickable)
        {
            token.ThrowIfCancellationRequested();
            if (!await PointAsync(client.X + c.X, client.Y + c.Y, area))
            {
                return $"{what} : souris pas déplacée";
            }
            await Task.Delay(HoverSettle);
            if (await Task.Run(CaptureGameNow) is not { } frame)
            {
                return $"{what} : image du jeu impossible";
            }
            var scan = OutlineScan.Analyze(frame, baseline, new OutlineBox(c.X - HoverColourPx, c.Y - HoverColourPx, c.X + HoverColourPx, c.Y + HoverColourPx, 0));
            // Rouge seul = ressource ou ennemi, traversés par le clic. Orange ou bleu = véhicule ou personnage : jamais.
            if (OutlineScan.RefusedColor(scan with { Red = 0 }) is { } colour)
            {
                _log.Detail(RepositionLog, $"Place en ({c.X}, {c.Y}) écartée : {colour} sous la souris.");
                continue;
            }
            if (OutlineScan.RefusedColor(scan) is not null || OutlineScan.Near(scan, c.X, c.Y) is not null)
            {
                covered ??= c;
                _log.Detail(RepositionLog, $"Place en ({c.X}, {c.Y}) : un objet couvre le sol, gardée en dernier recours.");
                continue;
            }
            pick = c;
            break;
        }
        if (pick is null && covered is { } under)
        {
            _log.Info(RepositionLog, $"{what} : aucun sol dégagé, clic à travers le décor en ({under.X}, {under.Y}) (le clic gauche ne fait que marcher).");
            pick = under;
            // La souris est sur la dernière place survolée : ClickAsync la ramène sur celle-ci.
        }
        if (pick is not { } chosen)
        {
            return $"{what} : un objet sous la souris sur chaque place essayée";
        }
        if (await WaitGestureAsync() is { } notReady)
        {
            return $"{what} : clic pas envoyé ({notReady})";
        }
        token.ThrowIfCancellationRequested();
        var before = reader.Snapshot();
        // Le personnage a pu avancer pendant la visée (fuite en marchant) : la ligne est recontrôlée d'où il est maintenant.
        var now = before.Position ?? from;
        if (WalkRule.RealTarget(snap.Position ?? from, now, chosen.Target, PathCheck.FromChunks(store.Around(now.ScreenEast, now.ScreenNorth, PathCheck.MaxDistance)),
            before.Resources.Select(r => r.Position)) is null)
        {
            return $"{what} : clic pas envoyé, nage, escalade ou ressource depuis la nouvelle position";
        }
        var sentAtMs = (reader.Clock.ToServer(DateTimeOffset.UtcNow)).ToUnixTimeMilliseconds() - 500;
        _log.Info(RepositionLog, $"{what} : clic gauche au sol en ({chosen.X}, {chosen.Y}), vers {chosen.Target.ScreenText}.");
        var clicked = await _actions.ClickAsync($"Replacement : {what}", client.X + chosen.X, client.Y + chosen.Y, area, _firstHitMouse);
        if (!clicked.Done)
        {
            return $"{what} : clic pas fait ({clicked.Detail})";
        }
        await WaitWalkEndAsync(token);
        var after = reader.Snapshot();
        // Le clic gauche ne doit lancer qu'une marche : toute autre action (récolte, chariot…) = arrêt, comme pour M.
        if (after.Action is { } act && act.StartMs >= sentAtMs && act.Type is not ("PlayerMove" or "DeployableMove" or "None"))
        {
            _log.Alerte(RepositionLog, $"Le clic au sol a lancé « {act.French} » au lieu d'une marche : arrêt, vérifie le jeu.");
            _actions.Halt("replacement : le clic au sol a lancé autre chose qu'une marche, vérifier le jeu");
            return $"le clic au sol a lancé « {act.French} »";
        }
        if (CheckAfterStep(after, start, mountedBefore, cartFixed) is { } guardWhy)
        {
            return guardWhy;
        }
        var moved = (after.Position ?? start).ScreenDistanceTo(before.Position ?? start);
        _log.Detail(RepositionLog, $"{what} : {moved:0.00} case parcourue, maintenant à {(after.Position ?? start).ScreenText}.");
        return moved < 0.05 ? $"{what} : le personnage n'a pas bougé (serveur)" : null;
    }

    // Marche finie : position relue stable pendant 0,5 s (personnage arrêté), WalkSettleLimit au plus.
    private async Task WaitWalkEndAsync(CancellationToken token)
    {
        ServerPosition? last = null;
        var started = DateTime.Now;
        var since = DateTime.Now;
        while (DateTime.Now - started < WalkSettleLimit && !_stopping && !token.IsCancellationRequested)
        {
            var s = _serverReader?.Snapshot();
            if (s?.Position is not { } p || s.Walking == true || p != last)
            {
                last = s?.Position;
                since = DateTime.Now;
            }
            else if (DateTime.Now - since >= TimeSpan.FromMilliseconds(500) && DateTime.Now - started >= TimeSpan.FromMilliseconds(700))
            {
                return;
            }
            await Task.Delay(100);
        }
    }

    // Gardes après chaque clic. null = tout va bien.
    private string? CheckAfterStep(PlayerSnapshot s, ServerPosition start, ulong? mountedBefore, ServerPosition? cartFixed)
    {
        if (s.Position is not { } p)
        {
            return "position du personnage perdue";
        }
        if (s.MountedOn != mountedBefore)
        {
            _log.Alerte(RepositionLog, "Chariot pris ou lâché pendant le replacement : arrêt par sécurité, vérifie le jeu.");
            _actions.Halt("replacement : chariot pris ou lâché, vérifier le jeu", HaltKind.Securite);
            return "chariot pris ou lâché pendant le replacement";
        }
        if (p.ScreenDistanceTo(start) > StepPlanner.MaxTravel + 1)
        {
            return $"plus de {StepPlanner.MaxTravel:0} cases parcourues";
        }
        if (cartFixed is { } c && p.ScreenDistanceTo(c) > StepPlanner.CartLimit + 0.5)
        {
            return $"trop loin du chariot lâché ({p.ScreenDistanceTo(c):0.0} cases)";
        }
        return null;
    }
}

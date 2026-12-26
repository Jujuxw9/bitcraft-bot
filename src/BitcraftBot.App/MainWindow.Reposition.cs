using System.IO;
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
    // Places essayées quand le feuillage d'un arbre bouche la vue une fois tourné vers l'arbre visé (23/12).
    private const int MaxViewTries = 3;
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

    // 23/12 : placé, puis vue contrôlée. Feuillage devant la caméra = place retenue comme aveugle, et une autre est essayée.
    private async Task<string?> RepositionCoreAsync(ServerReader reader, NearbyResource tree, ServerPosition? cart, CancellationToken token)
    {
        // Lus une seule fois : la distance et le chariot sont gardés d'un essai à l'autre.
        var first = reader.Snapshot();
        for (var i = 1; ; i++)
        {
            if (await PlaceFacingAsync(reader, tree, cart, first?.Position, token) is { } why)
            {
                return why;
            }
            token.ThrowIfCancellationRequested();
            var blocked = await ViewBlockedAsync(reader);
            token.ThrowIfCancellationRequested();
            if (first?.Position is { } from && CheckAfterStep(reader.Snapshot(), from, first.MountedOn, first.MountedOn is null ? cart : null) is { } guardWhy)
            {
                return guardWhy;
            }
            if (!blocked)
            {
                return null;
            }
            // Vue bouchée : le survol ne montre plus les objets. Un nouveau clic n'est sûr que si le clic gauche ne fait que marcher.
            if (!await Task.Run(LeftClickOnlyWalks))
            {
                return "vue bouchée par le feuillage d'un arbre, et le clic gauche du jeu ne fait pas que marcher : pas d'autre clic à l'aveugle";
            }
            if (i == MaxViewTries)
            {
                return $"vue bouchée par le feuillage d'un arbre aux {MaxViewTries} places essayées";
            }
            _log.Info(RepositionLog, $"Vue bouchée par le feuillage d'un arbre : essai d'une autre place ({i + 1} sur {MaxViewTries}).");
        }
    }

    // Caméra remise derrière le personnage : le feuillage d'un arbre remplit-il l'image ? Si oui, la place est retenue.
    // Impossible à dire (direction, relief ou image pas lus) : faux, le premier coup jugera.
    private async Task<bool> ViewBlockedAsync(ServerReader reader)
    {
        // W pendant que le personnage tourne encore donnerait une autre direction que celle du premier coup.
        if (!await WaitStandingAsync())
        {
            return false;
        }
        var snap = reader.Snapshot();
        _heading.Update(snap);
        var (cap, capWhy, _) = await ReadHeadingAsync();
        if (cap is null || !await RecenterCameraAsync() || BuildSight(snap, cap, capWhy, out _) is not { } sight
            || await Task.Run(CaptureGameNow) is not { } frame || !await Task.Run(() => ViewBlock.IsBlocked(frame)))
        {
            return false;
        }
        _blockedViews.Remember(sight.Camera, DateTimeOffset.UtcNow);
        return true;
    }

    // null = placé face à l'arbre ; sinon la raison. first : départ du premier essai (limite de MaxTravel comptée de là).
    private async Task<string?> PlaceFacingAsync(ServerReader reader, NearbyResource tree, ServerPosition? cart, ServerPosition? first, CancellationToken token)
    {
        if (!await WaitStandingAsync())
        {
            return "le personnage marche encore";
        }
        var snap = reader.Snapshot();
        if ((first ?? snap.Position) is not { } start || snap.Position is not { } standing)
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
        _log.Info(RepositionLog, $"Replacement face à « {tree.Name} » ({tree.Position.ScreenText}) : arbre à {standing.ScreenDistanceTo(tree.Position):0.0} cases, "
            + $"{(towing ? "chariot tiré" : "chariot lâché")}.");

        // Bonne place : à bonne distance de l'arbre, et pas connue pour avoir la vue bouchée.
        bool Good(ServerPosition p) => StepPlanner.Placed(p, tree.Position, cartFixed, towing) && !_blockedViews.Blocks(p, tree.Position, towing, DateTimeOffset.UtcNow);
        if (!Good(standing))
        {
            for (var i = 0; i < MaxRepositionClicks; i++)
            {
                token.ThrowIfCancellationRequested();
                var me = reader.Snapshot().Position ?? start;
                if (Good(me))
                {
                    break;
                }
                var goals = StepPlanner.Goals(me, tree.Position, cartFixed, towing).Where(g => g.ScreenDistanceTo(start) <= StepPlanner.MaxTravel
                    && !_blockedViews.Blocks(g, tree.Position, towing, DateTimeOffset.UtcNow)).ToList();
                if (goals.Count == 0)
                {
                    return $"aucune place{(_blockedViews.Count > 0 ? " à la vue libre" : "")} à {StepPlanner.MinGap:0.0} à {StepPlanner.IdealGap:0.0} cases de l'arbre, à {StepPlanner.CartLimit:0.0} cases au plus du chariot";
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
        ulong? mountedBefore, ServerPosition? cartFixed, ServerPosition start, CancellationToken token, bool turned = false, bool fleeing = false, bool turnStep = false)
    {
        if (CurrentGame() is not { } game)
        {
            return "jeu introuvable";
        }
        // Fuite : la place atteinte dans le pas en cours, le serveur n'en donne que le début.
        PlayerSnapshot Read() => reader.Snapshot() is var s && fleeing ? s with { Position = s.PositionAt(reader.Clock.ToServer(DateTimeOffset.UtcNow)) } : s;
        var snap = Read();
        // Simulateur 22/12 : jamais de clic dont la ligne droite passe par une eau où l'on nage ou une marche à escalader. Contrôlé
        // avant toute lecture de l'écran : un refus rend la main tout de suite (la fuite essaie l'angle suivant).
        var store = _terrainStore;
        if (store is null && !fleeing)
        {
            return $"{what} : relief pas encore lu";
        }
        // Essai du 24/12 : le personnage finit sa marche (prise du chariot) avant W et la visée. Une fuite n'attend pas.
        var stale = false;
        if (!fleeing && snap.Walking == true)
        {
            var watch = new StandWatch();
            var limit = DateTime.Now + StandWatch.Limit;
            while (!watch.Standing(DateTime.Now, snap.Position, snap.Walking))
            {
                if (_stopping || DateTime.Now >= limit)
                {
                    return "le personnage marche encore";
                }
                await Task.Delay(100, token);
                snap = reader.Snapshot();
            }
            stale = watch.Stale;
            _log.Detail(RepositionLog, $"{what} : personnage arrêté avant la visée{(stale ? " (position immobile, destination du serveur pas mise à jour)" : "")}.");
        }
        var still = snap.Position;
        var from = snap.Position ?? start;
        var cell = store is null ? null : PathCheck.FromChunks(store.Around(from.ScreenEast, from.ScreenNorth, PathCheck.MaxDistance));
        var noRelief = false;
        var dry = fleeing ? WalkRule.FleeTargets(from, targets, cell, out noRelief) : WalkRule.DryTargets(from, targets, cell!);
        if (noRelief)
        {
            _log.Info(RepositionLog, $"{what} : relief pas lu sous le personnage : fuite à l'aveugle (le jeu arrête la marche devant un obstacle).");
        }
        if (dry.Count == 0)
        {
            return $"{what} : nage ou escalade sur le chemin (ou relief pas lu)";
        }
        double? cap;
        string capWhy;
        for (var attempt = 1; ; attempt++)
        {
            var raw = fleeing ? reader.Snapshot() : snap;
            _heading.Update(raw);
            (cap, capWhy, _) = await ReadHeadingAsync();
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
            snap = Read();
            // Fuite en marchant : le chemin a tourné entre la lecture et W : tout refaire, une fois.
            if (!fleeing || !WalkRule.Turned(raw.LastMove, snap.LastMove))
            {
                break;
            }
            if (attempt == 2)
            {
                return $"{what} : le personnage tourne pendant la visée";
            }
            _log.Detail(RepositionLog, $"{what} : le personnage a tourné pendant la visée, direction relue.");
        }
        if (BuildSight(snap, cap, capWhy, out var sightWhy, standing: stale && snap.Position == still, fleeing: fleeing) is not { } sight)
        {
            return sightWhy.Length > 0 ? sightWhy : "caméra impossible à calculer";
        }
        var client = GameWindowLocator.GetClientArea(game.Handle);
        int width = client.Width, height = client.Height;
        var (camera, ground) = sight;
        // Touches relues avant chaque clic : le clic gauche ne fait que marcher (GroundClick) ? Sinon, aucune place près d'un objet.
        var walkOnly = await Task.Run(LeftClickOnlyWalks);
        var clickable = GroundClick.Places(camera, ground, snap.Vehicles, snap.Resources.Where(r => r.ScreenDistance <= SightRange).Select(r => r.Position),
            dry, width, height, HoverOutline.IsInterface, walkOnly);
        if (clickable.Count == 0 && !turned)
        {
            // But derrière la caméra : un petit pas vers lui tourne le personnage, puis nouvel essai. Une seule fois.
            var here = snap.Position ?? from;
            if (await ClickGroundAsync(reader, GroundClick.TurnTargets(here, dry[0]), $"{what}, pas pour se tourner", mountedBefore, cartFixed, start,
                token, turned: true, fleeing: fleeing, turnStep: true) is { } turnWhy)
            {
                return turnWhy;
            }
            // Le petit pas suffit quand le but est maintenant à moins d'une case (WalkRule.HereCases : sur place).
            if (reader.Snapshot().Position is { } near && near.ScreenDistanceTo(targets[0]) < WalkRule.HereCases)
            {
                return null;
            }
            return await ClickGroundAsync(reader, targets, what, mountedBefore, cartFixed, start, token, turned: true, fleeing: fleeing);
        }
        if (clickable.Count == 0)
        {
            return $"{what} : aucune place sur du sol libre à l'écran (interface, chariot, ressource ou eau)";
        }
        var area = new SafeArea(client.X, client.Y, client.X + client.Width - 1, client.Y + client.Height - 1);
        // Survol avant le clic (2e relecture) : souris d'abord sur l'heure (rien survolé), image de départ, puis chaque place ;
        // un contour sous la souris = un objet (tronc, cime, coffre, animal…) : place suivante.
        GroundPlace? pick = null, fallback = null;
        var covered = false;
        var blind = WalkRule.SkipHover(fleeing, walkOnly);
        if (blind)
        {
            pick = clickable.Where(c => !GroundClick.OnVehicle(camera, ground, from, from, snap.Vehicles, width, height, c.X, c.Y, GroundClick.CoveredMargin))
                .Select(c => (GroundPlace?)c).FirstOrDefault();
            covered = true;
            if (pick is null)
            {
                return $"{what} : un véhicule près de chaque place, clic pas envoyé";
            }
            _log.Detail(RepositionLog, $"{what} : fuite, sans survol (le clic gauche ne fait que marcher).");
        }
        if (!blind && !await PointAsync(client.X + 1752 * width / 1920, client.Y + 22 * height / 1080, area))
        {
            return $"{what} : souris pas déplacée";
        }
        await Task.Delay(blind ? 0 : 250);
        var baseline = blind ? null : await Task.Run(CaptureGameNow);
        if (!blind && baseline is null)
        {
            return $"{what} : image du jeu impossible";
        }
        foreach (var c in blind ? [] : clickable)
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
            // Rouge seul = ressource ou ennemi, traversés par le clic. Orange (objet sans colonie, place passager)
            // ou bleu (personnage non joueur) : jamais. Le chariot et la chèvre de Julien sont verts : seule leur zone les protège.
            if (OutlineScan.RefusedColor(scan with { Red = 0 }) is { } colour)
            {
                _log.Detail(RepositionLog, $"Place en ({c.X}, {c.Y}) écartée : {colour} sous la souris.");
                continue;
            }
            if (OutlineScan.RefusedColor(scan) is not null || OutlineScan.Near(scan, c.X, c.Y) is not null)
            {
                _log.Detail(RepositionLog, $"Place en ({c.X}, {c.Y}) : un objet couvre le sol, gardée en dernier recours.");
                if (GroundClick.OnVehicle(camera, ground, from, from, snap.Vehicles, width, height, c.X, c.Y, GroundClick.CoveredMargin))
                {
                    continue;
                }
                // Repli : contour vert ou rouge (jamais orange ni bleu), une place près d'une ressource connue d'abord.
                fallback = fallback is null || (fallback.Value.Spot == GroundSpot.Libre && c.Spot != GroundSpot.Libre) ? c : fallback;
                continue;
            }
            pick = c;
            break;
        }
        // Un objet sous la souris partout : sans danger si le clic gauche ne fait que marcher (le jeu vise le sol derrière lui).
        if (pick is null && walkOnly && fallback is not null)
        {
            pick = fallback;
            covered = true;
            _log.Detail(RepositionLog, $"{what} : un objet sous la souris partout, clic quand même (le clic gauche ne fait que marcher).");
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
        var before = Read();
        // Le personnage a pu avancer pendant la visée (fuite en marchant) : la ligne est recontrôlée d'où il est maintenant.
        var now = before.Position ?? from;
        Func<int, int, (short Elevation, short Water)?> nowCell = store is null ? static (_, _) => null : PathCheck.FromChunks(store.Around(now.ScreenEast, now.ScreenNorth, PathCheck.MaxDistance));
        if (WalkRule.RealTarget(snap.Position ?? from, now, chosen.Target, nowCell,
            walkOnly ? [] : before.Resources.Select(r => r.Position), noRelief) is not { } real)
        {
            return $"{what} : clic pas envoyé, nage, escalade ou ressource depuis la nouvelle position";
        }
        // Relecture : la chèvre ou le chariot a pu arriver sous la souris pendant les survols.
        if (GroundClick.OnVehicle(camera, ground, snap.Position ?? from, now, before.Vehicles, width, height, chosen.X, chosen.Y,
            covered ? GroundClick.CoveredMargin : 0))
        {
            return $"{what} : clic pas envoyé, un véhicule est arrivé sous la souris";
        }
        var sentAtMs = (reader.Clock.ToServer(DateTimeOffset.UtcNow)).ToUnixTimeMilliseconds() - 500;
        _log.Info(RepositionLog, $"{what} : clic gauche au sol en ({chosen.X}, {chosen.Y}), vers {chosen.Target.ScreenText}.");
        var clicked = await _actions.ClickAsync($"Replacement : {what}", client.X + chosen.X, client.Y + chosen.Y, area, _firstHitMouse);
        if (!clicked.Done)
        {
            // Interrompu ou en erreur : le clic est peut-être parti.
            _walkSent |= !turnStep && clicked.Outcome != ActionOutcome.Refuse;
            return $"{what} : clic pas fait ({clicked.Detail})";
        }
        // Le petit pas qui tourne la caméra n'est pas l'ordre de marche : s'il n'est suivi d'aucun clic, aucune case n'est bloquée (26/12).
        _walkSent |= !turnStep;
        // Fuite : le clic suivant se prépare en marchant, sauf après le petit pas qui tourne la caméra.
        await WaitWalkEndAsync(token, fleeing && !turnStep ? at => WalkRule.FleeStepSpent(now, real, at) : null);
        var after = reader.Snapshot();
        // Mort pendant la marche : l'action « Death » et la descente du chariot viennent d'elle, pas du clic. Pas d'arrêt posé ici.
        if (Engine.DangerWatch.IsDown(after))
        {
            return "personnage à terre";
        }
        // Le clic gauche ne doit lancer qu'une marche : toute autre action (récolte, chariot…) = arrêt, comme pour M.
        if (after.Action is { } act && act.StartMs >= sentAtMs && act.Type is not ("PlayerMove" or "DeployableMove" or "None"))
        {
            // Fuite : jamais d'arrêt à côté d'un ennemi (« Retaliate when attacked » fait riposter le jeu seul). Le pas suivant l'interrompt.
            if (fleeing)
            {
                _log.Alerte(RepositionLog, $"Fuite : le jeu a lancé « {act.French} » au lieu de marcher : nouveau pas depuis l'état du moment.");
                return null;
            }
            _log.Alerte(RepositionLog, $"Le clic au sol a lancé « {act.French} » au lieu d'une marche : arrêt, vérifie le jeu.");
            _actions.Halt("replacement : le clic au sol a lancé autre chose qu'une marche, vérifier le jeu");
            return $"le clic au sol a lancé « {act.French} »";
        }
        if (CheckAfterStep(after, start, mountedBefore, cartFixed, fleeing) is { } guardWhy)
        {
            return guardWhy;
        }
        var moved = (after.Position ?? start).ScreenDistanceTo(before.Position ?? start);
        _log.Detail(RepositionLog, $"{what} : {moved:0.00} case parcourue, maintenant à {(after.Position ?? start).ScreenText}.");
        return moved < 0.05 ? $"{what} : le personnage n'a pas bougé (serveur)" : null;
    }

    // Illisible : faux (aucune place près d'un objet, comme avant).
    private bool LeftClickOnlyWalks()
    {
        try
        {
            return GameSettingsNeeds.LeftClickOnlyWalks(GameSettingsInventory.Read(azerty: true));
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    // Marche finie : position relue stable pendant 0,5 s (personnage arrêté), WalkSettleLimit au plus.
    // enough : rendre la main plus tôt, en marchant (fuite).
    private async Task WaitWalkEndAsync(CancellationToken token, Func<ServerPosition, bool>? enough = null)
    {
        ServerPosition? last = null;
        var started = DateTime.Now;
        var since = DateTime.Now;
        while (DateTime.Now - started < WalkSettleLimit && !_stopping && !token.IsCancellationRequested)
        {
            var s = _serverReader?.Snapshot();
            if (enough is not null && _serverReader is { } r && s?.PositionAt(r.Clock.ToServer(DateTimeOffset.UtcNow)) is { } here && enough(here))
            {
                return;
            }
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
    private string? CheckAfterStep(PlayerSnapshot s, ServerPosition start, ulong? mountedBefore, ServerPosition? cartFixed, bool fleeing = false)
    {
        if (s.Position is not { } p)
        {
            return "position du personnage perdue";
        }
        // Fuite : le chariot vient d'être lâché exprès, la preuve du serveur peut arriver pendant la marche.
        if (s.MountedOn != mountedBefore && !(fleeing && s.MountedOn is null))
        {
            _log.Alerte(RepositionLog, "Chariot pris ou lâché pendant le replacement : arrêt par sécurité, vérifie le jeu.");
            _actions.Halt("replacement : chariot pris ou lâché, vérifier le jeu", HaltKind.Securite);
            return "chariot pris ou lâché pendant le replacement";
        }
        // Fuite : pas de limite, les pas s'enchaînent en marchant.
        if (!fleeing && p.ScreenDistanceTo(start) > StepPlanner.MaxTravel + 1)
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

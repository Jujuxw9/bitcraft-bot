using BitcraftBot.Core.Overlay;
using BitcraftBot.Engine;
using BitcraftBot.Input.Actions;
using BitcraftBot.Input.Human;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// Premier coup de hache donné par le bot. v0.5.5 (D-124) : visée calculée, plus de balayage de l'écran.
// Arrêt complet, W, souris sur le tronc calculé, contour vert contrôlé, un seul M, puis confirmation par le serveur.
// Le chariot est toujours là : être attaché à lui est le cas normal, et sa place à l'écran est interdite à la souris.
// Au moindre doute, rien n'est envoyé et Julien est invité à cliquer lui-même.
public partial class MainWindow
{
    private const string FirstHitLog = "Premier coup";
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
    // Places où le feuillage bouche la vue (23/12) : écartées par le replacement.
    private readonly BlockedViews _blockedViews = new();
    // v0.5.13 (D1b) : ressource visée par M qui n'est pas un arbre sauvage permis (posé par StopOnTarget, lu par l'appelant).
    private (ulong Id, string Name)? _wrongTarget;
    private static readonly TimeSpan WrongHarvestProof = TimeSpan.FromSeconds(10);

    // v0.5.13 (D1b) : M a visé ou lancé la récolte d'une ressource qui n'est pas un arbre sauvage permis. D'abord un clic au sol
    // à 3 cases, à l'opposé de la ressource (la marche arrête la récolte : même geste que l'arrêt d'une coupe interdite),
    // prouvé sur le serveur (plus d'action « Extract ») ; ENSUITE le blocage (posé avant, il refuserait le clic), et une alerte
    // visible avec un son. Clic raté ou récolte toujours en cours : arrêt de SÉCURITÉ (plus rien ne part).
    // 24/12 : ressource connue et sauvage (buisson, arbre d'un autre palier), récolte prouvée arrêtée : simple échec, comme le fait déjà
    // le moteur (HarvestTargets.IsForbiddenTouch). Chose inconnue, plantée, ou arrêt pas prouvé : arrêt, comme avant.
    private async Task StopWrongHarvestAsync(ulong otherId, string otherName, string haltReason, string toast)
    {
        var touched = _serverReader?.Snapshot()?.Resources.FirstOrDefault(r => r.EntityId == otherId);
        string? failed = null;
        var reader = _serverReader;
        var s = reader?.Snapshot();
        if (reader is null || s?.Position is not { } me)
        {
            failed = "position du personnage inconnue";
        }
        else
        {
            var res = s.Resources.FirstOrDefault(r => r.EntityId == otherId)?.Position;
            var away = res is { } at && at.ScreenDistanceTo(me) > 0.01
                ? StepPlanner.Toward(at, me, at.ScreenDistanceTo(me) + 3)
                : StepPlanner.Toward(me, new ServerPosition(me.X + 9, me.Z), 3);
            var steps = new[] { 3.0, 2.5, 2.0 }.Select(d => StepPlanner.Toward(me, away, d)).ToList();
            try
            {
                failed = await ClickGroundAsync(reader, steps, "arrêt d'une récolte pas permise : clic au sol", s.MountedOn, null, me, CancellationToken.None);
            }
            catch (Exception ex) when (ex is InvalidOperationException or OperationCanceledException)
            {
                failed = ex.Message;
            }
            if (failed is null)
            {
                var deadline = DateTime.Now + WrongHarvestProof;
                while (reader.Snapshot().Action?.Type == "Extract" && DateTime.Now < deadline)
                {
                    await Task.Delay(250);
                }
                if (reader.Snapshot().Action?.Type == "Extract")
                {
                    failed = $"récolte toujours en cours {WrongHarvestProof.TotalSeconds:0} s après le clic au sol";
                }
            }
        }
        System.Media.SystemSounds.Exclamation.Play();
        if (failed is null && touched is not null && !HarvestTargets.IsForbiddenTouch(touched))
        {
            Refuse($"« {otherName} » (sauvage) touché à la place, récolte arrêtée par un clic au sol : simple échec", "Mauvaise cible, récolte arrêtée : nouvel essai");
            return;
        }
        if (failed is null)
        {
            _log.Alerte(FirstHitLog, $"Récolte de « {otherName} » arrêtée par un clic au sol (serveur : plus de récolte en cours).");
            _actions.Halt(haltReason);
            NotifyOverlay(BitcraftBot.Core.Overlay.OverlayEventKind.Alert, toast);
            return;
        }
        _log.Alerte(FirstHitLog, $"Récolte de « {otherName} » PAS arrêtée ({failed}) : arrêt de sécurité, vérifier le jeu tout de suite.");
        _actions.Halt($"{haltReason} ; récolte pas arrêtée ({failed})", HaltKind.Securite);
        NotifyOverlay(BitcraftBot.Core.Overlay.OverlayEventKind.Alert, $"{toast} ; récolte PAS arrêtée, vérifier le jeu");
    }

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
            _log.Info(FirstHitLog, $"Récolte de « {tree.Name} » reprise par le bot.");
        }
    }

    private async Task<bool> FirstHitCoreAsync(NearbyResource tree)
    {
        if (await WaitGestureAsync() is { } notReady)
        {
            _log.Info(FirstHitLog, $"Pas de premier coup : {notReady}.");
            return false;
        }
        if (CurrentGame() is not { } game || _serverReader?.Snapshot()?.Position is null)
        {
            _log.Info(FirstHitLog, "Pas de premier coup : jeu ou position introuvable.");
            return false;
        }
        var client = GameWindowLocator.GetClientArea(game.Handle);
        var area = new SafeArea(client.X, client.Y, client.X + client.Width - 1, client.Y + client.Height - 1);
        if (!await WaitStandingAsync() || _serverReader is not { } reader)
        {
            _log.Info(FirstHitLog, "Pas de premier coup : le personnage marche encore.");
            return false;
        }
        var snap = reader.Snapshot();
        // v0.5.5 (Julien, 13/12) : un tronc est un objet de taille cargo. Sans chariot ni chèvre à côté, rien pour le ranger.
        // 22/12 : la portée se compte depuis l'arbre, pas depuis le personnage (LootRange, règle du serveur).
        // 23/12 : fleurs, baies et champignons vont dans le sac, sans chariot.
        if (!WildPlants.GoesToBag(tree) && reader.MountingReadable && snap.MountedOn is null && !snap.Vehicles.Any(v => LootRange.Reaches(tree.Position, v)))
        {
            _log.Alerte(FirstHitLog, "Pas de premier coup : ni chariot ni chèvre à portée de l'arbre, les troncs n'iraient nulle part.");
            NotifyOverlay(BitcraftBot.Core.Overlay.OverlayEventKind.Alert, "Pas de chariot à côté : prends-le d'abord");
            return false;
        }
        _heading.Update(snap);
        var (cap, capWhy, source) = await ReadHeadingAsync();
        if (cap is null)
        {
            return Refuse($"direction du personnage inconnue ({capWhy})", "Fais deux pas, puis relance");
        }
        if (!await RecenterCameraAsync())
        {
            return false;
        }
        // Souris sur l'heure, en haut à droite : rien n'est survolé, aucun contour ne reste sur l'image de départ.
        if (!await PointAsync(client.X + 1752 * client.Width / 1920, client.Y + 22 * client.Height / 1080, area))
        {
            return false;
        }
        await Task.Delay(250);
        snap = reader.Snapshot();
        if (BuildSight(snap, cap, capWhy, out var why) is not { } sight || await Task.Run(CaptureGameNow) is not { } baseline)
        {
            return Refuse(why.Length > 0 ? why : "image du jeu impossible", "Relance la récolte");
        }
        var (camera, ground) = sight;
        // Image de départ gardée (celle que la recherche du contour compare au survol), à la même heure que les images
        // « premier-coup » de cet essai. Écriture sur un autre fil : la visée n'attend pas.
        var stamp = DateTime.Now;
        FireAndLog(Task.Run(() => SaveAnalysisAsync(baseline, "premier-coup-depart", stamp, "Image de départ gardée")), "Image de départ du premier coup");
        // 23/12 : caméra dans le feuillage d'un arbre : aucun contour ne peut se voir, inutile d'essayer chaque point du tronc.
        if (await Task.Run(() => ViewBlock.IsBlocked(baseline)))
        {
            _blockedViews.Remember(camera, DateTimeOffset.UtcNow);
            return Refuse("vue bouchée par le feuillage d'un arbre devant la caméra : aucun contour visible d'ici", "Vue bouchée par un arbre : le bot doit changer de place");
        }
        int width = baseline.Width, height = baseline.Height;
        var forbidden = TrunkAim.Forbidden(camera, ground, snap.Vehicles, width, height);
        // E-011, E-012 : pour une roche ou une plante, tout ce qui peut la cacher reste dans la liste (23/12 : toutes les ressources, M
        // frapperait la première sous la souris). Pour un arbre : inchangé.
        var kind = AimedKind(tree);
        var low = kind != HarvestKind.Bois;
        // 22/12 : pour un arbre aussi, une grosse roche mesurée peut cacher le tronc ; une ressource sans étiquette est gardée (inconnue).
        var trees = snap.Resources.Where(r => (low || r.IsTree || r.Tag is null || HarvestTargets.LooksPlanted(r) || WildRocks.Allowed.ContainsKey(r.ResourceId))
            && r.ScreenDistance <= SightRange).ToList();
        var accept = SameAccept(tree);
        // 22/12 : voisin pris à la place : jamais près d'un arbre planté, et son bois doit aller aux mêmes véhicules.
        var (seen, wanted) = (snap, tree.Position);
        bool Neighbour(NearbyResource r) => accept(r) && !HarvestWoodLoop.NearPlanted(seen.Resources, r, kind)
            && (seen.MountedOn is not null || LootRange.SameVehicles(wanted, r.Position, seen.Vehicles));
        if (TrunkAim.Choose(camera, ground, trees, tree.EntityId, Neighbour, forbidden, width, height,
                (px, py) => HoverOutline.IsInterface(px / width, py / height), snap.Placed, snap.Dropped) is not { } choice)
        {
            await KeepSearchCaptureAsync(stamp);
            return Refuse($"{HarvestTargets.None(kind)} T{tree.Tier} bien visible à {TrunkAim.MaxCases:0} cases ou moins devant le personnage", $"Approche-toi d'{HarvestTargets.One(kind)} T{tree.Tier}, face à {(low ? "elle" : "lui")}");
        }
        if (choice.Tree.EntityId != tree.EntityId)
        {
            _log.Info(FirstHitLog, $"« {tree.Name} » trop loin ou caché : le bot prend « {choice.Tree.Name} » ({choice.Tree.Position.ScreenText}), même palier.");
            tree = choice.Tree;
            // 24/12 : la reprise d'une coupe à la main passe aussi par ici : pas de suivi de tâche du bot créé pour elle.
            if (_harvestWatch is not null)
            {
                _harvestWatch = new HarvestWatch(tree.EntityId, tree.Name, DateTimeOffset.UtcNow) { AcceptOther = accept };
                _harvestLastHealth = snap.Health;
            }
        }
        _log.Info(FirstHitLog, $"Visée de « {tree.Name} » à {tree.ScreenDistance:0.0} cases, cap {cap:0}° ({source}), {(snap.MountedOn is not null ? "chariot tiré" : "à pied")} : {choice.Points.Count} point(s) du tronc, premier en {choice.Points[0]}.");
        // E-011 : place de la roche (ou de la plante) à l'écran (marge d'un quart) : les couleurs refusées ne comptent que là.
        (double Radius, double Reach)? rockSize = low ? RockSight.SizeOnScreen(camera, ground, tree, width, height) : null;
        OutlineBox? rockZone = null;
        if (rockSize is { } rs)
        {
            var (cx, cy) = choice.Points[0];
            var half = (int)(rs.Reach * 1.25) + 10;
            rockZone = new OutlineBox(cx - half, cy - half, cx + half, cy + half, 0);
        }
        // 23/12 : profondeur de la ressource : un petit objet apparu en frappant (HarvestDrops) devant elle recevrait M.
        var depth = TrunkAim.DepthOf(camera, ground, tree, width, height) ?? double.MaxValue;
        var moves = _cameraMoves;
        for (var i = 0; i < choice.Points.Count; i++)
        {
            var (px, py) = choice.Points[i];
            // 22/12 : la chèvre suit et bouge pendant la visée ; sous la souris, M la monterait. Places relues à chaque point.
            if (InTheWay(camera, ground, reader.Snapshot(), px, py, depth, width, height) is { } onPoint)
            {
                _log.Info(FirstHitLog, $"Point ({px}, {py}) écarté : {onPoint} dessus.");
                continue;
            }
            if (_stopping || !await PointAsync(client.X + px, client.Y + py, area) || await LookUnderMouseAsync(px, py, baseline, rockZone) is not { } look)
            {
                return false;
            }
            if (moves != _cameraMoves)
            {
                return Refuse("caméra bougée pendant la visée", "Caméra bougée : relance la récolte");
            }
            if (look.Box is not { } box)
            {
                continue;
            }
            if (low)
            {
                // E-011 : une roche ou une plante est basse : sa taille calculée remplace la règle « il monte haut » des arbres.
                var rockWhy = rockSize is { } size
                    ? OutlineScan.WhyNotRock(box, px, py, size.Radius, size.Reach, HarvestTargets.Noun(kind)) ?? RockSight.WhyCrowded(reader.Snapshot(), tree)
                    : $"taille de la {HarvestTargets.Noun(kind)} impossible à calculer";
                if (rockWhy is not null)
                {
                    _log.Info(FirstHitLog, $"Contour en ({px}, {py}) refusé ({box.Width}×{box.Height} px, {box.Count} pixels) : {rockWhy}.");
                    continue;
                }
            }
            else if (OutlineScan.WhyNotTree(box, py, height) is { } small)
            {
                // v0.5.8 (E-001) : arbre collé, cime cachée par le jeu : contour court accepté seulement si le serveur ne voit
                // rien d'autre à cet endroit (ni souche, ni chariot). Un contour trop petit reste toujours refusé.
                var closeWhy = box.Count < OutlineScan.MinBlobCount ? small : CloseTree.WhyNot(reader.Snapshot(), tree);
                if (closeWhy is not null)
                {
                    _log.Info(FirstHitLog, $"Contour en ({px}, {py}) refusé : {small}{(closeWhy == small ? "" : $" ; arbre collé pas accepté : {closeWhy}")}.");
                    continue;
                }
                _log.Info(FirstHitLog, $"Contour court en ({px}, {py}) ({small}) : arbre collé à {tree.ScreenDistance:0.0} case, cime cachée par le jeu, rien d'autre à côté selon le serveur : accepté.");
            }
            var live = reader.Snapshot();
            if (InTheWay(camera, ground, live, px, py, depth, width, height) is { } underMouse)
            {
                _log.Info(FirstHitLog, $"Pas de M en ({px}, {py}) : {underMouse} sous la souris.");
                continue;
            }
            if (HarvestTargets.Refusal(kind, live.Resources.FirstOrDefault(r => r.EntityId == tree.EntityId)) is { } gone)
            {
                return Refuse($"« {tree.Name} » n'est plus permis ou plus là juste avant M ({gone})", "Arbre plus permis : pas de coup");
            }
            _hitSight = (client.X + px, client.Y + py, moves, camera, ground, depth, width, height);
            _log.Info(FirstHitLog, $"Contour vert au point n° {i + 1}, ({px}, {py}) : {box.Width}×{box.Height} px. Un seul M.");
            FireAndLog(SaveAnalysisAsync(look.Frame, "premier-coup-vise", stamp), "Image du premier coup");
            if (await InteractAndConfirmAsync(tree, client.X + px, client.Y + py, snap.LastExtract, snap.MountedOn) is not { } hit)
            {
                return false;
            }
            if (!hit && _windowAfterMiss)
            {
                // 24/12 : tant que cette fenêtre est là, ScreenGate refuse tout geste ; l'attente d'une relance la ferme (une Échap après 5 min).
                return Refuse("M n'a pas lancé de récolte et l'écran n'est pas redevenu « en jeu » (fenêtre ouverte ?) : simple échec, aucun geste tant qu'elle est là", "Premier coup raté : fenêtre à l'écran");
            }
            if (!hit && _harmlessMiss)
            {
                // 23/12 : bloquer ici arrêtait la nuit entière (arrêt jamais relancé) pour un simple coup pas parti.
                return Refuse($"le serveur dit que M a bien visé « {tree.Name} », mais la récolte n'a pas commencé : simple échec, rien d'autre n'a été touché", "Premier coup pas parti : nouvel essai");
            }
            if (!hit)
            {
                _log.Alerte(FirstHitLog, "M n'a pas lancé de récolte : arrêt par sécurité (un objet a peut-être été ouvert, vérifie le jeu).");
                _actions.Halt("premier coup : M sans récolte, vérifier le jeu");
                NotifyOverlay(BitcraftBot.Core.Overlay.OverlayEventKind.Alert, "Premier coup raté : vérifie le jeu");
            }
            return hit;
        }
        await KeepSearchCaptureAsync(stamp);
        return Refuse($"aucun contour vert sur les {choice.Points.Count} points du tronc de « {tree.Name} »{LightNote()}", "Arbre pas trouvé sous la souris : clique toi-même");
    }

    // 22/12 : vue du dernier premier coup (point de l'écran, caméra) : la reprise après un repos reclique au même point et doit
    // savoir si un véhicule est venu dessus entre-temps.
    private (int X, int Y, int Moves, GameCamera Camera, GroundMap Ground, double Depth, int Width, int Height)? _hitSight;

    // Ce qui recevrait M à la place de la ressource (null : rien).
    private static string? InTheWay(GameCamera camera, GroundMap ground, PlayerSnapshot s, int px, int py, double depth, int width, int height) =>
        TrunkAim.Forbidden(camera, ground, s.Vehicles, width, height).Any(z => z.Contains(px, py)) ? "chariot ou chèvre"
        : TrunkAim.DropOver(camera, ground, s.Dropped, (px, py, depth), width, height) ? "petit objet apparu en frappant"
        : null;

    // Dernier M sans récolte, mais le serveur montre l'arbre visé comme cible et rien d'autre n'a été ouvert (InteractCheck.HarmlessMiss).
    private bool _harmlessMiss;
    // Dernier M sans récolte, et une fenêtre ou un écran pas reconnu à la place du jeu.
    private bool _windowAfterMiss;

    private bool Refuse(string why, string bubble)
    {
        _log.Info(FirstHitLog, $"Pas de M : {why}.");
        NotifyOverlay(BitcraftBot.Core.Overlay.OverlayEventKind.Info, bubble);
        return false;
    }

    // Arrêté depuis 1 s : avant, le personnage tourne encore et W donnerait une autre direction (essai de Julien, 13/12).
    private async Task<bool> WaitStandingAsync()
    {
        ServerPosition? last = null;
        var since = DateTime.Now;
        var limit = DateTime.Now + WalkConfirmWait;
        while (DateTime.Now < limit && !_stopping)
        {
            var s = _serverReader?.Snapshot();
            if (s?.Position is not { } p || s.Walking == true || p != last)
            {
                last = s?.Position;
                since = DateTime.Now;
            }
            else if (DateTime.Now - since >= TimeSpan.FromSeconds(1))
            {
                return true;
            }
            await Task.Delay(100);
        }
        return false;
    }

    private async Task<bool> PointAsync(int x, int y, SafeArea area)
    {
        var moved = await _actions.MoveAsync("Premier coup : souris", x, y, area, _firstHitMouse, counted: false);
        if (!moved.Done)
        {
            _log.Info(FirstHitLog, $"Pas de M : souris pas déplacée ({moved.Detail}).");
        }
        return moved.Done;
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

    // v0.4.50 (P3) : image sous la souris, 100 ms après le geste. Contour rouge, orange ou bleu = refusé (journal).
    // Tache verte sous la souris : vue sur deux images de suite (le jeu recalcule le survol toutes les 0,1 s).
    // null = image impossible ; Box null = rien d'utilisable sous la souris.
    private async Task<HoverLook?> LookUnderMouseAsync(int px, int py, Frame baseline, OutlineBox? colours = null)
    {
        await Task.Delay(HoverSettle);
        if (await Task.Run(CaptureGameNow) is not { } first)
        {
            return null;
        }
        var scan = OutlineScan.Analyze(first, baseline, colours);
        if (OutlineScan.RefusedColorAt(scan, px, py) is { } refused)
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
        var again = OutlineScan.Analyze(second, baseline, colours);
        if (OutlineScan.RefusedColorAt(again, px, py) is not null || OutlineScan.Near(again, px, py) is not { } blob2 || !OutlinePick.SameObject(blob, blob2))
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
    private async Task<string?> WaitGestureAsync()
    {
        await CloseStrayMapAsync();
        var since = DateTime.Now;
        return await ActionReadiness.WaitAsync(() =>
        {
            var why = _actions.WhyNot();
            if (why is not null && DateTime.Now - since >= ScreenWaitNotice)
            {
                TellGestureWait(why);
            }
            return why;
        }, GestureWait, TimeSpan.FromMilliseconds(500), () => _stopping, null, BetweenWaitsAsync);
    }

    // Toutes les 2 s pendant l'attente d'un geste : carte laissée ouverte refermée, puis souris écartée du HUD si elle le cache.
    private async Task BetweenWaitsAsync()
    {
        await CloseStrayMapAsync();
        await MoveMouseOffHudAsync();
    }

    private static readonly TimeSpan OffHudEvery = TimeSpan.FromSeconds(15);
    private DateTime _offHudAt = DateTime.MinValue;
    private static readonly TimeSpan StillOnHud = TimeSpan.FromSeconds(1.5);
    // Place de la souris et heure où elle y a été vue pour la première fois.
    private (int X, int Y, DateTime At)? _hudCursor;

    // 26/12 : souris immobile sur le HUD (même place depuis StillOnHud, donc Julien ne la tient pas) et écran cru couvert sans fenêtre
    // reconnue : une bulle du jeu cache sans doute un repère. Le bot écarte la souris, sans clic, une fois par 15 s au plus.
    private async Task MoveMouseOffHudAsync()
    {
        if (_mapOpenByBot || _stopping || _actions.IsHalted || CharacterIsDown() || ChatLikelyOpen(DateTime.Now) || DateTime.Now - _lastReadingAt > ScreenGate.MaxAge || CurrentGame() is not { } game)
        {
            _hudCursor = null;
            return;
        }
        var client = GameWindowLocator.GetClientArea(game.Handle);
        var (x, y) = _inputSender.CursorPosition();
        if (client.IsEmpty || !HudHover.MayHideHud(_lastReading, _view?.Windows ?? [], (x - client.X) / (double)client.Width, (y - client.Y) / (double)client.Height))
        {
            _hudCursor = null;
            return;
        }
        var now = DateTime.Now;
        if (_hudCursor is not { } first || first.X != x || first.Y != y)
        {
            _hudCursor = (x, y, now);
            return;
        }
        if (now - first.At < StillOnHud || now - _offHudAt < OffHudEvery)
        {
            return;
        }
        _offHudAt = now;
        _hudCursor = null;
        _log.Info(EngineLog, $"Souris sur l'interface du jeu et écran caché en partie ({_lastReading?.Evidence}) : le bot l'écarte, sans clic.");
        var area = new SafeArea(client.X, client.Y, client.X + client.Width - 1, client.Y + client.Height - 1);
        var moved = await _actions.MoveOffHudAsync("Souris écartée de l'interface", client.X + (int)(client.Width * HudHover.RestX),
            client.Y + (int)(client.Height * HudHover.RestY), area, _firstHitMouse);
        if (moved.Done)
        {
            // Le temps qu'une nouvelle image soit lue (une par seconde).
            await Task.Delay(1500);
        }
    }

    // 26/12 : un geste retenu par l'écran attendait 60 s sans rien dire (deux F3 « pour rien »). Après 3 s, la raison est écrite
    // au journal et sur l'overlay, une fois par minute au plus pour une même raison.
    private static readonly TimeSpan ScreenWaitNotice = TimeSpan.FromSeconds(3);
    private readonly Dictionary<string, DateTime> _waitToldAt = [];

    // Toute raison est dite (fenêtre du jeu pas active, jeu caché, Maj tenue, serveur en retard…), sauf ce qui vient du bot lui-même.
    private void TellGestureWait(string why)
    {
        // Sans les chiffres : « plus lu depuis 5 s » et « depuis 6 s » sont la même raison.
        var key = string.Concat(why.Where(c => !char.IsDigit(c)));
        if (DateTime.Now - _waitToldAt.GetValueOrDefault(key) < TimeSpan.FromMinutes(1) || ActionReadiness.IsOwn(why) || ActionReadiness.IsFinal(why))
        {
            return;
        }
        _waitToldAt[key] = DateTime.Now;
        var covered = _lastReading is { Screen: GameScreen.Couvert } r && why == ScreenNotReadyNow() ? r : null;
        _log.Alerte(EngineLog, $"Le bot attend avant d'agir : {why}{(covered is null ? "" : $" : {covered.Evidence}")}.");
        _toasts.Add(OverlayEventKind.Alert, $"Le bot attend : {why}.{(covered is null ? "" : " Ferme la fenêtre ou écarte la souris.")}", DateTimeOffset.Now);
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
    private async Task<bool?> InteractAndConfirmAsync(NearbyResource tree, int x, int y, ExtractInfo? before, ulong? mountedBefore)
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
        _harmlessMiss = false;
        _windowAfterMiss = false;
        InteractVerdict? judged = null;
        while (DateTime.Now < deadline)
        {
            // Contrôle de la cible : lectures rapprochées pendant la fenêtre de contrôle (1,5 s), puis comme avant.
            await Task.Delay(targetChecked ? 250 : 100);
            var s = _serverReader?.Snapshot();
            // Mort pendant l'attente : l'action « Death » et la descente du chariot ne viennent pas de M. Coup abandonné, sans bloquer les gestes.
            if (s is not null && Engine.DangerWatch.IsDown(s))
            {
                _log.Info(FirstHitLog, "Personnage à terre pendant l'attente du premier coup : coup abandonné.");
                return null;
            }
            if (s is not null && _serverReader is { } reader)
            {
                var verdict = InteractCheck.Judge(tree.EntityId, targetBefore, s.Target, reader.TargetReadable,
                    s.MountedOn, reader.MountingReadable, DateTime.Now - started >= InteractCheck.Window, mountedBefore);
                if (verdict == InteractVerdict.Mounted)
                {
                    // 24/12 : chariot lâché au pied de l'arbre pendant le cycle : il le reprend lui-même avant de repartir (CheckConvoyAsync).
                    if (CycleRunning && mountedBefore is not null && s.MountedOn is null)
                    {
                        Refuse("M a fait lâcher le chariot : simple échec, le cycle le reprend avant le trajet suivant", "Chariot lâché : le bot le reprendra");
                        return null;
                    }
                    StopMounted();
                    return null;
                }
                if (!targetChecked && verdict != InteractVerdict.Pending)
                {
                    targetChecked = true;
                    judged = verdict;
                    if (StopOnTarget(verdict, tree, s, sentAtMs))
                    {
                        // v0.5.13 (D1b) : M a visé autre chose qu'un arbre sauvage permis : clic au sol d'abord, blocage ensuite.
                        if (_wrongTarget is { } wrong)
                        {
                            _wrongTarget = null;
                            await StopWrongHarvestAsync(wrong.Id, wrong.Name, "premier coup : M a visé autre chose que l'arbre (serveur), vérifier le jeu",
                                "M a visé autre chose que l'arbre : bot arrêté");
                        }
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
            if (s?.Action is { } act && act.StartMs >= sentAtMs && act.Type is not ("Extract" or "PlayerMove")
                && !(act.Type == "DeployableMove" && mountedBefore is not null))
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
                if (s!.Resources.FirstOrDefault(r => r.EntityId == other) is { } neighbour && SameAccept(tree)(neighbour))
                {
                    // v0.4.59 (Julien, 07/12) : accepté, mais noté clairement : ce n'était pas l'arbre prévu.
                    _log.Info(FirstHitLog, $"Pas l'arbre prévu : M a lancé la récolte d'un arbre voisin, « {neighbour.Name} » ({neighbour.Position.ScreenText}), au lieu de « {tree.Name} » ({tree.Position.ScreenText}). Même palier : accepté, la tâche continue sur lui.");
                    NotifyOverlay(BitcraftBot.Core.Overlay.OverlayEventKind.Info, $"Pas l'arbre prévu : voisin « {neighbour.Name} » accepté");
                    _harvestWatch = new HarvestWatch(neighbour.EntityId, neighbour.Name, DateTimeOffset.UtcNow) { AcceptOther = SameAccept(tree) };
                    _harvestLastHealth = s.Health;
                    return true;
                }
                var name = s.Resources.FirstOrDefault(r => r.EntityId == other)?.Name ?? $"entité {other}";
                _log.Alerte(FirstHitLog, $"M a lancé la récolte d'autre chose (« {name} ») au lieu de « {tree.Name} » : arrêt.");
                // v0.5.13 (D1b) : clic au sol d'abord (le blocage refuserait le clic), blocage ensuite.
                await StopWrongHarvestAsync(other, name, "premier coup sur une autre ressource que l'arbre visé : vérifier le jeu",
                    $"Récolte de « {name} » (pas un arbre permis) : bot arrêté");
                return null;
            }
        }
        // Écran lu bien après M (une lecture peut réutiliser une image de 1,5 s) et cible relue maintenant (la réponse arrive en 0,6 s au plus).
        var seenAfter = started + TimeSpan.FromSeconds(2);
        bool Clear() => _view is { } view && view.At > seenAfter && !view.Windows.Any(w => w.Kind == WindowKind.Fenetre)
            && _lastReadingAt > seenAfter && StartupScreens.ScreenOf(_lastReading) == GameScreen.EnJeu;
        // Une seule lecture ratée ne doit pas compter comme une fenêtre : quelques regards de plus.
        for (var i = 0; i < 12 && !Clear(); i++)
        {
            await Task.Delay(250);
        }
        var clear = Clear();
        var targetNow = _serverReader?.Snapshot()?.Target;
        _harmlessMiss = InteractCheck.HarmlessMiss(judged, tree.EntityId, targetBefore, targetNow, clear);
        _windowAfterMiss = !_harmlessMiss && InteractCheck.WindowAfterMiss(judged, tree.EntityId, targetBefore, targetNow, clear);
        _log.Info(FirstHitLog, $"M sans récolte confirmée{(walked ? " après la marche" : $" en {ConfirmWait.TotalSeconds:0} s")} : point suivant.");
        return false;
    }

    // Image donnée gardée dans imagesnalyse (nom : date, sujet, heure).
    // v0.4.46 (P2) : personnage monté (M sur le chariot = « Monter ») : alerte et arrêt. Jamais de Maj + B.
    private void StopMounted()
    {
        _log.Alerte(FirstHitLog, $"{InteractCheck.Explain(InteractVerdict.Mounted, "")}.");
        _actions.Halt("premier coup : M a fait prendre ou lâcher le chariot, vérifier le jeu");
        NotifyOverlay(BitcraftBot.Core.Overlay.OverlayEventKind.Alert, "Chariot pris ou lâché : bot arrêté, vérifie le jeu");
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
                    if (resource is not null && SameAccept(tree)(resource))
                    {
                        _log.Info(FirstHitLog, $"Pas l'arbre prévu : M a visé un arbre voisin du même palier, « {resource.Name} », au lieu de « {tree.Name} » : accepté, attente de la récolte.");
                        return false;
                    }
                    var name = resource?.Name ?? $"entité {other}";
                    _log.Alerte(FirstHitLog, $"{InteractCheck.Explain(verdict, tree.Name, name)}.");
                    // v0.5.13 (D1b) : le clic au sol et le blocage sont faits par l'appelant (geste asynchrone).
                    _wrongTarget = (other, name);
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

    // at : heure mise dans le nom (relie les images d'un même essai). Écriture hors du fil de l'interface.
    private async Task SaveAnalysisAsync(Frame frame, string subject, DateTime? at = null, string label = "Image du contour gardée")
    {
        try
        {
            var folder = FindAnalysisFolder() ?? System.IO.Path.Combine(AppContext.BaseDirectory, "captures");
            var path = await Task.Run(() => SaveCappedPngAsync(frame, folder, AnalysisFileName(subject, at), AnalysisPattern(subject)));
            _log.Detail(FirstHitLog, $"{label} : {path}");
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.IO.IOException)
        {
            _log.Detail(FirstHitLog, $"Image impossible : {ex.Message}");
        }
    }

    // Image gardée quand aucun contour n'est trouvé : sert à régler la recherche (dossier images\analyse).
    private async Task KeepSearchCaptureAsync(DateTime? at = null)
    {
        try
        {
            if (await Task.Run(CaptureGameNow) is not { } frame)
            {
                return;
            }
            var folder = FindAnalysisFolder() ?? System.IO.Path.Combine(AppContext.BaseDirectory, "captures");
            var path = await Task.Run(() => SaveCappedPngAsync(frame, folder, AnalysisFileName("premier-coup", at), AnalysisPattern("premier-coup")));
            _log.Info(FirstHitLog, $"Capture gardée pour l'analyse : {path}");
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.IO.IOException)
        {
            _log.Detail(FirstHitLog, $"Capture impossible : {ex.Message}");
        }
    }
}

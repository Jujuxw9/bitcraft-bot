using BitcraftBot.Engine;
using BitcraftBot.Engine.Deposit;
using BitcraftBot.Input.Actions;
using BitcraftBot.Input.Human;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Ocr;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server;
using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// v0.5.11 (dépôt au Settlement Stash) : gestes à l'écran, d'après les captures de Julien du 21/12 (gardées hors de Git).
// Aucune coordonnée en pixels figée : les fenêtres sont reconnues par leur titre (StashScreen), les boutons par leur texte.
// - Ouvrir : caméra W, le bâtiment (position lue sur le serveur) projeté à l'écran, survol de quelques points au-dessus de
//   son pied ; l'étiquette « Settlement Stash » doit être lue près de la souris, puis M (touche d'interaction du bot,
//   À VÉRIFIER : ouvre-t-elle le stash comme un clic ?). Preuve : fenêtre « SETTLEMENT STASH » vue.
// - Chariot / chèvre : clic sur le titre du stash PUIS sur celui du véhicule : ce sont alors les deux inventaires visés (cadres
//   jaunes, FaceStashAsync), le sac ne l'est plus ; puis bouton TRANSFER de la fenêtre du chariot (ou de la chèvre). Tout le contenu part, nourriture comprise (Julien, 21/12).
// - Sac (MainWindow.StashBag.cs) : Maj + clic pile par pile sur les cases de la fenêtre INVENTORY (BagGrid), nourriture et
//   outils jamais visés (DepositPlanner). JAMAIS le TRANSFER du sac (il viderait aussi la nourriture).
// - Fermer : croix des fenêtres du dépôt (WindowFrames.CloseButton), jamais Échap.
// Pendant le dépôt (3 min au plus, prolongé à chaque geste), ces fenêtres-là ne bloquent pas les gestes du bot (ScreenGate).
public partial class MainWindow
{
    private const string StashLog = "Dépôt";
    private static readonly TimeSpan DepositWindowsFor = TimeSpan.FromMinutes(3);
    // Fois de suite où l'étiquette du stash n'a pas été lue : la fois suivante, le personnage fait d'abord un petit pas vers lui.
    private int _stashHidden;

    private DateTime _depositWindowsAllowedUntil = DateTime.MinValue;

    // Une fenêtre du dépôt est peut-être ouverte : vrai au démarrage (bot relancé en plein dépôt) et dès qu'un dépôt commence ; faux
    // seulement quand une image prouve qu'il n'y en a plus, quel que soit le temps passé (pause, panne du serveur).
    private bool _depositWindowsMaybeOpen = true;

    // Dernier M sur le stash : ses fenêtres peuvent encore s'ouvrir pendant StashOpenWait.Max.
    private DateTime _stashKeyAt = DateTime.MinValue;

    private void AllowDepositWindows()
    {
        _depositWindowsAllowedUntil = DateTime.Now + DepositWindowsFor;
        _depositWindowsMaybeOpen = true;
    }

    // Dépôt coupé (délai, danger, panne, relance) : ses fenêtres sont restées ouvertes. Permises (3 min), un clic au sol ou la grande carte
    // pourraient agir sur une case du sac ; plus permises, elles bloqueraient tous les gestes. Elles sont fermées avant. null = rien
    // d'ouvert, geste permis. busy : l'appelant a déjà pris le tour (_firstHitBusy) ; sinon pris ici, pour qu'une fuite attende son tour.
    private async Task<SkillResult?> CloseLeftoverDepositAsync(string what, bool busy, CancellationToken token)
    {
        if (!_depositWindowsMaybeOpen || _ocr is null || CurrentGame() is null)
        {
            return null;
        }
        if (!busy && (_firstHitBusy || _travelBusy))
        {
            return SkillTranslation.FromGesture(false, HaltNow(), $"{what} : un autre geste est en cours", durable: false);
        }
        _firstHitBusy = true;
        SkillResult open;
        try
        {
            open = await EngineCloseDepositAsync(token);
        }
        finally
        {
            _firstHitBusy = busy;
        }
        if (open.IsOk)
        {
            return null;
        }
        _log.Alerte(StashLog, $"{what} : {open.Reason} ; geste pas envoyé tant qu'une fenêtre du dépôt peut être ouverte.");
        return SkillTranslation.FromGesture(false, HaltNow(), open.Reason ?? "fenêtre du dépôt encore ouverte", durable: false);
    }

    private async Task<SkillResult> EngineOpenStashAsync(StashSite site, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        // Nouveau dépôt : les poches refusées du dépôt précédent peuvent être réessayées.
        ResetBagDeposit();
        if (CurrentGame() is not { } game || _ocr is not { } ocr)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), "jeu ou lecture de texte introuvable", durable: true);
        }
        if (_serverReader is not { } reader)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), "serveur pas lu", durable: false);
        }
        if (_firstHitBusy || _travelBusy)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), "un autre geste est en cours", durable: false);
        }
        // Déjà ouvert (essai précédent) : rien à faire.
        if (await FindDepositWindowAsync(ocr, StashScreen.IsStash) is { } open)
        {
            AllowDepositWindows();
            _log.Info(StashLog, $"Stash déjà ouvert ({open.French}).");
            return SkillResult.Ok();
        }
        _firstHitBusy = true;
        try
        {
            // Stash fermé mais sac ou véhicule encore ouvert : le jeu n'ouvre les véhicules qu'avec le sac ; tout refermer d'abord.
            if (await CloseLeftoverDepositAsync("Ouvrir le stash", busy: true, token) is { } left)
            {
                return left;
            }
            var why = await HoverAndOpenStashAsync(game, ocr, reader, site, token);
            token.ThrowIfCancellationRequested();
            if (why is not null)
            {
                _log.Info(StashLog, $"Stash pas ouvert : {why}.");
            }
            return SkillTranslation.FromGesture(why is null, HaltNow(), why ?? "", durable: false);
        }
        finally
        {
            _firstHitBusy = false;
        }
    }

    // null = fenêtre du stash vue ; sinon la raison (aucune touche envoyée si l'étiquette n'a pas été lue).
    private async Task<string?> HoverAndOpenStashAsync(GameWindow game, OcrReader ocr, ServerReader reader, StashSite site, CancellationToken token)
    {
        if (!await WaitStandingAsync())
        {
            return "le personnage marche encore";
        }
        if (_stashHidden > 0 && reader.Snapshot() is { Position: { } spot } hidden && spot.DistanceTo(site.Position) > 6)
        {
            // Quelque chose cachait le stash : un petit pas vers lui change la vue. Pas possible : même place, nouvel essai.
            var step = StepPlanner.FaceSteps.Select(d => StepPlanner.Toward(spot, site.Position, d)).ToList();
            var stepWhy = await ClickGroundAsync(reader, step, "petit pas vers le stash (étiquette cachée)", hidden.MountedOn, null, spot, token);
            _log.Info(StashLog, $"Étiquette du stash pas lue la dernière fois : petit pas vers lui{(stepWhy is null ? "" : $" pas fait ({stepWhy})")}.");
            token.ThrowIfCancellationRequested();
            if (!await WaitStandingAsync())
            {
                return "le personnage marche encore";
            }
        }
        for (var turn = 0; turn < 2; turn++)
        {
            var snap = reader.Snapshot();
            _heading.Update(snap);
            var (cap, capWhy, _) = await ReadHeadingAsync();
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
            var (camera, ground) = sight;
            var (x, z) = WorldGeometry.OfFixed(site.Position);
            var y = ground.PlayerHeight(WorldGeometry.CellOfFixed(site.Position)) ?? camera.Feet.Y;
            var foot = camera.Project(new WorldPoint(x, y, z), client.Width, client.Height);
            if (foot is not { } p || p.X < 40 || p.X > client.Width - 40 || p.Y < 120 || p.Y > client.Height - 40)
            {
                if (turn == 0 && snap.Position is { } me)
                {
                    // Bâtiment derrière ou hors de l'écran : se tourner vers lui (petit clic au sol, comme le replacement), puis W.
                    _log.Info(StashLog, "Stash hors de l'écran : le personnage se tourne vers lui.");
                    var face = StepPlanner.FaceSteps.Select(d => StepPlanner.Toward(me, site.Position, d)).ToList();
                    if (await ClickGroundAsync(reader, face, "clic pour se tourner vers le stash", snap.MountedOn, null, me, token) is { } faceWhy)
                    {
                        return faceWhy;
                    }
                    continue;
                }
                return "stash pas visible à l'écran après le demi-tour";
            }
            var area = new SafeArea(client.X, client.Y, client.X + client.Width - 1, client.Y + client.Height - 1);
            var scale = client.Height / 1080.0;
            foreach (var (side, lift) in StashScreen.HoverPoints)
            {
                token.ThrowIfCancellationRequested();
                var px = (int)Math.Round(p.X + side * scale);
                var py = (int)Math.Round(p.Y - lift * scale);
                if (px < 40 || px > client.Width - 40 || py < 120 * scale || HoverOutline.IsInterface(px / (double)client.Width, py / (double)client.Height))
                {
                    continue;
                }
                if (!await PointAsync(client.X + px, client.Y + py, area))
                {
                    return "souris pas déplacée";
                }
                await Task.Delay(250);
                if (await Task.Run(CaptureGameNow) is not { } frame)
                {
                    return "image du jeu impossible";
                }
                var zone = ClipTo(frame, new ScreenRect(px - 260, py - 160, 520, 260));
                var lines = await ocr.ReadLinesAsync(frame, zone, TextStyle.BrightText, 170);
                if (!lines.Any(l => StashScreen.IsBuildingLabel(l.Text)))
                {
                    continue;
                }
                var (cx, cy) = _inputSender.CursorPosition();
                if (Math.Abs(cx - (client.X + px)) > 4 || Math.Abs(cy - (client.Y + py)) > 4)
                {
                    return "souris bougée avant M : touche pas envoyée";
                }
                _log.Info(StashLog, $"Étiquette « {StashScreen.BuildingLabel} » lue sous la souris en ({px}, {py}) : M.");
                FireAndLog(SaveAnalysisAsync(frame, "stash-survole"), "Image du stash survolé");
                _stashHidden = 0;
                // Les fenêtres du dépôt vont s'ouvrir : elles ne doivent pas bloquer la suite du dépôt.
                AllowDepositWindows();
                _stashKeyAt = DateTime.Now;
                var pressed = await ActAsync(() => _actions.PressAsync("Dépôt : ouvrir le Settlement Stash (M)", GameKeys.Interact));
                if (!pressed.Done)
                {
                    return $"M pas envoyée ({pressed.Detail})";
                }
                var opening = new StashOpenWait(DateTimeOffset.Now, snap.Position);
                while (opening.Go(reader.Snapshot().Position, DateTimeOffset.Now))
                {
                    await Task.Delay(400, token);
                    if (await FindDepositWindowAsync(ocr, StashScreen.IsStash) is { } seen)
                    {
                        AllowDepositWindows();
                        _log.Info(StashLog, $"Stash ouvert : {seen.French}.");
                        return null;
                    }
                }
                return $"M envoyée mais aucune fenêtre « SETTLEMENT STASH » vue ({StashOpenWait.Still.TotalSeconds:0} s sans bouger, ou {StashOpenWait.Max.TotalSeconds:0} s en tout)";
            }
            _stashHidden++;
            return $"étiquette « {StashScreen.BuildingLabel} » pas lue sur {StashScreen.HoverPoints.Count} points au-dessus du bâtiment : aucune touche envoyée";
        }
        return "stash pas visible à l'écran";
    }

    // Une pile (en fait : tout le véhicule) vers le stash. Sac : pas encore fait.
    private async Task<SkillResult> EngineStoreAsync(DepositMove move, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (move.Source.Kind == SourceKind.Sac)
        {
            return await EngineStoreBagAsync(move, token);
        }
        if (CurrentGame() is not { } game || _ocr is not { } ocr)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), "jeu ou lecture de texte introuvable", durable: true);
        }
        AllowDepositWindows();
        Func<string?, bool> rule = move.Source.Kind == SourceKind.Chariot ? StashScreen.IsCart : StashScreen.IsGoat;
        var what = move.Source.Label;
        var client = GameWindowLocator.GetClientArea(game.Handle);
        var area = new SafeArea(client.X, client.Y, client.X + client.Width - 1, client.Y + client.Height - 1);

        // 1. Le stash et le véhicule deviennent les deux inventaires visés (jaunes) : TRANSFER va alors du véhicule au stash.
        var (faced, frame, windows) = await FaceStashAsync(ocr, rule, what, area, token);
        if (!faced.IsOk)
        {
            return faced;
        }
        var again = StashScreen.Single(windows, rule)!;

        // 2. Bouton TRANSFER de la fenêtre du véhicule, sur l'image qui vient de prouver les cadres jaunes.
        var bottom = StashScreen.TransferZone(again, frame!.Width, frame.Height);
        if (StashScreen.TransferOf(again, await ocr.ReadLinesAsync(frame!, bottom, TextStyle.DarkText, 120, scale: 2)) is not { } button)
        {
            return SkillResult.Failed($"bouton TRANSFER du {what} pas lu : aucun clic envoyé", canRetry: false);
        }
        if (StashScreen.Covering(button, again, windows, () => WindowFrames.Lines(frame!)) is { } over)
        {
            if (await CloseInTheWayAsync(frame!, windows, rule, again, what, area, token))
            {
                return await EngineStoreAsync(move, token);
            }
            // Rejeu du 22/12 : le bouton d'une autre fenêtre (le sac surtout : nourriture) ne doit jamais être cliqué à sa place.
            return SkillResult.Failed($"bouton TRANSFER du {what} touché par {over.French} : aucun Transfer envoyé", canRetry: false);
        }
        FireAndLog(SaveAnalysisAsync(frame, "stash-transfer"), "Image du Transfer");
        if (!await ClickStashAsync($"Dépôt : TRANSFER du {what}", frame, button, area, token))
        {
            return SkillTranslation.FromGesture(false, HaltNow(), $"clic sur TRANSFER du {what} pas fait", durable: false);
        }
        AllowDepositWindows();
        return SkillResult.Ok();
    }

    // Fermer : croix de chaque fenêtre du dépôt, puis plus aucune fenêtre du dépôt vue. Jamais Échap.
    private async Task<SkillResult> EngineCloseDepositAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (CurrentGame() is not { } game || _ocr is not { } ocr)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), "jeu ou lecture de texte introuvable", durable: true);
        }
        var client = GameWindowLocator.GetClientArea(game.Handle);
        var area = new SafeArea(client.X, client.Y, client.X + client.Width - 1, client.Y + client.Height - 1);
        for (var i = 0; i < 8; i++)
        {
            token.ThrowIfCancellationRequested();
            var frame = await Task.Run(CaptureGameNow);
            if (frame is null)
            {
                return SkillResult.Failed("image du jeu impossible", canRetry: true);
            }
            var windows = await TitledWindowsAsync(ocr, frame);
            var mine = windows.Where(StashScreen.IsDepositWindow).ToList();
            if (mine.Count == 0)
            {
                if (DateTime.Now - _stashKeyAt > StashOpenWait.Max)
                {
                    // M trop récent : le stash peut encore s'ouvrir, ses fenêtres restent permises et seront cherchées de nouveau.
                    _depositWindowsAllowedUntil = DateTime.MinValue;
                    _depositWindowsMaybeOpen = false;
                }
                var others = windows.Count > 0 ? $" ; autre(s) fenêtre(s) encore ouverte(s) : {Describe(windows)}" : "";
                return others.Length == 0 ? SkillResult.Ok() : SkillResult.Failed($"fenêtres du dépôt fermées{others}", canRetry: false);
            }
            AllowDepositWindows();
            if (StashScreen.NextToClose(windows) is not { } next)
            {
                return SkillResult.Failed($"croix des fenêtres du dépôt toutes sous une autre fenêtre ({Describe(windows)}) : aucun clic envoyé", canRetry: false);
            }
            var (w, cross) = next;
            if (!await ClickStashAsync($"Dépôt : fermer {w.French}", frame, cross, area, token))
            {
                return SkillTranslation.FromGesture(false, HaltNow(), $"croix de {w.French} pas cliquée", durable: false);
            }
            await Task.Delay(400);
        }
        return SkillResult.Failed("fenêtres du dépôt encore ouvertes après 8 clics sur leur croix", canRetry: false);
    }

    // Le stash et « source » deviennent les deux inventaires visés du jeu (cadres jaunes) : clic sur le titre du stash, puis sur celui
    // de la source, qui passe ainsi devant. Deux tours au plus : un clic sur une fenêtre déjà devant peut ne rien changer.
    // Rien à faire si c'est déjà le cas (StashFacingSteps). Halted ou Failed : rien d'autre ne doit être cliqué.
    private async Task<(SkillResult Result, Frame? Frame, IReadOnlyList<OpenWindow> Windows)> FaceStashAsync(OcrReader ocr,
        Func<string?, bool> source, string what, SafeArea area, CancellationToken token)
    {
        var steps = new StashFacingSteps(source);
        // Une fenêtre de véhicule posée sur le stash ou sur la source est fermée (les deux au plus) : elle se rouvre avec le stash.
        var closed = 0;
        async Task<bool> Clear(Frame frame, IReadOnlyList<OpenWindow> windows, OpenWindow? blocked)
        {
            if (closed >= 2 || !await CloseInTheWayAsync(frame, windows, source, blocked, what, area, token))
            {
                return false;
            }
            closed++;
            steps = new StashFacingSteps(source);
            return true;
        }
        while (true)
        {
            token.ThrowIfCancellationRequested();
            if (await Task.Run(CaptureGameNow) is not { } frame)
            {
                return (SkillResult.Failed("image du jeu impossible", canRetry: true), null, []);
            }
            var windows = await TitledWindowsAsync(ocr, frame);
            if (StashScreen.Single(windows, StashScreen.IsStash) is not { } stash)
            {
                return (SkillResult.Failed($"fenêtre du stash pas vue ({Describe(windows)}) ; aucun transfert envoyé", canRetry: true), frame, windows);
            }
            if (StashScreen.Single(windows, source) is not { } other)
            {
                if (await Clear(frame, windows, null))
                {
                    continue;
                }
                return (SkillResult.Failed($"fenêtre « {what} » pas vue, ou cachée par une autre ({Describe(windows)}) ; aucun transfert envoyé", canRetry: false), frame, windows);
            }
            var step = steps.Next(windows);
            if (step == FacingStep.Ready)
            {
                return (SkillResult.Ok(), frame, windows);
            }
            if (step == FacingStep.GiveUp)
            {
                return (SkillResult.Failed($"le stash et « {what} » ne sont pas les deux seules fenêtres visées (cadre jaune ; {Describe(windows)}) : aucun transfert envoyé", canRetry: false), frame, windows);
            }
            var (w, rule, name) = step == FacingStep.ClickStash ? (stash, (Func<string?, bool>)StashScreen.IsStash, "stash") : (other, source, what);
            var band = StashScreen.TitleBand(w, frame.Width, frame.Height);
            if (StashScreen.Title(await ocr.ReadLinesAsync(frame, band, TextStyle.BrightText, 200, scale: 2), rule) is not { } title)
            {
                return (SkillResult.Failed($"titre « {name} » pas lu : aucun clic envoyé", canRetry: true), frame, windows);
            }
            if (StashScreen.TitleClick(title, w, windows) is not { } spot)
            {
                if (await Clear(frame, windows, w))
                {
                    continue;
                }
                return (SkillResult.Failed($"titre « {name} » sous une autre fenêtre ({Describe(windows)}) : aucun clic envoyé", canRetry: false), frame, windows);
            }
            if (!await ClickStashAsync($"Dépôt : titre « {name} »", frame, spot, area, token))
            {
                return (SkillTranslation.FromGesture(false, HaltNow(), $"clic sur le titre « {name} » pas fait", durable: false), frame, windows);
            }
            await Task.Delay(400, token);
        }
    }

    // Ferme la fenêtre du véhicule qui cache « blocked » (null : qui cache peut-être la source). Vrai : croix cliquée, à relire.
    private async Task<bool> CloseInTheWayAsync(Frame frame, IReadOnlyList<OpenWindow> windows, Func<string?, bool> source, OpenWindow? blocked,
        string what, SafeArea area, CancellationToken token)
    {
        if (StashScreen.VehicleToClose(windows, source, blocked) is not { } way
            || !await ClickStashAsync($"Dépôt : fermer {way.Window.French}, qui cache « {what} »", frame, way.Cross, area, token))
        {
            return false;
        }
        await Task.Delay(400, token);
        return true;
    }

    // Fenêtres vues sur l'image, avec leur titre lu.
    private static async Task<IReadOnlyList<OpenWindow>> TitledWindowsAsync(OcrReader ocr, Frame frame)
    {
        var list = new List<OpenWindow>();
        foreach (var w in GameWindows.Detect(frame))
        {
            list.Add(await GameWindows.ReadTitleAsync(ocr, frame, w));
        }
        return list;
    }

    private async Task<OpenWindow?> FindDepositWindowAsync(OcrReader ocr, Func<string?, bool> rule) =>
        await Task.Run(CaptureGameNow) is { } frame ? StashScreen.Single(await TitledWindowsAsync(ocr, frame), rule) : null;

    // Clic au centre d'une zone de l'image, converti en position de l'écran.
    private async Task<bool> ClickStashAsync(string label, Frame frame, ScreenRect box, SafeArea area, CancellationToken token)
    {
        if (await WaitGestureAsync() is { } notReady)
        {
            _log.Info(StashLog, $"{label} : pas envoyé ({notReady}).");
            return false;
        }
        var x = frame.Source.X + box.X + box.Width / 2;
        var y = frame.Source.Y + box.Y + box.Height / 2;
        // Geste abandonné pendant l'attente (délai du moteur) : la fenêtre a pu se fermer, un clic tardif partirait dans le monde.
        var clicked = await ActAsync(() => IfNotCancelled(token, () => _actions.ClickAsync(label, x, y, area, _firstHitMouse)));
        _log.Info(StashLog, $"{label} en ({x}, {y}) : {clicked.Detail}.");
        return clicked.Done;
    }

    private static Task<Input.Actions.ActionResult> IfNotCancelled(CancellationToken token, Func<Task<Input.Actions.ActionResult>> act)
    {
        token.ThrowIfCancellationRequested();
        return act();
    }

    private static ScreenRect ClipTo(Frame f, ScreenRect r)
    {
        var x = Math.Clamp(r.X, 0, f.Width - 1);
        var y = Math.Clamp(r.Y, 0, f.Height - 1);
        return new ScreenRect(x, y, Math.Max(1, Math.Min(r.X + r.Width, f.Width) - x), Math.Max(1, Math.Min(r.Y + r.Height, f.Height) - y));
    }

    private static string Describe(IReadOnlyList<OpenWindow> windows) =>
        windows.Count == 0 ? "aucune fenêtre" : string.Join(", ", windows.Select(w => w.French));
}

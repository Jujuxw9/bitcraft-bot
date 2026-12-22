using BitcraftBot.Engine;
using BitcraftBot.Engine.Deposit;
using BitcraftBot.Input.Human;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Ocr;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// Cycle (21/12) : dépôt du SAC au Settlement Stash, une pile par geste (Maj + clic sur sa case). Étapes d'un geste :
// 1. La poche à vider est choisie sur le serveur (BagPick) : une poche qui contient l'objet du geste (jamais nourriture ni
//    outil : DepositPlanner), pas déjà refusée pendant ce dépôt.
// 2. La souris est posée sur un coin vide de la fenêtre INVENTORY (aucune case survolée), puis image neuve.
// 3. Le stash doit être la cible (cadre jaune) et ni le chariot ni la chèvre (sinon la pile irait chez eux) : sinon clic sur
//    le titre du stash, puis nouvelle image.
// 4. Contrôles avant le clic : forme de la fenêtre (BagGrid.CheckLayout), cases pleines à l'écran = poches pleines sur le
//    serveur (toutes les cases), case visée pleine à l'écran. Un seul écart : aucun clic.
// 5. Maj + clic au centre de la case (ActionController.ShiftClickAsync : Maj toujours relâchée).
// 6. Preuve sur le serveur (3 s au plus) : la pile a quitté sa poche. Restée : poche notée refusée (on passe à la suivante,
//    jamais de clic en boucle). Une AUTRE poche vidée : mauvaise case, plus aucun clic dans le sac pendant ce dépôt.
// La procédure du dépôt (DepositProcedure) vérifie ensuite que la source baisse ET que le stash monte.
public partial class MainWindow
{
    private static readonly TimeSpan BagProofWait = TimeSpan.FromSeconds(3);
    private readonly HashSet<int> _bagRefusedPockets = [];
    private string? _bagBroken;

    private void ResetBagDeposit()
    {
        _bagRefusedPockets.Clear();
        _bagBroken = null;
    }

    private async Task<SkillResult> EngineStoreBagAsync(DepositMove move, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_bagBroken is { } broken)
        {
            return SkillResult.Failed($"sac : {broken} ; plus aucun clic dans le sac pendant ce dépôt", canRetry: false);
        }
        if (CurrentGame() is not { } game || _ocr is not { } ocr)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), "jeu ou lecture de texte introuvable", durable: true);
        }
        if (_serverReader is not { } reader || reader.BagPockets() is not { } bag)
        {
            return SkillResult.Failed("sac pas lu sur le serveur : aucun clic envoyé", canRetry: true);
        }
        if (BagPick.Pocket(bag, move.ItemId, move.IsCargo, _bagRefusedPockets, move.Keep) is not { } pocket)
        {
            return SkillResult.Failed(_bagRefusedPockets.Count > 0
                ? "sac : toutes les piles de cet objet ont déjà été refusées pendant ce dépôt ; aucun clic envoyé"
                : "sac : plus de pile de cet objet sur le serveur ; aucun clic envoyé", canRetry: false);
        }
        if (move.IsCargo && bag.CargoPockets != 1)
        {
            return SkillResult.Failed($"sac : {bag.CargoPockets} cases de cargo sur le serveur (une seule repérée à l'écran) ; aucun clic envoyé", canRetry: false);
        }
        AllowDepositWindows();
        var client = GameWindowLocator.GetClientArea(game.Handle);
        var area = new SafeArea(client.X, client.Y, client.X + client.Width - 1, client.Y + client.Height - 1);

        // 2. Souris sur un coin vide de la fenêtre du sac (pas de case survolée ni d'infobulle).
        var (frame, windows, why) = await BagWindowsAsync(ocr);
        if (why is not null)
        {
            return SkillResult.Failed(why, canRetry: true);
        }
        var inventory = StashScreen.Single(windows, StashScreen.IsInventory)!;
        var (rx, ry) = BagGrid.Rest(inventory);
        var rest = await ActAsync(() => _actions.MoveAsync("Dépôt : souris sur un coin vide du sac", frame!.Source.X + rx, frame.Source.Y + ry, area, _firstHitMouse, counted: false));
        if (!rest.Done)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), $"souris pas posée hors des cases du sac ({rest.Detail})", durable: false);
        }
        await Task.Delay(300, token);

        // 3. Le stash doit être la cible (cadre jaune), pas le chariot ni la chèvre.
        (frame, windows, why) = await BagWindowsAsync(ocr);
        if (why is not null)
        {
            return SkillResult.Failed(why, canRetry: true);
        }
        if (!StashIsTarget(windows))
        {
            var stash = StashScreen.Single(windows, StashScreen.IsStash)!;
            var band = StashScreen.TitleBand(stash, frame!.Width, frame.Height);
            if (StashScreen.Title(await ocr.ReadLinesAsync(frame!, band, TextStyle.BrightText, 200, scale: 2)) is not { } title)
            {
                return SkillResult.Failed("titre « SETTLEMENT STASH » pas lu : aucun clic envoyé", canRetry: true);
            }
            if (!await ClickStashAsync("Dépôt : titre du stash (cible du Maj + clic du sac)", frame!, title, area, token))
            {
                return SkillTranslation.FromGesture(false, HaltNow(), "clic sur le titre du stash pas fait", durable: false);
            }
            await Task.Delay(400, token);
            (frame, windows, why) = await BagWindowsAsync(ocr);
            if (why is not null)
            {
                return SkillResult.Failed(why, canRetry: true);
            }
            if (!StashIsTarget(windows))
            {
                return SkillResult.Failed($"le stash n'est pas la seule cible (cadre jaune) après le clic sur son titre ({Describe(windows)}) : aucun Maj + clic envoyé", canRetry: false);
            }
        }
        inventory = StashScreen.Single(windows, StashScreen.IsInventory)!;
        if (StashScreen.Overlapping(inventory, windows) is { } over)
        {
            // Rejeu du 22/12 : une fenêtre posée sur le sac cache des cases (le clic tomberait dans l'autre fenêtre).
            return SkillResult.Failed($"fenêtre INVENTORY chevauchée par {over.French} : aucun Maj + clic envoyé", canRetry: false);
        }

        // 4. Contrôles : forme de la fenêtre, cases pleines écran = serveur, case visée pleine. Serveur relu (image neuve).
        if (reader.BagPockets() is not { } now)
        {
            return SkillResult.Failed("sac pas lu sur le serveur : aucun clic envoyé", canRetry: true);
        }
        bag = now;
        if (BagGrid.CheckLayout(inventory, bag.ItemPockets) is { } layout)
        {
            return SkillResult.Failed($"{layout} : aucun clic envoyé", canRetry: false);
        }
        var mismatches = BagGrid.Mismatches(BagGrid.Occupancy(frame!, inventory, bag.ItemPockets), BagPick.ItemOccupancy(bag));
        if (mismatches.Count > 0)
        {
            FireAndLog(SaveAnalysisAsync(frame!, "stash-sac-ecart"), "Image du sac (écart)");
            return SkillResult.Failed($"cases du sac à l'écran ≠ serveur (case(s) n° {string.Join(", ", mismatches.Select(i => i + 1))}) : aucun clic envoyé", canRetry: true);
        }
        if (BagPick.Pocket(bag, move.ItemId, move.IsCargo, _bagRefusedPockets, move.Keep) is not { } target)
        {
            return SkillResult.Failed("sac : plus de pile de cet objet sur le serveur ; aucun clic envoyé", canRetry: false);
        }
        pocket = target;
        var cell = move.IsCargo ? BagGrid.CargoCell(inventory) : BagGrid.Cell(inventory, pocket, bag.ItemPockets)!.Value;
        if (!BagGrid.IsOccupied(frame!, cell))
        {
            return SkillResult.Failed($"case n° {pocket + 1} du sac vide à l'écran : aucun clic envoyé", canRetry: true);
        }

        // 5. Maj + clic au centre de la case (la souris doit être dans la case, 8 px de marge).
        if (await WaitGestureAsync() is { } notReady)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), $"Maj + clic pas envoyé ({notReady})", durable: false);
        }
        var sx = frame!.Source.X + cell.X;
        var sy = frame.Source.Y + cell.Y;
        var x = sx + cell.Width / 2;
        var y = sy + cell.Height / 2;
        var inCell = new SafeArea(sx + 8, sy + 8, sx + cell.Width - 9, sy + cell.Height - 9);
        var label = $"Dépôt : Maj + clic sur la case n° {pocket + 1} du sac ({ItemName(move.ItemId, move.IsCargo)})";
        FireAndLog(SaveAnalysisAsync(frame, "stash-sac"), "Image du sac");
        var before = bag;
        var clicked = await ActAsync(() => IfNotCancelled(token, () => _actions.ShiftClickAsync(label, x, y, area, _firstHitMouse, inCell)));
        _log.Info(StashLog, $"{label} en ({x}, {y}) : {clicked.Detail}.");
        if (!clicked.Done)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), $"Maj + clic pas fait ({clicked.Detail})", durable: false);
        }
        AllowDepositWindows();

        // 6. Preuve sur le serveur : la pile a quitté sa poche.
        var outcome = BagClickOutcome.Unchanged;
        var until = DateTime.Now + BagProofWait;
        while (DateTime.Now < until)
        {
            await Task.Delay(250, token);
            if (reader.BagPockets() is { } after)
            {
                outcome = BagPick.Compare(before, after, pocket);
                if (outcome != BagClickOutcome.Unchanged)
                {
                    break;
                }
            }
        }
        switch (outcome)
        {
            case BagClickOutcome.Moved:
                _log.Info(StashLog, $"Case n° {pocket + 1} du sac vidée (serveur).");
                return SkillResult.Ok();
            case BagClickOutcome.OtherChanged:
                _bagBroken = $"Maj + clic sur la case n° {pocket + 1}, mais c'est une autre poche qui s'est vidée (ordre des cases à revoir)";
                _log.Alerte(StashLog, $"{_bagBroken} : plus aucun clic dans le sac pendant ce dépôt.");
                return SkillResult.Failed(_bagBroken, canRetry: false);
            default:
                _bagRefusedPockets.Add(pocket);
                _log.Alerte(StashLog, $"Case n° {pocket + 1} du sac : pile pas partie en {BagProofWait.TotalSeconds:0} s (serveur) ; pas de nouvel essai sur cette case, pile suivante.");
                return SkillResult.Failed($"pile de la case n° {pocket + 1} pas partie du sac", canRetry: true);
        }
    }

    // Image neuve et fenêtres titrées ; raison si le stash ou le sac n'est pas vu (une seule fenêtre de chaque).
    private async Task<(Frame? Frame, IReadOnlyList<OpenWindow> Windows, string? Why)> BagWindowsAsync(OcrReader ocr)
    {
        if (await Task.Run(CaptureGameNow) is not { } frame)
        {
            return (null, [], "image du jeu impossible");
        }
        var windows = await TitledWindowsAsync(ocr, frame);
        if (StashScreen.Single(windows, StashScreen.IsStash) is null)
        {
            return (frame, windows, $"fenêtre du stash pas vue ({Describe(windows)}) ; aucun clic envoyé");
        }
        if (StashScreen.Single(windows, StashScreen.IsInventory) is null)
        {
            return (frame, windows, $"fenêtre INVENTORY du sac pas vue ({Describe(windows)}) ; aucun clic envoyé");
        }
        return (frame, windows, null);
    }

    private static bool StashIsTarget(IReadOnlyList<OpenWindow> windows) => StashScreen.BagTargetIsStash(windows);
}

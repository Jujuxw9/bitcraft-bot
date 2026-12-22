using BitcraftBot.Engine;
using BitcraftBot.Engine.Deposit;
using BitcraftBot.Input.Human;
using BitcraftBot.Perception.Capture;
using BitcraftBot.Perception.Ocr;
using BitcraftBot.Perception.Screen;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// Repas au stash (22/12, éteint par défaut, jamais vu en jeu) : un clic SIMPLE sur une pile de plats de la fenêtre « SETTLEMENT
// STASH » ; le jeu en met au plus une case dans l'autre inventaire actif, qui doit être le sac. La souris ne clique jamais une case du
// sac : la nourriture ne peut pas en sortir. Contrôles avant le clic, un seul écart = aucun clic :
// 1. sac et stash ont le cadre jaune, et ni le chariot ni la chèvre (sinon le plat irait chez eux) ;
// 2. forme de la fenêtre du stash, 64 cases pleines ou vides à l'écran comme sur le serveur ;
// 3. la case visée contient toujours ce plat sur le serveur.
// La procédure (DepositProcedure) prouve ensuite que le stash baisse et que le sac monte.
public partial class MainWindow
{
    // Un geste raté deux fois n'est plus essayé jusqu'au prochain démarrage du bot.
    private readonly MealRestockState _mealRestock = new();

    private void StashMealsCheck_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        _settings.StashMealsEnabled = StashMealsCheck.IsChecked == true;
        _settings.Save(LocalSettings.DefaultPath);
        _log.Info(StashLog, _settings.StashMealsEnabled
            ? $"Repas au stash allumé : pendant un dépôt, plats cuisinés repris si le sac en a pour moins de {MealRestock.Low.TotalHours:0} h."
            : "Repas au stash éteint.");
    }

    private async Task<SkillResult> EngineTakeMealAsync(MealTake take, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (CurrentGame() is not { } game || _ocr is not { } ocr)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), "jeu ou lecture de texte introuvable", durable: true);
        }
        if (_serverReader is not { } reader)
        {
            return SkillResult.Failed("serveur pas lu : aucun clic envoyé", canRetry: false);
        }
        AllowDepositWindows();
        var client = GameWindowLocator.GetClientArea(game.Handle);
        var area = new SafeArea(client.X, client.Y, client.X + client.Width - 1, client.Y + client.Height - 1);
        var (frame, windows, why) = await BagWindowsAsync(ocr);
        if (why is not null)
        {
            return SkillResult.Failed(why, canRetry: false);
        }

        // 1. Les deux derniers inventaires touchés doivent être le sac puis le stash : clic sur leurs titres.
        if (!StashScreen.StashTargetIsBag(windows))
        {
            foreach (var (rule, name) in new (Func<string?, bool>, string)[] { (StashScreen.IsInventory, "sac"), (StashScreen.IsStash, "stash") })
            {
                var w = StashScreen.Single(windows, rule)!;
                var band = ClipTo(frame!, new ScreenRect(w.Area.X, w.Area.Y - 110, w.Area.Width, 110));
                if (StashScreen.Title(await ocr.ReadLinesAsync(frame!, band, TextStyle.BrightText, 200, scale: 2), rule) is not { } title)
                {
                    return SkillResult.Failed($"titre du {name} pas lu : aucun plat pris", canRetry: false);
                }
                if (StashScreen.TitleClick(title, w, windows) is not { } spot)
                {
                    return SkillResult.Failed($"titre du {name} sous une autre fenêtre : aucun plat pris", canRetry: false);
                }
                if (!await ClickStashAsync($"Repas au stash : titre du {name}", frame!, spot, area, token))
                {
                    return SkillTranslation.FromGesture(false, HaltNow(), $"clic sur le titre du {name} pas fait", durable: false);
                }
                await Task.Delay(400, token);
                (frame, windows, why) = await BagWindowsAsync(ocr);
                if (why is not null)
                {
                    return SkillResult.Failed(why, canRetry: false);
                }
            }
        }

        // 2. Souris sur un coin vide du sac (aucune case survolée, pas d'infobulle), image neuve.
        var (rx, ry) = BagGrid.Rest(StashScreen.Single(windows, StashScreen.IsInventory)!);
        var rest = await ActAsync(() => _actions.MoveAsync("Repas au stash : souris sur un coin vide du sac", frame!.Source.X + rx, frame.Source.Y + ry, area, _firstHitMouse, counted: false));
        if (!rest.Done)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), $"souris pas posée hors des cases ({rest.Detail})", durable: false);
        }
        await Task.Delay(300, token);
        (frame, windows, why) = await BagWindowsAsync(ocr);
        if (why is not null)
        {
            return SkillResult.Failed(why, canRetry: false);
        }
        if (!StashScreen.StashTargetIsBag(windows))
        {
            return SkillResult.Failed($"le sac et le stash ne sont pas les deux seules fenêtres actives (cadre jaune ; {Describe(windows)}) : aucun plat pris", canRetry: false);
        }

        // 3. Forme de la fenêtre, cases à l'écran = serveur, plat toujours dans la case visée.
        var stash = StashScreen.Single(windows, StashScreen.IsStash)!;
        if (new ServerDepositWorld(reader, reader.Snapshot).StashPockets is not { } pockets)
        {
            return SkillResult.Failed("stash pas lu sur le serveur : aucun plat pris", canRetry: false);
        }
        if (StashGrid.CheckLayout(stash, pockets.ItemPockets) is { } layout)
        {
            return SkillResult.Failed($"{layout} : aucun plat pris", canRetry: false);
        }
        var mismatches = BagGrid.Mismatches(StashGrid.Occupancy(frame!, stash), BagPick.ItemOccupancy(pockets));
        if (mismatches.Count > 0)
        {
            FireAndLog(SaveAnalysisAsync(frame!, "stash-repas-ecart"), "Image du stash (écart)");
            return SkillResult.Failed($"cases du stash à l'écran ≠ serveur (case(s) n° {string.Join(", ", mismatches.Select(i => i + 1))}) : aucun plat pris", canRetry: false);
        }
        if (pockets.Pockets[take.StashPocket].Contents is not { Quantity: > 0, IsCargo: false } there || there.ItemId != take.Food.ItemId)
        {
            return SkillResult.Failed($"« {take.Food.Name} » n'est plus dans la case n° {take.StashPocket + 1} du stash : aucun plat pris", canRetry: false);
        }
        if (await WaitGestureAsync() is { } notReady)
        {
            return SkillTranslation.FromGesture(false, HaltNow(), $"clic pas envoyé ({notReady})", durable: false);
        }
        // v0.5.16 (relecture) : une fenêtre qui touche le stash (le sac posé dessus) ferait tomber le clic sur une case du sac :
        // nourriture ou hache rangée au stash. Aucun clic dans ce cas.
        if (StashScreen.MealClickRefusal(stash, windows) is { } overlap)
        {
            return SkillResult.Failed(overlap, canRetry: false);
        }
        var cell = StashGrid.Cell(stash, take.StashPocket);
        var sx = frame!.Source.X + cell.X;
        var sy = frame.Source.Y + cell.Y;
        var inCell = new SafeArea(sx + 8, sy + 8, sx + cell.Width - 9, sy + cell.Height - 9);
        var label = $"Repas au stash : clic sur la case n° {take.StashPocket + 1} du stash ({take.Food.Name})";
        FireAndLog(SaveAnalysisAsync(frame, "stash-repas"), "Image du stash");
        var clicked = await ActAsync(() => IfNotCancelled(token, () => _actions.ClickAsync(label, sx + cell.Width / 2, sy + cell.Height / 2, area, _firstHitMouse, inCell)));
        _log.Info(StashLog, $"{label} : {clicked.Detail}.");
        AllowDepositWindows();
        if (clicked.Done)
        {
            // L'infobulle du plat cacherait la fenêtre pour la prise suivante : souris reposée sur le coin vide du sac (raté : tant pis).
            await ActAsync(() => IfNotCancelled(token, () => _actions.MoveAsync("Repas au stash : souris sur un coin vide du sac", frame.Source.X + rx, frame.Source.Y + ry, area, _firstHitMouse, counted: false)));
        }
        return clicked.Done ? SkillResult.Ok() : SkillTranslation.FromGesture(false, HaltNow(), $"clic pas fait ({clicked.Detail})", durable: false);
    }
}

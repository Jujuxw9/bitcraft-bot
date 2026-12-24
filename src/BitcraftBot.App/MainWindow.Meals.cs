using System.Windows;
using System.Windows.Media;
using BitcraftBot.Engine;
using BitcraftBot.GameData;
using BitcraftBot.Input.Actions;
using BitcraftBot.Server;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// Repas automatique (D-042, demande de Julien du 2026-11-19) : Maj + E quand la faim passe sous 30 %
// ou quand le bonus de nourriture est fini. Un aliment à la fois, avec une pause, vérifié sur le serveur.
// Sécurités : personnage connecté dans le jeu, au plus 8 aliments en 10 minutes, et celles du contrôleur d'actions
// (BitCraft actif et visible, Julien ne tape pas, souris bougée = arrêt). Actif à chaque démarrage (v0.3.18).
public partial class MainWindow
{
    private const int MaxMealsPer10Min = 8;
    private static readonly TimeSpan MealConfirmTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan MealFailurePause = TimeSpan.FromMinutes(5);

    private readonly Random _mealRandom = new();
    private readonly Queue<DateTime> _mealTimes = new();
    private FoodBook? _foods;
    private bool _foodsLoading;
    private bool _mealSeries;
    private DateTime _mealNextAllowed = DateTime.MinValue;
    private DateTime _mealPausedUntil = DateTime.MinValue;
    private int _mealFailures;
    private PendingMeal? _pendingMeal;
    private string _mealLastLogged = "";
    private bool? _hadFood;
    // v0.5.9 (E-004) : dernière décision du repas automatique (lue par le moteur avant de demander un repas).
    private MealDecision? _mealLast;
    private (bool Read, FoodInfo? Next, FoodInfo? Blocker, double Missing) _mealView;
    private double? _foodInBag;
    // 24/12 : de quoi calculer la nourriture pour la nuit au F3 (faim, bonus restant, sac dans l'ordre des poches).
    private (double? Satiation, double? Max, int? Regen, IReadOnlyList<ItemStackInfo>? Sac) _foodView;

    // Nourriture pour 8 h, avec les vraies règles du repas automatique (FoodReserve) ; null : faim ou sac pas lus.
    private FoodReserveResult? FoodForNight() =>
        FoodReserve.Check(_foodView.Satiation, _foodView.Max, _foodView.Regen, _foodView.Sac, _foods?.Foods);
    private bool? _foodRegenActive;
    private DateTime _lastPhysicalKey = DateTime.MinValue;
    // Couleurs des états du repas (charte de l'overlay).
    private static Brush OnBrush => OverlayStyle.Active;
    private static Brush WaitBrush => OverlayStyle.Waiting;
    private static Brush OffBrush => OverlayStyle.Off;

    private sealed record PendingMeal(DateTime At, double? Satiation, int? Regen, string Food, int FoodCount);

    private void InitMeals()
    {
        // Actif à chaque démarrage (demande de Julien, v0.3.18). La case le coupe jusqu'à la fermeture.
        SetAutoEat(true, "au démarrage du bot");
        _gameData.Loaded += _ => Dispatcher.BeginInvoke(LoadFoodsInBackground);
    }

    private void LoadFoodsInBackground()
    {
        if (_foodsLoading || _foods is not null || !FoodBook.CanLoad(GameDataLoader.Folder))
        {
            return;
        }
        _foodsLoading = true;
        FireAndLog(Task.Run(() =>
        {
            try
            {
                var book = FoodBook.Load(GameDataLoader.Folder);
                Dispatcher.BeginInvoke(() =>
                {
                    _foods = book;
                    _log.Info("Données", $"Aliments chargés : {book.Foods.Count} aliments, {book.FoodRegenBuffIds.Count} niveaux de bonus de nourriture.");
                });
            }
            catch (Exception ex)
            {
                _log.Erreur("Données", $"Aliments illisibles : {ex.Message}");
            }
            finally
            {
                _foodsLoading = false;
            }
        }), "Chargement des aliments");
    }

    private void AutoEatCheck_Click(object sender, RoutedEventArgs e) => SetAutoEat(AutoEatCheck.IsChecked == true, "case cochée par Julien");

    private void SetAutoEat(bool enabled, string why)
    {
        _settings.AutoEatEnabled = enabled;
        AutoEatCheck.IsChecked = enabled;
        _mealSeries = false;
        _pendingMeal = null;
        _mealFailures = 0;
        _mealPausedUntil = DateTime.MinValue;
        _mealLastLogged = "";
        _hadFood = null;
        _log.Info("Repas", enabled ? $"Repas automatique activé ({why})." : $"Repas automatique désactivé ({why}).");
        if (enabled)
        {
            NoteStillHalted("Repas");
        }
        AutoEatStatusText.Text = enabled ? "Activé." : "Désactivé.";
        UpdateOverlay();
    }

    // Appelé par le crochet clavier : Julien tape (touche physique, pas simulée).
    private void NotePhysicalKey() => _lastPhysicalKey = DateTime.Now;

    // Appelé toutes les 500 ms avec la dernière lecture du serveur.
    private void RunMeals(ServerReader reader, PlayerSnapshot s, IReadOnlyList<InventoryInfo> inventories)
    {
        var now = DateTime.Now;
        var foods = _foods;
        var sac = s.EntityId is { } me && !reader.InventoryRefused
            ? inventories.FirstOrDefault(i => i.Owner == me && i.Index == 0)
            : null;
        var regen = foods is null ? null : MealPlanner.FoodRegenSeconds(s.Buffs ?? [], s.Buffs is not null, foods.FoodRegenBuffIds, reader.Clock.ToServer(DateTimeOffset.UtcNow));
        var (next, blocker) = sac is not null && foods is not null ? MealPlanner.FirstFood(sac.Stacks, foods.Foods) : (null, null);
        // v0.5.9 (E-004) : vu par la demande de repas du moteur (potion devant, plus de nourriture, aliment trop gros).
        _mealView = (sac is not null && foods is not null, next, blocker, Math.Max(0, (s.MaxSatiation ?? MealPlanner.DefaultMaxSatiation) - (s.Satiation ?? 0)));
        // v0.5.9 (E-008) : bonus de repas actif (repos d'endurance court) pour l'estimation du temps ; null = pas lu.
        _foodRegenActive = regen is null ? null : regen > 0;
        // v0.5.9 (E-007) : faim rendue par toute la nourriture du sac (réserve de repas du contrôle avant départ).
        _foodInBag = sac is not null && foods is not null
            ? sac.Stacks.Where(st => !st.IsCargo && foods.Foods.TryGetValue(st.ItemId, out var f) && f.IsMeal).Sum(st => foods.Foods[st.ItemId].Hunger * st.Quantity)
            : null;
        _foodView = (s.Satiation, s.MaxSatiation, regen, sac?.Stacks);
        var max = s.MaxSatiation ?? MealPlanner.DefaultMaxSatiation;

        // Affichage (onglet Personnage) : faim, maximum et bonus.
        SrvSatiation.Text = s.Satiation is { } sa
            ? $"{sa:0.#} / {max:0}{(s.MaxSatiation is null ? " (max supposé)" : "")} · bonus de nourriture : {RegenText(regen)}"
            : "—";
        AutoEatFoodText.Text = sac is null || foods is null
            ? "Sac pas encore lu."
            : blocker is not null ? $"« {blocker.Name} » passe avant la nourriture."
            : next is not null ? $"Prochain : {next.Name} (+{next.Hunger:0}) × {Count(sac, next.ItemId)}"
            : "Aucune nourriture dans le sac.";
        WarnIfNoFood(sac is not null && foods is not null ? next is not null || blocker is not null : null);

        if (!_settings.AutoEatEnabled)
        {
            return;
        }

        // 1. Un repas attend sa confirmation par le serveur.
        if (_pendingMeal is { } p)
        {
            var confirmed = (s.Satiation is { } after && p.Satiation is { } before && after > before + 0.5)
                            || (p.Regen == 0 && regen > 0)
                            || (sac is not null && next is not null && next.Name == p.Food && Count(sac, next.ItemId) < p.FoodCount);
            if (confirmed)
            {
                _log.Info("Repas", $"Mangé : « {p.Food} ». Faim {p.Satiation:0.#} → {s.Satiation:0.#} ; bonus de nourriture : {RegenText(regen)}.");
                _pendingMeal = null;
                _mealFailures = 0;
                _mealNextAllowed = now + TimeSpan.FromSeconds(8 + _mealRandom.NextDouble() * 6);
            }
            else if (now - p.At > MealConfirmTimeout)
            {
                _pendingMeal = null;
                _mealSeries = false;
                _mealFailures++;
                if (_mealFailures >= 2)
                {
                    _mealPausedUntil = now + MealFailurePause;
                    _mealFailures = 0;
                    _log.Alerte("Repas", $"Maj + E n'a rien donné deux fois de suite (pas de nourriture ? chat ouvert ? menu ouvert ?). Repas automatique en pause {MealFailurePause.TotalMinutes:0} min.");
                }
                else
                {
                    _log.Alerte("Repas", $"Maj + E envoyé, mais le serveur ne montre ni faim en hausse ni bonus après {MealConfirmTimeout.TotalSeconds:0} s.");
                }
            }
            ShowMealState("en train de manger…", WaitBrush);
            return;
        }
        if (now < _mealPausedUntil)
        {
            ShowMealState($"en pause jusqu'à {_mealPausedUntil:HH:mm} (échecs)", WaitBrush);
            return;
        }
        if (now < _mealNextAllowed)
        {
            ShowMealState("pause entre deux aliments", WaitBrush);
            return;
        }

        // 2. Faut-il manger ?
        if (reader.State != ReaderState.Connecte || s.SignedIn != true)
        {
            _mealSeries = false;
            ShowMealState("attend : personnage pas connecté dans le jeu (ou serveur pas lu)", OffBrush);
            return;
        }
        var decision = MealPlanner.Decide(new MealSituation(s.Satiation, s.MaxSatiation, regen, sac is not null && foods is not null, next, blocker, _mealSeries));
        _mealLast = decision;
        if (decision.Action == MealAction.Rien)
        {
            _mealSeries = false;
            ShowMealState("actif, rien à manger : " + decision.Reason, OnBrush);
            return;
        }
        if (decision.Action == MealAction.Bloque)
        {
            _mealSeries = false;
            ShowMealState("bloqué : " + decision.Reason, WaitBrush, alert: true);
            return;
        }

        // 3. Conditions de sécurité avant d'appuyer sur une touche.
        // Sécurités communes à toutes les actions (contrôleur d'actions, v0.3.18).
        var wait = _actions.WhyNot();
        while (_mealTimes.Count > 0 && now - _mealTimes.Peek() > TimeSpan.FromMinutes(10))
        {
            _mealTimes.Dequeue();
        }
        wait ??= _mealTimes.Count >= MaxMealsPer10Min ? $"déjà {MaxMealsPer10Min} aliments en 10 min" : null;
        if (wait is not null)
        {
            ShowMealState($"veut manger ({decision.Reason}), attend : {wait}", WaitBrush);
            return;
        }

        _log.Info("Repas", $"Maj + E : {decision.Reason}.");
        _pendingMeal = new PendingMeal(now, s.Satiation, regen, next?.Name ?? "aliment inconnu", next is not null && sac is not null ? Count(sac, next.ItemId) : 0);
        _mealSeries = decision.ContinuesSeries;
        _mealTimes.Enqueue(now);
        ShowMealState("en train de manger…", WaitBrush);
        FireAndLog(EatAsync(), "Repas automatique", () => _pendingMeal = null);
    }

    // v0.5.9 (E-004) : repas demandé par le moteur (faim qui ne tiendrait pas toute la coupe, ou famine). Le repas automatique
    // mange au prochain passage, comme une série en cours : vrai aliment, jamais une potion, sans dépasser le manque.
    private async Task<SkillResult> EngineEatAsync(CancellationToken token)
    {
        if (EngineEatRequest() is { IsOk: false } refused)
        {
            return refused;
        }
        // Attendre la fin de la série (plusieurs aliments) : le moteur ne reprend ses clics qu'après le dernier Maj + E.
        var until = DateTime.Now + TimeSpan.FromSeconds(110);
        try
        {
            do
            {
                await Task.Delay(250, token);
            }
            while ((_mealSeries || _pendingMeal is not null) && DateTime.Now < until);
        }
        catch (OperationCanceledException)
        {
            // Tâche arrêtée pendant le repas : la série demandée par le moteur s'arrête aussi.
            _mealSeries = false;
            return SkillResult.Halted("repas interrompu par l'arrêt de la tâche");
        }
        if (_mealSeries || _pendingMeal is not null)
        {
            // Série pas finie (plafond de 8 aliments en 10 min…) : arrêtée, pour qu'aucun Maj + E ne tombe pendant un clic.
            _mealSeries = false;
            return SkillResult.Failed("série de repas pas finie à temps (plafond d'aliments ?)", canRetry: true);
        }
        return SkillResult.Ok();
    }

    private SkillResult EngineEatRequest()
    {
        if (!_settings.AutoEatEnabled)
        {
            return SkillResult.Failed("repas automatique coupé (case dans OPTIONS)", canRetry: true) with { Lasting = true };
        }
        if (DateTime.Now < _mealPausedUntil)
        {
            return SkillResult.Failed($"repas automatique en pause jusqu'à {_mealPausedUntil:HH:mm} (deux échecs)", canRetry: true);
        }
        var (read, next, blocker, missing) = _mealView;
        if (!read)
        {
            // Relecture croisée du 19/12 : sans sac lu, le repas ne partirait pas ; ne pas faire attendre le moteur 110 s.
            return SkillResult.Failed("sac ou liste des aliments pas encore lus", canRetry: true);
        }
        if (blocker is not null)
        {
            return SkillResult.Failed($"« {blocker.Name} » est avant la nourriture dans le sac : Maj+E le mangerait", canRetry: true) with { Lasting = true };
        }
        if (read && next is null)
        {
            return SkillResult.Failed("plus de nourriture dans le sac", canRetry: true) with { Lasting = true };
        }
        if (next is not null && missing < next.Hunger)
        {
            // Pas d'échec : manger maintenant gaspillerait ; le repas automatique mangera plus tard (faim < 30 %).
            return SkillResult.Failed($"« {next.Name} » (+{next.Hunger:0}) dépasserait le manque ({missing:0})", canRetry: false);
        }
        if (_mealLast is { Action: MealAction.Bloque } blocked)
        {
            return SkillResult.Failed(blocked.Reason, canRetry: true);
        }
        _mealSeries = true;
        _log.Info("Repas", "Repas demandé par le moteur : Maj + E au prochain passage (mêmes sécurités).");
        return SkillResult.Ok();
    }

    // Maj + E par le contrôleur d'actions : mêmes sécurités que toute autre action, touches toujours relâchées.
    private async Task EatAsync()
    {
        var result = await _actions.PressAsync("Repas automatique", GameKeys.Shift, GameKeys.E);
        if (!result.Done)
        {
            _log.Info("Repas", $"Maj + E pas envoyé : {result.Detail}.");
            _pendingMeal = null;
        }
    }

    // Pas de nourriture dans le sac : signalé dans le journal (alerte), une fois, puis quand il y en a de nouveau.
    private void WarnIfNoFood(bool? hasFood)
    {
        if (!_settings.AutoEatEnabled || hasFood is null || hasFood == _hadFood)
        {
            return;
        }
        if (hasFood == false)
        {
            _log.Alerte("Repas", "Aucune nourriture dans le sac : le repas automatique ne pourra pas manger.");
        }
        else if (_hadFood == false)
        {
            _log.Info("Repas", "Nourriture de nouveau dans le sac.");
        }
        _hadFood = hasFood;
    }

    private void ShowMealState(string text, Brush color, bool alert = false)
    {
        AutoEatStatusText.Text = text[..1].ToUpperInvariant() + text[1..] + ".";
        // Journal : seulement quand l'état change (sans les chiffres qui bougent toutes les minutes).
        var key = new string(text.Where(c => !char.IsDigit(c)).ToArray());
        if (key != _mealLastLogged)
        {
            _mealLastLogged = key;
            if (alert) _log.Alerte("Repas", text);
            else _log.Detail("Repas", text);
        }
    }

    private static string RegenText(int? seconds) => seconds switch
    {
        null => "inconnu",
        0 => "aucun",
        int.MaxValue => "permanent",
        < 90 => $"{seconds} s",
        _ => $"{seconds / 60} min",
    };

    private static int Count(InventoryInfo sac, int itemId) => sac.Stacks.Where(st => !st.IsCargo && st.ItemId == itemId).Sum(st => st.Quantity);
}

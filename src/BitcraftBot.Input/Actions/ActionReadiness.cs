namespace BitcraftBot.Input.Actions;

// v0.4.30 (T-12) : attente avant un geste lancé depuis la fenêtre du bot (ex. « Se déplacer ici »).
// Au moment du clic dans le menu, c'est le bot qui est au premier plan : le contrôleur refuserait tout de suite
// (« BitCraft n'est pas la fenêtre active »). On attend que Julien repasse sur le jeu et lâche souris et clavier.
public static class ActionReadiness
{
    // Raisons qui ne passeront pas toutes seules : inutile d'attendre.
    public static bool IsFinal(string reason) =>
        reason.StartsWith("actions bloquées", StringComparison.Ordinal)
        || reason.StartsWith("jeu introuvable", StringComparison.Ordinal);

    // Attentes normales du bot (son propre geste, sa limite par minute) : rien à dire à Julien.
    public static bool IsOwn(string reason) =>
        reason.StartsWith("une action est déjà en cours", StringComparison.Ordinal)
        || reason.EndsWith("actions dans la minute", StringComparison.Ordinal);

    // Rend null quand les actions sont permises, sinon la dernière raison du refus (temps dépassé, arrêt, raison définitive).
    public static Task<string?> WaitAsync(Func<string?> whyNot, TimeSpan max, TimeSpan step, Func<bool>? stop = null, Func<TimeSpan, Task>? delay = null) =>
        WaitAsync(whyNot, max, step, stop, delay, between: null);

    // Toutes les BetweenEvery pendant l'attente : « between » (carte laissée ouverte par le bot refermée dès qu'elle est vue).
    // Nuit simulée dure 74019 : la carte redevenait visible au début d'une attente de 60 s avant une fuite ; rien ne la refermait,
    // le chariot n'était pas lâché et le personnage mourait.
    public static readonly TimeSpan BetweenEvery = TimeSpan.FromSeconds(2);

    public static async Task<string?> WaitAsync(Func<string?> whyNot, TimeSpan max, TimeSpan step, Func<bool>? stop, Func<TimeSpan, Task>? delay, Func<Task>? between)
    {
        delay ??= Task.Delay;
        var waited = TimeSpan.Zero;
        var sinceBetween = TimeSpan.Zero;
        while (true)
        {
            if (between is not null && sinceBetween >= BetweenEvery)
            {
                sinceBetween = TimeSpan.Zero;
                // Le temps d'une fermeture (45 s au plus, un essai toutes les 10 s au plus : MapKeyOwner) n'est pas compté : l'attente peut
                // dépasser « max » d'autant. Accepté (relecture du 24/12) : la carte refermée est ce qui débloque le geste.
                await between();
            }
            var why = whyNot();
            if (why is null)
            {
                return null;
            }
            if (IsFinal(why))
            {
                return why;
            }
            if (stop?.Invoke() == true)
            {
                return "arrêt demandé";
            }
            if (waited >= max)
            {
                return why;
            }
            await delay(step);
            waited += step;
            sinceBetween += step;
        }
    }

    // Répète une vérification jusqu'à ce qu'elle réussisse (ex. carte vue fermée), au plus « tries » fois.
    public static async Task<bool> UntilAsync(Func<Task<bool>> check, int tries, TimeSpan step, Func<TimeSpan, Task>? delay = null)
    {
        delay ??= Task.Delay;
        for (var i = 0; i < tries; i++)
        {
            if (await check())
            {
                return true;
            }
            if (i < tries - 1)
            {
                await delay(step);
            }
        }
        return false;
    }
}

using System.Diagnostics;
using System.Text;
using BitcraftBot.Core.Night;

namespace BitcraftBot.Guardian;

// v0.5.9 (E-006) : gardien du bot. Lancé par le Planificateur de tâches (toutes les 5 min, session de Julien ouverte).
// Lit le signal de vie du bot (signal-de-vie.json), regarde les programmes ouverts, décide (GuardianRule), agit, note tout
// dans journaux/gardien.log, puis se ferme. Dossier : celui du gardien (à côté du bot), ou « --dossier <chemin> ».
// Fenêtre invisible (WinExe) : rien ne s'affiche toutes les 5 min.
public static class Program
{
    public const string GameProcessName = "BitCraft";
    public const string BotPrefix = "BitcraftBot-v";
    public const string OtherBotFolder = "experimental-bitcraft-bot";

    public static int Main(string[] args)
    {
        var folder = args.Length >= 2 && args[0] == "--dossier" ? args[1] : AppContext.BaseDirectory;
        try
        {
            Run(folder);
            return 0;
        }
        catch (Exception ex)
        {
            Log(folder, $"Erreur du gardien : {ex.Message}");
            return 1;
        }
    }

    private static void Run(string folder)
    {
        // Un seul gardien à la fois (le Planificateur peut le lancer pendant qu'un passage lent finit).
        using var single = new Mutex(true, @"Local\Gardien-BitcraftBot", out var alone);
        if (!alone)
        {
            return;
        }
        var beat = HeartbeatFile.Read(folder);
        var history = GuardianHistory.Read(folder);
        var processes = Process.GetProcesses();
        var botAlive = beat is { Pid: > 0 } b && processes.Any(p => p.Id == b.Pid && IsOurBot(p));
        var otherBot = processes.Any(p => p.Id != (beat?.Pid ?? -1) && p.Id != Environment.ProcessId && IsAnyBot(p));
        var games = processes.Where(p => p.ProcessName.Equals(GameProcessName, StringComparison.OrdinalIgnoreCase)).ToList();
        var ourGame = beat?.GamePid is { } gp && games.Any(g => g.Id == gp);
        var otherGame = games.Any(g => g.Id != beat?.GamePid);
        var locked = processes.Any(p => p.ProcessName.Equals("LogonUI", StringComparison.OrdinalIgnoreCase));
        var now = DateTimeOffset.UtcNow;
        var decision = GuardianRule.Decide(new GuardianView(beat, now, botAlive, otherBot, ourGame, otherGame, locked, UserInput.Idle(), history));
        if (decision.Action == GuardianAction.Rien)
        {
            // Une ligne seulement quand la garde est allumée (sinon le journal grossirait toutes les 5 min pour rien).
            if (beat is { Guarded: true })
            {
                Log(folder, $"Rien à faire : {decision.Reason}.");
            }
            return;
        }
        // Relancer. Le bot doit être dans le même dossier que le gardien (jamais un programme ailleurs).
        var exe = beat!.ExePath;
        if (!File.Exists(exe) || !SameFolder(Path.GetDirectoryName(exe), folder) || !Path.GetFileName(exe).StartsWith(BotPrefix, StringComparison.OrdinalIgnoreCase))
        {
            Log(folder, $"Relance impossible : programme du bot introuvable ou hors du dossier du gardien ({exe}).");
            return;
        }
        Log(folder, $"RELANCE : {decision.Reason}.");
        // Compté tout de suite : même si la suite échoue, l'attente qui s'allonge s'applique (pas d'essai toutes les 5 min).
        (history with { Relaunches = [.. history.Relaunches.Where(t => now - t < GuardianRule.BudgetWindow), now] }).Write(folder);
        if (decision.KillBot && processes.FirstOrDefault(p => p.Id == beat.Pid && IsOurBot(p)) is { } hung)
        {
            Log(folder, $"Arrêt du bot figé (processus {hung.Id}).");
            // Le bot seul : jamais ses enfants (Steam lancé par steam://, le jeu), fermés proprement à part.
            hung.Kill(entireProcessTree: false);
            if (!hung.WaitForExit(15_000))
            {
                Log(folder, "Le bot figé ne s'est pas fermé : pas de relance (jamais deux bots).");
                return;
            }
        }
        if (decision.CloseGame && games.FirstOrDefault(g => g.Id == beat.GamePid) is { } game)
        {
            // D-133 : toujours le bot avant le jeu (le bot refuse de démarrer si le jeu tourne). Fermeture propre seulement :
            // jamais de fermeture forcée du jeu.
            Log(folder, $"Fermeture du jeu lancé par le bot (processus {game.Id}) avant de relancer le bot.");
            game.CloseMainWindow();
            if (!game.WaitForExit(30_000))
            {
                Log(folder, "Le jeu ne s'est pas fermé proprement en 30 s : pas de relance.");
                return;
            }
            Thread.Sleep(10_000);
        }
        Process.Start(new ProcessStartInfo(exe, "--reprise-gardien") { WorkingDirectory = folder, UseShellExecute = false });
        Log(folder, "Bot relancé avec « --reprise-gardien » : il se connecte, lance le jeu, puis reprend la tâche depuis le point de reprise (s'il est valable).");
    }

    // Notre bot : BitcraftBot-vX.Y.Z.
    public static bool IsOurBot(Process p) => p.ProcessName.StartsWith(BotPrefix, StringComparison.OrdinalIgnoreCase);

    // N'importe quel bot, au moindre doute : le nôtre (une autre instance), le second bot de Julien (dossier
    // « experimental-bitcraft-bot », nom réel à vérifier), ou tout programme dont le nom contient « bitcraft » hors du jeu
    // et du gardien.
    public static bool IsAnyBot(Process p)
    {
        var name = p.ProcessName;
        if (IsOurBot(p) || name.Contains("experimental", StringComparison.OrdinalIgnoreCase)
            || (name.Contains("bitcraft", StringComparison.OrdinalIgnoreCase) && !name.Equals(GameProcessName, StringComparison.OrdinalIgnoreCase)
                && !name.StartsWith("Gardien-", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }
        try
        {
            return p.MainModule?.FileName?.Contains(OtherBotFolder, StringComparison.OrdinalIgnoreCase) == true;
        }
        catch (Exception)
        {
            // Programme protégé (droits) : pas un bot de Julien.
            return false;
        }
    }

    private static bool SameFolder(string? a, string b) =>
        a is not null && string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    private static void Log(string folder, string line)
    {
        try
        {
            var dir = Path.Combine(folder, "journaux");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "gardien.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}", new UTF8Encoding(false));
        }
        catch (IOException)
        {
            // Journal indisponible : la décision reste prise.
        }
    }
}

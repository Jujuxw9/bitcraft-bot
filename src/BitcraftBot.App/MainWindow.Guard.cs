using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using BitcraftBot.Core.Night;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.App;

// v0.5.9 (E-006) : côté bot du gardien. Signal de vie (signal-de-vie.json) écrit toutes les 30 s par une minuterie hors de la
// fenêtre (un bot figé n'écrit plus) ; la fenêtre note son dernier passage toutes les 5 s (fenêtre figée = UiAt vieux).
// « --reprise-gardien » : une fois en jeu, la récolte repart seule, seulement depuis un point de reprise valable.
public partial class MainWindow
{
    private static readonly TimeSpan HeartbeatEvery = TimeSpan.FromSeconds(30);
    private static readonly bool RelaunchedByGuardian =
        Environment.GetCommandLineArgs().Any(a => a.Equals("--reprise-gardien", StringComparison.OrdinalIgnoreCase));

    private readonly DateTimeOffset _startedAt = DateTimeOffset.UtcNow;
    private long _uiTicks = DateTimeOffset.UtcNow.UtcTicks;
    private Timer? _heartbeatTimer;
    private DispatcherTimer? _guardUiTimer;
    private volatile string? _guardBlocked;
    private DateTimeOffset? _gameLaunchedAt;
    private int? _gamePid;
    private bool _guardResumeDone;
    private readonly object _heartbeatLock = new();
    // Une fois fermé proprement, toujours fermé proprement (la minuterie peut encore passer avant la fin du programme).
    private volatile bool _closedCleanly;

    // Signal de vie laissé par le bot d'avant (lu avant d'écrire le nôtre) : temps de session à reprendre après une relance.
    private readonly Heartbeat? _previousBeat = HeartbeatFile.Read(AppContext.BaseDirectory);
    private bool _guardResumeEnded;
    private bool _carryUsed;

    private TimeSpan GuardCarriedSession()
    {
        if (!RelaunchedByGuardian || _carryUsed || _previousBeat is not { } before)
        {
            return TimeSpan.Zero;
        }
        _carryUsed = true;
        // Le temps entre le plantage et la relance compte aussi (la session de jeu, elle, a continué ou repris).
        var carried = before.SessionElapsed + (DateTimeOffset.UtcNow - before.At);
        _log.Info("Gardien", $"Relance du gardien : la session reprend {carried.TotalMinutes:0} min déjà faites (limite de {Core.Safety.OnlineTime.SessionLimit.TotalHours:0} h par session).");
        return carried;
    }

    private void InitGuard()
    {
        GuardCheck.IsChecked = GuardOn();
        _guardUiTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _guardUiTimer.Tick += (_, _) =>
        {
            Interlocked.Exchange(ref _uiTicks, DateTimeOffset.UtcNow.UtcTicks);
            // Garde éteinte d'office après 12 h : la case le montre.
            if (GuardCheck.IsChecked == true && !GuardOn())
            {
                GuardCheck.IsChecked = false;
                _log.Info("Gardien", "Garde de nuit éteinte d'office (12 h passées).");
            }
        };
        _guardUiTimer.Start();
        _heartbeatTimer = new Timer(_ => WriteHeartbeat(closedCleanly: false), null, TimeSpan.Zero, HeartbeatEvery);
        if (RelaunchedByGuardian)
        {
            _log.Alerte("Gardien", "Bot relancé par le gardien : la récolte reprendra seule depuis le point de reprise, une fois en jeu.");
        }
    }

    // Garde allumée depuis moins de 12 h (au-delà, éteinte d'office : le gardien ne relance plus).
    private bool GuardOn() =>
        _settings.GuardEnabled && _settings.GuardedSince is { } since && DateTimeOffset.UtcNow - since < GuardianRule.GuardMax;

    private void GuardCheck_Click(object sender, RoutedEventArgs e)
    {
        _settings.GuardEnabled = GuardCheck.IsChecked == true;
        _settings.GuardedSince = _settings.GuardEnabled ? DateTimeOffset.UtcNow : null;
        _settings.Save(LocalSettings.DefaultPath);
        _log.Info("Gardien", _settings.GuardEnabled
            ? $"Garde de nuit allumée (jusqu'à {DateTime.Now.AddHours(GuardianRule.GuardMax.TotalHours):HH:mm}) : si le bot plante ou se fige, le gardien le relance."
            : "Garde de nuit éteinte : le gardien ne relancera pas le bot.");
        WriteHeartbeat(closedCleanly: false);
    }

    // Bloqué pour une raison qu'une relance ne réglerait pas : le gardien ne relance pas.
    private void MarkGuardBlocked(string reason)
    {
        _guardBlocked = reason;
        WriteHeartbeat(closedCleanly: false);
    }

    // 24/12 : jeu relancé par Steam après un plantage : l'ancien numéro de processus est mort. Sans l'oublier, le nouveau jeu n'était
    // jamais retenu (le signal de vie ne cherche que si le numéro est vide) et le gardien le prenait pour celui de Julien : plus aucune
    // relance du bot de la nuit.
    // Un jeu ouvert plus tard que ce délai après le lancement par Steam n'est pas celui du bot (Julien, le matin) : jamais adopté.
    private static readonly TimeSpan GameAdoptMax = TimeSpan.FromMinutes(10);

    private void NoteBotLaunchedGame()
    {
        lock (_heartbeatLock)
        {
            _gameLaunchedAt = DateTimeOffset.UtcNow;
            _gamePid = null;
        }
    }

    // E-011 : récolte du point de reprise (null : aucun point lisible).
    private HarvestKind? SavedKind()
    {
        try
        {
            return _runner?.Checkpoints?.Load() is { } cp ? cp.HarvestKind : null;
        }
        catch (Exception ex)
        {
            _log.Alerte("Gardien", $"Point de reprise illisible ({ex.Message}).");
            return null;
        }
    }

    // Appelé quand le personnage est en jeu (entrée par le bot réussie).
    private void GuardResumeIfAsked()
    {
        if (!RelaunchedByGuardian || _guardResumeDone)
        {
            return;
        }
        _guardResumeDone = true;
        FireAndLog(GuardResumeAsync(), "Reprise après une relance du gardien");
    }

    // Attend que le chariot soit lu (30 s au plus), puis reprend la récolte depuis le point de reprise.
    private async Task GuardResumeAsync()
    {
        for (var i = 0; i < 60 && _engineWorld?.Cart is null; i++)
        {
            await Task.Delay(500);
        }
        _log.Info("Gardien", "Personnage en jeu après une relance du gardien : reprise de la récolte depuis le point de reprise.");
        _night?.ExpectRestart("bot planté ou figé, relancé par le gardien");
        // E-011 : même récolte (bois ou pierre) que le point de reprise, même si l'interrupteur a changé depuis.
        StartEngineHarvest(fromGuardian: true, resumeKind: SavedKind());
        if (_runner?.IsBusy != true)
        {
            // Reprise refusée : ce bot n'est plus « relancé par le gardien » (il ne sera pas relancé sans récolte).
            _guardResumeEnded = true;
            _night?.ExpectNoRestart();
        }
    }

    // Toutes les 30 s (minuterie hors de la fenêtre), et à la fermeture. Une erreur d'écriture n'arrête rien.
    private void WriteHeartbeat(bool closedCleanly)
    {
        try
        {
            lock (_heartbeatLock)
            {
                _closedCleanly |= closedCleanly;
                closedCleanly = _closedCleanly;
                if (_gamePid is null && _gameLaunchedAt is { } launched)
                {
                    // Le jeu lancé par le bot : le seul que le gardien a le droit de fermer.
                    foreach (var p in Process.GetProcessesByName("BitCraft"))
                    {
                        try
                        {
                            if (p.StartTime.ToUniversalTime() >= launched.UtcDateTime.AddSeconds(-5)
                                && p.StartTime.ToUniversalTime() <= launched.UtcDateTime.Add(GameAdoptMax))
                            {
                                _gamePid = p.Id;
                            }
                        }
                        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
                        {
                            // Processus fermé ou protégé : on essaiera au prochain signal.
                        }
                    }
                }
                var status = _runner?.Status;
                HeartbeatFile.Write(AppContext.BaseDirectory, new Heartbeat
                {
                    Pid = Environment.ProcessId,
                    ExePath = Environment.ProcessPath ?? "",
                    At = DateTimeOffset.UtcNow,
                    Guarded = GuardOn(),
                    GuardedSince = _settings.GuardedSince,
                    ClosedCleanly = closedCleanly,
                    // v0.5.13 : relance après panne en attente = « en attente » : si le bot plante pendant l'attente, le gardien le relance.
                    EngineState = _restartPending && status is { Busy: false } ? "EnAttente" : status?.State.ToString() ?? "",
                    Task = status?.TaskName,
                    StartedAt = _startedAt,
                    UiAt = new DateTimeOffset(Interlocked.Read(ref _uiTicks), TimeSpan.Zero),
                    Blocked = _guardBlocked,
                    GamePid = _gamePid,
                    RelaunchedByGuardian = RelaunchedByGuardian && !_guardResumeEnded,
                    SessionElapsed = _safety.Elapsed,
                });
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // Signal de vie pas écrit cette fois : le suivant réessaiera.
        }
    }
}

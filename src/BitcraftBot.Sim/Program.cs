using System.Globalization;
using System.Text;
using BitcraftBot.Sim;

// Simulateur de nuit (chantier 5-0). Usage :
//   simulateur-nuit [--scenario realiste|dur|objectif|rapide|pannes|sans-chevre|tous] [--nuits N] [--graine G] [--heures H]
//                   [--sans-aide] [--echap] [--gestes-parfaits] [--rapport chemin.md] [--journal]
//                   [--premier-coup-bloquant P] [--touche-0-refusee P] (éteints d'office : aucune fréquence prouvée)
//                   [--depot-resume] (ancien dépôt résumé, pour comparer)
//                   [--cases] (cases de coupe proposées par l'onglet Nuit, comme Julien les lancera)
// Écrit un rapport Markdown (par défaut : rapport-simulation.md dans le dossier courant) et un résumé à l'écran.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
Console.OutputEncoding = Encoding.UTF8;
if (TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026, 12, 21)) != TimeSpan.FromHours(1))
{
    // La journée de jeu change à 6 h, heure de la machine (OnlineTime) : le simulateur suppose l'heure de Julien (UTC+1).
    Console.Error.WriteLine("Attention : la machine n'est pas à l'heure de Paris (sous Linux : TZ=Europe/Paris) ; la limite de 8 h par jour sera décalée.");
}
// Tests corsés (familles de pannes, memory/technique/tests-corses.md) : simulateur-nuit corses …
if (args.Length > 0 && args[0] == "corses")
{
    return await BitcraftBot.Sim.Corses.Campagne.MainAsync(args[1..]);
}
// Reproductible : tout tourne sur le fil du lanceur (SimSkills.Pump), même graine = même nuit.
var scenario = "tous";
var nights = 3;
var seed = 1;
double? hours = null;
var assist = true;
var escape = false;
var maintenance = 0.0;
var goat = true;
var startupKnown = true;
var reportPath = "rapport-simulation.md";
var fullLog = false;
var noEnemies = false;
var perfect = false;
var deathStops = false;
var screenFaults = true;
double? zoomMisread = null;
var zoomLegs = 1;
double? enemies = null;
int? stash = null;
bool? goatFollows = null;
var oneTour = false;
var cutCells = false;
var summaryDeposit = false;
double? firstHitBlock = null, goatKeyRefused = null;
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--scenario": scenario = args[++i]; break;
        case "--nuits": nights = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
        case "--graine": seed = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
        case "--heures": hours = double.Parse(args[++i], CultureInfo.InvariantCulture); break;
        case "--sans-aide": assist = false; break;
        case "--maintenance": maintenance = double.Parse(args[++i], CultureInfo.InvariantCulture); break;
        case "--echap": escape = true; break;
        case "--chevre": goat = true; break;
        case "--chevre-rangee": goat = false; break;
        case "--accueil-inconnu": startupKnown = false; break;
        case "--rapport": reportPath = args[++i]; break;
        case "--journal": fullLog = true; break;
        case "--sans-ennemis": noEnemies = true; break;
        // Banc d'avant le 23/12 : aucun geste refusé par le jeu.
        case "--gestes-parfaits": perfect = true; break;
        // 24/12 : nuits sans les pannes d'écran (comparaison), et rejeu de l'essai du 24/12 (carte zoomée mal lue S secondes à chaque tronçon).
        case "--sans-pannes-ecran": screenFaults = false; break;
        case "--carte-zoomee-mal-lue": zoomMisread = double.Parse(args[++i], CultureInfo.InvariantCulture); break;
        case "--troncons-touches": zoomLegs = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
        // Le bot d'avant le 23/12 : la première mort arrête la nuit.
        case "--mort-arrete": deathStops = true; break;
        case "--ennemis": enemies = double.Parse(args[++i], CultureInfo.InvariantCulture); break;
        case "--chevre-suit": goatFollows = true; break;
        case "--chevre-fixe": goatFollows = false; break;
        case "--un-tour": oneTour = true; break;
        case "--cases": cutCells = true; break;
        case "--depot-resume": summaryDeposit = true; break;
        case "--premier-coup-bloquant": firstHitBlock = double.Parse(args[++i], CultureInfo.InvariantCulture); break;
        case "--touche-0-refusee": goatKeyRefused = double.Parse(args[++i], CultureInfo.InvariantCulture); break;
        case "--stash": stash = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
        default:
            Console.Error.WriteLine($"argument inconnu : {args[i]}");
            return 2;
    }
}

var scenarios = scenario == "tous" ? SimConfig.Scenarios : [scenario];
var results = new List<NightResult>();
var watch = System.Diagnostics.Stopwatch.StartNew();
foreach (var name in scenarios)
{
    for (var n = 0; n < nights; n++)
    {
        var cfg = SimConfig.Scenario(name, seed + n);
        if (hours is { } h)
        {
            cfg = cfg with { Duration = TimeSpan.FromHours(h) };
        }
        if (stash is { } st)
        {
            cfg = cfg with { StashSlots = st };
        }
        if (goatFollows is { } gf)
        {
            cfg = cfg with { GoatFollows = gf };
        }
        if (perfect)
        {
            cfg = cfg.PerfectGestures();
        }
        if (noEnemies)
        {
            cfg = cfg with { EnemyPerHour = 0 };
        }
        else if (enemies is { } perHour)
        {
            cfg = cfg with { EnemyPerHour = perHour };
        }
        if (!screenFaults)
        {
            cfg = cfg.WithoutScreenFaults();
        }
        if (firstHitBlock is { } fhb)
        {
            cfg = cfg with { FirstHitBlockChance = fhb };
        }
        if (goatKeyRefused is { } gkr)
        {
            cfg = cfg with { GoatKeyRefusedChance = gkr };
        }
        if (summaryDeposit)
        {
            // Ancien dépôt résumé (avant le 25/12), pour comparer.
            cfg = cfg with { DepositWindows = false };
        }
        if (cutCells)
        {
            cfg = cfg with { CutCells = true };
        }
        if (deathStops)
        {
            cfg = cfg with { CycleHandlesDeath = false };
        }
        var night = new NightRunner(cfg with { UseGoat = goat, MaintenancePerHour = maintenance }, assist) { EscapeAfter5Min = escape, StartupRecognized = startupKnown, OneTour = oneTour };
        night.World.Screen!.ForcedZoomMisreadSeconds = zoomMisread;
        night.World.Screen.ForcedZoomMisreadLegs = zoomLegs;
        await night.RunAsync();
        var r = new NightResult(name, cfg, night);
        results.Add(r);
        Console.WriteLine(r.OneLine());
        if (oneTour)
        {
            Console.WriteLine($"  essai court : tour {(night.TourDone ? "fini" : "PAS fini")} à {night.EndedAt?.ToString("HH:mm", CultureInfo.InvariantCulture) ?? "?"} ; {night.EndReason}");
            Console.WriteLine(night.TourBilan ?? "  (pas de bilan des gestes)");
        }
        if (fullLog)
        {
            var logPath = Path.ChangeExtension(reportPath, null) + $"-{name}-{cfg.Seed}.log";
            File.WriteAllLines(logPath, night.Log.Lines);
        }
    }
}
File.WriteAllText(reportPath, SimReport.Markdown(results, watch.Elapsed, assist));
Console.WriteLine($"Rapport : {Path.GetFullPath(reportPath)} ({watch.Elapsed.TotalSeconds:0} s)");
return results.Any(r => r.Bugs.Count > 0) ? 1 : 0;

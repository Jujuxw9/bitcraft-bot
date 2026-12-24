using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BitcraftBot.App;

// Réglages propres au PC (position de la fenêtre, sécurité, affichage), enregistrés dans config.local.json
// à côté du .exe. Ce fichier n'est jamais versionné (.gitignore).
public sealed class LocalSettings
{
    public const string FileName = "config.local.json";

    // Taille de départ : moitié de 1920 × 1080 (D-031).
    public double WindowLeft { get; set; } = double.NaN;
    public double WindowTop { get; set; } = double.NaN;
    public double WindowWidth { get; set; } = 960;
    public double WindowHeight { get; set; } = 540;

    public bool MaxDurationEnabled { get; set; } = false;
    public int MaxDurationMinutes { get; set; } = 15;

    // Cadence de capture visée (images par seconde). 5 par défaut ; on pourra monter si besoin.
    public int TargetFps { get; set; } = 5;

    // Affiche les zones lues sur l'image du jeu.
    public bool ShowZones { get; set; } = true;


    // Arrêt sur anomalie (RAM du bot critique).
    public bool AnomalyStopEnabled { get; set; } = true;

    // Seuils de surveillance CPU / RAM (onglet Système).
    public BitcraftBot.Core.Monitoring.ResourceLimits Limits { get; set; } = new();

    // Onglet Paramètres (connexion) : région lue (R18 = module idc-18) et adresse e-mail du compte, gardées sur ce PC seulement.
    public int ServerRegion { get; set; } = 18;
    public string ServerEmail { get; set; } = string.Empty;

    // Overlay sur l'écran du jeu (onglet Paramètres).
    public bool OverlayEnabled { get; set; } = true;

    // Repas automatique (D-042). Remis à « actif » à chaque démarrage (v0.3.18) : la valeur enregistrée ne sert pas au démarrage.
    public bool AutoEatEnabled { get; set; } = true;

    // Capacités automatiques (v0.4.17, D-069). Coupées tant que Julien ne les allume pas (nouveauté, jamais essayée en jeu).
    // 23/12 : allumées avec les options recommandées (Julien s'en sert).
    public bool AutoAbilitiesEnabled { get; set; } = true;

    // Reprise automatique des récoltes arrêtées faute d'endurance (v0.4.24, demande de Julien). Allumée par défaut.
    public bool AutoResumeEnabled { get; set; } = true;

    // v0.5.9 (E-005, Q-038) : arrêter la récolte quand le sac déborde (objets au sol).
    // v0.5.10 (E-009, Julien 20/12) : allumé, et remis à « allumé » à chaque démarrage (voir Load) : alerte puis arrêt propre.
    // Éteint à la main : alerte seule jusqu'au prochain démarrage.
    public bool StopOnBagFullEnabled { get; set; } = true;

    // v0.5.11 (cycle complet, Julien 21/12) : F3 lance le cycle (couper, déposer à Riverwood, revenir) au lieu de la récolte seule.
    // 23/12 (Julien : « mets les trucs recommandés ») : allumé par défaut, aussi pour un réglage déjà enregistré (OptionsProfile).
    public bool FullCycleEnabled { get; set; } = true;

    // Options recommandées déjà appliquées à ce fichier (0 : fichier d'une ancienne version). Elles ne le sont qu'une fois : ce que
    // Julien change ensuite reste. Monter CurrentOptionsProfile pour les appliquer de nouveau à tout le monde.
    // 2 (24/12) : cycle complet resté éteint chez Julien depuis la nuit : réglages recommandés remis une fois de plus.
    public const int CurrentOptionsProfile = 2;

    public int OptionsProfile { get; set; }

    // Vrai si ce chargement vient de changer des options enregistrées (dit au journal).
    [JsonIgnore]
    public bool RecommendedJustApplied { get; private set; }

    // E-011 : F3 récolte la pierre au lieu du bois (roches sauvages de la liste WildRocks). Éteint par défaut.
    public bool StoneEnabled { get; set; }

    // E-012 : F3 cueille les plantes sauvages (liste WildPlants) au lieu du bois. Éteint par défaut ; jamais en même temps que la pierre.
    public bool ForageEnabled { get; set; }

    // Chèvre toujours sortie et qui suit. Allumé par défaut (Julien 23/12 : elle stocke du bois). Nouveau nom : l'ancien réglage
    // (GoatEnabled), enregistré éteint par les v0.5.21 et v0.5.22, ne compte plus.
    public bool GoatOut { get; set; } = true;

    // Repas au stash (22/12) : pendant un dépôt, reprendre des plats cuisinés si le sac n'en a plus assez. Éteint par défaut.
    public bool StashMealsEnabled { get; set; }

    // v0.5.9 (E-006) : « Garde de nuit » (le gardien peut relancer le bot) et l'heure où elle a été allumée (12 h au plus).
    public bool GuardEnabled { get; set; }

    public DateTimeOffset? GuardedSince { get; set; }

    // v0.5.9 (E-007) : objectif de la nuit (vide = aucun) et plan B (éteint par défaut).
    public int? TargetTrees { get; set; }

    // « HH:mm » : heure de fin de la tâche (prochaine fois que cette heure arrive après le F3).
    public string? StopAtTime { get; set; }

    public bool PlanBEnabled { get; set; }

    // « Se déplacer ici » depuis la carte du bot (v0.4.29, T-10). Allumé par défaut (chaque trajet est demandé par Julien).
    public bool TravelEnabled { get; set; } = true;

    // v0.5.0 : points calculés sur les arbres après W (essai de la visée, aucune action).
    public bool TreePointsEnabled { get; set; } = true;

    // v0.5.2 (D-118) : clics d'entrée dans le jeu, seulement quand le bot l'a lancé.
    public bool StartupClicksEnabled { get; set; } = true;

    // 24/12 : une fois entré dans le jeu lancé par le bot, F3 part seul après un compte à rebours. Éteint par défaut ; préférence de
    // Julien, comme la garde de nuit : « Remettre les réglages recommandés » n'y touche pas.
    public bool AutoStartInGame { get; set; }

    // v0.4.37 (D-091) : palier visé par les tâches de bois du menu de l'overlay (F6 le change). T2 par défaut.
    public int OverlayTier { get; set; } = 2;

    // Chantier overlay du 01/12 (étape 1) : taille (S, M, L, XL), côté du panneau (Left, Center, Right) et opacité du fond.
    public string OverlayScale { get; set; } = "L";

    public string OverlayPosition { get; set; } = "Left";

    public double OverlayOpacity { get; set; } = BitcraftBot.Core.Overlay.OverlayTheme.DefaultOpacity;

    // Choix de Julien par capacité (id de ability_custom_desc → allumée ou non). Absente = choix par défaut.
    public Dictionary<int, bool> AbilityChoices { get; set; } = [];

    // Filtres de la carte (v0.4.18, D-070) : catégories affichées (null = toutes) et paliers masqués.
    public List<string>? MapShownCategories { get; set; }

    public List<int> MapHiddenTiers { get; set; } = [];

    // Ressource recherchée sur la carte (v0.4.23, nom exact des données du jeu ; null = aucune).
    public string? MapSoughtResource { get; set; }

    // Arrêt d'urgence si la souris bouge pendant un geste du bot (contrôleur d'actions, v0.3.18).
    public bool StopOnMouseMove { get; set; } = true;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        // Position de fenêtre pas encore connue = NaN : sans cela, l'enregistrement levait une erreur avant la première fermeture.
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, FileName);

    public static LocalSettings Load(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var loaded = JsonSerializer.Deserialize<LocalSettings>(File.ReadAllText(path), JsonOptions) ?? new LocalSettings();
                // v0.5.10 (E-009) : un ancien réglage « éteint » (défaut de la v0.5.9) ne survit pas au démarrage.
                loaded.StopOnBagFullEnabled = true;
                // 23/12 : le panneau dit quel mode F3 va lancer ; masqué par F1, il ne l'est que jusqu'au prochain démarrage.
                loaded.OverlayEnabled = true;
                if (loaded.OptionsProfile < CurrentOptionsProfile)
                {
                    loaded.ApplyRecommended();
                    loaded.RecommendedJustApplied = true;
                }
                return loaded;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // Fichier illisible : on repart des valeurs par défaut.
        }
        return new LocalSettings { OptionsProfile = CurrentOptionsProfile };
    }

    // Options du prochain essai : le cycle complet du bois, sans rien à cocher. Ne touche ni aux préférences (palier, affichage,
    // arrêt si la souris bouge) ni à la garde de nuit, que Julien allume lui-même.
    public void ApplyRecommended()
    {
        AutoEatEnabled = true;
        StopOnBagFullEnabled = true;
        GoatOut = true;
        FullCycleEnabled = true;
        StoneEnabled = false;
        ForageEnabled = false;
        StashMealsEnabled = false;
        PlanBEnabled = false;
        TargetTrees = null;
        StopAtTime = null;
        MaxDurationEnabled = false;
        AutoAbilitiesEnabled = true;
        AutoResumeEnabled = true;
        TravelEnabled = true;
        StartupClicksEnabled = true;
        OptionsProfile = CurrentOptionsProfile;
    }

    // Ce qui s'écarte des réglages recommandés, en mots simples (vide = rien). Mêmes réglages que ApplyRecommended.
    // maxDuration : l'interrupteur « Durée max » en vigueur (gardé dans ce fichier seulement à la fermeture).
    public IReadOnlyList<string> NotRecommended(bool maxDuration)
    {
        var changed = new List<string>();
        void Add(bool differs, string text)
        {
            if (differs)
            {
                changed.Add(text);
            }
        }
        Add(!FullCycleEnabled, "récolte seule");
        Add(StoneEnabled, "pierre au lieu du bois");
        Add(ForageEnabled, "cueillette au lieu du bois");
        Add(!GoatOut, "chèvre rangée");
        Add(!AutoEatEnabled, "repas auto éteint");
        Add(!AutoResumeEnabled, "reprise des récoltes éteinte");
        Add(!AutoAbilitiesEnabled, "capacités auto éteintes");
        Add(!TravelEnabled, "déplacements éteints");
        Add(!StartupClicksEnabled, "entrée dans le jeu éteinte");
        Add(!StopOnBagFullEnabled, "arrêt si le sac déborde éteint");
        Add(StashMealsEnabled, "repas au stash allumé");
        Add(PlanBEnabled, "plan B allumé");
        Add(TargetTrees is not null, $"arrêt après {TargetTrees} arbres");
        Add(StopAtTime is not null, $"arrêt à {StopAtTime}");
        Add(maxDuration, "durée max allumée");
        return changed;
    }

    public void Save(string path)
    {
        try
        {
            File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Échec d'enregistrement : sans gravité, la fenêtre reprendra sa taille par défaut.
        }
    }
}

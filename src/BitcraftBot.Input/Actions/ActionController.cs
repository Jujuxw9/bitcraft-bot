using BitcraftBot.Input.Human;

namespace BitcraftBot.Input.Actions;

// Ce que le contrôleur sait faire avec Windows : tout passe par là (SendInput dans le vrai bot, un faux dans les tests).
public interface IInputDevice
{
    (int X, int Y) CursorPosition();
    bool IsForeground(IntPtr window);
    void MoveTo(int x, int y);
    void LeftDown();
    void LeftUp();
    void KeyDown(ushort scanCode);
    void KeyUp(ushort scanCode);

    // v0.5.0 : Maj, Ctrl ou Alt tenue (par Julien ou restée coincée) : le jeu ignore alors presque tous ses raccourcis.
    bool ModifierHeld() => false;

    // v0.4.36 : un cran de molette (positif = vers le haut, négatif = vers le bas), à la position actuelle de la souris.
    void Wheel(int notches) => throw new NotSupportedException("Molette non prise en charge.");
}

// Touches que le bot a le droit d'envoyer au jeu (scancodes = position physique, AZERTY de Julien).
// Toute autre touche est refusée par le contrôleur.
public static class GameKeys
{
    public const ushort Shift = 0x2A;
    public const ushort E = 0x12;
    public const ushort Z = 0x11;
    public const ushort Q = 0x1E;
    public const ushort S = 0x1F;
    public const ushort D = 0x20;
    public const ushort W = 0x2C;
    // v0.4.24 : reprise des récoltes. Tab = cible suivante (plus envoyée depuis v0.4.25, gardée dans la liste) ;
    // Interact = M en AZERTY (touche à droite de L : code 0x27).
    public const ushort Tab = 0x0F;
    public const ushort Interact = 0x27;

    // v0.4.48 (P4, D-104) : remise de la caméra par W seul (code du jeu : zoom 0,5, inclinaison 32°, derrière le
    // personnage, en 0,3 s), puis 0,5 s d'attente. S et Z (D-094) ne servaient à rien et faisaient bouger le personnage.
    public static readonly ushort[] CameraReset = [W];
    public static readonly TimeSpan CameraResetSettle = TimeSpan.FromMilliseconds(500);

    // Rangée du haut du clavier (cases de la barre d'action, v0.4.17) : touches « 1 » à « 0 », « - », « = » du clavier QWERTY,
    // soit « & é " ' ( - è _ ç à ) = » en AZERTY : même position physique.
    public static readonly ushort[] ActionBarKeys = [0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0A, 0x0B, 0x0C, 0x0D];

    private static readonly string[] ActionBarNames = ["1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "="];

    // Touche de la case de la barre d'action (0 = touche 1). null hors de la barre.
    // Case de la barre d'action pour cette touche, ou null.
    public static int? SlotOf(ushort key) => Array.IndexOf(ActionBarKeys, key) is >= 0 and var i ? i : null;

    public static ushort? ForSlot(int slot) => slot >= 0 && slot < ActionBarKeys.Length ? ActionBarKeys[slot] : null;

    // Déclarée avant Allowed (ordre d'initialisation).
    public static readonly IReadOnlySet<ushort> Forbidden = new HashSet<ushort> { 0x0C, 0x0D, V, B };

    public static readonly IReadOnlyDictionary<ushort, string> Allowed = BuildAllowed();

    private static Dictionary<ushort, string> BuildAllowed()
    {
        var keys = new Dictionary<ushort, string>
        {
            [Shift] = "Maj",
            [E] = "E",
            [Z] = "Z",
            [Q] = "Q",
            [S] = "S",
            [D] = "D",
            [W] = "W",
            [Tab] = "Tab",
            [Interact] = "M",
            [MapKey] = "carte (« , » AZERTY)",
            [MapKeyNumpad] = "carte (« . » pavé numérique)",
        };
        for (var i = 0; i < ActionBarKeys.Length; i++)
        {
            // v0.4.29 : « - » et « = » (chariot, bateau) jamais permis, même si une capacité y est rangée.
            if (!Forbidden.Contains(ActionBarKeys[i]))
            {
                keys[ActionBarKeys[i]] = ActionBarNames[i];
            }
        }
        return keys;
    }

    // v0.4.29 (règles de Julien, 27/11) : touches JAMAIS envoyées, quoi qu'il arrive. Vérifiées avant la liste permise.
    // « - » (0x0C) = chariot, « = » (0x0D) = bateau à voile ; V (0x2F) et B (0x30) : Maj + V = Quick Deploy/Store,
    // Maj + B = Quick Board. V et B ne sont jamais utiles au bot : interdites seules aussi.
    public const ushort V = 0x2F;
    public const ushort B = 0x30;

    // Touche de la grande carte du jeu. v0.4.34 (Julien, 28/11) : touche « , » / « ? » à droite du N en AZERTY
    // (0x32, place du M en QWERTY ; raccourci du jeu par défaut). 0x34 (v0.4.29) n'ouvrait pas la carte.
    // 0x53 (« . » du pavé numérique) gardée seulement pour le mode d'essai.
    public const ushort MapKey = 0x32;
    public const ushort MapKeyNumpad = 0x53;

    // Sprint = case 4 de la barre (touche « ' » en AZERTY, position du « 4 »).
    public const ushort Sprint = 0x05;

    // Vrai si la touche (ou la combinaison) est interdite.
    public static bool IsForbidden(IEnumerable<ushort> keys) => keys.Any(Forbidden.Contains);

    public static string Name(ushort scanCode) => Allowed.TryGetValue(scanCode, out var name) ? name : $"0x{scanCode:X2}";

    // Entrée et Échap : PAS dans la liste autorisée. Entrée n'est jamais envoyée ; Échap seulement par
    // ActionController.PressRestartEscapeAsync (v0.5.20, relance du cycle). Elles servent aussi à reconnaître les frappes de Julien (chat ouvert ou fermé).
    public const ushort Enter = 0x1C;
    public const ushort Escape = 0x01;
}

// v0.5.11 (D-137) : les deux seules combinaisons de véhicule permises, par PressVehicleChordAsync.
public enum VehicleChord
{
    // Maj + V : Quick Deploy/Store (sortir le chariot rangé).
    DeployCart,
    // Maj + B : Quick Board (prendre le chariot lâché à portée, ou lâcher le chariot tiré).
    ToggleCart,
    // Touche « 0 » (« à » en AZERTY) : case 10 de la barre, qui contient la chèvre (DeployableToggle). Le contrôle « case de
    // véhicule » de PressAsync est sauté : l'appelant DOIT avoir vérifié sur le serveur que la case contient bien la chèvre.
    GoatSlotZero,
}

public enum ActionOutcome
{
    Fait,
    Refuse,
    Interrompu,
    Erreur,
}

// Nature d'un arrêt (D-099). Blocage : une tâche du bot a échoué ou est en pause ; les capacités automatiques
// continuent. Sécurité : mort, voile, connexion ailleurs, souris bougée, arrêt demandé, erreur inattendue ;
// plus rien ne part, capacités comprises, jusqu'à un geste explicite de reprise.
public enum HaltKind
{
    Blocage,
    Securite,
}

public sealed record ActionResult(ActionOutcome Outcome, string Detail)
{
    public bool Done => Outcome == ActionOutcome.Fait;
}

public enum ActionLogLevel
{
    Detail,
    Info,
    Alerte,
    Erreur,
}

// Ce que le contrôleur demande au reste du bot, à chaque vérification.
public sealed class ActionContext
{
    // Fenêtre du jeu (null si introuvable).
    public Func<IntPtr?> GameWindow { get; init; } = () => null;

    // Jeu visible, pas caché par une autre fenêtre.
    public Func<bool> GameVisible { get; init; } = () => false;

    // Dernière touche tapée par Julien (touche physique, pas simulée).
    public Func<DateTime> LastPhysicalKey { get; init; } = () => DateTime.MinValue;

    public Func<DateTime> Now { get; init; } = () => DateTime.Now;

    // Écran du jeu pas prêt (accueil, connexion, chargement) : la raison, sinon null (v0.4.1).
    public Func<string?> ScreenNotReady { get; init; } = () => null;

    // v0.5.0 (D-116) : raison de refuser UNE touche d'après ce qu'elle fait en ce moment dans le jeu (case de la barre
    // d'action qui contient le chariot, le radeau ou la chèvre), sinon null.
    public Func<ushort, string?> KeyRefused { get; init; } = _ => null;

    // v0.5.0 : autre raison générale de ne pas agir (lecture du serveur en retard, 8 h de jeu atteintes), sinon null.
    public Func<string?> Blocked { get; init; } = () => null;
}

public sealed class ActionOptions
{
    // Au plus N actions par minute, toutes actions confondues (garde-fou contre une boucle folle).
    public int MaxActionsPerMinute { get; set; } = 20;

    // Pendant une fuite seulement (D-145, Julien, 26/12) : à 20, la fuite s'est figée 14 s devant un ennemi.
    public int MaxActionsPerMinuteFleeing { get; set; } = 40;

    // Pas d'action si Julien a tapé au clavier il y a moins de ce délai.
    public TimeSpan UserQuietTime { get; set; } = TimeSpan.FromSeconds(3);

    // Arrêt si la souris bouge pendant un geste du bot (c'est Julien qui la tient).
    public bool StopOnMouseMove { get; set; } = true;

    public int MouseTolerancePx { get; set; } = 4;
}

// Contrôleur d'actions commun : TOUTES les touches et tous les clics du bot passent par lui, avec les mêmes sécurités :
// - une seule action à la fois ;
// - touches limitées à la liste autorisée ;
// - BitCraft fenêtre active et visible, vérifié avant chaque appui ;
// - rien si Julien tape au clavier ;
// - nombre d'actions par minute limité ;
// - arrêt (Halt : fermeture, souris bougée) : l'action en cours est interrompue et plus rien ne part jusqu'à la reprise ;
// - souris bougée par Julien pendant un geste : arrêt d'urgence ;
// - touches et bouton toujours relâchés, même en cas d'erreur ;
// - chaque action est écrite dans le journal.
public sealed class ActionController
{
    private readonly IInputDevice _device;
    private readonly ActionContext _context;
    private readonly Random _random;
    private readonly Func<int, CancellationToken, Task> _delay;
    private readonly Queue<DateTime> _recent = new();
    private readonly object _lock = new();
    private CancellationTokenSource? _current;
    private int _busy;

    public ActionController(IInputDevice device, ActionContext context, ActionOptions? options = null, Random? random = null,
        Func<int, CancellationToken, Task>? delay = null)
    {
        _device = device;
        _context = context;
        Options = options ?? new ActionOptions();
        _random = random ?? new Random();
        _delay = delay ?? ((ms, token) => Task.Delay(ms, token));
    }

    public ActionOptions Options { get; }

    public event Action<ActionLogLevel, string>? Log;

    public bool IsHalted { get; private set; }

    public string? HaltReason { get; private set; }

    // Vrai si l'arrêt en cours est un arrêt de sécurité (voir HaltKind).
    public bool IsSafetyHalt { get; private set; }

    public bool IsBusy => Volatile.Read(ref _busy) == 1;

    public int ActionsLastMinute
    {
        get
        {
            lock (_lock)
            {
                Prune(_context.Now());
                return _recent.Count;
            }
        }
    }

    // Arrêt : interrompt l'action en cours, refuse toutes les suivantes jusqu'à Resume().
    // Par défaut un blocage (les capacités continuent) ; HaltKind.Securite arrête tout, capacités comprises.
    // Un arrêt de sécurité remplace un blocage déjà en place (la raison la plus grave reste affichée).
    public void Halt(string reason, HaltKind kind = HaltKind.Blocage)
    {
        lock (_lock)
        {
            var safety = kind == HaltKind.Securite;
            if (!IsHalted)
            {
                IsHalted = true;
                IsSafetyHalt = safety;
                HaltReason = reason;
                Log?.Invoke(ActionLogLevel.Alerte, safety ? $"Arrêt de sécurité : {reason}." : $"Actions bloquées : {reason}.");
            }
            else if (safety && !IsSafetyHalt)
            {
                IsSafetyHalt = true;
                HaltReason = reason;
                Log?.Invoke(ActionLogLevel.Alerte, $"Arrêt de sécurité : {reason} (capacités arrêtées aussi).");
            }
            _current?.Cancel();
        }
    }

    // v0.4.45 (Julien, 02/12 : « bot bloqué, la hache ne se déclenche plus ») : les capacités automatiques sont un
    // circuit à part. Elles gardent toutes les sécurités (jeu actif, Julien qui tape, chat, limite par minute),
    // mais un blocage du bot (premier coup raté, pause…) ne les arrête pas : seul leur interrupteur compte.
    // Un arrêt de sécurité (HaltKind.Securite) les arrête, lui.
    private static readonly AsyncLocal<bool> IgnoreHalt = new();

    // Fuite en cours dans ce geste : limite de fuite au lieu de la limite normale. Suit l'appel (AsyncLocal), donc les autres gestes
    // lancés en même temps (capacités, repas) gardent la limite normale. Les gestes de la fuite restent comptés après elle.
    private static readonly AsyncLocal<bool> Fleeing = new();

    // À garder le temps de la fuite : using var rate = actions.AllowFleeRate();
    public IDisposable AllowFleeRate()
    {
        var before = Fleeing.Value;
        Fleeing.Value = true;
        return new FleeRate(before);
    }

    private sealed class FleeRate(bool before) : IDisposable
    {
        public void Dispose() => Fleeing.Value = before;
    }

    private int RateLimit => Fleeing.Value ? Options.MaxActionsPerMinuteFleeing : Options.MaxActionsPerMinute;

    private bool HaltApplies => IsHalted && (!IgnoreHalt.Value || IsSafetyHalt);

    public async Task<ActionResult> PressIndependentAsync(string label, ushort key)
    {
        IgnoreHalt.Value = true;
        try
        {
            return await PressAsync(label, key);
        }
        finally
        {
            IgnoreHalt.Value = false;
        }
    }

    public string? WhyNotIndependent()
    {
        IgnoreHalt.Value = true;
        try
        {
            return WhyNot();
        }
        finally
        {
            IgnoreHalt.Value = false;
        }
    }

    public void Resume(string why)
    {
        lock (_lock)
        {
            if (IsHalted)
            {
                IsHalted = false;
                IsSafetyHalt = false;
                HaltReason = null;
                Log?.Invoke(ActionLogLevel.Info, $"Actions de nouveau permises ({why}).");
            }
        }
    }

    // Raison pour laquelle aucune action ne peut partir maintenant (null = tout est bon).
    public string? WhyNot() => WhyNot(checkRate: true);

    // v0.4.37 : checkRate faux = la limite par minute ne compte pas (souris déplacée sans clic, pour mesurer).
    public string? WhyNot(bool checkRate) => WhyNot(checkRate, checkScreen: true);

    // v0.5.20 : checkScreen faux = l'écran « pas en jeu » ne compte pas (seule la touche Échap de la relance, PressRestartEscapeAsync).
    private string? WhyNot(bool checkRate, bool checkScreen)
    {
        if (HaltApplies)
        {
            return $"actions bloquées ({HaltReason})";
        }
        if (IsBusy)
        {
            return "une action est déjà en cours";
        }
        var game = _context.GameWindow();
        if (game is not { } handle || handle == IntPtr.Zero)
        {
            return "jeu introuvable";
        }
        if (!_device.IsForeground(handle))
        {
            return "BitCraft n'est pas la fenêtre active";
        }
        if (!_context.GameVisible())
        {
            return "le jeu est caché par une autre fenêtre";
        }
        if (checkScreen && _context.ScreenNotReady() is { } screen)
        {
            return screen;
        }
        if (_context.Blocked() is { } blocked)
        {
            return blocked;
        }
        if (_device.ModifierHeld())
        {
            return "Maj, Ctrl ou Alt est tenue";
        }
        var now = _context.Now();
        if (now - _context.LastPhysicalKey() < Options.UserQuietTime)
        {
            return "vous tapez au clavier";
        }
        if (!checkRate)
        {
            return null;
        }
        lock (_lock)
        {
            Prune(now);
            if (_recent.Count >= RateLimit)
            {
                return $"déjà {RateLimit} actions dans la minute";
            }
        }
        return null;
    }

    // Appuie sur une touche ou une combinaison (ex. Maj + E) : appui dans l'ordre, relâchement dans l'ordre inverse.
    public async Task<ActionResult> PressAsync(string label, params ushort[] keys)
    {
        if (keys.Length > 0 && GameKeys.IsForbidden(keys))
        {
            var forbidden = $"{label} : touche interdite (chariot, bateau, Quick Deploy/Board), jamais envoyée";
            Log?.Invoke(ActionLogLevel.Erreur, forbidden);
            return new ActionResult(ActionOutcome.Refuse, forbidden);
        }
        if (keys.Length == 0 || keys.Any(k => !GameKeys.Allowed.ContainsKey(k)))
        {
            var refused = $"{label} : touche non autorisée ({string.Join(" + ", keys.Select(GameKeys.Name))})";
            Log?.Invoke(ActionLogLevel.Erreur, refused);
            return new ActionResult(ActionOutcome.Refuse, refused);
        }
        if (keys.Select(_context.KeyRefused).FirstOrDefault(r => r is not null) is { } unsafeKey)
        {
            Log?.Invoke(ActionLogLevel.Alerte, $"{label} refusé : {unsafeKey}.");
            return new ActionResult(ActionOutcome.Refuse, unsafeKey);
        }
        return await PressCoreAsync(label, keys);
    }

    // v0.5.11 (cycle, module chariot et chèvre, D-137) : SEULES exceptions à l'interdiction de V et B : Maj + V (sortir le
    // chariot) et Maj + B (prendre / lâcher le chariot), combinaisons exactes, pour les gestes du module seulement.
    // « - », « = », V seule et B seule restent interdites ; PressAsync les refuse toujours. Touche 0 pour la chèvre : voir GoatSlotZero.
    public async Task<ActionResult> PressVehicleChordAsync(string label, VehicleChord chord, Func<string?>? whyNot = null)
    {
        ushort[] keys = chord switch
        {
            VehicleChord.DeployCart => [GameKeys.Shift, GameKeys.V],
            VehicleChord.ToggleCart => [GameKeys.Shift, GameKeys.B],
            VehicleChord.GoatSlotZero => [GameKeys.ActionBarKeys[9]],
            _ => [],
        };
        if (keys.Length == 0)
        {
            var refused = $"{label} : combinaison de véhicule inconnue, jamais envoyée";
            Log?.Invoke(ActionLogLevel.Erreur, refused);
            return new ActionResult(ActionOutcome.Refuse, refused);
        }
        // Dernier contrôle, juste avant la touche : l'état a pu changer pendant l'attente (Maj+B et 0 font l'inverse selon l'état).
        if (whyNot?.Invoke() is { } changed)
        {
            Log?.Invoke(ActionLogLevel.Info, $"{label} : pas envoyé, {changed}.");
            return new ActionResult(ActionOutcome.Refuse, changed);
        }
        return await PressCoreAsync(label, keys);
    }

    // v0.5.20 (accord écrit de Julien, 22/12 : « ok pour faire le échappe ») : SEUL chemin d'Échap. Une touche, pendant
    // l'attente d'une relance, quand l'écran est bloqué depuis 5 min (règle : Engine/CycleRestart.WhyNoEscape,
    // appliquée par MainWindow.Restart.cs). L'écran « pas en jeu » ne compte pas (c'est lui qu'on veut débloquer) ; toutes les
    // autres sécurités restent (arrêt, jeu au premier plan et visible, Julien qui tape, Maj tenue, lecteur du serveur, limite).
    // PressAsync refuse toujours Échap : elle n'est pas dans GameKeys.Allowed.
    public Task<ActionResult> PressRestartEscapeAsync(string label) => PressCoreAsync(label, [GameKeys.Escape], checkScreen: false);

    // 24/12 (nuit simulée dure 74019, essai du 24/12 à 1 h) : touche de la carte quand la carte que le bot a ouverte est lue « jeu sans
    // ses barres ». Seul appelant : MapCloser (PressBlind), une fois par fermeture. L'écran « pas en jeu » ne compte pas, toutes les
    // autres sécurités restent, comme pour Échap.
    public Task<ActionResult> PressMapBlindAsync(string label, ushort key = GameKeys.MapKey) =>
        key is GameKeys.MapKey or GameKeys.MapKeyNumpad
            ? PressCoreAsync(label, [key], checkScreen: false)
            : Task.FromResult(new ActionResult(ActionOutcome.Refuse, $"{label} : seule la touche de la carte part à l'aveugle"));

    private async Task<ActionResult> PressCoreAsync(string label, ushort[] keys, bool checkScreen = true)
    {
        var chord = string.Join(" + ", keys.Select(k => k == GameKeys.V ? "V" : k == GameKeys.B ? "B" : k == GameKeys.Escape ? "Échap" : GameKeys.Name(k)));
        return await RunAsync(label, chord, async token =>
        {
            var pressed = new Stack<ushort>();
            try
            {
                foreach (var key in keys)
                {
                    EnsureStillAllowed(token);
                    // Notée avant l'envoi : si Windows refuse à moitié, elle sera quand même relâchée.
                    pressed.Push(key);
                    KeyDownTracked(key);
                    await _delay(40 + _random.Next(70), token);
                }
                await _delay(50 + _random.Next(80), token);
            }
            finally
            {
                // Relâchement garanti, sans tenir compte de l'arrêt : une touche ne reste jamais enfoncée.
                // Chaque touche est essayée, même si une autre a échoué ; l'erreur n'est levée qu'à la fin.
                var failures = new List<string>();
                while (pressed.Count > 0)
                {
                    TryKeyUp(pressed.Pop(), failures);
                    if (pressed.Count > 0)
                    {
                        await SafeDelay(20 + _random.Next(40));
                    }
                }
                ThrowIfReleaseFailed(failures);
            }
        }, checkScreen: checkScreen);
    }

    // Déplace la souris d'une façon humaine jusqu'à (x, y), dans la zone autorisée, puis clique (bouton gauche).
    // v0.5.2, mustBeIn : la souris doit être dans cette zone au moment d'appuyer, sinon pas de clic (bouton voisin dangereux).
    public Task<ActionResult> ClickAsync(string label, int x, int y, SafeArea area, HumanMouse mouse, SafeArea? mustBeIn = null) =>
        ClickCoreAsync(label, x, y, area, mouse, mustBeIn, checkScreen: true, whyNot: null);

    // Clic « Get Up » du voile « Knocked Out » : SEUL clic permis sous ce voile (l'écran n'est pas « en jeu », le contrôle normal le
    // refuserait toujours). L'appelant a lu « Get Up » ET « Go Home » à l'écran (GetUpChooser). whyNot : relu juste avant d'appuyer,
    // le serveur doit encore montrer le personnage à terre. La souris doit être sur le texte « Get Up », jamais à côté.
    public Task<ActionResult> ClickGetUpAsync(string label, int x, int y, SafeArea area, HumanMouse mouse, Func<string?> whyNot) =>
        ClickCoreAsync(label, x, y, area, mouse, new SafeArea(x - GetUpHalfWidth, y - GetUpHalfHeight, x + GetUpHalfWidth, y + GetUpHalfHeight),
            checkScreen: false, whyNot);

    // Bouton du voile « Signed out » / « Failed to connect » (SignedOutChooser) : le jeu a déjà quitté le serveur. Mêmes gardes que « Get Up ».
    // lastLook : dernier regard sur l'écran (peut durer), souris posée ; les autres contrôles sont refaits après lui, juste avant l'appui.
    public Task<ActionResult> ClickSignedOutAsync(string label, int x, int y, SafeArea area, HumanMouse mouse, Func<string?> whyNot,
        Func<Task<string?>>? lastLook = null) =>
        ClickCoreAsync(label, x, y, area, mouse, new SafeArea(x - SignedOutHalfWidth, y - GetUpHalfHeight, x + SignedOutHalfWidth, y + GetUpHalfHeight),
            checkScreen: false, whyNot, lastLook);

    // « Ok » est plus étroit que « Get Up ».
    private const int SignedOutHalfWidth = 14;
    private const int GetUpHalfWidth = 30;
    private const int GetUpHalfHeight = 12;

    private async Task<ActionResult> ClickCoreAsync(string label, int x, int y, SafeArea area, HumanMouse mouse, SafeArea? mustBeIn,
        bool checkScreen, Func<string?>? whyNot, Func<Task<string?>>? lastLook = null)
    {
        if (!area.Contains(x, y))
        {
            var refused = $"{label} : clic hors de la zone autorisée ({x}, {y})";
            Log?.Invoke(ActionLogLevel.Erreur, refused);
            return new ActionResult(ActionOutcome.Refuse, refused);
        }
        return await RunAsync(label, $"clic en ({x}, {y})", async token =>
        {
            var (fromX, fromY) = _device.CursorPosition();
            (int X, int Y)? expected = null;
            // Vraie horloge : Windows attend souvent 15 ms au lieu de 8, le trajet durait deux fois trop longtemps (v0.5.4).
            var clock = System.Diagnostics.Stopwatch.StartNew();
            foreach (var step in mouse.Path(fromX, fromY, x, y, area))
            {
                EnsureStillAllowed(token);
                if (expected is { } e && Options.StopOnMouseMove)
                {
                    var (cx, cy) = _device.CursorPosition();
                    if (Math.Abs(cx - e.X) > Options.MouseTolerancePx || Math.Abs(cy - e.Y) > Options.MouseTolerancePx)
                    {
                        Halt("souris bougée pendant un geste du bot", HaltKind.Securite);
                        throw new OperationCanceledException(token);
                    }
                }
                var wait = (int)Math.Round(step.AtMs - clock.Elapsed.TotalMilliseconds);
                if (wait > 0)
                {
                    await _delay(wait, token);
                }
                _device.MoveTo(step.X, step.Y);
                expected = (step.X, step.Y);
            }
            await _delay(60 + _random.Next(120), token);
            if (lastLook is not null && await lastLook() is { } gone)
            {
                _interruption = gone;
                throw new OperationCanceledException(token);
            }
            EnsureStillAllowed(token);
            if (mustBeIn is { } zone && _device.CursorPosition() is var at && !zone.Contains(at.X, at.Y))
            {
                _interruption = "souris bougée avant le clic";
                throw new OperationCanceledException(token);
            }
            if (whyNot?.Invoke() is { } changed)
            {
                _interruption = changed;
                throw new OperationCanceledException(token);
            }
            try
            {
                // Noté avant l'envoi : si Windows refuse à moitié, le bouton sera quand même relâché.
                lock (_heldLock)
                {
                    _leftHeld = true;
                }
                _device.LeftDown();
                await _delay(50 + _random.Next(70), token);
            }
            finally
            {
                var failures = new List<string>();
                TryLeftUp(failures);
                ThrowIfReleaseFailed(failures);
            }
        }, checkScreen: checkScreen);
    }

    // Cycle (21/12, dépôt du sac) : Maj + clic gauche (ranger une pile du sac dans l'inventaire visé, cadre jaune). Chemin
    // dédié, combinaison exacte : la souris va d'abord à (x, y) SANS Maj, puis Maj appuyée, clic, Maj relâchée. Bouton puis
    // Maj toujours relâchés, même sur arrêt ou exception. mustBeIn : la souris doit être dans cette zone (la case) avant Maj.
    public async Task<ActionResult> ShiftClickAsync(string label, int x, int y, SafeArea area, HumanMouse mouse, SafeArea mustBeIn)
    {
        if (!area.Contains(x, y) || !mustBeIn.Contains(x, y))
        {
            var refused = $"{label} : Maj + clic hors de la zone autorisée ({x}, {y})";
            Log?.Invoke(ActionLogLevel.Erreur, refused);
            return new ActionResult(ActionOutcome.Refuse, refused);
        }
        return await RunAsync(label, $"Maj + clic en ({x}, {y})", async token =>
        {
            var (fromX, fromY) = _device.CursorPosition();
            (int X, int Y)? expected = null;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            foreach (var step in mouse.Path(fromX, fromY, x, y, area))
            {
                EnsureStillAllowed(token);
                if (expected is { } e && Options.StopOnMouseMove)
                {
                    var (cx, cy) = _device.CursorPosition();
                    if (Math.Abs(cx - e.X) > Options.MouseTolerancePx || Math.Abs(cy - e.Y) > Options.MouseTolerancePx)
                    {
                        Halt("souris bougée pendant un geste du bot", HaltKind.Securite);
                        throw new OperationCanceledException(token);
                    }
                }
                var wait = (int)Math.Round(step.AtMs - clock.Elapsed.TotalMilliseconds);
                if (wait > 0)
                {
                    await _delay(wait, token);
                }
                _device.MoveTo(step.X, step.Y);
                expected = (step.X, step.Y);
            }
            await _delay(60 + _random.Next(120), token);
            EnsureStillAllowed(token);
            if (_device.CursorPosition() is var at && !mustBeIn.Contains(at.X, at.Y))
            {
                _interruption = "souris bougée avant le Maj + clic";
                throw new OperationCanceledException(token);
            }
            var shiftDown = false;
            var leftDown = false;
            try
            {
                shiftDown = true;
                KeyDownTracked(GameKeys.Shift);
                await _delay(40 + _random.Next(60), token);
                EnsureStillAllowed(token);
                lock (_heldLock)
                {
                    _leftHeld = true;
                }
                leftDown = true;
                _device.LeftDown();
                await _delay(50 + _random.Next(70), token);
            }
            finally
            {
                // Bouton d'abord, puis Maj : chacun essayé même si l'autre échoue ; l'erreur n'est levée qu'à la fin.
                var failures = new List<string>();
                if (leftDown)
                {
                    TryLeftUp(failures);
                    await SafeDelay(30 + _random.Next(40));
                }
                if (shiftDown)
                {
                    TryKeyUp(GameKeys.Shift, failures);
                }
                ThrowIfReleaseFailed(failures);
            }
        });
    }

    // v0.4.36 (zoom de la grande carte) : crans de molette, un par un, souris immobile. 10 crans au plus par geste.
    public async Task<ActionResult> ScrollAsync(string label, int notches)
    {
        if (notches == 0 || Math.Abs(notches) > 10)
        {
            var refused = $"{label} : nombre de crans refusé ({notches})";
            Log?.Invoke(ActionLogLevel.Erreur, refused);
            return new ActionResult(ActionOutcome.Refuse, refused);
        }
        var what = $"{Math.Abs(notches)} cran(s) de molette vers le {(notches > 0 ? "haut" : "bas")}";
        return await RunAsync(label, what, async token =>
        {
            var (x, y) = _device.CursorPosition();
            for (var i = 0; i < Math.Abs(notches); i++)
            {
                EnsureStillAllowed(token);
                if (Options.StopOnMouseMove)
                {
                    var (cx, cy) = _device.CursorPosition();
                    if (Math.Abs(cx - x) > Options.MouseTolerancePx || Math.Abs(cy - y) > Options.MouseTolerancePx)
                    {
                        Halt("souris bougée pendant un geste du bot", HaltKind.Securite);
                        throw new OperationCanceledException(token);
                    }
                }
                _device.Wheel(Math.Sign(notches));
                await _delay(90 + _random.Next(80), token);
            }
        });
    }

    // v0.4.25 (reprise des récoltes) : déplace la souris d'une façon humaine jusqu'à (x, y), dans la zone autorisée,
    // SANS cliquer. Mêmes sécurités que ClickAsync (souris bougée par Julien pendant le geste = arrêt d'urgence).
    // v0.4.37 : counted faux = mouvement sans clic qui ne compte pas dans la limite par minute (mesure de la carte).
    public async Task<ActionResult> MoveAsync(string label, int x, int y, SafeArea area, HumanMouse mouse, bool counted = true)
    {
        if (!area.Contains(x, y))
        {
            var refused = $"{label} : souris hors de la zone autorisée ({x}, {y})";
            Log?.Invoke(ActionLogLevel.Erreur, refused);
            return new ActionResult(ActionOutcome.Refuse, refused);
        }
        return await RunAsync(label, $"souris en ({x}, {y})", async token =>
        {
            var (fromX, fromY) = _device.CursorPosition();
            (int X, int Y)? expected = null;
            // Vraie horloge : Windows attend souvent 15 ms au lieu de 8, le trajet durait deux fois trop longtemps (v0.5.4).
            var clock = System.Diagnostics.Stopwatch.StartNew();
            foreach (var step in mouse.Path(fromX, fromY, x, y, area))
            {
                EnsureStillAllowed(token);
                if (expected is { } e && Options.StopOnMouseMove)
                {
                    var (cx, cy) = _device.CursorPosition();
                    if (Math.Abs(cx - e.X) > Options.MouseTolerancePx || Math.Abs(cy - e.Y) > Options.MouseTolerancePx)
                    {
                        Halt("souris bougée pendant un geste du bot", HaltKind.Securite);
                        throw new OperationCanceledException(token);
                    }
                }
                var wait = (int)Math.Round(step.AtMs - clock.Elapsed.TotalMilliseconds);
                if (wait > 0)
                {
                    await _delay(wait, token);
                }
                _device.MoveTo(step.X, step.Y);
                expected = (step.X, step.Y);
            }
            // Dernier point exact (le chemin humain finit sur la cible, on s'en assure).
            _device.MoveTo(x, y);
        }, counted);
    }

    // 26/12 : souris posée sur le HUD, sa bulle cache un repère et l'écran est cru couvert : le bot l'écarte. L'écran « pas en jeu » ne
    // compte pas (c'est lui qu'on veut débloquer), toutes les autres sécurités restent ; jamais de clic. Souris tenue par Julien :
    // simple abandon, pas d'arrêt de sécurité (ce geste n'a rien d'important).
    public Task<ActionResult> MoveOffHudAsync(string label, int x, int y, SafeArea area, HumanMouse mouse)
    {
        if (!area.Contains(x, y))
        {
            return Task.FromResult(new ActionResult(ActionOutcome.Refuse, $"{label} : souris hors de la zone autorisée ({x}, {y})"));
        }
        return RunAsync(label, $"souris en ({x}, {y})", async token =>
        {
            var (fromX, fromY) = _device.CursorPosition();
            var expected = (X: fromX, Y: fromY);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            foreach (var step in mouse.Path(fromX, fromY, x, y, area))
            {
                var wait = (int)Math.Round(step.AtMs - clock.Elapsed.TotalMilliseconds);
                if (wait > 0)
                {
                    await _delay(wait, token);
                }
                EnsureStillAllowed(token);
                var (cx, cy) = _device.CursorPosition();
                if (Math.Abs(cx - expected.X) > Options.MouseTolerancePx || Math.Abs(cy - expected.Y) > Options.MouseTolerancePx)
                {
                    _interruption = "souris tenue par Julien";
                    throw new OperationCanceledException(token);
                }
                _device.MoveTo(step.X, step.Y);
                expected = (step.X, step.Y);
            }
        }, counted: false, checkScreen: false);
    }

    private async Task<ActionResult> RunAsync(string label, string what, Func<CancellationToken, Task> body, bool counted = true,
        bool checkScreen = true)
    {
        var why = WhyNot(counted, checkScreen);
        if (why is not null)
        {
            Log?.Invoke(ActionLogLevel.Detail, $"{label} ({what}) refusé : {why}.");
            return new ActionResult(ActionOutcome.Refuse, why);
        }
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
        {
            return new ActionResult(ActionOutcome.Refuse, "une action est déjà en cours");
        }
        CancellationTokenSource cts;
        lock (_lock)
        {
            if (counted)
            {
                _recent.Enqueue(_context.Now());
            }
            cts = new CancellationTokenSource();
            _current = cts;
        }
        Log?.Invoke(ActionLogLevel.Info, $"{label} : {what}.");
        try
        {
            await body(cts.Token);
            return new ActionResult(ActionOutcome.Fait, what);
        }
        catch (OperationCanceledException)
        {
            var reason = IsHalted ? HaltReason ?? "arrêt" : _interruption ?? "interrompu";
            Log?.Invoke(ActionLogLevel.Alerte, $"{label} interrompu : {reason}. Touches relâchées.");
            return new ActionResult(ActionOutcome.Interrompu, reason);
        }
        catch (Exception ex)
        {
            Log?.Invoke(ActionLogLevel.Erreur, $"{label} : échec ({ex.Message}). Touches relâchées.");
            return new ActionResult(ActionOutcome.Erreur, ex.Message);
        }
        finally
        {
            lock (_lock)
            {
                _current = null;
            }
            _interruption = null;
            cts.Dispose();
            Volatile.Write(ref _busy, 0);
        }
    }

    private string? _interruption;

    // Touches et bouton que le bot tient en ce moment (pour le relâchement général).
    private readonly object _heldLock = new();
    private readonly List<ushort> _held = [];
    private bool _leftHeld;

    private void KeyDownTracked(ushort key)
    {
        lock (_heldLock)
        {
            if (!_held.Contains(key))
            {
                _held.Add(key);
            }
        }
        _device.KeyDown(key);
    }

    // Relâche une touche ; un échec est noté (et journalisé) au lieu d'arrêter le relâchement des autres.
    private void TryKeyUp(ushort key, List<string> failures)
    {
        try
        {
            _device.KeyUp(key);
            lock (_heldLock)
            {
                _held.Remove(key);
            }
        }
        catch (Exception ex)
        {
            failures.Add($"{GameKeys.Name(key)} ({ex.Message})");
            Log?.Invoke(ActionLogLevel.Erreur, $"Touche {GameKeys.Name(key)} pas relâchée : {ex.Message}.");
        }
    }

    private void TryLeftUp(List<string> failures)
    {
        try
        {
            _device.LeftUp();
            lock (_heldLock)
            {
                _leftHeld = false;
            }
        }
        catch (Exception ex)
        {
            failures.Add($"bouton gauche ({ex.Message})");
            Log?.Invoke(ActionLogLevel.Erreur, $"Bouton gauche de la souris pas relâché : {ex.Message}.");
        }
    }

    // Pendant un arrêt, l'échec est seulement journalisé : rien ne doit lever pendant un arrêt d'urgence.
    private void ThrowIfReleaseFailed(List<string> failures)
    {
        if (failures.Count > 0 && !IsHalted)
        {
            throw new InvalidOperationException($"relâchement impossible : {string.Join(", ", failures)}");
        }
    }

    // Petite attente entre deux relâchements, qui ne peut pas empêcher le relâchement suivant.
    private async Task SafeDelay(int ms)
    {
        try
        {
            await _delay(ms, CancellationToken.None);
        }
        catch (Exception)
        {
            // Attente ratée : sans importance, on relâche quand même la suite.
        }
    }

    // Vrai si le bot tient encore une touche ou le bouton (par exemple après un relâchement refusé par Windows).
    public bool HoldsInput
    {
        get
        {
            lock (_heldLock)
            {
                return _held.Count > 0 || _leftHeld;
            }
        }
    }

    // Relâchement général (fermeture du bot, erreur inattendue) : toutes les touches et le bouton encore tenus par
    // le bot sont relâchés, chacun essayé même si un autre échoue. Ne lève jamais. Rend le nombre d'échecs.
    public int ReleaseAll(string why)
    {
        ushort[] keys;
        bool left;
        lock (_heldLock)
        {
            keys = [.. _held];
            left = _leftHeld;
        }
        if (keys.Length == 0 && !left)
        {
            return 0;
        }
        var failures = new List<string>();
        for (var i = keys.Length - 1; i >= 0; i--)
        {
            TryKeyUp(keys[i], failures);
        }
        if (left)
        {
            TryLeftUp(failures);
        }
        Log?.Invoke(failures.Count == 0 ? ActionLogLevel.Info : ActionLogLevel.Erreur,
            failures.Count == 0
                ? $"Relâchement général ({why}) : {keys.Length} touche(s){(left ? " et le bouton gauche" : "")} relâché(s)."
                : $"Relâchement général ({why}) : échec pour {string.Join(", ", failures)}.");
        return failures.Count;
    }

    // Vérifié avant chaque appui et chaque pas de souris : le jeu doit rester actif, et pas d'arrêt demandé.
    private void EnsureStillAllowed(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (HaltApplies)
        {
            throw new OperationCanceledException(token);
        }
        var game = _context.GameWindow();
        if (game is not { } handle || !_device.IsForeground(handle))
        {
            _interruption = "BitCraft n'est plus la fenêtre active";
            throw new OperationCanceledException(token);
        }
    }

    private void Prune(DateTime now)
    {
        while (_recent.Count > 0 && now - _recent.Peek() > TimeSpan.FromMinutes(1))
        {
            _recent.Dequeue();
        }
    }
}

namespace BitcraftBot.Perception.Screen;

// Type de rangement d'un réglage (Config/UserPrefsTypes du code publié du jeu).
public enum GameSettingType
{
    Bool,       // entier 0 ou 1 (le jeu lit « == 1 »)
    Int,        // entier
    Float,      // nombre à virgule
    Enum,       // entier = position dans la liste d'options
    Volume,     // entier de 0 à 100
    Text,       // texte
    Resolution, // entier = position dans la liste des résolutions de l'écran
}

// Un réglage de la liste blanche : où il se range, comment il s'appelle dans le menu, son défaut.
public sealed record GameSettingDef(
    string Category,     // Gameplay, Chat, Controls, Graphics, Audio, Map, Autre
    string Group,        // sous-catégorie du menu (General, Entity Labels…)
    string Key,          // nom exact dans le registre, sans le suffixe « _hNNNN »
    string Label,        // libellé anglais du menu
    GameSettingType Type,
    string Default,      // valeur par défaut du jeu (texte libre si le défaut dépend de la machine)
    string[]? Options = null);

// Liste blanche écrite en dur de tous les réglages utilisateur du jeu (UserPrefs.cs, lu le 2026-12-13).
// Jamais de jeton, d'e-mail ni de DiscordToken ici (le test de la liste le vérifie).
// Le nom du registre = « EarlyAccess: » + nom du membre C# du jeu (attribut CallerMemberName).
public static class GameSettingsCatalog
{
    public const string Prefix = "EarlyAccess:";

    private static readonly string[] ChatTextSizes = ["Small", "Default", "Large", "Extra Large", "Extra Extra Large"];
    private static readonly string[] Qualities = ["Low", "High", "Ultra"];
    private static readonly string[] Themes = ["Light", "Dark"];
    private static readonly string[] FontSizes = ["Default", "Large", "ExtraLarge"];
    private static readonly string[] AudioLocations = ["Player", "Camera"];
    private static readonly string[] DisplayModes = ["Fullscreen", "Borderless", "Windowed"];
    private static readonly string[] SeasonalWeather = ["Disabled", "Standard", "Enhanced"];
    private static readonly string[] CraftFilters = ["NoFilter", "Craftable", "Unacquired"];

    public const string LanguageDefault = "(langue du système)";
    public const string ResolutionDefault = "(dernière résolution de l'écran)";

    private static GameSettingDef B(string cat, string grp, string key, string label, bool def) =>
        new(cat, grp, Prefix + key, label, GameSettingType.Bool, def ? "1" : "0");
    private static GameSettingDef I(string cat, string grp, string key, string label, int def) =>
        new(cat, grp, Prefix + key, label, GameSettingType.Int, def.ToString(System.Globalization.CultureInfo.InvariantCulture));
    private static GameSettingDef F(string cat, string grp, string key, string label, string def) =>
        new(cat, grp, Prefix + key, label, GameSettingType.Float, def);
    private static GameSettingDef E(string cat, string grp, string key, string label, int def, string[] options) =>
        new(cat, grp, Prefix + key, label, GameSettingType.Enum, def.ToString(System.Globalization.CultureInfo.InvariantCulture), options);
    private static GameSettingDef V(string cat, string grp, string key, string label, int def = 100) =>
        new(cat, grp, Prefix + key, label, GameSettingType.Volume, def.ToString(System.Globalization.CultureInfo.InvariantCulture));
    private static GameSettingDef T(string cat, string grp, string key, string label, string def) =>
        new(cat, grp, Prefix + key, label, GameSettingType.Text, def);

    // Un onglet de chat : 7 réglages (nom + 6 filtres). Nom du registre : ChatTab{n}Name, …Local, …Region, …LookingForGroup, …Trade, …System, …Whisper.
    private static IEnumerable<GameSettingDef> ChatTab(int n, string name, bool local, bool general, bool lfg, bool trade, bool system, bool whisper)
    {
        var grp = $"Chat tab {n + 1}";
        var k = $"ChatTab{n}";
        yield return T("Chat", grp, k + "Name", "Tab Name", name);
        yield return B("Chat", grp, k + "Local", "Local", local);
        yield return B("Chat", grp, k + "Region", "General", general);
        yield return B("Chat", grp, k + "LookingForGroup", "Looking For Group", lfg);
        yield return B("Chat", grp, k + "Trade", "Trade", trade);
        yield return B("Chat", grp, k + "System", "System", system);
        yield return B("Chat", grp, k + "Whisper", "Whisper", whisper);
    }

    public static IReadOnlyList<GameSettingDef> All { get; } = Build();

    private static List<GameSettingDef> Build()
    {
        var all = new List<GameSettingDef>
        {
            // ---- Gameplay (menu : GameplayScreen) ----
            T("Gameplay", "General", "Language", "Language", LanguageDefault),
            B("Gameplay", "General", "EmoteAtCursor", "Emote at cursor", false),
            B("Gameplay", "General", "CameraObjectCollision", "Camera collision detection", true),
            B("Gameplay", "General", "ProfanityFilter", "Profanity filter", true),
            B("Gameplay", "General", "ShowDeployableRangeRadius", "Show deployable range radius", false),
            B("Gameplay", "General", "AutoOpenStoragesInRange", "Open nearby deploy storage", true),
            B("Gameplay", "General", "ShowExperienceBarOnCharacter", "Show XP bar on character", false),
            B("Gameplay", "General", "ShowQuickClimbHint", "Show quick climb hint", true),
            B("Gameplay", "General", "ShowLootNotifications", "Show loot notifications", true),
            B("Gameplay", "General", "EnableDebugKeys", "Enable Debug F keys", false), // true dans l'éditeur, false en version publiée
            B("Gameplay", "General", "HideUnusedDeployables", "Hide unused deployables", true),
            B("Gameplay", "General", "TooltipAlwaysInteractable", "Tooltips are always interactable", false),
            B("Gameplay", "General", "MilitaryTime", "24 Hour Clock", false),
            B("Gameplay", "General", "RetaliateWhenAttacked", "Retaliate when attacked", true),
            B("Gameplay", "Accessibility", "ReduceMotion", "Reduce motion", false),
            B("Gameplay", "Crafting", "AutoCloseCraftModal", "Automatically close window", true),
            B("Gameplay", "Crafting", "AlwaysEnableAcceptHelpForNewCrafts", "New craft accept help", false),
            E("Gameplay", "Crafting", "NewCraftFilter", "New craft filter", 0, CraftFilters),
            F("Gameplay", "Delays", "ContextMenuDelay", "Context menu", "0"),
            F("Gameplay", "Delays", "TooltipDelay", "Tooltips", "0"),
            B("Gameplay", "Entity Labels", "ShowItemPileLabels", "Dropped Items", true),
            B("Gameplay", "Entity Labels", "ShowBuildingLabels", "Buildings", true),
            B("Gameplay", "Entity Labels", "OnlyShowLabelsForPersonalCrafts", "Only show building labels for personal crafts", false),
            B("Gameplay", "Entity Labels", "ShowCraftsRequiringHelp", "Show crafts requiring help", false),
            B("Gameplay", "Entity Labels", "ShowDeployableLabels", "Deployables", true),
            B("Gameplay", "Entity Labels", "ShowPlaceableLabels", "Placeables", true),
            B("Gameplay", "Entity Labels", "ShowTravelerLabels", "Travelers", true),
            B("Gameplay", "Entity Labels", "ShowProjectSiteLabels", "Project Sites", true),
            B("Gameplay", "Entity Labels", "ShowSignpostLabels", "Signposts", true),
            B("Gameplay", "Entity Labels", "ShowTimedResourceLabels", "Timed Resources", true),
            B("Gameplay", "Entity Labels", "ShowLabelsOnHover", "Show On Hover", true),
            B("Gameplay", "Player Name Tags", "ShowNameTags", "Show", true),
            I("Gameplay", "Player Name Tags", "NameTagsDepth", "Depth", 2),
            I("Gameplay", "Player Name Tags", "NameTagsMaxDistance", "Max distance", 400),
            B("Gameplay", "Player Name Tags", "CheapNameTags", "Cheap", false),
            // Rangés avec le Gameplay dans le code du jeu, mais pas dans le menu.
            B("Gameplay", "Hors menu", "LockActionBar", "Lock action bar", false),
            I("Gameplay", "Hors menu", "MinimapRadius", "Minimap Radius", 500), // boutons + et − de la mini-carte

            // ---- Chat (fenêtre « Chat Settings » du chat, pas le menu des réglages) ----
            E("Chat", "Chat Settings", "ChatTextSize", "Text Size", 1, ChatTextSizes),
            F("Chat", "Chat Settings", "ChatScaleMultiplier", "Scale Multiplier", "1"),
            F("Chat", "Chat Settings", "ChatBackgroundOpacity", "Background opacity", "0.9"),
            F("Chat", "Chat Settings", "UnfocusedChatBackgroundOpacity", "Unfocused background opacity", "0.3"),
            B("Chat", "Chat Settings", "ChatShowTimestamps", "Show Timestamps", false),
            B("Chat", "Chat Settings", "ChatShowChannelTag", "Show Channel Tag", true),
            B("Chat", "Chat Settings", "ChatShowInWorld", "Show In-World Bubble", true),
            T("Chat", "Chat Settings", "ChatLanguage", "Chat Language", LanguageDefault),
        };
        all.AddRange(ChatTab(0, "General", local: true, general: true, lfg: true, trade: true, system: false, whisper: true));
        all.AddRange(ChatTab(1, "Trade", local: false, general: false, lfg: true, trade: true, system: false, whisper: true));
        all.AddRange(ChatTab(2, "System", local: false, general: false, lfg: false, trade: false, system: true, whisper: true));

        all.AddRange(
        [
            // ---- Controls (menu : ControlsScreen) ----
            B("Controls", "General", "InvertedXAxis", "Inverted X Axis", false),
            B("Controls", "General", "InvertedYAxis", "Inverted Y Axis", false),
            F("Controls", "General", "CameraPanSensitivity", "Camera pan sensitivity", "0.5"),
            B("Controls", "General", "CameraPanSmoothing", "Camera pan smoothing", true),
            F("Controls", "General", "MouseWheelSensitivity", "Mouse wheel sensitivity", "0.5"),

            // ---- Graphics (menu : GraphicsScreen) ----
            // Jeu 1.1 (20/12) : neige, allumée par défaut (GameSettingsNeeds.SnowOn).
            E("Graphics", "General", "SeasonalWeatherEffects", "Seasonal weather effects", 1, SeasonalWeather),
            B("Graphics", "General", "FallingSnow", "Falling snow", true),
            B("Graphics", "General", "SnowOnResources", "Snow on resources", true),
            E("Graphics", "General", "DisplayMode", "Display mode", 0, DisplayModes),
            new("Graphics", "General", Prefix + "Resolution", "Resolution", GameSettingType.Resolution, ResolutionDefault),
            E("Graphics", "General", "Quality", "Quality", 0, Qualities),
            F("Graphics", "General", "ShadowSoftness", "Shadow softness", "0.66"),
            I("Graphics", "General", "EntityRadius", "Render Distance", 30),
            I("Graphics", "General", "GrassDensity", "Grass density", 30),
            I("Graphics", "General", "MaxFPS", "Max FPS", 60),
            I("Graphics", "General", "UnfocusedFPS", "Out of focus FPS limit", 60),
            I("Graphics", "General", "UIRefreshRate", "UI Refresh Rate (FPS)", 30),
            B("Graphics", "General", "ToggleBackgroundModeOnFocus", "Toggle background mode on focus", false),
            B("Graphics", "General", "VerticalSync", "Vertical sync", false),
            B("Graphics", "General", "SimplifyExcessCharacters", "Simplify excess characters", true),
            I("Graphics", "General", "MaxAnimatedCharacters", "Max Animated Characters", 40),
            I("Graphics", "General", "MaxVisibleCharacters", "Max Visible Characters", 60),
            I("Graphics", "General", "MaxVisiblePets", "Max Visible Pets", 40),
            F("Graphics", "General", "Brightness", "Brightness", "0.5"),
            B("Graphics", "Particles", "DisableParticles", "Disable all particles", false),
            B("Graphics", "Particles", "DisableBuildingParticles", "Disable building particles", false),
            B("Graphics", "Particles", "DisableResourceParticles", "Disable resource particles", false),
            B("Graphics", "Particles", "DisableBiomeParticles", "Disable biome particles", false),
            E("Graphics", "User Interface", "UITheme", "Theme", 0, Themes),
            E("Graphics", "User Interface", "UIFontSizePreset", "Font Size (Experimental)", 0, FontSizes),
            F("Graphics", "User Interface", "UIScale", "Scale", "1"),
            F("Graphics", "User Interface", "UIOpacity", "Windows Opacity", "1"),
            F("Graphics", "User Interface", "TrackingBackgroundOpacity", "Tracking background opacity", "0.9"),
            F("Graphics", "User Interface", "XPNotificationBackgroundOpacity", "XP notification background opacity", "0.3"),
            // Réglages d'Unity lui-même (pas dans UserPrefs.cs) : noms déjà lus par GameSettings.cs ; « Fullscreen mode » À vérifier.
            new("Graphics", "Unity", "Screenmanager Resolution Width", "Resolution width", GameSettingType.Int, "(selon l'écran)"),
            new("Graphics", "Unity", "Screenmanager Resolution Height", "Resolution height", GameSettingType.Int, "(selon l'écran)"),
            new("Graphics", "Unity", "Screenmanager Fullscreen mode", "Fullscreen mode", GameSettingType.Int, "(selon l'écran)"),

            // ---- Audio (menu : AudioScreen) ----
            E("Audio", "General", "AudioLocation", "Audio location", 0, AudioLocations),
            V("Audio", "Volume", "MasterVolume", "Master"),
            V("Audio", "Volume", "MusicVolume", "Music"),
            V("Audio", "Volume", "AmbienceVolume", "Ambience"),
            V("Audio", "Volume", "SfxVolume", "SFX"),
            V("Audio", "Volume", "CraftingVolume", "Crafting/Gathering"),
            V("Audio", "Volume", "UiVolume", "UI"),
            V("Audio", "Volume", "OtherPlayerVolume", "Other Player", 10),
            V("Audio", "Volume", "EnemyVolume", "Enemy", 40),

            // ---- Map (menu : MapScreen, plus le panneau d'options de la carte, MapOptions) ----
            B("Map", "Map", "LockMinimap", "Lock minimap", false),
            B("Map", "Map", "ClickToMoveOnMinimap", "Click to move on minimap", true),
            B("Map", "Map", "AnimateMapTransition", "Animate Map Transition", true),
            B("Map", "Trackers", "ShowBuildingAndDungeonTrackers", "Buildings", true),
            B("Map", "Trackers", "ShowClaimTrackers", "Claims", true),
            B("Map", "Trackers", "ShowDeployableTrackers", "Deployables", true),
            B("Map", "Trackers", "ShowEmpireTerritory", "Empires", false),
            B("Map", "Trackers", "ShowPlaceableTrackers", "Placeables", true),
            B("Map", "Trackers", "ShowTravelerTrackers", "Travelers", true),
            B("Map", "Trackers", "ShowWatchtowerTrackers", "Watchtowers", false),
            B("Map", "Trackers", "ShowWind", "Wind", false),

            // ---- Autre (divers et anciens réglages du jeu, hors des 7 catégories du menu) ----
            I("Autre", "Divers", "ActionBarIndex", "Action Bar Index", 0),
            T("Autre", "Divers", "SelectedServer", "World", ""),
            B("Autre", "Anciens", "ShowingClaimsBorders", "Showing claims borders", false),
            B("Autre", "Anciens", "FreeCamera", "Free camera", true),
            B("Autre", "Anciens", "ShowConstructionAlert", "Show construction alert", true),
        ]);
        return all;
    }
}

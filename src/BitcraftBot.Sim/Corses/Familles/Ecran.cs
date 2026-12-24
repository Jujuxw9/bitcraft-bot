namespace BitcraftBot.Sim.Corses;

// EXEMPLE de famille (à copier pour en écrire une autre). Pannes d'écran (fil « Corser les tests avec l'écran », 24/12) : SimScreen joue
// les vraies règles d'écran du bot (ScreenGate, MapOpener, MapCloser, MapKeyOwner, ActionReadiness) ; seul le jeu est simulé.
// Fréquences INVENTÉES (aucune mesurée) : réaliste et dur = scénarios « realiste » et « dur » de SimConfig ; extrême = dur × 2.
public sealed class Ecran : IFamillePannes
{
    public string Nom => "ecran";

    public string Imite => "Écran mal lu ou lu en retard, grande carte zoomée pas reconnue (essai du 24/12), texte de la carte illisible, clic au sol sans effet, caméra bouchée au premier coup, jeu ralenti, carte ouverte par surprise.";

    public string AttenduDuBot => "Ne jamais agir sur un écran douteux, refermer la carte oubliée, réessayer le tronçon ou le premier coup, et finir la nuit sans arrêt définitif.";

    public IReadOnlyList<string> Evenements => ["écran :"];

    public IReadOnlyList<string> Reprend =>
    [
        nameof(SimConfig.ScreenFaults), nameof(SimConfig.ScreenMisreadPerHour), nameof(SimConfig.ScreenMisreadMaxSeconds), nameof(SimConfig.ZoomMisreadChance),
        nameof(SimConfig.ScreenReadLagMax), nameof(SimConfig.BarUnreadableChance), nameof(SimConfig.ClickIgnoredChance), nameof(SimConfig.CameraBlockedChance),
        nameof(SimConfig.SlowGamePerHour), nameof(SimConfig.SurpriseMapPerHour),
    ];

    public SimConfig Allumer(SimConfig cfg, Profil p) => cfg with
    {
        ScreenFaults = true,
        ScreenMisreadPerHour = p.Choisir(4, 12),
        ScreenMisreadMaxSeconds = p.Choisir(12, 40),
        ZoomMisreadChance = p.Choisir(0.05, 0.2, chance: true),
        ScreenReadLagMax = p.Choisir(1, 2.5),
        BarUnreadableChance = p.Choisir(0.05, 0.15, chance: true),
        ClickIgnoredChance = p.Choisir(0.03, 0.1, chance: true),
        CameraBlockedChance = p.Choisir(0.05, 0.15, chance: true),
        SlowGamePerHour = p.Choisir(0.5, 2),
        SurpriseMapPerHour = p.Choisir(0.05, 0.3),
    };

    // Règle propre : la grande carte ne reste pas ouverte à la fin de la nuit.
    public IReadOnlyList<Regle> Regles =>
    [
        new("carte refermée", "une carte restée ouverte bloque tous les gestes suivants",
            r => r.Night.World.Screen is { MapOpen: true } ? ["grande carte encore ouverte à la fin de la nuit"] : []),
    ];
}

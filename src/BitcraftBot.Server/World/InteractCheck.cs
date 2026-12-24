namespace BitcraftBot.Server.World;

// v0.4.46 (P2, D-102) : contrôle par le serveur juste après l'appui sur M du premier coup.
// Le jeu envoie « target_update » à chaque Interact sur une entité : target_state du personnage dit donc quelle
// entité M a visée (arbre, fougère, chariot…). mounting_state dit si le personnage est monté (chariot, chèvre).
// Règle pure, sans écran ni clavier : la fenêtre lit le serveur et applique le verdict.
public enum InteractVerdict
{
    // Rien de décidé encore : la cible n'a pas changé, la fenêtre de contrôle n'est pas finie.
    Pending,

    // Le serveur dit que la cible est l'arbre visé.
    Confirmed,

    // M a visé une autre entité (nouvelle cible, différente de l'arbre).
    OtherTarget,

    // Fenêtre de contrôle finie sans cible (ou la cible d'avant n'a pas changé) : M n'a rien visé.
    NoTarget,

    // M a fait prendre ou lâcher le chariot (ou la monture) : arrêt.
    Mounted,

    // target_state n'est pas lisible (refusée par le serveur) : comportement d'avant la v0.4.46.
    Unchecked,
}

public static class InteractCheck
{
    // Fenêtre de contrôle après M. Plan du 07/12 : 300 à 500 ms. v0.4.47 : 1,5 s, car les journaux de Julien
    // montrent que la réponse du serveur à M arrive 350 à 620 ms après l'appui (500 ms aurait fait abandonner à tort).
    public static readonly TimeSpan Window = TimeSpan.FromMilliseconds(1500);

    // expected : arbre visé. before : cible lue juste avant M. now : cible lue maintenant (null = aucune).
    // targetReadable / mountingReadable : faux si la table a été refusée par le serveur.
    // windowOver : vrai quand la fenêtre de contrôle est passée.
    public static InteractVerdict Judge(ulong expected, ulong? before, ulong? now, bool targetReadable,
        ulong? mountedOn, bool mountingReadable, bool windowOver, ulong? mountedBefore = null)
    {
        // M sur le chariot du joueur = le prendre, ou le lâcher s'il le tire déjà. Toujours prioritaire.
        // v0.5.5 : tirer le chariot avant ET après M est le cas normal (Julien, 13/12).
        if (mountingReadable && (mountedOn ?? 0) != (mountedBefore ?? 0))
        {
            return InteractVerdict.Mounted;
        }
        if (!targetReadable)
        {
            return InteractVerdict.Unchecked;
        }
        if (now == expected)
        {
            return InteractVerdict.Confirmed;
        }
        if (now is { } other && other != 0 && other != before)
        {
            return InteractVerdict.OtherTarget;
        }
        return windowOver ? InteractVerdict.NoTarget : InteractVerdict.Pending;
    }

    // v0.4.47 : « M n'a rien visé » n'est retenu que si le serveur ne montre aucun effet de M : ni récolte,
    // ni marche, ni action lancée après l'appui (sentAtMs). Sinon la confirmation habituelle décide
    // (récolte confirmée, ou arrêt si M a lancé autre chose qu'une récolte).
    public static bool InteractHadEffect(string? actionType, long? actionStartMs, bool walking, long sentAtMs) =>
        walking || actionType == "Extract" || (actionType is not null && actionStartMs >= sentAtMs);

    // 23/12 : M a visé l'arbre voulu, mais aucune récolte n'est partie. Simple échec si rien d'autre n'a pu être ouvert : la cible vient
    // de devenir cet arbre, ou elle l'était déjà et l'écran lu après M est « en jeu », sans fenêtre.
    // La cible relue à la fin de l'attente doit toujours être cet arbre (au second essai, « Confirmed » peut venir d'une cible d'avant). Sinon le bot se bloque, comme avant.
    public static bool HarmlessMiss(InteractVerdict? verdict, ulong expected, ulong? before, ulong? now, bool screenClear) =>
        verdict == InteractVerdict.Confirmed && now == expected && (before != expected || screenClear);

    // 24/12 : pas de récolte, et l'écran n'est pas (ou plus) « en jeu ». Rien d'autre que l'arbre n'est visé : pas besoin de bloquer la nuit, les
    // gestes sont déjà refusés tant que l'écran n'est pas revenu. Une autre cible, apparue après M, reste un arrêt.
    public static bool WindowAfterMiss(InteractVerdict? verdict, ulong expected, ulong? before, ulong? now, bool screenClear) =>
        // Cible illisible : on ne sait pas ce que M a touché.
        verdict is not (null or InteractVerdict.Unchecked) && !screenClear && (now is null or 0 || now == expected || now == before);

    // Texte du journal pour chaque verdict qui arrête le premier coup.
    public static string Explain(InteractVerdict verdict, string treeName, string? otherName = null) => verdict switch
    {
        InteractVerdict.Mounted => "M a fait prendre ou lâcher le chariot (ou la monture) : arrêt du bot. Remets-le toi-même (le bot n'appuie jamais sur Maj + B)",
        InteractVerdict.OtherTarget => $"M a visé « {otherName ?? "une autre entité"} » au lieu de « {treeName} » (lu sur le serveur) : abandon, pas de second essai",
        InteractVerdict.NoTarget => $"M n'a visé aucune entité en {Window.TotalSeconds:0.#} s (cible inchangée sur le serveur) : abandon, pas de second essai",
        InteractVerdict.Unchecked => "cible du serveur illisible (table refusée) : contrôle après M sauté",
        _ => "",
    };
}

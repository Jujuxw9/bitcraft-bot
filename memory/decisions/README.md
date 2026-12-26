# Décisions — règles en vigueur et historique

Série réservée au **bot**. Le site des recettes a sa série `DS-NNN` : [site-recettes/decisions/](../site-recettes/decisions/README.md).
Une décision = un fichier `D-NNN-sujet.md` + une ligne dans l'historique + une ligne ici si elle crée ou change une règle. Une décision remplacée n'est jamais supprimée : son statut dit « Remplacée par D-NNN ».

## Règles en vigueur (au 2026-12-22)

### But
- Bot autonome sur le serveur officiel, compte principal (D-001, D-127).
- Boucle : sortir chariot et chèvre → couper → chariot ou sac plein → long trajet jusqu'à **Riverwood** → tout déposer au **Settlement Stash** → zone suivante, en boucle (D-002, D-128, D-136, D-137).
- Bois d'abord (écorce et troncs gardés), puis pierre, puis cueillette ; moteur générique (D-021, D-118, D-129).
- Jour et nuit, nuits entières (D-025, D-120, D-127). À terme, un seul bot avec le second bot de Julien (D-120).

### Sécurité
- Interdits non négociables : pas d'exploit, pas de modification du client, pas de lecture mémoire, pas d'injection, aucune action envoyée au serveur (`CLAUDE.md`, D-039).
- Voie hybride : le serveur est lu en lecture seule avec le jeton ; on agit au clavier et à la souris ; le serveur d'abord, l'écran en contrôle (D-039, D-044).
- Toute touche et tout clic passent par le contrôleur d'actions commun (D-045) : 20 gestes par minute au plus, 40 pendant une fuite (D-145).
- Aucune action sans preuve récente « en jeu » (repères du HUD, 4 s) ; écran inconnu, fenêtre du jeu ou chat ouvert = aucune action (D-052, D-116).
- Lecture du serveur en retard de plus de 3 s = aucune action (D-116).
- Pas de touche d'arrêt d'urgence : bouton ARRÊTER (arrête tout), souris bougée, pause 3 s quand Julien tape (D-004, D-022, D-047, D-116).
- Échap : une seule fois par attente de relance, quelle que soit la cause (déconnexion comprise, personnage revenu en jeu), après 5 min d'écran lu bloqué par une fenêtre ou un écran inconnu ; écran pas revenu en jeu (deux lectures) 15 s après = arrêt définitif (D-137, D-138, D-140).
- Voile plein écran (mort, connexion ailleurs) = arrêt ; la raison de chaque arrêt est lue sur le serveur (D-108, D-109, D-112, D-113).
- Le jeton et l'e-mail n'apparaissent jamais (journal, Git, réponse) (D-039).

### Compte et risque
- Risque de bannissement accepté par Julien ; nuits entières ; **8 h par jour, temps du bot seul**, session de 8 h au plus (D-001, D-137 ; remplace D-116 point 6 et les 6 h de D-136). Sac qui déborde : départ au dépôt dans le cycle complet ; alerte puis arrêt propre dans la récolte simple (D-136, D-137).
- Jamais deux bots en même temps ; vérifier les processus avant tout essai (D-120).
- Bot connecté **avant** le jeu, jamais après (D-039). Reconnexion automatique seulement pendant l'attente d'une relance, si le jeu est fermé ou à l'écran de connexion (D-133, D-142). Jeu planté : relancé par Steam 6 fois au plus par attente, étalées sur 1 h (D-144, 25/12). Jeu à l'accueil et personnage qui se déplace = compte joué ailleurs : arrêt définitif (D-143).
- Essais en jeu lancés par Claude : seulement quand Julien ne joue pas, toujours sous sa supervision (D-131).
- Jeu ou serveur coupé : le bot se relance **toujours**, bot reconnecté avant le jeu, attente qui s'allonge entre deux relances (D-133).
- Overlay et interface : l'essentiel seulement, technique et robuste avant l'apparence (D-133).
- Dépôt public, licence MIT : rien du dépôt privé du second bot, aucun détail de faille (D-014, D-120).

### Chariot et récolte
- Chariot toujours sorti, près de l'arbre : c'est le cas normal ; sa place à l'écran est interdite à la souris (D-124, D-128).
- Touches `-`, `=` interdites (D-086). **Maj + B permis** pour prendre ou lâcher le chariot ; **Maj + V permis** pour sortir le chariot devant les arbres et le ranger **vide** (pour marcher plus vite, et après le dépôt). État lu sur le serveur avant et après (D-132).
- Cycle : chariot et chèvre sortis devant les arbres → récolte → chariot plein conduit au stash de Riverwood → dépôt → retour (D-128, D-132, D-137). La chèvre est toujours sortie et suit ; avec elle, le chariot reste tiré pendant la coupe (touche 0, module dédié, D-137, D-139).
- Palier T2 par défaut ; nuit : T4 autour de la base, terrain plat (D-137) ; après une fuite, récupérer le chariot puis récolter ailleurs ; jamais nager avec le chariot (D-132).
- Premier coup : arbre à 4 cases au plus, souris sur le tronc calculé, contour vert, un seul M, confirmation du serveur en 1,5 s ; sinon arrêt (D-102, D-103, D-124).
- **Règle absolue : jamais un arbre planté ou fertile, seulement les arbres sauvages** (D-118, D-137) ; premiers essais longs : T1 à Safe Meadows (D-118).
- Outil de la ceinture = palier coupé ; niveau de métier exigé (D-098, D-110). Un outil de tier X a le niveau X + 1 : la hache Emarium (T3) coupe le T4 (D-135).
- Endurance : attendre, puis reprendre pour 5 coups au moins (D-028, D-110).
- Capacités auto (Let It Run, Hewing Strikes, Heavy Swings) à l'heure du serveur + 1,5 s ; jamais une touche sur une case de véhicule (D-099, D-116).
- Repas automatique Maj + E (D-042).
- Dépôt : chariot et chèvre vidés en entier ; sac vidé pile par pile, nourriture et outils gardés (D-118, D-137).

### Danger
- Le bot fuit toujours les ennemis (D-072). Fuite ratée : déconnexion par le menu (D-118).
- À terre : « Get Up », jamais « Go Home » ; récupérer le cargo et le chariot, puis partir ; arrêt après 5 morts (D-118, D-119, D-120).
- Après une fuite réussie : reprendre si l'endroit est de nouveau sûr ; durée d'attente à fixer (D-118).

### Déplacement
- Trajet simple de 30 cases au plus ; plus loin, tronçons vérifiés de 20 cases au plus (D-137) ; eau peu profonde permise ; jamais nager ni grimper (D-086, D-118).
- « Set destination » par défaut, marche visée pour les petits trajets (D-074).

### Caméra et visée
- W seul remet la caméra (rotation, hauteur, zoom) par rapport au personnage (D-057, D-104).
- Direction après une marche : goutte de la mini-carte ; avec le chariot, le calcul est pris s'il est d'accord à 4° près (D-123, D-124).
- Visée vérifiée : contour vert sous la souris, puis confirmation du serveur (D-052, D-106, D-107).
- Affichage : jeu en fenêtré sans bordure 1920×1080, même échelle d'interface, sur ce PC ; sinon le bot refuse de démarrer (D-006, D-131). Jeu en anglais, monde 1.0 (D-015).

### Versions
- C# / .NET 10, WPF, un .exe (D-009).
- Chaque version : `<Version>` dans `Directory.Build.props`, message de version, `tools/publier-version.ps1` ; .exe dans `artifacts/release`, 10 anciennes au plus dans `artifacts/old` (D-040).
- Release GitHub seulement aux grandes étapes ; **pas de Release pour la 0.5** (D-076, D-117).
- Captures d'écran en local, jamais dans Git (D-026).

### Méthode de travail
- Français partout, sauf les lignes de code (D-019). Claude code tout ; Julien ne lit pas le code (D-023).
- Un seul projet Claude pour le bot ; Claude gère GitHub (pull, commit, push) ; `ETAT.md` et `PASSATION.md` restent le point d'entrée (D-135, remplace l'alternance de D-126).
- Méthode par étape : fiche de conception (`memory/etapes/`), sans attendre un « go » à chaque étape (D-137), petits lots, relecture indépendante go / no go, tests qui rejouent le réel, essai guidé, rapport d'essai automatique, questions juste après l'action, étape finie seulement si l'essai en jeu réussit (D-134).
- Sous-agents : Sonnet pour le simple, Opus pour le délicat, jamais Fable ; session ou tâche planifiée : accord de Julien (D-125).
- Overlay F1 à F8 pour commander le bot depuis le jeu (D-091, D-092).
- Chat et recettes retirés du bot ; marché et voyageurs gardés (D-130).

### Contradictions connues (à trancher avec Julien)
- D-093 (objectif : une nuit en forêt de T2) contre D-118 (premiers essais longs en T1 à Safe Meadows). Ordre probable : T1 d'abord. **À vérifier.**

## Historique (D-001 à D-145)

| ID | Titre | Statut | Date |
|---|---|---|---|
| [D-001](D-001-orientation-a.md) | Orientation A : bot sur le serveur officiel | Validée | 2026-11-15 |
| [D-002](D-002-mvp.md) | MVP : boucle récolte → banque | Validée | 2026-11-15 |
| [D-003](D-003-niveaux-autonomie.md) | Niveaux d'autonomie N1 → N2 → N3 | Validée | 2026-11-15 |
| [D-004](D-004-securite.md) | Sécurité : 4 mécanismes d'arrêt | Validée | 2026-11-15 |
| [D-005](D-005-fenetre-supervision.md) | Fenêtre de supervision sur le 2ᵉ écran | Validée | 2026-11-15 |
| [D-006](D-006-affichage-jeu.md) | Affichage du jeu : fenêtré sans bordure 1920×1080 | Validée | 2026-11-15 |
| [D-007](D-007-vision-interface.md) | Vision de l'interface : motifs + OCR | Validée | 2026-11-15 |
| [D-008](D-008-donnees-jeu.md) | Données de jeu : base locale depuis BitCraftPublic | Validée | 2026-11-15 |
| [D-009](D-009-langage-csharp.md) | Langage : C# / .NET 10, WPF | Validée | 2026-11-15 |
| [D-010](D-010-distribution.md) | Distribution : .exe unique en GitHub Releases | Remplacée en partie par D-051 | 2026-11-15 |
| [D-011](D-011-memoire.md) | Mémoire du projet : dossier memory/ | Validée ; structure changée par D-126 et D-130 | 2026-11-15 |
| [D-012](D-012-langue.md) | Langue : doc en français, code en anglais | Remplacée par D-019 | 2026-11-15 |
| [D-013](D-013-dossier-images.md) | Dossier images : structure et nommage | Validée | 2026-11-15 |
| [D-014](D-014-repo-public.md) | Repo public, licence MIT | Validée | 2026-11-15 |
| [D-015](D-015-monde-langue-jeu.md) | Monde 1.0, jeu en anglais | Validée | 2026-11-15 |
| [D-016](D-016-depot-banque.md) | Dépôt à la Banque | Validée | 2026-11-15 |
| [D-017](D-017-recolte-generique.md) | Récolte générique | Validée | 2026-11-15 |
| [D-018](D-018-localisation-ocr-hud.md) | Localisation par OCR du HUD | Remplacée par D-048 | 2026-11-15 |
| [D-019](D-019-francais-partout.md) | Français partout, sauf le code | Validée | 2026-11-16 |
| [D-020](D-020-exe-valide-dans-repo.md) | Le .exe validé est versionné dans le repo | Remplacée par D-040 | 2026-11-16 |
| [D-021](D-021-premiere-ressource-bois.md) | Première ressource : le bois (arbres) | Validée | 2026-11-16 |
| [D-022](D-022-reglages-securite-defaut.md) | Réglages par défaut de la sécurité | Validée | 2026-11-16 |
| [D-023](D-023-autonomie-code-claude.md) | Claude code tout, Julien suit l'architecture | Validée | 2026-11-16 |
| [D-024](D-024-commandes-du-bot.md) | Commandes utilisées par le bot | Validée ; Entrée remplacée en partie par D-054 | 2026-11-16 |
| [D-025](D-025-jour-et-nuit.md) | Le bot fonctionne de jour comme de nuit | Validée | 2026-11-16 |
| [D-026](D-026-captures-en-local.md) | Captures d'écran en local, pas dans Git | Validée | 2026-11-16 |
| [D-027](D-027-ecorce-seulement.md) | MVP : écorce seulement, troncs au sol | Validée ; troncs gardés depuis D-118 | 2026-11-16 |
| [D-028](D-028-cycle-endurance.md) | Cycle d'endurance : attendre 100 % puis relancer | Validée | 2026-11-16 |
| [D-029](D-029-zone-sans-ennemis.md) | Zone de coupe : loin des ennemis, près du village | Validée | 2026-11-16 |
| [D-030](D-030-banque-et-nourriture.md) | Procédure de dépôt à la Banque et repas | Validée | 2026-11-16 |
| [D-031](D-031-fenetre-et-journaux.md) | Fenêtre du bot et journaux de session | Validée | 2026-11-16 |
| [D-032](D-032-regles-repas.md) | Règles de repas | Remplacée par D-042 | 2026-11-16 |
| [D-033](D-033-source-donnees-jeu.md) | Source des données du jeu : BitCraft_GameData | Validée | 2026-11-16 |
| [D-034](D-034-arbres-vieux-d-abord.md) | v0.3 : les vieux arbres d'abord | Validée | 2026-11-16 |
| [D-035](D-035-banc-essai-mouvements.md) | v0.2.2 : banc d'essai des mouvements humains | Terminée (retiré en v0.3.16) | 2026-11-16 |
| [D-036](D-036-choix-arbre-clic-droit.md) | Choisir un vieil arbre : viser le plus grand, cliquer, lire, annuler si besoin | Validée | 2026-11-16 |
| [D-037](D-037-mouvements-avec-intention.md) | Mouvements de souris et de caméra guidés par une intention | Validée | 2026-11-16 |
| [D-038](D-038-exploration-beta.md) | Onglet « Bêta : exploration » : règles et réglages | Validée | 2026-11-16 |
| [D-039](D-039-voie-hybride.md) | Voie hybride prioritaire : lire le serveur, agir au clavier et à la souris | Validée | 2026-11-17 |
| [D-040](D-040-dossiers-release-old.md) | Versions rangées dans artifacts/release (dernière) et artifacts/old | Validée | 2026-11-18 |
| [D-041](D-041-num5-jeu-actif.md) | Num 5 n'agit que si BitCraft est la fenêtre active | Remplacée par D-047 | 2026-11-19 |
| [D-042](D-042-repas-automatique.md) | Repas automatique avec Maj + E (faim < 30 %, plus de bonus) | Validée | 2026-11-19 |
| [D-043](D-043-onglets-par-usage.md) | Onglets regroupés par usage (Bot, Personnage, Carte, Recettes, Paramètres) | Validée | 2026-11-19 |
| [D-044](D-044-serveur-avant-ecran.md) | Le serveur d'abord, l'écran en contrôle (cible, jauge) | Validée | 2026-11-19 |
| [D-045](D-045-controleur-actions.md) | Contrôleur d'actions commun : mêmes sécurités pour toutes les touches et clics | Validée | 2026-11-19 |
| [D-046](D-046-interface-bitcraft.md) | Interface aux couleurs de BitCraft, peu de texte, adaptative | Validée | 2026-11-19 |
| [D-047](D-047-suppression-num5.md) | Plus de touche d'arrêt d'urgence (Num 5 supprimée) | Validée | 2026-11-19 |
| [D-048](D-048-ecran-cible-seulement.md) | L'écran ne lit plus que la cible sélectionnée | Validée | 2026-11-19 |
| [D-049](D-049-recolte-auto-choix.md) | Récolte auto : arbres d'abord, vieux arbres, caméra W (Q/D avec précaution), clics de Julien comme indices | Validée | 2026-11-19 |
| [D-050](D-050-camera-reponses-q024.md) | Caméra : bouton du milieu tourne la vue, W revient en 3 s et remet le zoom | Validée ; point 2 remplacé par D-053 | 2026-11-22 |
| [D-051](D-051-jamais-de-release-github.md) | Jamais de Release ni de tag GitHub : .exe local seulement | Remplacée par D-076 | 2026-11-22 |
| [D-052](D-052-visee-verifiee-fenetres.md) | Visée vérifiée (cône de la mini-carte, contour vert, serveur) et détection des fenêtres du jeu avant toute action | Validée | 2026-11-22 |
| [D-053](D-053-attente-apres-w-1s.md) | Après W, la caméra revient en 1 s (et pas 3 s) | Validée | 2026-11-23 |
| [D-054](D-054-chat-gpt-reponses.md) | Module « @GPT » : Entrée permise pour répondre dans le chat Région, déclencheur « @GPT » en majuscules, 1 réponse par minute (la plus récente), phrases toutes faites sans clé API | Validée ; retrait décidé par D-118 | 2026-11-23 |
| [D-055](D-055-chat-gpt-suite.md) | Module « @GPT » : clavier pendant la récolte, chat refermé, pas de mention « bot », Haiku plus tard | Validée | 2026-11-23 |
| [D-056](D-056-v045-chat-reel-camera.md) | v0.4.5 : réponses « @GPT » envoyées pour de vrai, caméra adoucie coupée, molette après W (quand le bot fera W), exploration en v0.5 | Validée | 2026-11-23 |
| [D-057](D-057-w-camera-canal-region-auto.md) | W remet une caméra fixe par rapport au personnage ; chat passé automatiquement sur Région au lancement du jeu | Validée | 2026-11-23 |
| [D-058](D-058-v047-chat-canaux-commandes.md) | v0.4.7 : « @gpt » et « @chatgpt », réponse dans le canal du message par les commandes du jeu (/s, /y, /lfg, /t), 40 phrases, smiley 30 %, frappe humaine, minuteur | Validée | 2026-11-23 |
| [D-059](D-059-v048-chat-frappe-verifiee-themes-fautes.md) | v0.4.8 : chat vérifié avant chaque lettre, clic de Julien = arrêt, 2 s après un retour dans le jeu ; réponses par thème (base de phrases fr/en) ; faute volontaire 5 % | Validée | 2026-11-24 |
| [D-060](D-060-v049-chat-langue-style-correction-bots-fichiers.md) | v0.4.9 : langue du message, style relâché, faute corrigée « *mot », autres bots ignorés, phrases modifiables dans « phrases-chat » | Validée | 2026-11-24 |
| [D-061](D-061-v0410-chat-plafonds-pause-amis-infos-onglet.md) | v0.4.10 : plafonds, pause quand Julien écrit, amis et liste noire, ton selon canal et heure, infos du jeu, onglet CHAT | Validée | 2026-11-24 |
| [D-062](D-062-v0412-recettes-simples-voyageurs-listes.md) | v0.4.12 : recettes simples sans paquets, plan d'actions, voyageurs en trois listes, interrupteurs | Validée | 2026-11-24 |
| [D-063](D-063-v0413-ecran-epure-recettes-images-claims.md) | v0.4.13 : écrans épurés, arbre de recettes en rectangles, images en local, overlay déplacé, colonies lues | Validée | 2026-11-24 |
| [D-064](D-064-plan-lots-v0414-v0416-site-recettes.md) | Plan : v0.4.14 fenêtre, v0.4.15 archive du chat, v0.4.16 capacités ; overlay sans touche ; site des recettes sur Unraid, même dépôt | Validée | 2026-11-25 |
| [D-065](D-065-v0414-fenetre-barres-parametres-overlay.md) | v0.4.14 : barres animées, PERSONNAGE (Où au survol), curseur main, filtre par palier, PARAMÈTRES refait, overlay en bas, touche tenue | Validée | 2026-11-25 |
| [D-066](D-066-v0415-demarrage-sequence-voyageurs-personnage.md) | v0.4.15 : démarrage en séquence (serveur → écran → jeu par Steam), voyageurs, personnage, overlay ; suite en tâches planifiées | Validée | 2026-11-26 |
| [D-067](D-067-taches-planifiees.md) | Quatre tâches planifiées le 26/11 (03:30 v0.4.16, 08:45 v0.4.17, 13:15 v0.4.18, 14:00 T-04 vérification de la mémoire), sessions indépendantes, règles dans `taches-planifiees/` | Validée | 2026-11-26 |
| [D-068](D-068-v0416-archive-chat.md) | v0.4.16 : archive du chat en local (SQLite à côté du .exe), messages privés lus à la découverte, onglet CHAT avec tableau, recherche, filtre | Validée | 2026-11-26 |
| [D-069](D-069-v0417-capacites-auto.md) | v0.4.17 : capacités automatiques de la barre d'action pendant les récoltes (métier déduit des bonus, réserve d'endurance 30 %, une touche / 2 s, interrupteur par capacité) | Validée | 2026-11-26 |
| [D-070](D-070-v0418-carte-fond-filtres.md) | v0.4.18 : onglet CARTE refait (fond de carte lu sur le serveur : biomes, relief, eau, zones découvertes ; filtres en pastilles par catégorie et tier, retenus) | Validée | 2026-11-26 |
| [D-071](D-071-v0419-requetes-par-morceau.md) | v0.4.19 : ressources demandées par morceau de carte (nouvelle limite du serveur), repli qui ne retire que la partie en trop | Validée | 2026-11-26 |
| [D-072](D-072-reponses-consignes-sessions-ennemis.md) | Consignes dans un onglet Exploration, sessions aléatoires de 30 min à 4 h, le bot fuit toujours les ennemis | Validée | 2026-11-26 |
| [D-073](D-073-v0420-retours-v0419.md) | v0.4.20 : fond de carte en hexagones, pierre et minerai séparés, tiers d’une couleur, boutons retirés, images agrandies, chat en direct (récent en bas), activité sans clignotement | Validée | 2026-11-26 |
| [D-074](D-074-deplacements-set-destination.md) | Déplacements : « Set destination » par défaut, marche visée pour les petits trajets | Validée | 2026-11-26 |
| [D-075](D-075-v0421-zone-25-release.md) | v0.4.21 : zone lue et carte à 25 cases, boutons de tier T1 à T5, Release GitHub de la v0.4.21 (exception à D-051) | Validée | 2026-11-26 |
| [D-076](D-076-releases-aux-grandes-etapes.md) | Releases GitHub aux grandes étapes seulement (une par palier : 0.4 faite, prochaine en 0.5.x) ; remplace D-051 | Validée | 2026-11-26 |
| [D-077](D-077-site-recettes-proposition.md) | Site des recettes : proposition validée (session « site des recettes ») | Validée | 2026-11-26 |
| [D-078](D-078-v0422-carte-memoire-craft-ram.md) | v0.4.22 : carte à 30 cases, un cercle, zoom, mémoire de la carte ; vraie progression des fabrications ; ceinture en vignettes ; seuils RAM 1000 / 1600 Mo | Validée | 2026-11-26 |
| [D-079](D-079-v0423-carte-recherche-ceinture-overlay.md) | v0.4.23 : zoom 10 à 100 cases (+ et − remis), carte coupée au cadre, vraies proportions des hexagones, zones découvertes gardées ; ressource recherchée ; ceinture réparée ; overlay CPU / RAM | Validée | 2026-11-26 |
| [D-080](D-080-v0424-reprise-recoltes.md) | v0.4.24 : reprise automatique des récoltes (Tab vérifié par le serveur, puis M) ; ceinture en bandeau, banque plus grande | Validée | 2026-11-26 |
| [D-081](D-081-taches-nuit-2026-11-27.md) | Tâches planifiées de la nuit du 27/11 (T-05 à T-16, 01:00 à 12:00), quota, bilan unique, essai en jeu T-11, sécurité en jeu, mémoire des ressources 72 h | Validée | 2026-11-27 |
| [D-082](D-082-v0425-reprise-souris-overlay.md) | v0.4.25 : reprise des récoltes à la souris (point du clic de Julien, plus de Tab), compteur d'échecs remis à zéro, overlay plus étroit | Validée | 2026-11-27 |
| [D-083](D-083-v0426-onglet-recettes-retire.md) | v0.4.26 : onglet Recettes retiré (site à part) ; livre des recettes, planificateur, images, données du jeu gardés (Personnage, barre de fabrication, Voyageurs) | Validée | 2026-11-27 |
| [D-084](D-084-v0427-carte-donnees.md) | v0.4.27 : carte, données : zoom jusqu’à 200, morceaux découverts à 230 cases, ressources vues gardées 72 h sur le disque, terrain gardé pas redemandé (sauf 3 × 3), zones inconnues gris-bleu ; cause des zones noires | Validée | 2026-11-27 |
| [D-085](D-085-v0428-carte-affichage.md) | v0.4.28 : carte, affichage : carte carrée sur toute la hauteur (≤ 69 % de la largeur), tableau à 6 colonnes, fond calculé point par point en arrière-plan (200 cases sans gel), points plus petits au dézoom, clic droit préparé | Validée | 2026-11-27 |
| [D-086](D-086-v0429-se-deplacer-ici.md) | v0.4.29 : « Se déplacer ici » (clic droit sur la carte du bot, Set destination visé par la barre de la carte, 30 cases, sans escalade ni nage) ; touches chariot / bateau / Maj + V / Maj + B interdites ; Sprint et fuite ; Get Up seulement ; modes d’essai | Validée | 2026-11-27 |
| [D-087](D-087-v0430-corrections-deplacement.md) | v0.4.30 : « Se déplacer ici » corrigé après relecture : attente du retour sur le jeu (Alt + Tab, 20 s), carte lente mieux attendue, touche de la carte jamais rappuyée pour rien ; clics de démarrage pas codés (Q-028) | Validée | 2026-11-27 |
| [D-088](D-088-v0431-petits-defauts.md) | v0.4.31 : cible de nouveau lue (panneau sombre du jeu depuis le 23/11), barre de fabrication jusqu’à 100 %, conseil `[Conseil]` en fin de pêche / minage sans capacités | Validée | 2026-11-27 |
| [D-089](D-089-v0432-recolter-ressource.md) | v0.4.32 : « Aller à cette ressource » / « Récolter jusqu’à épuisement » (carte, tableau, bouton « Y aller… ») ; case voisine à 2 cases ; premier coup laissé à Julien, puis reprise des récoltes jusqu’à épuisement ; fuite si la vie baisse | Validée | 2026-11-27 |
| [D-090](D-090-site-recettes-ameliorations.md) | Site des recettes : améliorations retenues (copier la liste, lien à partager, ordre par machine, projet à plusieurs objets, accueil « récents ») ; outil du tier d'avant refusé | Validée | 2026-11-28 |
| [D-091](D-091-recadrage-taches-overlay.md) | Recadrage : bot par tâches commandé depuis l'overlay (F1 à F8, F1 = menu), fenêtre bot pour regarder ; « Récolter du bois » par palier, arrêt après un arbre ; onglet CHAT retiré (archive gardée) ; touche de la carte « , » AZERTY (0x32, v0.4.34) | Validée | 2026-11-28 |
| [D-092](D-092-touches-overlay-choix-par-defaut.md) | Overlay v0.4.37 : choix par défaut (F5 retour, F6 palier, F7 pause / reprise ; touches prises seulement jeu devant ; F8 bloque jusqu'à F7 ; premier coup toujours par Julien ; mesure hors limite par minute ; zoom ≥ 0,05) | Validée (à confirmer à l'essai) | 2026-11-28 |
| [D-093](D-093-premier-coup-par-le-bot.md) | Premier coup donné par le bot (survol du côté de l'arbre, contour vert, M, confirmation serveur) ; objectif : une nuit en forêt de T2, « Récolter la zone » à venir | Validée | 2026-11-28 |
| [D-094](D-094-camera-sequence-s-z-w.md) | Caméra remise par S, Z, W (deux fois) avant toute recherche à l'écran (le cône ne suit pas W seul) ; petit pas Q / D / S + W pour tourner vers l'arbre ; cône lu en forêt sombre ; reprise bloquée = nouvelle recherche (séquence remplacée par W seul, D-104) | Validée | 2026-11-28 |
| [D-095](D-095-fin-de-zone-deco-du-jeu.md) | Fin de « Récolter la zone » (10 arbres, 4 h ou inventaire plein) : déconnexion du jeu par son menu ; arbre voisin du même palier accepté | Remplacée par D-132 | 2026-11-28 |
| [D-096](D-096-arbres-jeunes-et-murs-chariot.md) | Tâches de bois : jeunes et mûrs (mûrs préférés), arbre à 10 cases ou moins sans trajet, recherche sur tout l'écran, attente de la limite d'actions, arrêt si M lance autre chose ; chariot et chèvre dans le bilan des objets | Validée | 2026-11-29 |
| [D-097](D-097-premier-coup-prudent.md) | Premier coup prudent : survol sans appuyer, contour choisi d'après les objets du serveur, jamais du côté du chariot (toujours sorti), une seule tentative puis arrêt, pas de M si caméra illisible | Validée | 2026-12-02 |
| [D-098](D-098-outils-rayon-memoire-overlay.md) | La ceinture d'outils décide (outil de niveau N = T1 à TN), carte filtrée, rayon de 40 cases, ressources gardées 30 jours, overlay à 4 pages (Journal lisible, Système rempli), couleur par palier, premier coup vers les arbres devant la caméra | Validée | 2026-12-02 |
| [D-099](D-099-capacites-a-part-marche.md) | Capacités auto à part (un blocage du bot ne les arrête plus), seulement Let It Run, Hewing Strikes, Heavy Swings ; onglet Marché (R18) ; vignettes ; recherche du centre vers les bords ; @GPT coupé au démarrage | Validée | 2026-12-02 |
| [D-100](D-100-carte-couleurs-officielles.md) | Carte du bot aux couleurs officielles des biomes (19 couleurs, eau `#2F374D`, relief comme le jeu) ; proposition P16 | Validée | 2026-12-06 |
| [D-101](D-101-architecture-apres-taches-0712.md) | Tâches du 07/12 telles quelles ; ensuite visée calculée (prototype), moteur à part, jumeau du serveur, puis « Récolter la zone » | Validée | 2026-12-06 |
| [D-102](D-102-controle-serveur-apres-m.md) | Premier coup contrôlé par le serveur après M (P2) : cible lue dans les 500 ms (autre objet = arrêt, rien = abandon), personnage monté = arrêt, jamais Maj + B (fenêtre portée à 1,5 s par D-103) | Validée | 2026-12-07 |
| [D-103](D-103-fenetre-controle-apres-m.md) | Contrôle après M : fenêtre de 1,5 s (serveur mesuré à 0,35–0,62 s) ; « rien visé » seulement sans aucun effet de M | Validée | 2026-12-07 |
| [D-104](D-104-camera-w-seul-inactivite.md) | Caméra remise par W seul (plus de S, Z) et direction prise dans celle du personnage (dernier déplacement) ; alerte d'inactivité à 25 min (P4, P7) | Validée | 2026-12-07 |
| [D-105](D-105-direction-personnage-prudente.md) | Direction du personnage : action nouvelle = début différent (plus d'horloge), récolte en fin de marche vue ; saut > 20 cases = téléportation, direction inconnue | Validée | 2026-12-07 |
| [D-106](D-106-premier-coup-taches-vertes.md) | Premier coup : taches vertes séparées (seule celle sous la souris), rouge/orange/bleu refusés, petite tache = fougère, bas du tronc visé, deux images d'accord | Validée | 2026-12-07 |
| [D-107](D-107-miette-verte-ignoree.md) | Premier coup : miette verte (< 30 pixels) ignorée sous la souris, la tache qui entoure la souris d'abord (vérif de la ligne 5) | Validée | 2026-12-07 |
| [D-108](D-108-raison-des-arrets-serveur.md) | Raison de chaque arrêt lue sur le serveur : messages du jeu traduits (sans arrêt), déconnexion, mort, déplacement = arrêt ; tables retirées en premier si refusées | Validée | 2026-12-07 |
| [D-109](D-109-verif-raison-des-arrets.md) | Vérification de la ligne 7 : événement reçu juste avant la coupure du serveur = arrêt quand même ; « permission » avant « outil » dans les traductions | Validée | 2026-12-07 |
| [D-110](D-110-metier-endurance-repousse.md) | P6 + P10 + P14 : niveau de métier et bonus exigés dans le filtre ; reprise après l'endurance pour 5 coups au moins ; arbres qui repoussent sur place gardés sur la carte | Validée | 2026-12-07 |
| [D-111](D-111-coordonnees-couleurs-carte.md) | P9 + P17 + P18 + D-100 : coordonnées N/E avec la formule exacte du jeu ; couleurs officielles du panneau de la cible et de la carte ; barre de la grande carte = coordonnées et région sous la souris ; touche de la carte « , » confirmée | Validée | 2026-12-07 |
| [D-112](D-112-fenetres-voile-lumiere.md) | P12 + P13 : voile plein écran du jeu (mort, connexion ailleurs) = arrêt du bot ; fenêtres vérifiées par leur largeur, thème sombre vu aussi ; heure du jeu et forêts sombres dans le journal (aucun seuil changé) | Validée | 2026-12-07 |
| [D-113](D-113-verif-voile-goutte-bleue.md) | Vérification de la ligne 13 : goutte bleue de la mini-carte testée avant le voile, une nuit sombre n'est plus prise pour le voile | Validée | 2026-12-07 |
| [D-114](D-114-donnees-du-serveur.md) | P8 : lecture des tables `*_desc` du serveur préparée (comparaison avec BitCraft_GameData, serveur d'abord, communautaire en secours), pas encore branchée ; P15 non fait | Validée | 2026-12-07 |
| [D-115](D-115-reponses-julien-p8-p15.md) | Réponses de Julien au bilan du 07/12 ; P8 branché (comparaison au journal, communautaire gardé pour décider) ; P15 fait (morceaux entiers, requêtes du jeu) ; arbre voisin noté ; téléportation sans alerte au repos | Validée | 2026-12-07 |
| [D-116](D-116-v050-socle-sur.md) | v0.5.0 : réponses A à F du recadrage ; écran prouvé par le HUD et écrans appris ; barre relue en continu ; heure du serveur ; 2 h par session, 8 h par jour ; points calculés sur les arbres | Validée ; point A annulé par D-120, point 6 changé par D-127 | 2026-12-12 |
| [D-117](D-117-cap-depuis-les-poignees.md) | v0.5.1 : avec le chariot, direction prise depuis les poignées pendant une coupe ; dernier pas lu dans chaque message ; pas de Release GitHub pour la 0.5 | Validée | 2026-12-12 |
| [D-118](D-118-reponses-julien-18-questions.md) | Réponses aux 18 questions : troncs gardés, jamais « Go Home », reprise après une fuite si l'endroit est sûr, cargo récupéré après « Get Up », clics de démarrage en option, « @GPT » retiré | Validée ; point 2 changé par D-128 | 2026-12-12 |
| [D-119](D-119-v052-entree-dans-le-jeu.md) | v0.5.2 : le bot entre seul dans le jeu qu'il a lancé ; « @GPT » retiré ; à terre : récupérer le chariot et fuir, arrêt après 5 morts | Validée | 2026-12-12 |
| [D-120](D-120-deux-bots-et-nuits.md) | Jamais deux bots en même temps ; nuits entières voulues ; reprise du chariot permise après une mort ; à terme un seul bot | Validée ; complétée par D-127 | 2026-12-12 |
| [D-121](D-121-v053-entree-simple-direction-reglages.md) | v0.5.3 : entrée dans le jeu sans attente de couleur ; direction pendant une coupe corrigée (distance hexagonale) ; tous les réglages du jeu notés à chaque lancement | Validée | 2026-12-13 |
| [D-122](D-122-sous-agents-sonnet.md) | Sous-agents permis sans demander, toujours Sonnet, jamais Opus ; sessions et tâches planifiées : accord de Julien | Remplacée par D-125 | 2026-12-13 |
| [D-123](D-123-v054-direction-goutte.md) | v0.5.4 : après une marche, direction lue sur la goutte de la mini-carte ; souris et entrée dans le jeu plus rapides | Validée | 2026-12-13 |
| [D-124](D-124-v055-premier-coup-calcule.md) | v0.5.5 : premier coup de hache calculé (tronc, contour vert, un seul M, serveur) ; chariot toujours là = cas normal, sa place à l'écran est interdite à la souris | Validée | 2026-12-13 |
| [D-125](D-125-sous-agents-opus-ou-sonnet.md) | Sous-agents : Opus ou Sonnet, jamais Fable ; sessions et tâches planifiées : accord de Julien ; remplace D-122 | Validée | 2026-12-14 |
| [D-126](D-126-deux-assistants-en-alternance.md) | Deux assistants en alternance : Fable maître, Opus suit ; ETAT.md et PASSATION.md ; pull avant de travailler et de pousser | Remplacée en partie par D-135 | 2026-12-14 |
| [D-127](D-127-nuits-entieres-risque-accepte.md) | Nuits entières sur le compte principal, limites 2 h / 8 h à retirer, tous les risques acceptés | Validée | 2026-12-14 |
| [D-128](D-128-cycle-chariot-banque.md) | Cycle : chariot toujours sorti ; plein → conduit à la banque de Snowrest, dépôt, retour | Validée ; point 3 changé par D-136 | 2026-12-14 |
| [D-129](D-129-bois-puis-pierre-puis-cueillette.md) | Bois d'abord, puis pierre, puis cueillette ; moteur générique dès le départ | Validée | 2026-12-14 |
| [D-130](D-130-menage-chat-recettes-memoire.md) | Ménage : chat et recettes retirés du bot, marché et voyageurs gardés, mémoire allégée | Validée | 2026-12-14 |
| [D-131](D-131-essais-en-jeu-relance-affichage.md) | Essais en jeu par Claude sous supervision ; jeu relancé une fois ; affichage 1920×1080 imposé | Validée | 2026-12-14 |
| [D-132](D-132-chariot-maj-b-palier-fuite.md) | Maj + B (prendre, lâcher) et Maj + V (sortir, ranger vide) permis ; palier T2 ; D-095 retirée ; après une fuite, récolter ailleurs ; jamais nager avec le chariot | Validée | 2026-12-14 |
| [D-133](D-133-relance-toujours-overlay-simple.md) | Relance après chaque coupure (bot avant le jeu) ; overlay réduit à l'essentiel ; réglages du jeu (Q-033 close) | Validée | 2026-12-14 |
| [D-134](D-134-methode-du-second-bot.md) | Méthode reprise du second bot : fiche de conception validée avant le code, petits lots, relecture indépendante, tests qui rejouent le réel, simulateur, essai guidé, rapport automatique | Validée | 2026-12-18 |
| [D-135](D-135-projet-claude-github-hache.md) | Un seul projet Claude pour le bot, GitHub géré par Claude ; outil de tier X = niveau X + 1 (hache Emarium T3 coupe le T4) ; remplace en partie D-126 | Validée | 2026-12-18 |
| [D-136](D-136-sac-plein-arret-session-6h-depot-riverwood.md) | Sac qui déborde : alerte et arrêt ; session de 6 h ; dépôt à Riverwood (change D-128 point 3 et D-116 point 6) | Validée | 2026-12-20 |
| [D-137](D-137-cycle-complet-stash-8h-bot.md) | Cycle complet : dépôt au Settlement Stash, chèvre, 8 h pour le bot seul, arbres plantés interdits, une Échap | Validée | 2026-12-21 |
| [D-138](D-138-echap-une-fois-relance.md) | Échap une seule fois pendant l'attente d'une relance pour fenêtre inconnue | Validée | 2026-12-22 |
| [D-139](D-139-chevre-toujours-sortie.md) | Chèvre toujours sortie et qui suit ; chariot tiré pendant la coupe, lâché seulement au stash | Validée | 2026-12-23 |
| [D-140](D-140-echap-apres-deconnexion.md) | Échap une fois aussi après une déconnexion du jeu, mêmes conditions que D-138 | Validée | 2026-12-24 |
| [D-141](D-141-lancement-rapide.md) | Lancement plus rapide (écran lu toutes les 250 ms jusqu'en jeu) et option « Démarrer tout seul », éteinte par défaut | Validée | 2026-12-24 |
| [D-142](D-142-reprise-apres-maintenance.md) | Reprise seule après une maintenance : voile « Signed out », lecteur reconnecté avant le jeu, mort pendant l'attente | Choix de Claude, à confirmer | 2026-12-24 |
| [D-143](D-143-reprise-plus-courte-et-fenetres.md) | Compte joué ailleurs = arrêt, « Logout » du menu si le jeu revient avant le bot, annonces du serveur, croix avant Échap | Choix de Claude, à confirmer | 2026-12-24 |
| [D-144](D-144-jeu-plante.md) | Jeu planté : cause relançable, Steam 6 fois au plus par attente (0, 5, 10, 20, 35, 60 min ; 3 avant le 25/12), gardien qui suit le jeu relancé | Choix de Claude, à confirmer | 2026-12-24 |
| [D-145](D-145-gestes-pendant-fuite.md) | 40 gestes par minute pendant une fuite, 20 le reste du temps | Validée | 2026-12-26 |

## Gabarit

```markdown
# D-NNN — Titre

- **Statut** : Validée | Proposée | Remplacée par D-NNN
- **Date** : AAAA-MM-JJ
- **Validée par** : Julien
- **Liens** : Q-NNN, D-NNN

## Contexte
## Décision
## Alternatives écartées
## Conséquences
```

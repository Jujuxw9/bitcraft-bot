# Nuit du 11 au 12/12/2026 : analyse profonde du client BitCraft, puis recadrage

Demandé par Julien le 11/12 à 18 h 30 : « une analyse du client, mais profonde… je veux que tu saches exactement comment ça fonctionne… utiliser toutes les infos possibles du client pour faire un bot BitCraft 100 % complet et fiable… recadre le projet : architecture, choix importants ». Sous-agents autorisés par Julien pour ce travail.

13 tâches planifiées (Opus 5.5), une par heure de 19 h 30 à 07 h 30, **sans Julien**. Les 12 premières écrivent une **fiche de connaissance** chacune ; la 13e écrit le **recadrage** (vision, architecture, feuille de route) à valider par Julien.

L'analyse du 06/12 (`memory/technique/jeu-open-source/`) était un **survol**. Cette fois : **lire en entier** le code de chaque sujet, sortir les **formules, constantes, conditions et ordres exacts**, avec le fichier et la ligne. But : que le bot puisse **prévoir** le jeu au lieu de le deviner.

## Tableau d'avancement (chaque tâche met sa ligne à jour)

| # | Heure | Sujet | Fiche | Statut |
|---|---|---|---|---|
| 1 | 19:30 | Boucle du client : connexion, caches, tables → entités → affichage ; **carte complète « table → qui la lit, pour quoi »** | `01-boucle-et-tables.md` | Fait (commit 254919e) |
| 2 | 20:30 | Joueur local : toutes les actions du client (file d'actions, start/action/annulation), validations côté client, délais ; `BotClient` comme modèle de joueur automatique | `02-actions-du-joueur.md` | Fait (commit 1769c05) |
| 3 | 21:30 | Capacités et interactions : les 91 classes `Abilities`, ce que font clic gauche, clic droit, Interact sur **chaque** type d'objet, priorités, curseurs, contours | `03-interactions.md` | Fait (commit 1858bd8) |
| 4 | 22:30 | **Caméra et projection monde → écran** : formule exacte, lissage, collisions, hauteur du sol, taille et position des colliders des arbres, orientation (`direction_index`), mini-carte | `04-camera-et-projection.md` | Fait (commit 61f2cb4) |
| 5 | 23:30 | Déplacement : recherche de chemin, segments, vitesses, escalade, eau, obstacles, véhicules, monter/descendre, validation du serveur | `05-deplacement.md` | Fait (commit 2428e28) |
| 6 | 00:30 | Récolte complète : toutes les recettes d'extraction, formules (durée, dégâts, endurance, régénération, XP, usure de l'outil, bonus), butin, inventaire plein, sol | `06-recolte-et-formules.md` | Fait (commit 979b345) |
| 7 | 01:30 | Inventaires et lieux : sac, ceinture, cargo, chariot, **banque** (dépôt pas à pas), coffres, artisanat, bâtiments, marché, colonies | `07-inventaires-banque-batiments.md` | Fait (commit 08b2a58) |
| 8 | 02:30 | **Carte de l'écran** en 1920 × 1080, thème sombre : position, taille, couleur et texte de chaque élément du HUD et des fenêtres, comment détecter chaque état | `08-carte-de-l-ecran.md` | Fait (commit 7ac565e) |
| 9 | 03:30 | Danger : ennemis (agressivité, rayon, poursuite), combat, mort, Knocked Out, Get Up / Go Home, sécurité du joueur | `09-danger-et-mort.md` | Fait (commit a07c6e7) |
| 10 | 04:30 | Monde : terrain (format des chunks, hauteurs, eau, biomes), apparition et repousse des ressources, jour/nuit, fichiers de carte, coordonnées | `10-monde.md` | Fait (commit a0a5c94) |
| 11 | 05:30 | Serveur : **toutes** les vérifications et traces (compteurs de fautes, cadence, inactivité, signalements, journaux de session) → comment rester sûr | `11-regles-du-serveur.md` | Fait (commit 63992f2) |
| 12 | 06:30 | Contrôle croisé : relire les fiches 1 à 11, combler les trous, contradictions, « À vérifier » restants, index | `12-controle.md` | Fait (commit 4f50a9a) |
| 13 | 07:30 | **Recadrage** pour Julien : vision, architecture cible, choix importants, feuille de route, ce qu'on jette, questions | `13-recadrage.md` | Fait (commit 05f3aef) |

Statuts : « À faire », « En cours (HH:MM) », « Fait (commit xxxxxxx) », « Bloqué : raison ».

## Quelle ligne faire
- Chaque tâche fait **la première ligne « À faire »**, en sautant la ligne 13. La tâche de 07 h 30 fait toujours la ligne 13 (si des lignes restent « À faire », elle le dit et fait le recadrage avec ce qui existe).
- Une tâche qui n'a pas tourné (PC éteint, quota) est rattrapée par la suivante.

## Règles communes

### Au début
1. `cd C:\Users\throj\Desktop\bitcraft-bot`, `git pull --rebase --autostash`. Ignorer « [SYNC PC-PERSO] » et les commits « [PERSO JULIEN] » (autre projet).
2. Lire `CLAUDE.md`, ce plan en entier, `memory/echanges/resume-global.md`, `memory/technique/jeu-open-source/README.md` et `resume-technique.md` (ce qu'on sait déjà), les fiches déjà écrites dans `memory/technique/client-profond/`, et le fichier de l'analyse du 06/12 qui touche ton sujet.
3. **Verrou** `artifacts/taches-2026-12-11.lock` (hors Git) : absent ou plus vieux que 60 min → l'écrire (heure + ligne) ; présent et récent → regarder toutes les 2 min, 15 min au plus, puis « reportée : verrou » et arrêt. Le supprimer à la fin, même en cas d'échec.
4. Ligne du tableau à « En cours (HH:MM) », commit + push.

### Pendant
- **Lecture seule** du code du jeu (`references/BitCraftPublic-complet/`, clone local) et du bot (`src/`). **Aucun changement dans `src/`**, aucun build, aucun .exe. On n'écrit que dans `memory/`.
- **Sous-agents permis** (accord de Julien du 11/12) : jusqu'à **4 sous-agents Sonnet** par tâche, pour lire en parallèle des parties du sujet. Leur donner des consignes précises (fichiers, questions, format), puis **contrôler** leurs résultats dans le code avant de les écrire. Aucune autre session.
- **Profondeur** : lire **en entier** les fichiers clés du sujet (pas de survol). Pour chaque mécanisme : condition, ordre des étapes, formule, constante (valeur), fichier:ligne. Les valeurs des données (`StaticData/ScriptableObjects/`) et des prefabs se lisent pour en tirer des chiffres ; ne pas les recopier en entier.
- **Toujours relier au bot** : pour chaque point, dire ce que le bot fait aujourd'hui (`src/`, `memory/technique/architecture*.md`) et ce qu'il devrait faire.
- **Aucune question** : personne ne répond. Au moindre doute, noter « À vérifier » et la question pour Julien en fin de fiche.
- **Jamais bloqué** : commande longue en arrière-plan ; étape qui échoue deux fois = notée et sautée. Durée : **55 min au plus**.
- **Jeu et bot jamais lancés**, aucun programme fermé, rien ne se connecte aux serveurs du jeu.
- **Limites qui restent** (Julien a dit « au diable les règles » ; ces limites-là restent, car elles exposent son compte à un bannissement et ne sont pas utiles : le code ouvert donne déjà tout) : pas de modification du client, pas de lecture de la mémoire du jeu, pas d'injection, aucun reducer envoyé au serveur officiel, jamais le jeton ni l'e-mail de Julien (ne pas lire la clé de registre du jeu). Une faille trouvée n'est ni décrite ni utilisée : une ligne « faille possible, thème : X ».
- Rien de `references/BitCraftPublic-complet/` dans Git (assets non libres) ; citer des noms et des valeurs, pas des fichiers entiers.
- Faits connus de Julien : jeu en anglais, 1920 × 1080 fenêtré sans bordure, AZERTY, thème **sombre**, mini-carte **verrouillée au nord**, mode de contrôle **par défaut** (ZQSD tourne la caméra, W recentre, clic gauche = aller, clic droit = cibler + aller + interagir), Interact = **M** AZERTY, carte = **« , »** AZERTY, cases 11 et 12 de la barre = radeau et chariot (interdites), **machette dans la ceinture** (fougères vertes), **chariot toujours sorti**, Foresterie ≈ 57.
- Français partout sauf les noms de code.

### Format d'une fiche (`memory/technique/client-profond/NN-sujet.md`)
1. **Résumé** (15 lignes au plus, mots simples).
2. **Ce que fait le jeu**, section par mécanisme : étapes, formules, constantes, fichier:ligne.
3. **Ce que le bot fait aujourd'hui** et **ce qu'il devrait faire** (tableau).
4. **Données à lire** (tables, colonnes) et **ce que l'écran doit confirmer**.
5. **À vérifier** en jeu ; **questions pour Julien** ; faille éventuelle (une ligne, sans détail).
- Pas de limite de 300 lignes pour ces fiches (Julien, 11/12) ; découper en `-suite.md` au-delà de 500 lignes.

### Toujours, à la fin
1. Fiche écrite ; ligne dans `memory/technique/client-profond/README.md` (index) ; ligne du tableau « Fait (commit xxxxxxx) » ou « Bloqué : raison ».
2. Résumé court de la tâche dans ce dossier : `TNN-HHhMM-sujet.md` (fait, pas fait, questions, consignes pour la suite, quota lu par `mcp__ccd_session_mgmt__get_usage` si l'outil existe), cité dans `README.md` de ce dossier.
3. `tools/agent-memoire/verifier-memoire.ps1` : 0 erreur.
4. `git status` avant `git add` ; ne commiter que tes fichiers (jamais `.claude/`, `website-recipes/`, `memory/site-recettes/`, `references/BitCraftPublic-complet/`). Commit en français préfixé « 11/12 ligne N : », terminé par `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. `git pull --rebase --autostash`, `git push`.
5. Supprimer le verrou. Réponse finale : 3 lignes.

## Fiches des sujets (points obligatoires)

### 1. Boucle et tables
- `GameInitializer`, `SpacetimeService`, `SubscriptionQueries`, `VisibleEntityManager`, tout `StateRendering/` (13 000 lignes), gestionnaires d'entités.
- **Tableau de toutes les tables lues par le client** : table → fichiers qui la lisent → usage (affichage, logique, son…) → requête d'abonnement. Les tables publiques non lues par le bot et utiles en premier.
- Ordre d'arrivée des mises à jour, événements (`OnInsert/OnUpdate/OnDelete`), tables d'événements (`*_event`) : durée de vie, filtrage.
- Coût : nombre de lignes par chunk (mesuré dans les journaux du bot, `artifacts/release/journaux/`), RAM.

### 2. Actions du joueur
- `PlayerActionController(+_Internals)`, `LocalPlayerAction`, `ActionQueue/RequestManager`, `PlayerActionClientValidation`, `Player.cs`, `HoldToMoveController`.
- Liste de **chaque reducer** appelé par le client : quand, arguments, ce que le serveur vérifie (lire le handler Rust), ce que le client affiche pendant et après, comment l'action finit ou s'annule (Échap, mouvement, autre clic).
- Une action qui ne prend pas (cas de Hewing Strikes et Heavy Swings, journaux du 08 et 09/12 : « touche envoyée, mais le serveur ne montre ni recharge ni bonus ») : chercher **toutes** les raisons possibles côté client (modificateur tenu, tiroir de barre, action en cours, file pleine, fenêtre ouverte, focus).
- `BotClient/` en entier : comment Clockwork Labs fait jouer ses robots (ordre des actions, délais, attentes) = modèle de séquences pour le bot (sans jamais envoyer de reducer).

### 3. Interactions
- Les 91 classes de `Abilities/` : pour chacune, cible, condition, priorité, curseur, couleur de contour, reducer.
- Tableau final : **type d'objet × entrée (survol, clic gauche, clic droit, Interact, touche de capacité) → ce qui se passe**. Cas du chariot, des fougères (machette dans la ceinture), des arbres jeunes et mûrs, des souches, des ateliers, de la banque.

### 4. Caméra et projection (priorité haute : D-101, visée calculée)
- `CameraController`, `WorldCameraState`, `Main Camera.prefab` (toutes les valeurs), `DesktopGestures`, lissage (`sharpness`), collisions (masques, rezoom), recentrage (courbe, durée, verrou), `MinimapRotation`, `LocalPlayerMiniContent`.
- **Formule complète** : position serveur → position Unity (origine flottante comprise) → hauteur du sol (mesh `HexTerrain`, `terrain_chunk_state`) → position de la caméra → pixel à l'écran (FOV 60, 1920 × 1080). Écrire la formule pas à pas, avec un exemple chiffré.
- Arbres : prefab de chaque arbre T1 à T5 (jeune, mûr) : collider (capsule : centre, rayon, hauteur), échelle, rotation selon `direction_index`. **Point à viser** pour chaque arbre.
- Orientation du personnage après un déplacement, pendant une récolte (se tourne-t-il vers la cible ?), et donc direction de la caméra après W.
- Ce qui fausse le calcul (collision de la caméra avec les arbres, lissage, intérieur, chariot monté) et comment le détecter.

### 5. Déplacement
- `WorldPathFinder*`, `Pathfinding_Player` et des véhicules, `ClimbController`, `QuickClimbController`, `player_move.rs`, `move_validation_helpers.rs`, `player_climb.rs`, `deployable_*.rs`.
- Coûts, voisins, interdits, eau, pente, vitesses (sol, route, sprint, chariot), segments, horodatage ; ce que fait un clic au sol, la grande carte, la mini-carte ; comment le bot peut **prévoir** le trajet du jeu et le vérifier sur le serveur.

### 6. Récolte et formules
- `extract.rs` en entier, `ExtractHandler`, `AbilityExtract`, recettes `Extraction` (arbres T1 à T5, pierres, fibres), `Tool`, `ToolType`, `Buff`, `CharacterStat`, `SkillLevelKnowledge`, `Parameters`.
- Formules : durée d'un coup, dégâts, coups par arbre, endurance par coup, **régénération de l'endurance** (au repos, en action), XP par coup, usure de l'outil, effet de Hewing Strikes. Tableau « arbre → coups, temps total, endurance totale, XP » pour Foresterie 57.
- Butin, inventaire plein (sol), cargo (bois = cargo ?), dépôt automatique dans le chariot (15 cases).

### 7. Inventaires, banque, bâtiments
- Sac, ceinture, cargo, chariot, banques (`Vault`, `Storage`), coffres, artisanat, bâtiments, marché, colonies : tables, reducers, fenêtres, **séquence exacte du dépôt à la banque** (pour la v0.5) : clics, glisser, raccourcis (Maj + clic ?), confirmations.

### 8. Carte de l'écran
- `Scripts/UI/` : HUD, cible, statut du joueur, barre d'action (4 tiroirs × 12), progression, bandeaux, bulles, mini-carte, grande carte, fenêtres, voile, chat, menus, Options.
- Pour 1920 × 1080, échelle 1, **thème sombre** : position, taille, couleurs, police, textes exacts ; ce qui bouge (fenêtres libres) ; ce qui est fixe. Comment **détecter** chaque état (en jeu, fenêtre ouverte, chat ouvert, chargement, mort, déconnecté, écran titre, file d'attente).
- Comparer avec `src/BitcraftBot.Perception/` (zones mesurées par le bot) et les captures `images/`.

### 9. Danger et mort
- `MobMonitorClient` (agressivité, rayon de détection, poursuite, retour), `enemy_*` tables, combat (`CombatManager`, `TargetManager`), dégâts, mort, `Knocked Out`, réapparition, perte d'objets, Get Up / Go Home, feux (« Nearby Flame »). Ce que le bot doit lire pour fuir à temps.

### 10. Monde
- `terrain_chunk_state` (format exact, hauteurs, eau, biomes), `HexTerrain`, génération, apparition et repousse des ressources (agents du serveur, délais), jour/nuit, fichiers `.gwm`, coordonnées, régions, intérieurs. Ce qu'il faut pour un **modèle local du monde** fiable.

### 11. Règles du serveur
- Tous les compteurs et vérifications : `move_validation_strike_counter_state`, fautes de récolte, cadence, inactivité (30 min), `player_report_state`, journaux de session (`player_session_log*`), modération, ce qui est enregistré sur chaque joueur et visible par les modérateurs. En déduire les **règles de prudence** du bot (cadences humaines, pauses, durées de session). Valeurs de `private_parameters_desc` : non lisibles en ligne ; noter ce qui est déductible du code.

### 12. Contrôle
- Relire les fiches 1 à 11 : contradictions, trous, « À vérifier » regroupés, index `README.md` du dossier propre, lien depuis `memory/README.md` et `memory/technique/README.md`.

### 13. Recadrage (pour Julien)
`13-recadrage.md`, en mots simples d'abord, détails ensuite :
1. **Vision** : ce que le bot doit savoir faire à la fin (récolte complète, banque, déplacement, sécurité, nuit entière), en une page.
2. **Principes** : le serveur dit la vérité, le calcul vise, l'écran confirme, rien n'est deviné ; chaque action a une condition de réussite lue sur le serveur.
3. **Architecture cible** (en partant de `memory/technique/jeu-open-source/architecture-cible.md`, D-101) : modules, ce qu'on garde, ce qu'on réécrit, ce qu'on jette du code actuel (avec la liste des fichiers).
4. **Choix importants** à faire par Julien (avec une recommandation pour chacun).
5. **Feuille de route** par étapes courtes, chacune avec un essai en jeu simple pour Julien.
6. Ce que les décisions en vigueur (D-001 à D-115) deviennent : gardées, remplacées, à revoir (liste).
- Mettre à jour `memory/echanges/resume-global.md` (point « prochaine étape ») et écrire le bilan de la nuit dans `bilan.md` de ce dossier (fiches faites, pas faites, quota).

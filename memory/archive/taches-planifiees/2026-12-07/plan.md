# Journée de tâches du 07/12/2026 : propositions de l'analyse du jeu (Q-034)

Demandé par Julien le 06/12 au soir. 17 tâches planifiées (Opus 5.5), de 3 h à 18 h, **sans Julien** : personne ne répond. Une heure sur deux on code, l'heure suivante on vérifie. Source des propositions : [impact-sur-le-bot.md](../../../technique/jeu-open-source/impact-sur-le-bot.md) (P2 à P18) et [resume-technique.md](../../../technique/jeu-open-source/resume-technique.md).

## Tableau d'avancement (chaque tâche met sa ligne à jour)

| # | Heure | Type | Travail | Statut |
|---|---|---|---|---|
| 1 | 03:00 | Code | **P2** : contrôle par le serveur après M | Fait (commit d6e1e49, v0.4.46) |
| 2 | 04:00 | Vérif | Vérifier la ligne 1 | Fait (commit f919023, v0.4.47) |
| 3 | 05:00 | Code | **P4 + P7** : caméra par W seul ; alerte d'inactivité | Fait (commit 0790fd6, v0.4.48) |
| 4 | 06:00 | Vérif | Vérifier la ligne 3 | Fait (commit 0e2436b, v0.4.49) |
| 5 | 07:00 | Code | **P3** : premier coup, taches vertes séparées | Fait (commit ce3d15c, v0.4.50) |
| 6 | 08:00 | Vérif | Vérifier la ligne 5 | Fait (commit 2a9a94b, v0.4.51) |
| 7 | 09:00 | Code | **P5** : raison de chaque arrêt lue sur le serveur | Fait (commit dab8e3e, v0.4.52) |
| 8 | 10:00 | Vérif | Vérifier la ligne 7 | Fait (commit 1e92d66, v0.4.53) |
| 9 | 11:00 | Code | **P6 + P10 + P14** : niveau de métier ; reprise après l'endurance ; repousse sur place | Fait (commit be48d8b, v0.4.54) |
| 10 | 12:00 | Vérif | Vérifier la ligne 9 | Fait (commit 37f2459, v0.4.54, sans changement) |
| 11 | 13:00 | Code | **P9 + P17 + P18 + D-100** : coordonnées exactes ; couleurs du panneau de la cible ; « coordonnées sous la souris » ; touche de la carte ; carte aux couleurs officielles | Fait (commit 412a930, v0.4.55) |
| 12 | 14:00 | Vérif | Vérifier la ligne 11 | Fait (commit f9ca272, v0.4.55, sans changement) |
| 13 | 15:00 | Code | **P12 + P13** : fenêtres du jeu par titre et largeur, voile = arrêt ; seuils selon l'heure et le biome | Fait (commit 6644122, v0.4.56) |
| 14 | 16:00 | Vérif | Vérifier la ligne 13 | Fait (commit 028040f, v0.4.57) |
| 15 | 17:00 | Code | **P8 + P15** : données du jeu lues sur le serveur ; requêtes copiées sur celles du jeu (**28 min au plus**) | Fait (commit eca9ccc, v0.4.58 ; P15 non fait) |
| 16 | 17:30 | Vérif | Vérifier la ligne 15 | Fait (commit f3564f4, v0.4.58, sans changement) |
| 17 | 18:00 | Bilan | Bilan final pour Julien (réservé à la tâche de 18 h) | Fait (bilan-final.md, v0.4.58, sans changement de code) |

Statuts : « À faire », « En cours (HH:MM) », « Fait (commit xxxxxxx, vX.Y.Z) », « Bloqué : raison ».

## Quelle ligne faire

- Chaque tâche fait **la première ligne « À faire »** du tableau, en sautant la ligne 17. Exception : la tâche de 18 h fait toujours la ligne 17.
- Ainsi, si une tâche n'a pas pu tourner (quota, PC), la suivante reprend son travail. Ce qui n'est pas fait à 18 h est listé dans le bilan.
- Une ligne « Vérif » dont la ligne « Code » est « Bloqué » : vérifier ce qui a été commité, sinon marquer « Sautée ».

## Règles communes

### Au début
1. `cd C:\Users\throj\Desktop\bitcraft-bot` puis `git pull --rebase --autostash`. Ignorer le message « [SYNC PC-PERSO] » et les commits « [PERSO JULIEN] » : autre projet.
2. Lire `CLAUDE.md`, ce plan en entier, `memory/echanges/resume-global.md`, les résumés des tâches déjà faites (`T??-*.md` de ce dossier), puis les fichiers utiles de `memory/technique/jeu-open-source/` et `memory/technique/architecture-suite.md`.
3. **Verrou** `artifacts/taches-2026-12-07.lock` (hors Git) :
   - absent, ou plus vieux que 60 min (tâche plantée) : l'écrire (heure de début + numéro de ligne) et continuer ;
   - présent et plus jeune que 60 min : regarder de nouveau toutes les 2 min, 15 min au plus ; toujours là : écrire « reportée : verrou » dans ton résumé et t'arrêter sans rien changer d'autre.
   - Le supprimer à la fin, **même en cas d'échec**.
4. Mettre la ligne du tableau à « En cours (HH:MM) », commit + push.

### Pendant
- **Aucune question** : ne jamais demander à Julien, ne jamais attendre une réponse. Au moindre doute, choisir l'option la plus prudente, la noter dans le résumé, et poser la question pour Julien en fin de résumé.
- **Jamais bloqué** : commande longue (> 2 min) en arrière-plan ; étape qui échoue deux fois = notée et sautée ; aucune boucle sans fin.
- **Aucune autre session, aucun agent ni sous-agent.**
- Durée : **50 min au plus** (ligne 15 : 28 min). À l'approche de la limite, publier seulement ce qui est testé et noter le reste.
- **Aucun essai en jeu** : le jeu et le bot de Julien sont fermés. Ne lance jamais le jeu, ni le bot, ni aucun `.exe` du bot. Ne ferme aucun programme.
- Interdits du projet (CLAUDE.md) : serveur en lecture seule (D-039), pas d'exploit, pas d'injection, pas de lecture mémoire du jeu, pas de modification du client. Jamais le jeton ni l'e-mail de Julien (ne pas lire la clé de registre du jeu). Rien de `references/BitCraftPublic-complet/` dans Git. Les failles notées dans l'analyse ne sont ni utilisées ni détaillées.
- Ne jamais appuyer ni programmer d'appui sur `-`, `=` (radeau et chariot), Maj + V, Maj + B.
- **Le chariot est toujours sorti** : jamais de M sur le chariot ; ne jamais proposer de le ranger.
- **La machette reste dans la ceinture** (Julien, 06/12) : les fougères ont donc un contour **vert**, comme les arbres. Ne pas compter sur le rouge pour les écarter.
- Français partout sauf les lignes de code (D-019). Code propre ; commentaires en français ; tests unitaires dans `tests/BitcraftBot.Tests` (un fichier `V04NNTests.cs` par version).

### À la fin d'une ligne « Code »
1. `dotnet build BitcraftBot.sln -c Release` sans avertissement ; `dotnet test tests/BitcraftBot.Tests` tout vert.
2. Version : la suivante de `<Version>` dans `Directory.Build.props` (0.4.45 au départ : la ligne 1 fait la v0.4.46, et ainsi de suite). Changer aussi le message de version (`MainWindow.xaml.cs`).
3. `.exe` : vérifier qu'aucun processus `BitcraftBot*` ne tourne, puis `powershell -ExecutionPolicy Bypass -File tools/publier-version.ps1`. Si un bot tourne : ne rien fermer, noter « .exe à fabriquer ». **Jamais de Release ni de tag GitHub.**
4. Mémoire : une décision `D-NNN` (numéro libre suivant, après `git pull`), statut « Validée » (Julien a validé ces propositions le 06/12) ; ligne dans `memory/decisions/README.md` ; section dans `memory/technique/architecture-suite.md` ; ligne dans `memory/echanges/resume-global.md` (10 lignes max, garder l'essentiel) ; index des dossiers modifiés.

### À la fin d'une ligne « Vérif »
1. Relire **tout** le commit de la ligne vérifiée (`git show`) : comportement voulu par la proposition, cas oubliés, sécurités (les règles ci-dessus), lisibilité, tests qui testent vraiment.
2. Rebâtir et relancer tous les tests.
3. Corriger ce qui est faux ou risqué (petites corrections). Si le code change : nouvelle version (étapes « Code » 1 à 4). Gros problème : le décrire, ne pas tout refaire.
4. Vérifier la mémoire : décision, architecture, index ; `tools/agent-memoire/verifier-memoire.ps1` à 0 erreur.
5. **Estimation du quota** (demande de Julien) : outil `mcp__ccd_session_mgmt__get_usage` (charger par ToolSearch si besoin). Noter les pourcentages (5 h, semaine) dans le résumé. Si l'outil manque, l'écrire.

### Toujours, à la fin
1. Écrire le résumé de la tâche dans ce dossier : `TNN-HHhMM-sujet.md` (NN = numéro de ligne), avec :
   - fait (en mots simples, pour Julien) ;
   - testé (build, tests, nombre) ;
   - pas fait, problèmes ;
   - à essayer en jeu par Julien ;
   - questions pour Julien ;
   - consignes pour les tâches suivantes ;
   - quota (lignes Vérif ; facultatif pour les autres).
   Ajouter une ligne qui cite ce résumé dans `README.md` de ce dossier (sinon le vérificateur de mémoire compte une erreur). Le bilan final y est cité aussi.
2. Ligne du tableau : « Fait (commit xxxxxxx, vX.Y.Z) » ou « Bloqué : raison ».
3. `tools/agent-memoire/verifier-memoire.ps1` : 0 erreur.
4. `git status` avant `git add` ; ne commiter que tes fichiers (jamais `.claude/`, `website-recipes/`, `memory/site-recettes/`, `references/BitCraftPublic-complet/`). Commit en français, préfixé « 07/12 ligne N : », terminé par la ligne `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. Puis `git pull --rebase --autostash` et `git push`.
5. Supprimer le verrou.
6. Réponse finale : 3 lignes en français.

## Fiches des lignes « Code »

### Ligne 1 : P2, contrôle par le serveur après M
- Après chaque appui sur M du premier coup (`MainWindow.FirstHit.cs`) : lire `target_state` du joueur dans les 300 à 500 ms. Si la cible n'est pas l'arbre visé (autre id, ou rien), abandon propre : bulle + journal, pas de second essai (D-097 : une seule tentative).
- Lire `mounting_state` : si le joueur est monté (sur le chariot ou autre), alerte + arrêt du bot. **Ne pas appuyer sur Maj + B** : Julien descend lui-même.
- Vérifier d'abord dans le code généré (`memory/technique/jeu-open-source/code-genere.md`, `references/BitCraftPublic/`) que ces tables sont publiques et leurs colonnes ; ajouter les requêtes (lecture seule, filtrées sur l'entité du joueur) dans `Queries`.
- Si une table est refusée par le serveur : la retirer, journal clair, et le bot garde le comportement d'avant.
- Tests : cible juste, cible fausse, aucune cible, monté, table refusée.

### Ligne 3 : P4 + P7
- **P4** : la remise de la caméra se fait par **W seul** (W en AZERTY = recentrer : zoom 0,5, inclinaison 32°, derrière le personnage, 0,3 s), puis attente 0,5 s. Supprimer les appuis S et Z de la remise (D-094). Ne pas toucher à la rotation (Q, D, flèches).
- Le cône de la mini-carte ne se met pas à jour après W : après W, la direction de la caméra = direction du personnage. Si le bot connaît cette direction (serveur : `mobile_entity_state`, destination, ou dernier déplacement), l'utiliser ; sinon garder la lecture du cône et le noter.
- **P7** : compteur « dernière action de jeu » (coup de récolte, déplacement, cible ; lu sur le serveur si possible, sinon les appuis du bot et de Julien). Alerte dans l'overlay (bulle) à 25 min sans action ; « Récolter la zone » (s'il existe) s'arrête proprement avant 30 min de blocage. Le jeu déconnecte à 30 min sans action.
- Tests : séquence de touches de la remise, seuils de l'alerte.

### Ligne 5 : P3, premier coup
- `Perception/Screen/OutlinePick.cs` et `MainWindow.FirstHit.cs`. Couleurs exactes du contour : vert (0,164,23), rouge (147,16,16), orange (197,139,22), bleu (84,109,125) ; alpha 0,835 ; 2 px. Rouge, orange ou bleu = ne pas appuyer.
- Survoler une ressource met **aussi** en vert les déployables du joueur à ≤ 15 cases (le chariot). Séparer les taches vertes (composantes connexes) : une tache près du point survolé + une tache au chariot = arbre survolé ; une seule tache au chariot (direction connue par le serveur) = ne pas appuyer.
- Viser le **bas du tronc** (seul collider de l'arbre). Attendre 100 ms et 2 images après chaque mouvement de souris avant de lire le contour.
- **Fougères vertes** (machette dans la ceinture) : les distinguer par la taille de la tache (fougère ≈ 8 fois plus petite qu'un arbre) et par les données du serveur (positions des fougères proches). Le contrôle P2 (ligne 1) reste le filet final.
- Tests sur images construites : arbre + chariot, chariot seul, rouge, petite tache (fougère).

### Ligne 7 : P5, raison de chaque arrêt
- S'abonner (lecture seule) à `player_notification_event`, `player_signed_out_event`, `player_death_event`, `server_teleport_event`, filtrés sur le joueur si possible. Vérifier d'abord dans le code généré qu'elles sont publiques et lisibles par abonnement.
- Afficher la raison en clair dans le journal et l'overlay (« Not enough stamina! » → « Plus d'endurance », « Too far » → « Trop loin », outil manquant, inventaire plein…). Déconnexion ou mort = arrêt du bot.
- Si une table est refusée : la retirer en premier, comme le marché (D-099).
- Tests : traduction des messages, arrêt sur mort ou déconnexion.

### Ligne 9 : P6 + P10 + P14
- **P6** : `GameData/HarvestReach.cs` : en plus du niveau de l'outil, exiger le niveau du métier (`experience_state` ; Foresterie 20 pour T2, 30 pour T3, 40 pour T4, 50 pour T5 ; lire les vraies exigences dans `extraction_recipe_desc.level_requirements`) et `required_buffs` (nouveau le 04/12). Appliqué aux tâches et à la carte.
- **P10** : reprise après manque d'endurance (D-082) : relancer seulement quand l'endurance permet plusieurs coups (coût d'un coup lu dans la recette) et quand l'arbre a encore des PV (`resource_health_state`).
- **P14** : mémoire des ressources : les arbres dont `scheduled_respawn_time > 0` (chêne et hêtre T1 : 600 s) repoussent au même endroit ; marquer « revient vers HH:MM » au lieu de les oublier.
- Tests pour chaque point.

### Ligne 11 : P9 + P17 + P18 + touche de la carte + D-100
- **P9** : formule exacte N/E (`MinimapArea.cs` du jeu : arrondi hexagonal, puis division entière par 3), à la place de x/3 et z/3. Tests sur des positions connues des journaux.
- **P17** : panneau de la cible : accepter les deux thèmes, crème `#E9DFC4` et sombre `#2E2B3B`.
- **P18** : grande carte : la barre du bas donne `Région (Rn) | (N, E)` sous la souris, pas une échelle. Renommer dans le code et la mémoire ; lire aussi la région. Aucun changement de comportement.
- **Touche de la carte** : Julien dit **« , »** (06/12). Les notes disaient « . » (`memory/technique/reglages-du-jeu.md`). Chercher la touche utilisée par le code. Si c'est « . » : regarder dans les journaux si l'ouverture de la carte a déjà marché avec « . » ; si oui, ne pas changer et poser la question ; sinon passer à « , ». Corriger les notes dans tous les cas. Noter aussi : cases 11 et 12 de la barre = radeau et chariot (`-` et `=`, interdits).
- **D-100** (validée) : carte du bot aux 19 couleurs officielles des biomes (liste dans `resume-technique.md` §13).

### Ligne 13 : P12 + P13
- **P12** : fenêtres du jeu reconnues par leur titre (OCR) et leur largeur (314 à 1340 px en 1080p), pas par leur position. Voile plein écran `#1D1B22` à 80 % (mort, « Logged in elsewhere ») = arrêt immédiat. Garder toutes les sécurités de D-052.
- **P13** : seuils de lecture de l'écran selon l'heure du jeu (cycle 6 900 s : jour 5 700 s, nuit 1 200 s, calculé depuis l'heure du serveur) et le biome (forêts sombres : Pine Woods, Volcanic Crag, Tundra, Jungle, Tropical Canopy). Prudence : changer peu, journaliser les seuils choisis.

### Ligne 15 : P8 + P15 (28 min au plus)
- **P8** : lire les tables `*_desc` utiles sur le serveur (même source que le jeu) au lieu de la source communautaire `BitCraft_GameData`. Garder la source communautaire en secours. Journaliser une comparaison unique (écarts).
- **P15** : requêtes d'abonnement du bot écrites comme celles du jeu (`SubscriptionQueries.GetRegionSubscriptionForChunk`, même texte), pour profiter de la déduplication de l'hébergeur.
- Si le temps manque : faire P8 seulement, noter P15 pour Julien.

### Ligne 17 : bilan final (tâche de 18 h)
- Attendre le verrou comme les autres (15 min au plus), puis faire cette ligne même si d'autres lignes sont « À faire ».
- Écrire `bilan-final.md` dans ce dossier :
  - en tête, **résumé pour Julien** en mots simples (10 à 15 lignes) ;
  - tableau ligne par ligne : fait, version, commit, résultat de la vérification ;
  - toutes les **choses à essayer en jeu**, dans l'ordre conseillé ;
  - toutes les **questions pour Julien** ;
  - quotas relevés au fil de la journée ;
  - ce qui reste (lignes non faites, propositions écartées : P11 flèches, à essayer en jeu).
- Dernière vérification : build, tests, `verifier-memoire.ps1`, `git status` propre, dernière version dans `artifacts/release/`.
- Journal `memory/journal/2026-12-07-taches-propositions.md` ; ligne dans `memory/journal/README.md` ; `resume-global.md` à jour ; ligne dans `memory/taches-planifiees/README.md`.

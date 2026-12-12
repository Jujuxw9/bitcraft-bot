# Impact sur le bot : ce que le code du jeu change (06/12)

Confrontation de l'analyse du jeu open source (fichiers de ce dossier) avec ce que fait le bot jusqu'à la v0.4.45 (journaux, D-001 à D-099, `architecture-suite.md`). **Rien n'est appliqué** : Julien choisit. Le bot reste en lecture seule sur le serveur (D-039) et n'envoie aucun reducer.

Légende de la colonne « code du jeu » : ✔ confirme, ✘ contredit, ➜ explique.

## 1. Tableau par fonction du bot

| Fonction du bot | Ce qu'on fait (v0.4.45) | Ce que dit le code du jeu | Proposition |
|---|---|---|---|
| Ordre des connexions (D-039) | Bot connecté avant le jeu, jamais après | ✔ Le serveur garde la dernière connexion (`active_connection_state`). L'ancienne reçoit « Stale connection » à son prochain appel, d'où « Logged in elsewhere ». Si la connexion active se ferme, le personnage est déconnecté du monde. | Rien à changer. Ajouter au journal la raison lue dans `player_signed_out_event`. |
| Déconnexion automatique (Q-008) | Inconnue ; « nuit en forêt » visée (D-093) | ➜ 30 min sans action de jeu, vérifié toutes les 30 s (le commentaire « 5 min » du code est faux). Chaque coup de récolte remet le compteur à zéro ; la lecture seule ne compte pas. | Alerte dans l'overlay après 25 min sans coup. Fin de « Récolter la zone » à prévoir avant 30 min de blocage. |
| Abonnements, rayon (D-071, D-098) | Une requête par `chunk_index`, 40 cases de rayon | ✔ Le jeu fait pareil : une requête par table et par chunk (3 × 3 chunks pour les entités, 5 × 5 pour le terrain). La limite « 20 millions de lignes » n'est pas dans le dépôt (chez l'hébergeur). Un chunk = 32 grandes cases = 96 petites. | Reprendre mot pour mot les requêtes du jeu (`SubscriptionQueries`) : l'hébergeur déduplique les requêtes identiques. |
| Position N/E | E ≈ x/3, N ≈ z/3, à ±1 | ✔➜ Formule exacte trouvée (`MinimapArea.cs`) : arrondi à la case hexagonale, puis division entière par 3. Le ±1 vient de l'arrondi. | Remplacer l'approximation par la formule exacte (à valider sur 5 positions réelles). |
| Données du jeu (Q-004, D-033) | Téléchargées depuis `BitCraft_GameData` (communautaire) | ✔ **Q-004 : oui**, toutes les valeurs sont dans le dépôt officiel (`StaticData`, 50 300 `.asset`). Le serveur les publie dans les tables `*_desc`. | Lire les `*_desc` sur le serveur (même source que le jeu) ou générer un fichier depuis les `.asset`. Garder une comparaison unique avec l'ancienne source. |
| Outils et paliers (D-098) | Outil de niveau N = paliers T1 à TN | ✔ Règle exacte (`tool.rs`). ✘ **Incomplète** : il faut aussi le niveau de Foresterie : 20 (T2), 30 (T3), 40 (T4), 50 (T5). Nouveau le 04/12 : certaines récoltes exigent un bonus actif (`required_buffs`). | Ajouter le niveau du métier (`experience_state`) et `required_buffs` au filtre `HarvestReach`. |
| Choix des arbres (D-096) | Jeunes et mûrs, mûrs préférés | ➜ Jeune et mûr sont deux ressources différentes : **pas de croissance** dans la nature. Chêne et hêtre T1 : 3 000 PV (jeune), 12 000 PV (mûr). | Rien à changer. Le score peut tenir compte des PV (coups restants). |
| Mémoire des ressources (30 jours) | Positions vues gardées | ➜ Corrigé le 12/12 : chêne et hêtre T1 repoussent après 600 s **ailleurs dans le même chunk** ; bouleau et épicéa au hasard dans toute la région ([fiche 10](../client-profond/10-monde.md), 2.5). | Marquer « revient dans 10 min » pour les arbres qui repoussent sur place. |
| Premier coup : contour vert (D-093, D-097) | Survol, pixels verts ≥ 250, choix d'après le serveur, M | ✘ Le vert ne veut pas dire « récoltable » : il vaut aussi pour le chariot, un bâtiment, un joueur. Survoler une ressource met **aussi** en vert tous les déployables du joueur à ≤ 15 cases. Couleurs : vert (0,164,23), orange, rouge (147,16,16), bleu ; alpha 0,835 ; largeur 2 px. Rendu final : à vérifier sur capture. | Compter les taches vertes séparées : arbre + chariot verts ensemble = arbre survolé ; chariot seul = ne pas appuyer. Rouge ou orange = ne pas appuyer. |
| Premier coup : objet survolé | Point choisi d'après l'angle de la caméra | ➜ Survol = rayon de la souris sur les colliders ; **le plus proche de la caméra gagne**, sans priorité par type. L'arbre a un collider de **tronc** ; le feuillage n'en a pas. Survol recalculé toutes les 0,1 s. | Viser le bas du tronc. Attendre 100 ms et 2 images après chaque mouvement de souris avant de lire le contour. |
| Premier coup : chariot (piège) | M a fait monter sur le chariot | ➜ Sur le chariot du joueur, Interact = **Monter** (priorité 1000), avant « Ouvrir le stockage » (900). | Après M, lire `target_state` dans les 300 ms : autre id que l'arbre = abandon. Lire `mounting_state` : monté = alerte et arrêt (Maj + B pour descendre, laissé à Julien). |
| Premier coup : fougères (02/12) | Contours refusés en série | ➜ Fougère = autre ressource (machette T2, Foraging 20), environ 8 fois plus petite. Sans machette, son contour est **rouge**. | Filtre par couleur (rouge = refus). Question à Julien : garder la machette hors de la ceinture ? |
| Interact = M (D-080) | M appuyé sur l'élément survolé | ✔ Interact n'a pas de touche par défaut : M est un remappage de Julien. ➜ Il agit **au relâchement**, à la position de la souris, et marche jusqu'à la cible. Une touche Maj, Ctrl ou Alt restée enfoncée bloque tous les raccourcis. | Souris immobile jusqu'au relâchement. Vérifier qu'aucun modificateur n'est tenu. |
| Curseur (v0.4.43) | Curseur Windows caché, non lu | ➜ Le jeu dessine 15 curseurs (main, hache, pioche…). Le curseur d'outil suit la recette, même sans l'outil. | Piste : lire le curseur à l'écran comme contrôle de plus (pas décisif). |
| Caméra : remise S, Z, W (D-094) | S, Z, W deux fois | ✘ W seul suffit : il remet zoom 0,5, inclinaison 32° et caméra derrière le personnage, en **0,3 s** (pas 1 s). S et Z ne servent à rien. | W seul, attente 0,5 s. Mesurer une fois en jeu. |
| Caméra : cône de la mini-carte | Lu pour connaître la direction ; figé après W | ➜ **Cause trouvée** : le cône ne se met à jour qu'après une rotation manuelle (`OnRotated`), jamais après W. C'est une image blanche à 33 % d'opacité, visible seulement si la mini-carte est verrouillée au nord. Sinon la carte tourne avec la caméra. | Après W, la caméra regarde dans la direction du personnage : se fier à ça plutôt qu'au cône. Sinon, une micro-rotation (flèche) pour rafraîchir le cône. |
| Caméra : tourner sans bouger | Pas fiable (question à Julien) | ➜ Dans le mode par défaut (clic pour bouger), Q et D (AZERTY) tournent la vue sans bouger le personnage. Les **flèches** tournent la vue dans tous les modes. | Utiliser les flèches (à essayer). Demander à Julien son mode de contrôle. |
| Grande carte (D-086, D-087) | Barre du bas lue comme « échelle », menu « Set destination » | ✘ La barre affiche `Région (Rn) | (N, E)` de la case **sous la souris**, pas une échelle ; « Set destination » n'est qu'un rappel du clic gauche. Le calcul du bot (trois lectures, cases par pixel) reste juste, car il compare des coordonnées. | Renommer dans le code et le journal ; lire la région en plus. Aucun changement de comportement. |
| Déplacement, chemin (D-086) | Refus si escalade ≥ 5 ou eau ≥ 5 | ✔ Seuils exacts du jeu. ➜ Le jeu calcule son chemin (A*) et envoie un `player_move` par segment ; le serveur vérifie vitesse, durée et horodatage. | Rien à changer. Le profil du chariot (eau ≤ 4, ± 5) est connu si un jour on l'utilise (Q-031). |
| Reprise des récoltes (D-082) | Reclique au même point après l'endurance | ✔ Le jeu ne reprend **jamais** seul après un manque d'endurance. ➜ L'endurance est une valeur absolue ; un coup coûte 0,75 à 0,89 pour les arbres T1-T2. | Relancer quand l'endurance permet plusieurs coups, et vérifier avant que la ressource a encore des PV. |
| Capacités auto (D-069, D-099) | Let It Run, Hewing Strikes, Heavy Swings ; une capacité n'est lancée que si son métier est celui de la récolte en cours (`AbilityPlanner`) et si son bonus est fini | ✔ Let It Run est une capacité de **pêche** (+2 FishingPower, mais `GatheringSpeed` −15 % pendant 5 s, 10 d'endurance) : le bot ne la lance qu'en pêchant, jamais en coupant du bois (déjà noté dans `capacites.md`). ✔ Hewing Strikes : Foresterie 6, 0 endurance, recharge 60 s, +10 % ForestrySpeed 20 s. Heavy Swings : minage, 25 endurance, recharge 120 s. | Rien à changer pour le bois. À discuter avec Julien : Let It Run ralentit aussi la pêche (−15 %) ; l'intérêt dépend du mini-jeu de pêche. |
| Panneau de la cible (D-088) | Crème puis sombre depuis le 23/11 | ➜ Thème clair ou sombre de l'interface (`UITheme`). Couleurs exactes : crème `#E9DFC4`, sombre `#2E2B3B`. | Accepter les deux thèmes avec les couleurs exactes. |
| Fenêtres du jeu (D-052) | Détectées pour bloquer les actions | ➜ Position libre et mémorisée ; largeur fixe par taille ; Échap sans rien d'ouvert ouvre Options. Voile plein écran `#1D1B22` à 80 % = mort ou déconnexion. | Détecter par le titre (OCR) et la largeur, pas la position. Voile = arrêt immédiat. |
| Erreurs du jeu | Peu lues | ➜ Bandeau en haut au centre, 3 s ; textes anglais exacts (« Not enough stamina! », « Too far », outil manquant, inventaire plein). Côté serveur : `player_notification_event`. | Lire `player_notification_event` (serveur) plutôt que l'écran : raison de chaque refus dans le journal et l'overlay. |
| Barre d'action | 1 à 9 | ➜ 12 cases (1-9, 0, -, =) et 4 tiroirs. Les codes interdits 0x0C et 0x0D sont les cases 11 et 12. | Rien à changer ; demander à Julien le contenu des cases 11 et 12. |
| Touches interdites (D-086) | Chariot, bateau, Maj + V, Maj + B | ✔ V = coffre, Maj + V = sort ou range le déployable, B = construction, Maj + B = monter ou descendre. Interdits justifiés. | Rien à changer. |
| Repas (D-042) | Maj + E | ✔ Quick Eat = Maj + E (premier aliment des poches). | Rien à changer. |
| Lecture en forêt sombre (D-094) | Seuils fixes | ➜ Jour 5 700 s + nuit 1 200 s = 6 900 s, calculable depuis l'heure du serveur. Forêts de pins sombres même de jour (lumière 0,3, brouillard 0,6). | Adapter les seuils selon l'heure du jeu et le biome. |
| Carte du bot (D-070) | Couleurs de biome choisies par le bot | ➜ 19 couleurs officielles (eau `#2F374D`) dans `WorldMapClient`. | Proposer à Julien la carte aux couleurs du jeu. |
| Marché (D-099) | Ventes et achats de la région | ✔ Prix **à l'unité** (`buy_order_state`, `sell_order_state`). | Rien à changer. |
| Chat @GPT (D-054 à D-061) | Réponses au clavier | ➜ Région : 3 messages / 15 s sans titre ; 250 octets au plus. Aucune détection de macro dans le client. | Vérifier les plafonds du bot (sous ces limites). |
| Règles du dépôt | Risque accepté (D-001) | ✘ Le README du dépôt interdit d'utiliser un « logiciel tiers » avec le jeu ou les serveurs officiels. | À rappeler à Julien : le risque est le même qu'avant, mais il est écrit. |

## 2. Propositions classées

Gain : 3 = fort. Difficulté : 1 = facile. Risque : pour le compte ou pour la stabilité du bot.

| # | Proposition | Gain | Difficulté | Risque |
|---|---|---|---|---|
| P2 | Après M, contrôle par le serveur : `target_state` (bon arbre ?) et `mounting_state` (monté sur le chariot ?) → arrêt propre | 3 | 1 | nul |
| P3 | Premier coup : taches vertes séparées (arbre + chariot), couleurs exactes, rouge/orange refusés, viser le tronc, attendre 100 ms après le survol | 3 | 2 | faible |
| P4 | Caméra : W seul (0,3 s), plus de S et Z ; direction après W = direction du personnage | 3 | 1 | faible |
| P5 | Lire les événements publics du serveur : `player_notification_event`, `player_signed_out_event`, `player_death_event`, `server_teleport_event` → raison de chaque arrêt | 2 | 2 | faible (abonnement de plus) |
| P6 | Niveau de Foresterie et `required_buffs` dans le filtre des arbres | 2 | 1 | nul |
| P7 | Alerte d'inactivité (30 min) dans l'overlay ; « Récolter la zone » s'arrête avant | 2 | 1 | nul |
| P8 | Données du jeu lues sur le serveur (`*_desc`) au lieu de la source communautaire | 2 | 2 | faible |
| P9 | Formule exacte des coordonnées N/E | 1 | 1 | nul |
| P10 | Reprise : attendre plusieurs coups d'endurance, vérifier les PV de l'arbre | 2 | 1 | nul |
| P11 | Rotation de la caméra par les flèches (essai en jeu) | 2 | 2 | faible |
| P12 | Fenêtres détectées par titre et largeur ; voile plein écran = arrêt | 2 | 2 | faible |
| P13 | Seuils de lecture d'écran selon l'heure du jeu et le biome | 1 | 2 | nul |
| P14 | Mémoire : arbres qui repoussent en 10 min (« sur place » est faux, corrigé le 12/12) | 1 | 1 | nul |
| P15 | Requêtes d'abonnement copiées sur celles du jeu | 1 | 2 | faible |
| P16 | Carte aux couleurs officielles des biomes (**validée : D-100**) | 1 | 1 | nul |
| P17 | Panneau de la cible : couleurs exactes des deux thèmes | 1 | 1 | nul |
| P18 | Renommer « échelle » en « coordonnées sous la souris » (grande carte) | 1 | 1 | nul |

**Les 5 plus utiles pour l'objectif « une nuit en forêt » (D-093)** : P2, P3, P4, P5, P7.

## 3. Points à vérifier en jeu (avant de coder)

- Rendu réel du contour (capture : arbre vert, fougère rouge, chariot vert).
- Durée réelle du retour de W (0,3 s dans le code, ~1 s selon Julien).
- Mode de contrôle de Julien, mini-carte verrouillée ou non, thème clair ou sombre.
- Formule N/E sur 5 positions.

## 4. Failles

Trois failles possibles ont été repérées par les agents (chat, authentification, vérification du terrain). **Aucun détail n'est écrit** (règle du dépôt). À signaler par Julien à Clockwork Labs s'il le souhaite (`SECURITY.md` du dépôt).

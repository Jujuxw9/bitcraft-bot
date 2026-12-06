# Architecture cible du bot après l'ouverture du code du jeu (proposition du 06/12)

Réponse à la demande de Julien (06/12 au soir) : « prendre du recul, changer de direction ? quelque chose d'opti et de propre ». **Décidé (D-101)** : à faire après les tâches du 07/12, dans l'ordre de la section 5. Rien n'est encore codé.

## 1. Ce qui ne change pas

- **Le bot reste un programme à côté du jeu.** Toutes les autres voies sont interdites par les règles du projet ET par le README du dépôt officiel : client modifié, mod, plugin, lecture de la mémoire, injection, reducers envoyés au serveur (le `BotClient` officiel montre comment agir sur le serveur : on ne s'en sert pas). Le code ouvert ne sert qu'à **comprendre et prévoir**.
- Lecture seule du serveur avec le jeton de Julien, bot connecté avant le jeu (D-039). Clavier et souris pour agir.

## 2. Le constat

- Le code du bot fait ≈ 33 000 lignes. **7 500 lignes de logique** (premier coup, trajets, reprise, tâches) sont dans les fichiers de la fenêtre (`MainWindow.*.cs`) : difficile à tester, à relire et à faire évoluer.
- La lecture du serveur est faite à la main : protocole JSON, lignes sans type (`Row`), requêtes écrites une par une. Gros messages, RAM élevée, chaque nouvelle table coûte du code.
- Les échecs viennent presque tous de la même cause : **le bot cherche à l'écran ce qu'il pourrait calculer** (où est l'arbre, où regarde la caméra, ce que M va prendre).

## 3. Les trois changements qui comptent

### A. La visée calculée (le plus important)
Le code du jeu donne tout ce qu'il faut pour savoir **où un arbre apparaît à l'écran**, sans balayer l'écran :
- caméra après W (`Main Camera.prefab`, `WorldCameraState.cs`) : champ de vision 60°, inclinaison 32°, zoom 0,5 → distance `lerp(6, 100, 1 − 0,5) = 53`, point suivi = personnage + 5 m de haut, point visé = personnage + 6 m ; direction = derrière le personnage ;
- position exacte du personnage et de l'arbre (serveur), hauteur du sol (`terrain_chunk_state`), échelle Unity (`X = 5,7735 × x/1000`, `Z = 5 × z/1000`) ;
- direction de la caméra : mini-carte verrouillée au nord chez Julien, donc le cône la donne après une petite rotation ; ou bien direction du personnage (il se tourne vers ce qu'il récolte ou vers où il marche).
→ Le bot **calcule le point du tronc à l'écran**, y pose la souris, puis **vérifie** : contour vert au point prévu, et après M, `target_state` = l'arbre attendu. Plus de balayage de 110 points, plus de fougère ni de chariot pris par erreur. Les fonctions écran restent, en contrôle seulement.
- À vérifier en jeu : lissage du suivi, collision de la caméra avec le décor (elle se rapproche), hauteur exacte du tronc.

### B. Un « jumeau » du serveur, typé et complet
Remplacer la lecture faite à la main par **le SDK officiel SpacetimeDB pour C#** (2.13) et **les classes générées du jeu** (`autogen/`, licence Apache 2.0, réutilisable avec mention) :
- toutes les tables avec leurs vrais types et index ; mises à jour en direct par événements (insertion, modification, suppression) comme dans le jeu ;
- protocole binaire (BSATN) : messages bien plus petits, moins de RAM ;
- les requêtes du jeu reprises telles quelles (`SubscriptionQueries`) : la limite de l'hébergeur ne gêne plus ;
- les données du jeu (`*_desc`) arrivent par le même chemin : plus de source communautaire ;
- **garde-fou** : le dossier des reducers n'est pas inclus, et la connexion est enveloppée pour qu'**aucun appel d'action ne soit possible**, même par erreur (lecture seule garantie par construction, testée).
- À vérifier : que le SDK accepte le jeton et l'hôte actuels (essai de connexion court, jeu fermé, comme en v0.3.7).

### C. Un moteur à part de la fenêtre
- Un **moteur de tâches** (dans `Core`, sans fenêtre) : chaque tâche = une suite d'étapes (aller, viser, frapper, attendre l'endurance, finir) avec, pour chacune, la condition de réussite lue sur le serveur et la raison d'échec (`player_notification_event`, `player_action_state`, `mounting_state`, déconnexion, mort).
- La fenêtre et l'overlay ne font qu'**afficher** l'état du moteur et lui envoyer les commandes F1 à F8.
- **Rejeu hors jeu** : enregistrer les messages du serveur et les captures d'une vraie session, puis rejouer le moteur dessus dans les tests. Les essais de nuit sans Julien deviennent possibles sans le jeu.

## 4. Ce qui devient plus simple

| Aujourd'hui | Demain |
|---|---|
| Balayer l'écran, compter les pixels verts | Calculer le point du tronc, vérifier un seul point |
| S, Z, W deux fois puis lire le cône | W seul (0,3 s), puis direction connue |
| Deviner pourquoi le bot s'arrête | Raison lue sur le serveur et affichée |
| Écrire du code pour chaque nouvelle table | Toutes les tables déjà typées |
| Données du jeu d'un dépôt communautaire | Données lues sur le serveur officiel |
| Tester seulement en jeu, avec Julien | Rejeu des sessions enregistrées |

## 5. Ordre proposé

1. **Prototype de visée calculée** (une version d'essai qui dessine dans l'overlay le point prévu du tronc, sans cliquer). Julien regarde si le point tombe sur l'arbre. C'est le test qui décide de tout le reste.
2. **Moteur à part** : déplacer premier coup, reprise et tâches de bois hors de la fenêtre, sans changer le comportement (tests existants gardés).
3. **Jumeau du serveur** (SDK + classes générées), d'abord en parallèle de l'ancien lecteur pour comparer, puis à la place.
4. Ensuite seulement : « Récolter la zone », nuit en forêt, banque (v0.5).

## 6. Lien avec les tâches du 07/12

Un plan de 17 tâches pour le 07/12 (`taches-planifiees/2026-12-07/plan.md`, préparé dans une autre conversation) code P2 à P15 dans l'architecture actuelle. P2, P5, P6, P7, P9, P10, P14 et D-100 restent utiles quelle que soit la direction. **P3** (premier coup par taches vertes) serait remplacé par la visée calculée, et **P8 + P15** (données et requêtes) par le jumeau du serveur. À trancher par Julien avant 3 h (Q-035).

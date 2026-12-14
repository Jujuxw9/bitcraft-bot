# ÉTAT DU PROJET — page de démarrage (à jour au 2026-12-14)

À lire en arrivant, puis [PASSATION.md](PASSATION.md), puis les « Règles en vigueur » de [decisions/README.md](decisions/README.md).

## But
Récolter seul, conduire le chariot plein à la banque de la colonie de Julien à Snowrest, déposer, revenir. Des heures, la nuit (D-127, D-128). Bois d'abord, puis pierre, puis cueillette (D-129).

## État réel
- Version **v0.5.5** (`Directory.Build.props`, `.exe` dans `artifacts/release`). 989 tests verts, 0 avertissement.
- Le bot **n'a jamais récolté seul**. Sur 8 sessions réelles (v0.5.2 à v0.5.4), il n'a fait que les clics d'entrée dans le jeu.
- Le premier coup calculé (v0.5.5, D-124) n'a **jamais été essayé en jeu**.
- Prouvé en jeu : lecture du serveur sans retard, capacités au bon moment, points calculés sur les troncs après une marche, entrée seule dans le jeu (v0.5.4, D-123).

## La boucle, étape par étape
| Étape | État |
|---|---|
| Choisir un arbre | Fait, à la main (F1) |
| Y aller | Ligne droite ≤ 30 cases, pas de recherche de chemin |
| Premier coup | Codé (v0.5.5), pas essayé |
| Couper et relancer | Fait |
| Arbre suivant | Absent |
| Chariot plein | Absent |
| Conduire le chariot, déposer, revenir | Absent |
| Ennemis | Non lus |
| Nuit | Impossible aujourd'hui (limites 2 h / 8 h encore codées) |

## Chantiers, dans l'ordre
1. Dépôt remis à plat — **en cours** (cette refonte de la mémoire ; chat et recettes retirés du code, D-130).
2. Socle qui ne meurt pas — **en cours** : filet global d'erreurs, lecteur du serveur surveillé, touches toujours relâchées, veille de Windows bloquée.
3. Moteur de tâches hors de la fenêtre.
4. Récolte en chaîne.
5. Trajets : recherche de chemin hexagonale, clic sur la mini-carte, conduite du chariot.
6. Dépôt à la banque.
7. Danger : ennemis lus, fuite, « Get Up », reprise.
8. Nuit : limites retirées, reprise automatique, relance du jeu une fois, bilan du matin.

Feuille de route détaillée (avant ces chantiers) : [technique/client-profond/13-recadrage.md](technique/client-profond/13-recadrage.md), section 6. Code : [technique/architecture.md](technique/architecture.md) (sommaire en tête).

## Qui fait quoi
- **Julien** : le besoin, les réponses, la supervision des essais en jeu. Il ne lit pas le code.
- **Session Fable** : maître. Plan, orchestration, arbitrages (D-126).
- **Session Opus** : suit le plan de Fable (D-126).
- **Session du site des recettes** : à part (`website-recipes/`, `memory/site-recettes/`, séries DS / QS).
- Sous-agents : Sonnet pour le simple, Opus pour le délicat, jamais Fable (D-125).

## Questions ouvertes pour Julien
1. Q-031 (chariot) et Q-034 (propositions du 06/12) : à clore ? Elles semblent réglées (D-128, D-102 à D-115).
2. Q-033 : réglages du jeu (mode de contrôle, mini-carte, thème, cases 11 et 12) : réponse partielle.
3. Q-032 : relais bitcraftsync : étude pas faite.
4. D-095 (fin de zone après 10 arbres ou 4 h, puis déconnexion) contre la boucle de nuit (D-127, D-128) : laquelle garder ?
5. D-131 : relancer le jeu oblige à reconnecter le bot **avant** le jeu (D-039). Comment, sans reconnexion automatique ? **À vérifier.**
6. D-118, interprétations à confirmer : point 11 (eau **peu** profonde), point 13 (« Déplacements » allumé).
7. Après une fuite : combien de temps attendre avant de reprendre (D-118) ?
8. Classer les images d'écrans inconnus restantes (onglet PARAMÈTRES).

## Pièges
- **Bot connecté avant le jeu, jamais après** : sinon le jeu est éjecté. Pas d'essai connecté pendant que Julien joue. `--sans-demarrage-auto` ouvre le bot sans connexion.
- **Jamais deux bots en même temps.** Vérifier les processus (autre bot, jeu) avant tout lancement.
- Ne fermer aucun programme de Julien. Publier seulement quand le bot est fermé.
- Chariot toujours sorti. `-`, `=`, Maj + V, Maj + B interdits. Jamais proposer de ranger le chariot.
- Interdits non négociables : pas d'exploit, de modification du client, de lecture mémoire, d'injection, d'action envoyée au serveur.
- Jeton et e-mail : nulle part. Ne jamais énumérer la clé de registre du jeu : elle contient le jeton.
- Dépôt **public** : rien des rapports du second bot, aucun détail de faille, aucune capture d'écran de Julien.
- `git status` avant `git add` ; ne pas commiter `.claude/`, `website-recipes/`, `memory/site-recettes/`.
- Julien dicte souvent : un mot peut être déformé. Sens étrange = reformuler et faire confirmer.
- **Un test vert ne prouve rien en jeu.** Dire clairement ce qui n'a pas été essayé.

## Où trouver le reste
- Règles et historique des décisions : [decisions/README.md](decisions/README.md). Questions : [questions-ouvertes/README.md](questions-ouvertes/README.md).
- Contexte et risques : [00-contexte/](00-contexte/regles-et-risques.md). Technique : [technique/README.md](technique/README.md).
- Idées du second bot : [echanges/2026-12-12-pour-le-second-bot.md](echanges/2026-12-12-pour-le-second-bot.md). Ancien : [archive/](archive/README.md).

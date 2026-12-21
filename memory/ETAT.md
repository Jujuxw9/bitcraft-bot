# ÉTAT DU PROJET — page de démarrage (à jour au 2026-12-21)

À lire en arrivant, puis [PASSATION.md](PASSATION.md), puis les « Règles en vigueur » de [decisions/README.md](decisions/README.md).

## But
Récolter seul, conduire le chariot plein au lieu de dépôt de la colonie de Julien (**Riverwood**, D-136 ; bâtiment exact à préciser), déposer, revenir. Des heures, la nuit (D-127, D-128). Bois d'abord (T2 par défaut, D-132), puis pierre, puis cueillette (D-129).

## État réel
- **Jeton refait le 18/12** (refusé du 15 au 18/12 après le correctif de sécurité du studio) : connexion acceptée.
- **v0.5.10** (`Directory.Build.props`), sur la branche `claude/v0.5.10-sac-plein-6h` (partie de la v0.5.9), pas sur `main`, **tests à lancer sur le PC**, jamais essayée en jeu : fiche [E-009](etapes/E-009-sac-plein-arret-session-6h.md) : sac qui déborde = bulle d'alerte, son et arrêt propre (allumé à chaque démarrage) ; session de **6 h** au plus (D-136). **Relecture de nuit du 21/12 (v0.5.9 + v0.5.10) : GO pour l'essai**, aucun bug certain. Pour une nuit : décocher « Durée max » (cochée à **15 min** par défaut) ou mettre 360 ; la limite de 8 h par jour peut couper la nuit ([Q-045](questions-ouvertes/Q-045-limite-8h-par-jour.md)) ; l'avertissement de réserve de repas (F3) est réglé sur **2 h** (6 h suggéré, mineur).
- **v0.5.9**, sur la branche `claude/project-thread-sso23u`, **pas sur `main`**, 1048 tests verts, **jamais essayée en jeu** : fiches [E-002](etapes/E-002-anti-blocage.md) (anti-blocage), [E-003](etapes/E-003-point-de-reprise.md) (point de reprise), [E-004](etapes/E-004-faim-endurance-serveur.md) (faim, famine, sac lus sur le serveur), [E-005](etapes/E-005-sac-plein-arbre-rentable.md) (ne pas couper à perte, céder l'arbre pris), [E-006](etapes/E-006-gardien.md) (gardien Windows, rien d'installé), [E-007](etapes/E-007-depart-objectif-planb.md) (contrôle avant départ, objectif, plan B), [E-008](etapes/E-008-estimation-temps.md) (estimation du temps de coupe). Chaque fiche relue (GO) ; relecture globale du 19/12 : GO pour un essai. **Go de Julien et essai en jeu nécessaires avant la fusion sur `main`.** Le `.exe` v0.5.9 n'est pas fabriqué.
- Limite : session de 6 h depuis la v0.5.10 (D-136), 8 h par jour (Julien et bot confondus) ; une relance du gardien reprend le temps déjà fait (chantier 8).
- **v0.5.8** (sur `main`, `.exe` dans `artifacts/release`), 963 tests : fiche [E-001](etapes/E-001-recolte-en-chaine-fiable.md). **Essai du 19/12 matin (bois T4)** : premier coup confirmé en 7 s, puis une coupe de 50 min arrêtée au bouton : **pas un blocage** (arbre mûr T4 ≈ 75 min, 8 repos d'endurance et repas repris seuls). Replacement E-001 jamais déclenché, donc pas essayé.
- **Essai en jeu du 18/12 (v0.5.7, T1, Safe Meadows)** : 3 arbres abattus par le bot sur 2 F3, 0 mauvais objet, fin propre. Défauts : arbre collé au haut caché refusé, arbre hors de vue ignoré, liste noire trop dure. Suite : fiche [etapes/E-001](etapes/E-001-recolte-en-chaine-fiable.md).
- **v0.5.7** : un moteur de tâches (projet `BitcraftBot.Engine`) pilote F3 : il enchaîne les arbres autour du chariot jusqu'au chariot plein, et revient toujours à « libre » avec une raison. Overlay : un panneau de six lignes. En v0.5.6 le bot coupait un seul arbre et la tâche restait « en cours ».
- **Premier coup calculé : prouvé en jeu le 14/12** (v0.5.6, arbres T3) : 5 essais, 5 réussis au premier point visé, chaque cible confirmée par le serveur, 0 mauvais objet. 2 à pied, 3 avec le chariot tiré. Entrée seule dans le jeu en 38 s. 0 erreur au journal.
- Prouvé en jeu : lecture du serveur sans retard, capacités au bon moment, points calculés sur les troncs après une marche, entrée seule dans le jeu (v0.5.4, D-123).

## La boucle, étape par étape
| Étape | État |
|---|---|
| Choisir un arbre | Codé (moteur : proches d'abord, mûrs avant jeunes, à 5 cases du chariot), **à voir en jeu** |
| Y aller | Ligne droite ≤ 30 cases, pas de recherche de chemin |
| Premier coup | **Prouvé en jeu** (5 sur 5, 14/12) |
| Couper et relancer | Fait |
| Arbre suivant | Marche en jeu (18/12) si l'arbre est devant et pas collé ; E-001 pour le reste |
| Chariot plein | Codé (case vide, ou pile apprise sous 250), **à voir en jeu** |
| Conduire le chariot, déposer, revenir | Absent |
| Ennemis | Non lus |
| Nuit | 6 h par session (v0.5.10), 8 h par jour ; pas encore essayé |

## Chantiers, dans l'ordre
1. Dépôt remis à plat — **fait** (v0.5.6 : mémoire refaite, 4 400 lignes de code retirées, D-130).
2. Socle qui ne meurt pas — **fait, à voir en jeu** (v0.5.6 : filet global d'erreurs, lecteur du serveur surveillé, touches toujours relâchées, veille bloquée).
3. Moteur de tâches et overlay simple — **codé (v0.5.7), essai en jeu à faire** (un F3, 5 arbres enchaînés, arrêt propre).
4. **En cours** : récolte en chaîne fiable (v0.5.8, puis v0.5.9 sur branche à essayer) ; reste le vrai chariot plein et le contrôle de tous les réglages du jeu.
5. Trajets : recherche de chemin hexagonale, clic sur la mini-carte, conduite du chariot.
6. Dépôt à la banque.
7. Danger : ennemis lus, fuite, « Get Up », reprise.
8. Nuit : limites retirées, reprise automatique, relance du jeu après chaque coupure (D-133), bilan du matin.

**Plan total, étape par étape, avec les essais : [PLAN.md](PLAN.md).** Moteur de tâches : [technique/moteur.md](technique/moteur.md).

Ancienne feuille de route (avant ces chantiers) : [technique/client-profond/13-recadrage.md](technique/client-profond/13-recadrage.md), section 6. Code : [technique/architecture.md](technique/architecture.md) (sommaire en tête).

## Qui fait quoi
- **Julien** : le besoin, les « go », la supervision des essais en jeu. Il ne lit pas le code.
- **Projet Claude « BOT BITCRAFT »** (depuis le 18/12) : seul interlocuteur pour le bot ; plan, code, relecture, GitHub (D-135). Méthode par étape : D-134, fiches dans [etapes/](etapes/README.md).
- **Session du site des recettes** : à part (`website-recipes/`, `memory/site-recettes/`, séries DS / QS).
- Sous-agents : Sonnet pour le simple, Opus pour le délicat, jamais Fable (D-125).

## Questions ouvertes pour Julien
1. [Q-038](questions-ouvertes/Q-038-arbre-rentable-et-sac-plein.md) : résolue le 20/12 (D-136) : alerte et arrêt, codé en v0.5.10.
2. [Q-039](questions-ouvertes/Q-039-reprise-seule-gardien.md) : après une relance par le gardien, la récolte repart-elle seule ?
3. Dépôt quand le sac est plein (analyse du 21/12 : 3 approches, A sac à pied → coffre, puis B chariot, C chèvre en option) : [Q-040](questions-ouvertes/Q-040-depot-batiment-riverwood.md) bâtiment, [Q-041](questions-ouvertes/Q-041-depot-distance-foret.md) distance, [Q-042](questions-ouvertes/Q-042-depot-objet-par-objet.md) objet par objet, [Q-043](questions-ouvertes/Q-043-depot-chevre.md) chèvre, [Q-044](questions-ouvertes/Q-044-reglage-remplir-vehicule.md) réglage de remplissage.
4. [Q-045](questions-ouvertes/Q-045-limite-8h-par-jour.md) : limite de 8 h par jour (compte le jeu de Julien) : garder ou retirer ?
5. Q-032 : relais bitcraftsync : étude pas faite.

## Pièges
- **Bot connecté avant le jeu, jamais après** : sinon le jeu est éjecté. Pas d'essai connecté pendant que Julien joue. `--sans-demarrage-auto` ouvre le bot sans connexion.
- **Jamais deux bots en même temps.** Vérifier les processus (autre bot, jeu) avant tout lancement.
- Ne fermer aucun programme de Julien. Publier seulement quand le bot est fermé.
- Chariot sorti pendant toute la récolte. `-`, `=` interdits. Maj + B : prendre ou lâcher le chariot. Maj + V : le sortir devant les arbres, le ranger **seulement vide** (D-132).
- Interdits non négociables : pas d'exploit, de modification du client, de lecture mémoire, d'injection, d'action envoyée au serveur.
- Jeton et e-mail : nulle part. Ne jamais énumérer la clé de registre du jeu : elle contient le jeton.
- Dépôt **public** : rien des rapports du second bot, aucun détail de faille, aucune capture d'écran de Julien.
- `git status` avant `git add` ; ne pas commiter `.claude/`, `website-recipes/`, `memory/site-recettes/`.
- Julien dicte souvent : un mot peut être déformé. Sens étrange = reformuler et faire confirmer.
- **Un test vert ne prouve rien en jeu.** Dire clairement ce qui n'a pas été essayé.
- **Mise à jour 1.1.1 (16/12)** : neige à l'écran et nouveaux repères bleus sur la mini-carte. Vérifier au premier essai : goutte lue, contour vert vu, HUD reconnu. Détail : [echanges/2026-12-16-patch-111-et-second-bot.md](echanges/2026-12-16-patch-111-et-second-bot.md).

## Où trouver le reste
- Règles et historique des décisions : [decisions/README.md](decisions/README.md). Questions : [questions-ouvertes/README.md](questions-ouvertes/README.md).
- Contexte et risques : [00-contexte/](00-contexte/regles-et-risques.md). Technique : [technique/README.md](technique/README.md).
- Idées du second bot : [echanges/2026-12-12-pour-le-second-bot.md](echanges/2026-12-12-pour-le-second-bot.md), [echanges/2026-12-16-patch-111-et-second-bot.md](echanges/2026-12-16-patch-111-et-second-bot.md). Ancien : [archive/](archive/README.md).

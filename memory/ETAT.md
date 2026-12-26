# ÉTAT DU PROJET — page de démarrage (à jour au 2026-12-27, v0.5.34)

À lire en arrivant, puis [PASSATION.md](PASSATION.md), puis les « Règles en vigueur » de [decisions/README.md](decisions/README.md).

## But
Couper seul le bois autour de la colonie de Julien (**Riverwood**), remplir le chariot, tout déposer au **Settlement Stash**, recommencer toute la nuit ([D-137](decisions/D-137-cycle-complet-stash-8h-bot.md)). Bois d'abord (T4 autour de la base), puis pierre, puis cueillette (D-129).

## État réel
- **v0.5.34**, branche `claude/cycle-complet`, **pas sur `main`** : le **cycle complet est codé**, relu et durci ; tests Windows verts. **Deux essais du cycle en jeu, tous deux arrêtés au départ** : 22/12 (v0.5.20, chariot jamais pris) et 24/12 vers 1 h (v0.5.23, grande carte zoomée pas reconnue au premier trajet). Les deux causes sont corrigées. Le 26/12 à 21h41 (v0.5.31) : chèvre et chariot sortis (vus en jeu), puis fuite en rond, 0 arbre. Le 27/12 à 0h05 (v0.5.33) : véhicules en va-et-vient, puis bloqué au pied d'une falaise, 0 arbre. Prochain essai : **trois arbres choisis un par un** sur la carte Nuit, puis une vraie nuit : [E-010](etapes/E-010-cycle-complet.md).
- **v0.5.34** (27/12) : arbres choisis un par un (`WoodCycleLoop.Picks`), trajets en quelques clics sur la grande carte (`GameWalk` : le jeu fait le détour), ordre des véhicules, carte Nuit relue en direct. Pas vu en jeu.
- **v0.5.33** (26/12 tard) : 40 gestes par minute pendant une fuite, 20 sinon ([D-145](decisions/D-145-gestes-pendant-fuite.md)). Pas vu en jeu.
- **v0.5.32** (26/12 tard) : essai de la v0.5.31, fuite en rond devant un Alpha Jakyl au repos : chemin à pied le plus court, relief des ennemis, petits trajets au sol, onglet Nuit fluide avec « Lancer dans ces cases », souris écartée de l'interface (132 à 136). Pas de grande série ; dangers dur, 30 nuits : 14 réussies avant et après. Rien vu en jeu.
- **v0.5.31** (26/12 soir) : essai de Julien, deux F3 sans geste (bulle « Open Map » prise pour une fenêtre) et carte Nuit noire : corrigés, pas revus en jeu.
- **v0.5.30** (26/12 nuit) : après une fuite, l'attente à l'abri s'arrête après 20 s de panne du serveur (avant : 15 min sans yeux sur une image figée, mort possible). Grande série mêmes graines 437 → 444/540 (« toutes » dur 2 → 6, extrême 0 → 3, aucune autre case ne bouge).
- **v0.5.29** (25/12 après-midi) : plantation relue avant chaque coup et chaque relance (arbre écarté pour la nuit) ; plan B qui garde les arbres écartés ; jeu planté relancé par Steam 6 fois étalées sur 1 h. Simulateur : cases de l'onglet Nuit, point de reprise et repas automatique comme la fenêtre. Grande série 437/540, réaliste 176/180 ; contre la v0.5.28 sur le même simulateur (540 nuits, mêmes graines) : 438 contre 437, seuls écarts en « plantage » et « toutes » dur (règle des 12 lancements Steam, voir E-010).
- **v0.5.28** (25/12) : coupe arrêtée après une reprise ratée relancée vite (20 s, 6 relances au plus) ; chariot trop loin mais pas plein ramené ; détour autour du chariot caché ; contours pas vus et faim pendant une attente ; pannes en chaîne ; étape ratée gardée. Simulateur aligné sur le jeu (marche 2 fois plus lente, endurance, famine) : chiffres plus comparables aux anciens. Grande série 431/540, réaliste 177/180 ; contre la v0.5.27 sur le même simulateur (360 nuits) : 326 contre 322, aucun recul du bot.
- **v0.5.27** (24/12 tard) : grande carte, un seul responsable de la touche (plus jamais rouverte par une seconde touche) ; jeu planté pendant un trajet relancé tout de suite ; voisin frappé par erreur sur une pente laissé. Grande série 427/540, réaliste 178/180, aucun recul.
- **v0.5.26** (24/12 soir) : essai court d'un tour avec bilan des gestes ; reprise de la coupe après l'endurance ; départ annulé sous 8 h de nourriture (jamais de repas au stash) ; usure de la hache au F3 ; jeu planté relancé par Steam ([D-144](decisions/D-144-jeu-plante.md)) ; grande carte zoomée refermée à l'aveugle ; fuite par le chemin à pied ; plusieurs défauts des nuits dures corrigés. Détail : [CHANGELOG](../CHANGELOG.md).
- **v0.5.25** (24/12 après-midi) : onglet **NUIT** (carte de la colonie, cases de coupe choisies et retouchées, chemins du chariot, claim, chemins et bâtiments ; sans case choisie, le bot choisit seul comme avant) ; F3 = toujours le cycle complet ; [tests corsés](technique/tests-corses.md) par familles de pannes et défauts corrigés (dangers, dépôt, coupe, trajets, serveur, chemin du chariot case par case).
- **v0.5.24** (nuit du 24/12) : grande carte zoomée, trajets et fuite relus, départ et retour au stash fiabilisés, lancement plus rapide ([D-141](decisions/D-141-lancement-rapide.md)), reprise seule après une maintenance ([D-142](decisions/D-142-reprise-apres-maintenance.md), [D-143](decisions/D-143-reprise-plus-courte-et-fenetres.md)), Échap aussi après une déconnexion ([D-140](decisions/D-140-echap-apres-deconnexion.md)). **v0.5.19 à v0.5.23** : coins dangereux, Échap (D-138), prise du chariot corrigée, chèvre toujours sortie ([D-139](decisions/D-139-chevre-toujours-sortie.md)), interface simplifiée, cycle allumé d'office. Détail : [CHANGELOG](../CHANGELOG.md).
- **v0.5.16 à v0.5.18** : arbres sur terrain plutôt plat ([règle](technique/terrain-plat.md)), repas repris au stash (éteint par défaut), trois arrêts définitifs à tort supprimés, zones sans chemin écartées sans finir la nuit.
- **v0.5.14 et v0.5.15** : défauts entre les morceaux corrigés ([relecture](technique/relecture-cycle-2026-12-22.md)), nuits dures ([mesures](technique/nuits-dures-2026-12-22.md)), bilan du matin, froid ou ennemi, avertissement neige, pierre et cueillette éteintes par défaut.
- **`main` = v0.5.10** (ea80709) : récolte autour du chariot, arrêt quand le sac déborde ; jamais essayée en jeu non plus.
- Dernier essai connu : v0.5.8, le 21/12 au soir (8 survols refusés de suite en forêt sombre, corrigé en v0.5.11, pas revu en jeu).
- **Simulateur de nuit** (`src/BitcraftBot.Sim`, aussi [sur GitHub](technique/simulateur-nuit-github.md)), version sévère (gestes que le jeu peut refuser) : v0.5.24 au bout **60 nuits sur 60** en réaliste (médiane 3 102 troncs) et **40 sur 40** en dur (3 073), aucun objet perdu. Un monde simulé ne prouve rien en jeu : il n'avait vu ni la chèvre montée au lieu du chariot, ni la carte zoomée.
- **Prouvé en jeu, avec d'anciennes versions (v0.5.8 au plus)** ; rien de ce qui suit n'a été revu avec le cycle : lecture du serveur sans retard, entrée seule dans le jeu, premier coup calculé (5 sur 5 le 14/12), 3 arbres enchaînés (18/12, T1), coupe de 50 min avec repos et repas repris seuls (19/12, T4).
- Jeu officiel : code 1.1 publié le 20/12, comparé à notre copie : [technique/jeu-open-source/changements-1.1.md](technique/jeu-open-source/changements-1.1.md). Rien ne casse le bot sur le papier ; la neige est à surveiller.

## La boucle, étape par étape
| Étape | Code | En jeu |
|---|---|---|
| Sortir le chariot et la chèvre | v0.5.23-24 : chèvre toujours sortie (même chariot chargé), chariot tiré pendant la coupe ([D-139](decisions/D-139-chevre-toujours-sortie.md), [règles](technique/gestes-vehicules.md)) | Essai du 22/12 (v0.5.20) : chèvre montée au lieu du chariot ; correction pas revue |
| Choisir un arbre : sauvage seulement, terrain plat, hors coin dangereux, du plus proche de la base au plus loin | Fait (v0.5.12, terrain plat branché en v0.5.16) | Jamais essayé |
| Premier coup, coupe, repos, repas | Fait | Vu avec d'anciennes versions (14/12, 19/12), pas dans le cycle |
| Départ quand le chariot est plein ou le sac à 2 cases libres | Fait (v0.5.12) | Jamais essayé |
| Long trajet en tronçons, chariot tiré | Fait (v0.5.11, revu en v0.5.24 : carte zoomée) | Essai du 24/12 (v0.5.23) : arrêt au premier trajet, carte zoomée pas reconnue ; correction pas revue |
| Dépôt au stash : véhicules, puis sac pile par pile, preuve serveur | Fait (v0.5.12) | Jamais essayé |
| Zone suivante, attente de la repousse | Fait (v0.5.12) | Jamais essayé |
| Ennemis : fuite, abri, « Get Up » | Fait (v0.5.12) | Jamais essayé |
| Fuite ratée : déconnexion par le menu | **Absent** (bouton pas repéré) | — |
| Panne du serveur, maintenance, déconnexion : relance seule | Fait (v0.5.13, élargi en v0.5.15, v0.5.24 : D-142, D-143) | Jamais essayé |
| Repas repris au stash pendant un dépôt | Fait (v0.5.16), éteint par défaut | Jamais essayé |
| Troncs laissés au sol par une fuite : retour et ramassage | Demande 32 ouverte, éteint : manque le geste à l'écran | — |
| Bilan du matin | Fait (v0.5.15) | Affichage vu, chiffres jamais essayés |
| Fenêtre de quête ou message resté ouvert : bouton ou croix, sinon une Échap après 5 min | Fait (v0.5.20, D-138, D-140, D-143) | Jamais essayé |

## Chantiers
1 à 4 (dépôt, socle, moteur, récolte en chaîne) : faits, reste l'essai du vrai chariot plein. 5 à 7 (trajets, dépôt, danger) : codés, essai en jeu à faire. 8 (nuit) : codé, Échap comprise. 9 : pierre codée et éteinte par défaut ([E-011](etapes/E-011-recolte-pierre.md)), cueillette aussi ([E-012](etapes/E-012-cueillette.md)). Détail et essais : [PLAN.md](PLAN.md). Code : [technique/architecture.md](technique/architecture.md) (« Le cycle complet et ses modules »), [technique/moteur.md](technique/moteur.md).

## Qui fait quoi
- **Julien** : le besoin, les essais en jeu. Il ne lit pas le code.
- **Projet Claude « BOT BITCRAFT »** : plan, code, relecture, GitHub (D-135). Fiches : [etapes/](etapes/README.md).
- **Session du site des recettes** : à part (`website-recipes/`, `memory/site-recettes/`, séries DS / QS).

## Questions ouvertes pour Julien
1. [Q-039](questions-ouvertes/Q-039-reprise-seule-gardien.md) : après une relance par le gardien Windows, la récolte repart-elle seule ? (codé, garde éteinte par défaut)
2. [Q-044](questions-ouvertes/Q-044-reglage-remplir-vehicule.md) : réglage « remplir d'abord le véhicule » (le bot sait maintenant le lire ; à voir au premier essai).
3. [Q-047](questions-ouvertes/Q-047-limite-de-pente.md) : limite de pente (5 pour l'instant), et faut-il l'appliquer à la pierre et à la cueillette ?
4. Q-032 : relais bitcraftsync : étude pas faite.

## Pièges
- **Bot connecté avant le jeu, jamais après** : sinon le jeu est éjecté. `--sans-demarrage-auto` ouvre le bot sans connexion.
- **Jamais deux bots en même temps.** Vérifier les processus (autre bot, jeu) avant tout lancement. Ne fermer aucun programme de Julien.
- **Jamais un arbre planté ou fertile** : Julien en plante autour de la base (D-137). Liste blanche `WildTrees`, et 3 cases de distance.
- `-`, `=` interdits. Maj + V, Maj + B et 0 : seulement par le module chariot et chèvre.
- Interdits non négociables : pas d'exploit, de modification du client, de lecture mémoire, d'injection, d'action envoyée au serveur.
- Jeton et e-mail : nulle part. Ne jamais énumérer la clé de registre du jeu : elle contient le jeton.
- Dépôt **public** : rien des rapports du second bot, aucun détail de faille, aucune capture d'écran de Julien.
- `git status` avant `git add` ; ne pas commiter `.claude/`, `website-recipes/`, `memory/site-recettes/`.
- Julien dicte souvent : un mot peut être déformé. Sens étrange = reformuler et faire confirmer.
- **Un test vert ne prouve rien en jeu.** Dire clairement ce qui n'a pas été essayé.

## Où trouver le reste
- Décisions : [decisions/README.md](decisions/README.md). Questions : [questions-ouvertes/README.md](questions-ouvertes/README.md). Contexte et risques : [00-contexte/](00-contexte/regles-et-risques.md). Technique : [technique/README.md](technique/README.md).
- Idées du second bot : [echanges/2026-12-12-pour-le-second-bot.md](echanges/2026-12-12-pour-le-second-bot.md), [echanges/2026-12-16-patch-111-et-second-bot.md](echanges/2026-12-16-patch-111-et-second-bot.md). Ancien : [archive/](archive/README.md).

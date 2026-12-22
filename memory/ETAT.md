# ÉTAT DU PROJET — page de démarrage (à jour au 2026-12-22 au soir, v0.5.18)

À lire en arrivant, puis [PASSATION.md](PASSATION.md), puis les « Règles en vigueur » de [decisions/README.md](decisions/README.md).

## But
Couper seul le bois autour de la colonie de Julien (**Riverwood**), remplir le chariot, tout déposer au **Settlement Stash**, recommencer toute la nuit ([D-137](decisions/D-137-cycle-complet-stash-8h-bot.md)). Bois d'abord (T4 autour de la base), puis pierre, puis cueillette (D-129).

## État réel
- **v0.5.18**, branche `claude/cycle-complet` (cde06bd9), **pas sur `main`** : le **cycle complet est codé**, relu et durci. 1661 tests verts. **Il n'a jamais tourné dans le vrai jeu** : marche à suivre du premier essai, en 10 étapes, dans [E-010](etapes/E-010-cycle-complet.md).
- **v0.5.16 à v0.5.18** : arbres sur terrain plutôt plat ([règle](technique/terrain-plat.md)), repas repris au stash (éteint par défaut), trois arrêts définitifs à tort supprimés, zones sans chemin écartées sans finir la nuit.
- **v0.5.14 et v0.5.15** : défauts entre les morceaux corrigés ([relecture](technique/relecture-cycle-2026-12-22.md)), nuits dures ([mesures](technique/nuits-dures-2026-12-22.md)), bilan du matin, froid ou ennemi, avertissement neige, pierre et cueillette éteintes par défaut.
- **`main` = v0.5.10** (ea80709) : récolte autour du chariot, arrêt quand le sac déborde ; jamais essayée en jeu non plus.
- Dernier essai connu : v0.5.8, le 21/12 au soir (8 survols refusés de suite en forêt sombre, corrigé en v0.5.11, pas revu en jeu).
- **Simulateur de nuit** (`src/BitcraftBot.Sim`, aussi [sur GitHub](technique/simulateur-nuit-github.md)) : avec du relief, sur la v0.5.17 et la demande 36 : 394 nuits sur 400 au bout **avec une touche Échap** après 5 min de fenêtre bloquante, 236 sur 400 **sans**. Cette touche est autorisée (D-137) mais **pas codée dans le vrai bot** : c'est le premier manque pour une nuit seule. Un monde simulé ne prouve rien en jeu.
- **Prouvé en jeu, avec d'anciennes versions (v0.5.8 au plus)** ; rien de ce qui suit n'a été revu avec le cycle : lecture du serveur sans retard, entrée seule dans le jeu, premier coup calculé (5 sur 5 le 14/12), 3 arbres enchaînés (18/12, T1), coupe de 50 min avec repos et repas repris seuls (19/12, T4).
- Jeu officiel : code 1.1 publié le 20/12, comparé à notre copie : [technique/jeu-open-source/changements-1.1.md](technique/jeu-open-source/changements-1.1.md). Rien ne casse le bot sur le papier ; la neige est à surveiller.

## La boucle, étape par étape
| Étape | Code | En jeu |
|---|---|---|
| Sortir le chariot (la chèvre reste rangée par défaut) | Fait, corrigé après l'essai ([règles](technique/gestes-vehicules.md)) | Essai du 22/12 (v0.5.20) : chèvre montée au lieu du chariot ; correction pas revue |
| Choisir un arbre : sauvage seulement, terrain plat, hors coin dangereux, du plus proche de la base au plus loin | Fait (v0.5.12, terrain plat branché en v0.5.16) | Jamais essayé |
| Premier coup, coupe, repos, repas | Fait | Vu avec d'anciennes versions (14/12, 19/12), pas dans le cycle |
| Départ quand le chariot est plein ou le sac à 2 cases libres | Fait (v0.5.12) | Jamais essayé |
| Long trajet en tronçons, chariot tiré | Fait (v0.5.11) | Jamais essayé |
| Dépôt au stash : véhicules, puis sac pile par pile, preuve serveur | Fait (v0.5.12) | Jamais essayé |
| Zone suivante, attente de la repousse | Fait (v0.5.12) | Jamais essayé |
| Ennemis : fuite, abri, « Get Up » | Fait (v0.5.12) | Jamais essayé |
| Fuite ratée : déconnexion par le menu | **Absent** (bouton pas repéré) | — |
| Panne du serveur, déconnexion : relance seule | Fait (v0.5.13, élargi en v0.5.15) | Jamais essayé |
| Repas repris au stash pendant un dépôt | Fait (v0.5.16), éteint par défaut | Jamais essayé |
| Troncs laissés au sol par une fuite : retour et ramassage | Demande 32 ouverte, éteint : manque le geste à l'écran | — |
| Bilan du matin | Fait (v0.5.15) | Affichage vu, chiffres jamais essayés |
| Fenêtre de quête ou message resté ouvert : une Échap après 5 min | **Autorisé, pas codé** (v0.5.18) | — |

## Chantiers
1 à 4 (dépôt, socle, moteur, récolte en chaîne) : faits, reste l'essai du vrai chariot plein. 5 à 7 (trajets, dépôt, danger) : codés, essai en jeu à faire. 8 (nuit) : codé, sauf l'Échap. 9 : pierre codée et éteinte par défaut ([E-011](etapes/E-011-recolte-pierre.md)), cueillette aussi ([E-012](etapes/E-012-cueillette.md)). Détail et essais : [PLAN.md](PLAN.md). Code : [technique/architecture.md](technique/architecture.md) (« Le cycle complet et ses modules »), [technique/moteur.md](technique/moteur.md).

## Qui fait quoi
- **Julien** : le besoin, les essais en jeu. Il ne lit pas le code.
- **Projet Claude « BOT BITCRAFT »** : plan, code, relecture, GitHub (D-135). Fiches : [etapes/](etapes/README.md).
- **Session du site des recettes** : à part (`website-recipes/`, `memory/site-recettes/`, séries DS / QS).

## Questions ouvertes pour Julien
1. [Q-039](questions-ouvertes/Q-039-reprise-seule-gardien.md) : après une relance par le gardien Windows, la récolte repart-elle seule ? (codé, garde éteinte par défaut)
2. [Q-044](questions-ouvertes/Q-044-reglage-remplir-vehicule.md) : réglage « remplir d'abord le véhicule » (le bot sait maintenant le lire ; à voir au premier essai).
3. [Q-048](questions-ouvertes/Q-048-sortir-la-chevre.md) : chèvre rangée par défaut depuis l'essai du 22/12 ; permettre un clic sur le chariot ?
4. [Q-047](questions-ouvertes/Q-047-limite-de-pente.md) : limite de pente (5 pour l'instant), et faut-il l'appliquer à la pierre et à la cueillette ?
5. Q-032 : relais bitcraftsync : étude pas faite.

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

# PASSATION — fichier roulant (réécrit en fin de chaque session)

- **Dernière session** : 2026-12-19 au soir, projet Claude « BOT BITCRAFT » (week-end, Julien absent jusqu'au lundi 21/12 au soir).
- **Version** : **v0.5.9** sur la branche `claude/project-thread-sso23u` (pas sur `main`), 1048 tests verts, `.exe` pas fabriqué, **jamais essayée en jeu**. `main` reste en v0.5.8.

## Fait le 19/12
- Essai v0.5.8 du matin (bois T4) analysé : la coupe de 50 min n'était **pas un blocage** (arbre mûr T4 ≈ 75 min).
- Sur la branche, chaque fiche relue par un agent qui n'a pas écrit le code (GO) :
  - [E-002](etapes/E-002-anti-blocage.md) anti-blocage ; [E-003](etapes/E-003-point-de-reprise.md) point de reprise ; [E-004](etapes/E-004-faim-endurance-serveur.md) faim, famine, sac lus sur le serveur ;
  - [E-005](etapes/E-005-sac-plein-arbre-rentable.md) ne pas couper à perte, céder l'arbre pris (« arbre le plus rentable » abandonné : faux) ;
  - [E-006](etapes/E-006-gardien.md) gardien Windows (rien d'installé : [marche à suivre](technique/gardien-installation.md)) ;
  - [E-007](etapes/E-007-depart-objectif-planb.md) contrôle avant départ, objectif de nuit, plan B (éteints par défaut) ;
  - [E-008](etapes/E-008-estimation-temps.md) estimation du temps de coupe des prochains arbres (repas et repos compris).
- Relecture globale (GO pour un essai) puis corrections (commit 9fdb506).
- Choix de Julien sur les idées : voir la fin de [PLAN.md](PLAN.md) (terrains des autres retiré ; réserve de repas, coins dangereux, circuit automatique gardés).

## À faire ensuite, dans l'ordre
1. **Go de Julien** sur E-002 à E-008, puis fabriquer la v0.5.9 (bot fermé).
2. **Essai en jeu guidé** (~60 min, avec Julien) : contrôle avant départ, coupe longue sans fausse relance, point de reprise, repas, estimation affichée. Lire le rapport d'essai.
3. Fusion sur `main` seulement si l'essai réussit et que Julien dit go.
4. Chantier 4 suite ([PLAN.md](PLAN.md)) : vrai chariot plein, contrôle des réglages ; puis chantiers 5 à 8 (nuit entière : limite de 2 h D-116 à retirer).

## Questions ouvertes
- [Q-038](questions-ouvertes/Q-038-arbre-rentable-et-sac-plein.md) sac qui déborde ; [Q-039](questions-ouvertes/Q-039-reprise-seule-gardien.md) reprise seule après le gardien ; Q-032 (relais bitcraftsync).
- Lieu de dépôt : colonie Riverwood (région 18) ou Snowrest (ville de départ) ? À confirmer avant le chantier 6.
- Arbres plantés de la base de Julien : le bot a-t-il le droit de les couper ? (16/12, sans réponse).

## À ne pas toucher
- `memory/site-recettes/`, `website-recipes/` : site des recettes (en ligne en v0.1.11).
- BitJita (site tiers, API publique) : analyse et plan de 3 pages pour le site des recettes (20/12), hors plan du bot, en attente du go de Julien ; fiches hors repo (dossier du projet). Ne rien coder.
- `memory/archive/` : lecture seule.

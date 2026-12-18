# PASSATION — fichier roulant (réécrit en fin de chaque session)

- **Dernière session** : 2026-12-14, session Fable (maître) : chantiers 1, 2, puis 3.
- **Version** : v0.5.7, fabriquée, 943 tests verts, 0 avertissement. **Pas encore lancée** (ni essai sans jeu, ni essai en jeu) : Julien jouait.

## Session Opus du 18/12 (rien codé)
- Journaux de la v0.5.7 lus : 3 lancements, **jamais connecté** (« 401 » depuis le 15/12 au soir, correctif de sécurité du studio). Procédure du nouveau jeton donnée à Julien ; si le nouveau jeton est refusé aussi, étudier la nouvelle méthode de connexion. Rapport : `echanges/2026-12-18-rapport-julien.md`.

## Session Opus du 16/12 (rien codé)
- Mise à jour 1.1.1 du jeu lue : neige et nouveaux repères bleus à vérifier au premier essai (goutte, contour, HUD). Second bot de Julien lu : 8 idées à arbitrer par Fable. Tout dans `echanges/2026-12-16-patch-111-et-second-bot.md`.
- Décor noir du 13/12 : cause = brouillard atmosphérique coupé (corrigé par le jeu en 1.1.1).

## Fait
- Chantiers 1 et 2 (v0.5.6) : mémoire remise à plat, ménage, socle. Essai en jeu du 14/12 : premier coup calculé 5 sur 5.
- Plan total : `PLAN.md`. Spécification du moteur : `technique/moteur.md`.
- Chantier 3 (v0.5.7), par trois sous-agents Opus (moteur, branchement, revue indépendante) : projet `BitcraftBot.Engine`, F3 enchaîne les arbres autour du chariot, overlay d'un panneau de six lignes, règle du chariot plein. Détail : `technique/architecture-suite-2.md`, section 64.
- Étude du contrôle de tous les réglages du jeu : `technique/controle-reglages-2026-12-14.md` (à coder au chantier 4).

## À faire ensuite, dans l'ordre
1. **Essai sans jeu** de la v0.5.7 (`--sans-demarrage-auto --sans-lancer-jeu`, jeu fermé), puis **essai en jeu avec Julien** (15 min) : chariot lâché au milieu d'arbres T2 ou T3, un seul F3. Réussi si 5 arbres enchaînés et arrêt propre. Lire au journal la catégorie « Moteur » : cargaison apprise, « marches par la carte ».
2. Chantier 4 : corrections venues de l'essai ; contrôle des réglages (dont lecture du registre sans énumération : défaut de confidentialité connu) ; marche courte au clavier guidée par le serveur si le premier coup direct ne suffit pas.
3. Chantiers 5 à 8 de `PLAN.md`.

## À vérifier en jeu (prouvé seulement par les tests)
- Tout le chantier 3 : enchaînement, F8 pendant un geste, lecture du chariot, 250 troncs par case.
- Risque principal : si le chariot n'est pas relu à temps, arrêt « bois pas entré » dès le premier arbre (arrêt sûr).
- Premier coup direct entre 4 et 10 cases : la visée ne porte qu'à 4 cases.
- v0.5.6 : seuil « serveur muet », veille de Windows empêchée.

## Dit par Julien le 14/12 (pas encore en décision)
- 250 troncs par case du chariot ; une case ne prend que ce qu'elle contient déjà ; « Fill deployables first » cochée.
- Collision de la caméra coupée, densité de l'herbe à 0.

## À ne pas toucher
- `memory/site-recettes/`, `website-recipes/` : session du site.
- `memory/archive/` : lecture seule.
- Les limites de 2 h / 8 h sont encore dans le code : elles partent au chantier 8, pas avant.

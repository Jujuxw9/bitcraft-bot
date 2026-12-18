# PASSATION — fichier roulant (réécrit en fin de chaque session)

- **Dernière session** : 2026-12-18, projet Claude « BOT BITCRAFT » (premier fil). Rien codé.
- **Version** : v0.5.7, fabriquée, 943 tests verts. **Jamais connectée** : le serveur refuse le jeton depuis le 15/12 au soir (« 401 », correctif de sécurité du studio).

## Fait le 18/12
- Passage en **projet Claude** (D-135) : un seul interlocuteur pour le bot, Claude gère GitHub. Les anciennes sessions du dossier ne servent plus.
- **Méthode du second bot** adoptée (D-134) : fiche de conception validée avant le code (`etapes/`), petits lots, relecture indépendante go / no go, tests qui rejouent le réel, simulateur de nuit, essai guidé, rapport d'essai automatique, questions juste après l'action. Écrite dans `CLAUDE.md`, les règles en vigueur et `PLAN.md`.
- Règle de la hache (D-135) : outil de tier X = niveau X + 1 ; la hache Emarium de Julien (T3) coupe le T4.
- Rapport à Julien : `echanges/2026-12-18-rapport-julien.md` (jeton, avis sur le second bot, jalons).

## À faire ensuite, dans l'ordre
1. **Ce soir, avec Julien** : oublier le jeton et refaire le code e-mail (PARAMÈTRES → Compte), relancer le bot. S'il se connecte : essai de la v0.5.7 (chariot au milieu d'arbres T3 ou T4, loin des ateliers, F6 puis F3 ; réussi si 5 arbres enchaînés et arrêt propre). Si le nouveau jeton est refusé : étudier la nouvelle méthode de connexion (première fiche d'étape).
2. Première fiche d'étape `E-001` pour le chantier 4 (récolte en chaîne fiable + rapport d'essai automatique), selon le résultat de l'essai.
3. Chantiers 5 à 8 de `PLAN.md`.

## À vérifier en jeu (prouvé seulement par les tests)
- Tout le chantier 3 : enchaînement, F8 pendant un geste, lecture du chariot, 250 troncs par case.
- Mise à jour 1.1.1 : goutte bleue de la mini-carte lue, contour vert vu malgré la neige, HUD reconnu.
- Premier coup direct entre 4 et 10 cases : la visée ne porte qu'à 4 cases.

## Questions ouvertes
- Q-032 (relais bitcraftsync) : étude pas faite.
- Arbres plantés de la base de Julien : le bot a-t-il le droit de les couper ? (posée le 16/12, sans réponse).

## À ne pas toucher
- `memory/site-recettes/`, `website-recipes/` : site des recettes (en ligne en v0.1.11).
- `memory/archive/` : lecture seule.
- Les limites de 2 h / 8 h sont encore dans le code : elles partent au chantier 8, pas avant.

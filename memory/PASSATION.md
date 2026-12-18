# PASSATION — fichier roulant (réécrit en fin de chaque session)

- **Dernière session** : 2026-12-18, projet Claude « BOT BITCRAFT » (premier fil). Rien codé.
- **Version** : v0.5.7, fabriquée, 943 tests verts. **Jamais connectée** : le serveur refuse le jeton depuis le 15/12 au soir (« 401 », correctif de sécurité du studio).

## Fait le 18/12
- Passage en **projet Claude** (D-135) : un seul interlocuteur pour le bot, Claude gère GitHub. Les anciennes sessions du dossier ne servent plus.
- **Méthode du second bot** adoptée (D-134) : fiche de conception validée avant le code (`etapes/`), petits lots, relecture indépendante go / no go, tests qui rejouent le réel, simulateur de nuit, essai guidé, rapport d'essai automatique, questions juste après l'action. Écrite dans `CLAUDE.md`, les règles en vigueur et `PLAN.md`.
- Règle de la hache (D-135) : outil de tier X = niveau X + 1 ; la hache Emarium de Julien (T3) coupe le T4.
- Rapport à Julien : `echanges/2026-12-18-rapport-julien.md` (jeton, avis sur le second bot, jalons).

## À faire ensuite, dans l'ordre
1. **Fait le 18/12 au soir** : jeton refait (connexion acceptée) ; essai v0.5.7 en T1 : 3 arbres par le bot sur 2 F3, 0 mauvais objet. Défauts lus au journal : voir `etapes/E-001`.
2. **Fiche `E-001` (v0.5.8) écrite, attend le « go » de Julien** : rapport d'essai, liste noire, arbre collé, mise en vue par petits pas.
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

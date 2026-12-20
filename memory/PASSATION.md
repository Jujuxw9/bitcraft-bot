# PASSATION — fichier roulant (réécrit en fin de chaque session)

- **Dernière session** : 2026-12-20 au soir (23 h), projet Claude « BOT BITCRAFT ».
- **Version** : **v0.5.10** sur la branche `claude/v0.5.10-sac-plein-6h`, partie de la v0.5.9 (`claude/project-thread-sso23u`). `main` reste en v0.5.8. **Tests pas lancés** (le cloud n'a pas Windows) : à lancer sur le PC. `.exe` pas fabriqué. Jamais essayée en jeu.

## Fait le 20/12
- Réponses de Julien (15 h 25) → [D-136](decisions/D-136-sac-plein-arret-session-6h-depot-riverwood.md) : sac qui déborde = alerte puis arrêt ; session de 6 h ; dépôt à **Riverwood** (D-128 point 3 changé) ; reprise auto après le gardien (Q-039) : plus tard. Q-038 résolue.
- [E-009](etapes/E-009-sac-plein-arret-session-6h.md) codée : arrêt « sac plein » allumé à chaque démarrage, bulle d'alerte rouge + son Windows ; plafond de session 6 h (8 h par jour inchangé).
- Julien lance lui-même la v0.5.9 (essai annoncé le 20/12).

## À faire ensuite, dans l'ordre
1. Sur le PC : lancer les tests de la branche v0.5.10 (1049 attendus), `verifier-memoire.ps1` à 0 erreur.
2. Lire les journaux de l'essai v0.5.9 de Julien (`artifacts/release/journaux/v0.5.9/`).
3. Go de Julien, fabriquer la v0.5.10 (bot fermé), essai guidé ; fusion sur `main` seulement après un essai réussi et le go de Julien.
4. Chantier 4 suite ([PLAN.md](PLAN.md)) : vrai chariot plein, réglages ; puis chantiers 5 (trajets) et 6 (dépôt à Riverwood : sac plein ou chariot plein → chariot et/ou chèvre → cargo stockpile, stash ou coffres).

## Questions ouvertes
- Bâtiment de dépôt exact à Riverwood (stockpile, stash, coffres) : avant le chantier 6.
- [Q-039](questions-ouvertes/Q-039-reprise-seule-gardien.md) reprise seule après le gardien (plus tard) ; Q-032 (relais bitcraftsync).
- Arbres plantés de la base de Julien : le bot a-t-il le droit de les couper ? (16/12, sans réponse).

## À ne pas toucher
- `memory/site-recettes/`, `website-recipes/` : site des recettes (en ligne en v0.1.11).
- BitJita : mémoire et site seulement, hors plan du bot ; fiches hors repo (dossier du projet).
- `memory/archive/` : lecture seule.

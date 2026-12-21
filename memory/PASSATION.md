# PASSATION — fichier roulant (réécrit en fin de chaque session)

- **Dernière session** : nuit du 20 au 21/12 (contrôle final vers 6 h), projet Claude « BOT BITCRAFT ».
- **Version** : **v0.5.10** sur la branche `claude/v0.5.10-sac-plein-6h`, partie de la v0.5.9 (`claude/project-thread-sso23u`). `main` reste en v0.5.8. **Tests pas lancés** (le cloud n'a pas Windows) : à lancer sur le PC. `.exe` pas fabriqué. Jamais essayée en jeu.

## Fait le 20/12
- Réponses de Julien (15 h 25) → [D-136](decisions/D-136-sac-plein-arret-session-6h-depot-riverwood.md) : sac qui déborde = alerte puis arrêt ; session de 6 h ; dépôt à **Riverwood** (D-128 point 3 changé) ; reprise auto après le gardien (Q-039) : plus tard. Q-038 résolue.
- [E-009](etapes/E-009-sac-plein-arret-session-6h.md) codée : arrêt « sac plein » allumé à chaque démarrage, bulle d'alerte rouge + son Windows ; plafond de session 6 h (8 h par jour inchangé).
- Julien lance lui-même la v0.5.9 (essai annoncé le 20/12).

## Fait la nuit du 20-21/12
- Site des recettes **v0.1.12 fusionné dans `main`** ([PR 22](https://github.com/Jujuxw9/bitcraft-bot/pull/22), commit 3b240bd) ; mise en ligne avec Julien.
- Relecture indépendante v0.5.9 + v0.5.10 : **GO pour l'essai**, aucun bug certain. « Durée max » cochée à **15 min** par défaut (à décocher ou 360 pour une nuit) ; limite de **8 h par jour** (journée dès 6 h, jeu de Julien compris) : [Q-045](questions-ouvertes/Q-045-limite-8h-par-jour.md) ; réserve de repas F3 réglée sur **2 h** (6 h suggéré, mineur). Fiches recalées (f94702d).
- Analyse du dépôt sac plein (pas de code) : A sac à pied → coffre d'abord, puis B chariot (touche B interdite aujourd'hui), C chèvre en option. Le jeu remplit le sac avant le chariot par défaut. Questions [Q-040](questions-ouvertes/Q-040-depot-batiment-riverwood.md) à [Q-044](questions-ouvertes/Q-044-reglage-remplir-vehicule.md).

## À faire ensuite, dans l'ordre
1. Sur le PC : lancer les tests de la branche v0.5.10 (1049 attendus), `verifier-memoire.ps1` à 0 erreur.
2. Lire les journaux de l'essai v0.5.9 de Julien (`artifacts/release/journaux/v0.5.9/`).
3. Go de Julien, fabriquer la v0.5.10 (bot fermé), essai guidé ; fusion sur `main` seulement après un essai réussi et le go de Julien.
4. Chantier 4 suite ([PLAN.md](PLAN.md)) : vrai chariot plein, réglages ; puis chantiers 5 (trajets) et 6 (dépôt à Riverwood : sac plein ou chariot plein → chariot et/ou chèvre → cargo stockpile, stash ou coffres).

## Questions ouvertes
- Dépôt : Q-040 à Q-044 (avant les chantiers 5-6) ; Q-045 limite de 8 h par jour (avant une nuit).
- [Q-039](questions-ouvertes/Q-039-reprise-seule-gardien.md) reprise seule après le gardien (plus tard) ; Q-032 (relais bitcraftsync).
- Arbres plantés de la base de Julien : le bot a-t-il le droit de les couper ? (16/12, sans réponse).

## À ne pas toucher
- `memory/site-recettes/`, `website-recipes/` : site des recettes (v0.1.12 sur `main`, PR 22).
- BitJita : mémoire et site seulement, hors plan du bot ; fiches hors repo (dossier du projet).
- `memory/archive/` : lecture seule.

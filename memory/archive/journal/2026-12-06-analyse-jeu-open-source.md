# Session — 2026-12-06 — Analyse complète du jeu open source

- **Agent** : Claude Code (Opus 5.5), avec 6 sous-agents Sonnet (plan proposé, accord de Julien)
- **Durée / poste** : une session, PC de Julien ; lecture seule du clone `references/BitCraftPublic-complet/`

## Objectif
Suivre le prompt `echanges/2026-12-06-prompt-analyse-client.md` : comprendre tout le jeu (client, serveur, services, données), puis confronter au bot.

## Réalisé
- Inventaire des 200 dossiers avec un statut définitif pour chacun (`00-inventaire.md`).
- Liste complète des tables et reducers générés, par script (`code-genere*.md`).
- 6 sous-agents : architecture du client, entrées et caméra, ciblage et récolte, interface, données et rendu, serveur et services. Livrables contrôlés (aucun e-mail, jeton, mot de passe ni détail de faille écrit).
- Vérifications de Claude dans le code : Let It Run (capacité de pêche, −15 % de vitesse de récolte, `extract.rs`) ; le bot ne la lance qu'en pêchant (`AbilityPlanner`, métier de la récolte) : pas d'erreur dans le bot. La barre de la grande carte donne des coordonnées : le calcul du bot reste juste.
- `impact-sur-le-bot.md` : tableau fonction par fonction, 17 propositions classées (P2 à P18), aucune appliquée.
- `README.md` du dossier : index et compte rendu en 30 lignes.
- Q-004 complétée (réponse officielle) ; index, sources, liens, `analyse-bitcraftpublic.md`, `references/README.md` mis à jour.
- Rien compilé, rien lancé, `src/` non modifié.

## Décisions prises (liens D-NNN)
Aucune. Plan de lecture validé par Julien (6 sous-agents Sonnet).

## Questions ouvertes créées (liens Q-NNN)
- [Q-033](../../questions-ouvertes/Q-033-reglages-du-jeu-julien.md) — réglages du jeu de Julien.
- [Q-034](../../questions-ouvertes/Q-034-propositions-jeu-open-source.md) — propositions à appliquer.

## Prochaines étapes
- Julien choisit les propositions (Q-034) et répond à Q-033.
- Trois failles possibles (chat, authentification, terrain) : à signaler à Clockwork Labs par Julien s'il le veut (`SECURITY.md`), aucun détail écrit.
- Essai en jeu : rendu du contour, durée de W, rotation par les flèches.

## Suite (réponses de Julien, 06/12)
- Q-033 en partie répondue : mini-carte verrouillée au nord, thème sombre, Foresterie ≈ 57.
- Carte aux couleurs officielles : validée → [D-100](../../decisions/D-100-carte-couleurs-officielles.md) (à coder).
- `resume-technique.md` : résumé technique autonome, demandé par Julien pour son autre bot.

## Suite (demande de Julien : prendre du recul, 06/12 au soir)
- Contrôle : réponses déjà données retrouvées (mode de contrôle par défaut, touches) et notées dans Q-033 ; questions de la nuit du 27/11 triées dans le résumé global.
- Une autre conversation a préparé 17 tâches pour le 07/12 (`taches-planifiees/2026-12-07/plan.md`, première à 3 h) : non modifiées ici.
- `architecture-cible.md` : visée calculée (caméra du jeu : 60°, 32°, distance 53), moteur à part de la fenêtre, jumeau du serveur (SDK officiel, sans reducers). Choix : [Q-035](../../questions-ouvertes/Q-035-direction-architecture.md).
- Choix de Julien : tâches du 07/12 telles quelles, nouvelle architecture ensuite → [D-101](../../decisions/D-101-architecture-apres-taches-0712.md).

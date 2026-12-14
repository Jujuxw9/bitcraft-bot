# Mémoire du projet bitcraft-bot — INDEX

Ce dossier contient toute la mémoire du projet. Il doit être compréhensible par n'importe quel agent IA (Claude chat, Claude Code, autre) et par Julien.

## Règles de mise à jour

1. Tout agent (Claude chat, Claude Code, autre) lit `memory/README.md` puis `echanges/resume-global.md` avant toute action.
2. Toute décision validée par Julien devient un fichier `decisions/D-NNN-*.md`. Une décision remplacée passe au statut « Remplacée par D-NNN », elle n'est jamais supprimée.
3. Toute interrogation non tranchée devient `questions-ouvertes/Q-NNN-*.md`. Une fois tranchée : statut « Résolue → D-NNN ».
4. Chaque session de travail ajoute un fichier dans `journal/` et met à jour `echanges/resume-global.md`.
5. Identifiants séquentiels, jamais réutilisés. Dates au format ISO `AAAA-MM-JJ`.
6. Ne pas inventer : ce qui n'est pas vérifié est marqué « À vérifier ».

Règle de découpage : dès qu'un fichier dépasse ~300 lignes ou mélange plusieurs sujets, le découper et mettre l'index à jour. Le `README.md` de chaque dossier sert d'index.

## Rôle de chaque dossier

| Dossier | Rôle |
|---|---|
| `00-contexte/` | Contexte stable : projet, matériel, règles du jeu et risques |
| `decisions/` | Décisions validées (une par fichier, `D-NNN`) |
| `questions-ouvertes/` | Questions non tranchées (une par fichier, `Q-NNN`) |
| `journal/` | Une entrée par session de travail |
| `echanges/` | Détail des conversations + résumé global à jour |
| `technique/` | Architecture, analyses de code, sources |
| `tests/` | Comptes rendus de tests (`T-AAAAMMJJ-NN`) |
| `site-recettes/` | Site des recettes (session à part) : cadrage, proposition, maquette, mise en ligne, améliorations ; index dans son `README.md` |
| `taches-planifiees/` | Tâches planifiées (sessions lancées seules) : règles, prompts, état (D-067) |

## Liste des fichiers

### 00-contexte/
- [projet.md](../00-contexte/projet.md) — porteur, but, usage, jeu
- [materiel.md](../00-contexte/materiel.md) — PC de Julien
- [regles-et-risques.md](../00-contexte/regles-et-risques.md) — règles BitCraft, risque accepté, interdits du projet

### decisions/
- [README.md](../decisions/README.md) — tableau D-001 à D-124

### questions-ouvertes/
- [README.md](../questions-ouvertes/README.md) — tableau Q-001 à Q-037

### journal/
- [README.md](journal/README.md) — liste des sessions

### echanges/
- [resume-global.md](echanges/resume-global.md) — **à lire en premier**
- [2026-11-15-cadrage-initial.md](echanges/2026-11-15-cadrage-initial.md) — session de cadrage n°1
- [2026-11-15-prompt-init-repo.md](echanges/2026-11-15-prompt-init-repo.md) — prompt d'initialisation du repo (archive)
- [2026-11-16-feuille-de-route.md](echanges/2026-11-16-feuille-de-route.md) — prochaines étapes, captures et infos demandées à Julien
- [2026-11-16-demande-captures-lot5.md](echanges/2026-11-16-demande-captures-lot5.md) — lot 5 : captures et vidéos précises demandées
- [2026-11-16-demande-lot6.md](echanges/2026-11-16-demande-lot6.md) — lot 6 : reste du lot 5, captures avec Num 0
- [2026-11-18-essai-h1.md](echanges/2026-11-18-essai-h1.md) — essai H1 (fait : lecture OK, ordre bot → jeu)
- [2026-11-18-essai-h2.md](echanges/2026-11-18-essai-h2.md) — essais H2 (v0.3.11, v0.3.12 : faits)
- [2026-11-19-essai-v0314.md](echanges/2026-11-19-essai-v0314.md) — essai v0.3.14 (archive, version dépassée) (overlay, Num 5, sac et banques, recettes)
- [2026-11-19-essai-v0315.md](echanges/2026-11-19-essai-v0315.md) — essai v0.3.15 (archive, version dépassée) (repas automatique, images des recettes)
- [2026-11-19-essai-v0316.md](echanges/2026-11-19-essai-v0316.md) — essai v0.3.16 (onglets regroupés, bonus actifs)
- [2026-11-19-essai-v0317.md](echanges/2026-11-19-essai-v0317.md) — essai v0.3.17 (fait : formats et % du métier vérifiés)
- [2026-11-19-essai-v0318.md](echanges/2026-11-19-essai-v0318.md) — essai v0.3.18 (archive, version dépassée) (thème, repas auto actif, Num 5, fermeture)
- [2026-11-19-passation-session-14.md](echanges/2026-11-19-passation-session-14.md) — passation vers la session 14 (traitée)
- [2026-11-19-essai-v0319.md](echanges/2026-11-19-essai-v0319.md) — essai v0.3.19 (fait : journal des tâches OK, image du jeu et icônes en panne → v0.3.20)
- [2026-11-19-essai-v0320.md](echanges/2026-11-19-essai-v0320.md) — essai v0.3.20 (pas fait : Julien juge que ce n'est pas utile)
- [2026-11-19-plan-recolte-auto.md](echanges/2026-11-19-plan-recolte-auto.md) — **plan de bataille de la récolte automatique** (étapes R1 à R7, validé : D-049)
- [2026-11-19-passation-recolte-auto.md](echanges/2026-11-19-passation-recolte-auto.md) — **passation** : prompt pour le nouveau chat (R1 à R7)
- [2026-11-19-essai-v040.md](echanges/2026-11-19-essai-v040.md) — essai v0.4.0 (fait le 22/11 : formule de la caméra pas fiable, voir l'analyse de la visée)
- [2026-11-22-essai-v041.md](echanges/2026-11-22-essai-v041.md) — essai v0.4.2 (fait le 22/11 : connexion pas reconnue, lectures de texte en même temps → v0.4.3)
- [2026-11-23-essai-v043.md](echanges/2026-11-23-essai-v043.md) — essai v0.4.3 (fait le 23/11 : fenêtres OK, cône figé après W, 20 « écran inconnu » en chasse)
- [2026-12-13-passation-nouveau-claude.md](echanges/2026-12-13-passation-nouveau-claude.md) — passation : état réel de la v0.5.2, défauts connus, ordre du travail
- [2026-12-12-pour-le-second-bot.md](../echanges/2026-12-12-pour-le-second-bot.md) — échange avec le second bot de Julien (dépôt privé) : idées prises, constats donnés
- [2026-11-23-essai-v044.md](echanges/2026-11-23-essai-v044.md) — essai v0.4.4 (archive, version dépassée) (sprint, barre d'action, sacs au sol, contrôle après W)
- [2026-11-23-passation-v044.md](echanges/2026-11-23-passation-v044.md) — **passation** : prompt pour le prochain chat (après la v0.4.4)
- [2026-11-23-passation-v045.md](echanges/2026-11-23-passation-v045.md) — **passation** après la v0.4.5 (module « @GPT » branché, envoi réel ; chat ouvert reconnu ; prochaines étapes).
- [2026-11-23-passation-v046.md](echanges/2026-11-23-passation-v046.md) — **passation** après la v0.4.6 (recettes en logigramme ; chat qui marche ; W à revoir ; prochaines étapes).
- [2026-11-23-passation-v047.md](echanges/2026-11-23-passation-v047.md) — **passation** après la v0.4.7 (chat dans 4 canaux par les commandes du jeu ; prochaines étapes).
- [2026-11-23-prompt-chatbot.md](echanges/2026-11-23-prompt-chatbot.md) — **prompt** de la session chatbot (module « @GPT », en parallèle de la session principale : zone de fichiers, versions, règles).
- [2026-11-25-prompt-reprise-opus.md](echanges/2026-11-25-prompt-reprise-opus.md) — **prompt** de reprise pour une session Opus 5.5 : analyser les journaux de la v0.4.10, faire le bilan, puis demander les nouvelles fonctionnalités.
- [2026-11-25-demandes-julien-session-28.md](echanges/2026-11-25-demandes-julien-session-28.md) — **demandes de Julien** du 25/11 et du 26/11 (fenêtre du bot, capacités, archive du chat, carte, démarrage automatique, voyageurs, exploration automatique), bilans des journaux, plan validé (D-064, D-066).
- [2026-12-06-prompt-analyse-client.md](echanges/2026-12-06-prompt-analyse-client.md) — **prompt d'analyse complète du jeu open source** (client Unity, serveur, services ; publié le 04/12), pour une autre session : méthode exhaustive, règles, livrables dans `technique/jeu-open-source/`.
- [2026-12-01-bilan-overlay.md](echanges/2026-12-01-bilan-overlay.md) — **bilan pour Julien** du chantier overlay (v0.4.42) : changements, touches F1 à F8, essai du soir, choix faits, questions en suspens.
- [2026-11-26-passation-session-28.md](echanges/2026-11-26-passation-session-28.md) — passation de la session 28 (traitée en session 29) : phrase de reprise, état (v0.4.15, tâches planifiées du 26/11), à vérifier, plus tard (caméra, exploration).
- [2026-11-26-methode-site-recettes.md](../echanges/2026-11-26-methode-site-recettes.md) — **site des recettes** : méthode proposée (cadrage, données du bot, site statique, maquette d'abord), réponses de Julien du 26/11 00:34.
- [2026-11-26-prompt-site-recettes.md](../echanges/2026-11-26-prompt-site-recettes.md) — **prompt de la session « site des recettes »** (à coller dans un nouveau chat) : contexte, méthode, questions de départ, règles.
- [2026-11-26-demande-deplacement-carte.md](echanges/2026-11-26-demande-deplacement-carte.md) — **demande de Julien (plus tard)** : clic droit sur la carte du bot, « Se déplacer ici » ou « Aller à cette ressource », chemin sans escalade.
- [2026-11-26-passation-session-29.md](echanges/2026-11-26-passation-session-29.md) — passation de la session 29 (traitée ; remplacée par la passation de la nuit du 27/11) : phrase de reprise, v0.4.19 à v0.4.22, questions en attente (Riverwood, essai v0.4.22), plus tard.
- [2026-11-27-passation-nuit.md](echanges/2026-11-27-passation-nuit.md) — **passation après la nuit du 27/11** (à lire pour reprendre) : phrase de reprise, v0.4.25 à v0.4.33, essais à faire avec Julien, questions.
- [2026-11-28-passation-site-recettes.md](../echanges/2026-11-28-passation-site-recettes.md) — **passation du site des recettes** (à lire pour reprendre le site) : phrase de reprise, site en ligne v0.1.1, améliorations D-090, méthode et pièges.
- [2026-11-24-prompt-session-taches.md](echanges/2026-11-24-prompt-session-taches.md) — **prompt** de la session « tâches » (Sonnet, quota réduit : onglet Voyageurs, bugs Recettes, tâches au fil de l'eau).
- [2026-11-24-reprise-apres-compact.md](echanges/2026-11-24-reprise-apres-compact.md) — phrase de reprise après le /compact de la session « tâches » et état de la v0.4.13.

### technique/
- [README.md](../technique/README.md) — index
- [architecture.md](../technique/architecture.md) — architecture logicielle cible ; suite : [architecture-suite.md](../technique/architecture-suite.md) (sections 18 à 47) puis [architecture-suite-2.md](../technique/architecture-suite-2.md) (sections 48 et suivantes, **nouvelles versions ici**)
- [capacites.md](../technique/capacites.md) — capacités de la barre d'action (v0.4.17)
- [deplacement-etude.md](../technique/deplacement-etude.md) — étude du déplacement automatique (T-09, 27/11)
- [controle-depot-2026-11-27.md](../technique/controle-depot-2026-11-27.md) — contrôle complet du dépôt (T-15, v0.4.33)
- [analyse-carte-bitjita-2026-11-26.md](../technique/analyse-carte-bitjita-2026-11-26.md) — analyse de la carte de bitjita.com
- [analyse-bitcraftpublic.md](../technique/analyse-bitcraftpublic.md) — analyse du code serveur
- [client-profond/README.md](../technique/client-profond/README.md) — **analyse profonde du client (nuit du 11/12)** : fiches exactes par sujet, puis recadrage
- [jeu-open-source/README.md](../technique/jeu-open-source/README.md) — **analyse complète du jeu open source (06/12)** : compte rendu, index, [impact sur le bot](../technique/jeu-open-source/impact-sur-le-bot.md)
- [sources.md](../technique/sources.md) — liens analysés
- [liens-utilises.md](../technique/liens-utilises.md) — tous les liens utilisés, classés
- [hybride/architecture-serveur.md](../technique/hybride/architecture-serveur.md) — brique Server, v0.3.5 à v0.4.5 (sections 17 à 39) ; suite : [hybride/architecture-serveur-suite.md](../technique/hybride/architecture-serveur-suite.md) (sections 40 et suivantes)
- [hybride/](../technique/hybride/README.md) — voie hybride : plan, livrables, constats (D-039)
- [hybride/analyse-visee-2026-11-22.md](../technique/hybride/analyse-visee-2026-11-22.md) — **analyse de la visée après l'essai R1** : méthode fiable, prochaines étapes, améliorations
- [reglages-du-jeu.md](../technique/reglages-du-jeu.md) — réglages du jeu lus dans le registre, 4 à changer ? (Q-026)
- [chat-gpt.md](../technique/chat-gpt.md) — **étude du module « @GPT »** (répondre dans le chat avec Claude Haiku) : lecture du chat, envoi, risques (Q-027)
- [analyse-captures-2026-11-16.md](../technique/analyse-captures-2026-11-16.md) — analyse des captures (lots 1 à 4)
- [interface-du-jeu.md](../technique/interface-du-jeu.md) — fenêtres internes du jeu (déplaçables, superposées)
- [analyse-lot5-2026-11-16.md](../technique/analyse-lot5-2026-11-16.md) — journaux v0.2.2, patch 1.0, lot 5 et vidéos

### taches-planifiees/
- [README.md](taches-planifiees/README.md) — **règles communes** des tâches planifiées, heures, prompts
- [etat.md](taches-planifiees/etat.md) — état de chaque tâche (démarrée, finie, questions pour Julien)
- [T-01-v0416-archive-chat.md](taches-planifiees/T-01-v0416-archive-chat.md), [T-02-v0417-capacites.md](taches-planifiees/T-02-v0417-capacites.md), [T-03-v0418-carte.md](taches-planifiees/T-03-v0418-carte.md), [T-04-verification-memoire.md](taches-planifiees/T-04-verification-memoire.md) — prompts des quatre tâches du 26/11 (T-04 : vérification de la mémoire en lecture seule)
- [nuit-2026-11-27-regles.md](taches-planifiees/nuit-2026-11-27-regles.md), [bilan-nuit-2026-11-27.md](taches-planifiees/bilan-nuit-2026-11-27.md) — nuit du 27/11 (T-05 à T-16, D-081) : règles communes et **bilan de la nuit** (résumé pour Julien en tête) ; fiches `T-05` à `T-16` dans le même dossier

### tests/
- [README.md](tests/README.md) — tableau des tests (T-20261116-01 à T-20261123-02 ; ensuite : résultats dans les journaux et `taches-planifiees/etat.md`)

# Jeu open source : analyse complète (06/12)

Analyse du dépôt BitCraftPublic publié en entier le 04/12/2026 (client Unity, serveur, services), faite le 06/12 selon le prompt [2026-12-06-prompt-analyse-client.md](../../archive/echanges/2026-12-06-prompt-analyse-client.md). Méthode : inventaire, puis 6 sous-agents Sonnet (accord de Julien), contrôle et confrontation au bot par Claude (Opus). Lecture seule : rien compilé, rien lancé, aucun asset copié.

## Index

- [changements-1.1.md](changements-1.1.md) — **jeu 1.1 (20/12) comparé à notre copie du 04/12** : effets pour le bot et 5 améliorations proposées
- [architecture-cible.md](architecture-cible.md) — **proposition d'architecture** (visée calculée, moteur à part, jumeau du serveur) ; choix : Q-035
- [resume-technique.md](resume-technique.md) — **résumé technique autonome** (à donner à un autre agent ou bot)
- [00-inventaire.md](00-inventaire.md) — 200 dossiers, nombre de fichiers par type, statut de lecture de chacun
- [client-architecture.md](client-architecture.md), [suite](client-architecture-suite.md) — démarrage, connexion, abonnements, boucle du jeu, coordonnées, intérieurs
- [entrees-et-camera.md](entrees-et-camera.md), [suite](entrees-et-camera-suite.md) — toutes les touches, remappages (registre), caméra, recentrage, cône de la mini-carte
- [ciblage-et-recolte.md](ciblage-et-recolte.md), [suite](ciblage-et-recolte-suite.md) — survol, contour (couleurs), Interact, curseurs, récolte coup par coup, capacités, déplacement, chariot
- [interface.md](interface.md), [interface-panneaux.md](interface-panneaux.md) — UI Toolkit, HUD, mini-carte, grande carte, erreurs, barre d'action, chat, marché, fenêtres
- [donnees-statiques.md](donnees-statiques.md), [suite](donnees-statiques-suite.md) — valeurs des données du jeu (Q-004), arbres T1-T5, outils, paramètres
- [rendu-des-ressources.md](rendu-des-ressources.md) — modèles, LOD, arbres et fougères à l'écran, biomes, jour et nuit, traductions
- [serveur-changements.md](serveur-changements.md), [suite](serveur-changements-suite.md) — serveur : changements depuis le 13/11, vérifications, agents
- [services.md](services.md), [suite](services-suite.md) — ApiServer, RelayServer, WorldMapClient (couleurs des biomes), MobMonitorClient, BotClient
- [code-genere.md](code-genere.md), [reducers](code-genere-reducers.md), [global](code-genere-global.md) — liste complète des tables et reducers
- [impact-sur-le-bot.md](impact-sur-le-bot.md) — **tableau fonction par fonction et propositions classées** (rien appliqué)

## Compte rendu (ce qu'on a appris)

1. Le dépôt contient tout le jeu : client Unity (≈ 2 700 fichiers C# écrits à la main, 3 500 générés), serveur Rust, services, et ≈ 50 000 fichiers de données.
2. **Q-004 : les valeurs des données du jeu sont dans le dépôt** (`StaticData`). Le serveur les publie dans les tables `*_desc`, que le bot peut lire.
3. Le client ouvre deux connexions (global puis région) avec le même jeton ; la région vient de `user_region_state`.
4. Il s'abonne table par table et chunk par chunk (3 × 3 chunks pour les entités, 5 × 5 pour le terrain) : la méthode du bot depuis la v0.4.19 est la bonne.
5. La règle « bot avant le jeu » est confirmée et expliquée (« Stale connection » → « Logged in elsewhere »).
6. Déconnexion automatique après 30 min sans action ; chaque coup de récolte remet le compteur à zéro.
7. Coordonnées N/E du HUD : formule exacte trouvée (arrondi hexagonal puis division par 3).
8. Toutes les touches par défaut sont connues. Interact n'a pas de touche par défaut (M est un choix de Julien) ; il agit au relâchement, sur l'objet sous la souris.
9. La caméra est maison : W (recentrage) remet zoom, inclinaison et direction derrière le personnage en 0,3 s. S et Z avant W sont inutiles.
10. Le cône de la mini-carte ne bouge qu'après une rotation manuelle, jamais après W : c'est la cause du « cône figé ».
11. Q et D (AZERTY) ou les flèches tournent la vue sans bouger le personnage (mode « clic pour bouger »).
12. Survol : l'objet dont le collider est le plus proche de la caméra gagne ; l'arbre n'a qu'un collider de tronc.
13. Contour : vert (utilisable), rouge (refusé), orange, bleu ; largeur 2 px. Survoler une ressource met aussi en vert les déployables du joueur à ≤ 15 cases.
14. Sur le chariot du joueur, Interact = Monter : explication du piège du premier coup.
15. Fougère = autre ressource (machette T2) ; sans machette, son contour est rouge.
16. Récolte : `target_update`, puis `extract_start` et `extract` à chaque coup ; le jeu n'enchaîne pas après un manque d'endurance.
17. Le serveur refuse un coup donné avant 95 % de sa durée ; il vérifie la portée et la cohérence du temps.
18. Au-delà de T1, il faut aussi le niveau de Foresterie (20, 30, 40, 50). Nouveau le 04/12 : certaines récoltes exigent un bonus.
19. Jeune et mûr sont deux ressources distinctes. Chêne et hêtre T1 repoussent après 10 min **ailleurs dans le même morceau** (corrigé le 12/12, [fiche 10](../client-profond/10-monde.md)).
20. Grande carte : la barre du bas donne les coordonnées sous la souris, pas une échelle ; « Set destination » = clic gauche.
21. Panneau de la cible crème ou sombre = thème de l'interface (couleurs exactes connues).
22. Erreurs : bandeau 3 s en haut au centre ; le serveur publie aussi `player_notification_event`.
23. Jour 5 700 s + nuit 1 200 s ; heure calculable depuis l'heure du serveur.
24. Couleurs officielles des 19 biomes connues (`WorldMapClient`).
25. Le français existe dans le jeu (25 466 lignes) ; le jeu de Julien reste en anglais.
26. Aucune détection de macro dans le client ; le signalement par les joueurs existe. **Corrigé le 12/12** : le studio repère aussi les robots par le temps en ligne ([fiche 11](../client-profond/11-regles-du-serveur.md)).
27. Le README du dépôt interdit tout logiciel tiers avec le jeu : même risque qu'avant (D-001), mais écrit.
28. Trois failles possibles repérées : aucun détail écrit, à signaler à Clockwork Labs si Julien le veut.
29. Propositions classées dans [impact-sur-le-bot.md](impact-sur-le-bot.md) ; choix de Julien : [Q-034](../../questions-ouvertes/Q-034-propositions-jeu-open-source.md).
30. Réglages du jeu de Julien à connaître : [Q-033](../../questions-ouvertes/Q-033-reglages-du-jeu-julien.md).

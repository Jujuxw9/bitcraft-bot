# Session du 28/11 : recadrage D-091, carte et zoom (v0.4.34 à v0.4.36), overlay F1 à F8 (v0.4.37)

- **Date** : 2026-11-28, 13 h 40 à 18 h 45
- **Agent** : Claude Code (Opus 5.5), plus un agent mémoire (Sonnet) lancé avec l'accord de Julien

## Objectif
Reprendre après la nuit du 27/11, faire marcher « Se déplacer ici », puis recentrer le bot sur des tâches commandées depuis le jeu (D-091).

## Réalisé
- **v0.4.34** : touche de la grande carte = « , » AZERTY (0x32). La touche 0x34 n'ouvrait rien.
- **v0.4.35** : seuils de mesure de la carte élargis (zoom habituel de Julien : 0,86 case par pixel).
- **v0.4.36** : zoom de la grande carte à la molette selon la distance ; clic jamais à moins de 40 pixels du personnage ; arrivée jugée sur la destination acceptée par le jeu ; blocage « carte restée ouverte » levé si l'image montre la carte fermée.
- **Essai v0.4.36 (15 h 45 à 15 h 57)** : 3 trajets sur 5 arrivés à moins d'1 case (1,1 ; 0,5 ; 0,8). Échecs :
  - limite de 20 gestes par minute atteinte pendant le zoom, puis frappe de Julien ;
  - zoom trop fin (0,02 case par pixel), mesure refusée (« échelles différentes »).
- **v0.4.37** :
  - menu de l'overlay commandé par F1 à F8 (navigation horizontale) ;
  - tâches « Récolter du bois · palier » et « Aller à l'arbre le plus proche » ;
  - F7 pause / reprise, F8 arrêt propre ;
  - ligne d'état toujours visible ;
  - mouvements de mesure hors de la limite par minute ;
  - zoom le plus fin visé : 0,05 case par pixel.
  - Tests 775 sur 775. Démarrage réel du .exe fait, jeu fermé : connexion au serveur, aucune erreur, fermeture propre.
- Mémoire : D-092, architecture (sections 38 et 39), résumé global. L'agent mémoire a relevé des écarts ; ses corrections mécaniques sont faites (dates de D-061 à D-063, état de l'architecture, touche 0x34 marquée dépassée).

## Décisions prises (liens D-NNN)
- D-091 : recadrage (tâches, overlay F1 à F8, fenêtre bot pour regarder).
- D-092 : choix par défaut de la v0.4.37, pris en l'absence de Julien, à confirmer à l'essai.

## Questions ouvertes créées (liens Q-NNN)
- Q-030, résolue par D-091.

## Prochaines étapes
- Essai de la v0.4.37 avec Julien :
  - F1 ouvre le menu ;
  - tâche « Récolter du bois T2 » ;
  - F8 pendant un trajet ;
  - vérifier que le jeu ignore F1 à F8.
- Points « à trancher par Julien » du rapport `2026-11-28-verification-memoire.md` (notes sur D-061, D-064, D-068, D-073, D-043 ; Q-029, Q-001, Q-018).
- Retirer l'onglet CHAT, simplifier la fenêtre bot, enchaîner plusieurs tâches.
- Accès à l'écran pour les essais de Claude (computer use) : à activer par Julien.

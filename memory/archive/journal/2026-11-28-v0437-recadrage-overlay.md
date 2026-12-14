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

- **Essai v0.4.37 (18 h 25)** :
  - Touches F1 à F8 et F8 bien vues ; trajet court réussi (0,5 case).
  - Un trajet long s'est arrêté « bloqué » à 2,7 cases.
  - Distance des arbres mal affichée (petites cases du serveur).
- **v0.4.38** :
  - Premier coup donné par le bot (D-093) : contour vert mesuré sur 268 captures (survol 1 246 pixels, sans survol 0 en médiane).
  - Deuxième trajet si le premier s'arrête avant l'arbre ; distance corrigée.
  - Tests 780 sur 780 ; démarrage réel OK (jeu fermé).

- **Essai v0.4.38 (18 h 45 à 19 h 05)** :
  - Cône jamais lu (fond de forêt sombre) : pas de premier coup par le bot.
  - Reprise des récoltes OK tant que la caméra ne bouge pas.
  - F1 à F8 ignorées par le jeu.
- **v0.4.39** : séquence S, Z, W de Julien (D-094), lecture du cône en forêt, recherche relancée quand la reprise est bloquée.
  - Tests 785 sur 785.
  - Pas d'essai de démarrage : le jeu était ouvert, et lancer le bot l'aurait éjecté.
  - Incident : un script a vidé `Directory.Build.props` ; restauré depuis Git avant la fabrication.
- Liste de l'agent mémoire appliquée avec l'accord de Julien : notes sur D-043, D-061, D-064, D-068, D-073 ; Q-029 point 1 tranché ; Q-001 et Q-018 closes.

## Décisions prises (liens D-NNN)
- D-094 : caméra remise par S, Z, W avant toute recherche à l'écran.
- D-093 : premier coup par le bot, objectif d'une nuit en forêt.
- D-091 : recadrage (tâches, overlay F1 à F8, fenêtre bot pour regarder).
- D-092 : choix par défaut de la v0.4.37, pris en l'absence de Julien, à confirmer à l'essai.

## Questions ouvertes créées (liens Q-NNN)
- Q-030, résolue par D-091.
- Q-031 : chariot (Maj + V) pour le bois, aujourd'hui interdit.

## Prochaines étapes
- Essai de la v0.4.38 avec Julien : premier coup donné par le bot sur 3 arbres T2 (journal « Premier coup »).
- « Récolter la zone » (arbres enchaînés), sécurité de nuit, puis le chariot (Q-031).
- Points « à trancher par Julien » du rapport `2026-11-28-verification-memoire.md` (notes sur D-061, D-064, D-068, D-073, D-043 ; Q-029, Q-001, Q-018).
- Retirer l'onglet CHAT, simplifier la fenêtre bot, enchaîner plusieurs tâches.
- Accès à l'écran pour les essais de Claude (computer use) : à activer par Julien.

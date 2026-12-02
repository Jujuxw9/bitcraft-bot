# 2026-12-02 (soir) — v0.4.44 : outils de la ceinture, rayon de 40 cases, overlay à 4 pages

- Agent : Claude Code (Opus 5.5)

## Fait
- Lecture du journal de la v0.4.43 (essais de Julien) :
  - 18 h 55 : arbre visé derrière la caméra (140°) ; 110 points survolés en 2 min 42 s ; 4 contours vus, tous refusés à cause des fougères et lichens autour (772 « autres ressources ») ;
  - 19 h 04 : pause de Julien ;
  - 3 sapins coupés normalement.
- La règle des outils est vérifiée dans le code du serveur et dans les données du jeu (`tool_desc`) : hache en Pyrelite = niveau 3 = bois T1 à T3.
- v0.4.44 (D-098) :
  - outils de la ceinture ;
  - carte filtrée ;
  - rayon de 40 cases ;
  - mémoire de 30 jours ;
  - overlay à 4 pages, Journal sur plusieurs lignes, Système rempli ;
  - une couleur par palier ;
  - premier coup : souris vers les arbres devant la caméra, boîte par différence.
- Bulles de notification (demande de Julien) :
  - à droite sous la mini-carte, plus petites ;
  - titre court et détail (`ToastText.Split`) ;
  - rendu vérifié dans une image, sans lancer le bot.
- Tests : 880 sur 880.
- **.exe pas encore fabriqué** : le bot v0.4.43 et le jeu tournaient (Julien en jeu).

## Pour la suite
- Fabriquer le .exe quand Julien a fermé le bot (`tools/publier-version.ps1`).
- Essai : RAM du bot avec le rayon de 40 cases ; premier coup avec des arbres devant la caméra.
- Question à Julien : comment tourner la caméra sans bouger le personnage (touches, clic de molette) ?
- À vérifier : les couleurs des paliers sont-elles celles du jeu ?

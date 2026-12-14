# 2026-12-02 — v0.4.43 : premier coup prudent

- Agent : Claude Code (Opus 5.5)
- Durée : environ 1 h

## Fait
- Topo du chantier overlay du 01/12 (10 tâches passées, v0.4.42). Julien garde le nouvel overlay tel quel. Bilan corrigé : écran 1920 × 1080, pas 2560 × 1440.
- Lecture des journaux v0.4.41 et v0.4.42 :
  - 30/11 : 2 réussites sur 3 ;
  - 01/12 18 h 58 : M sur le chariot (« déplacement en véhicule »), arrêt ;
  - 01/12 20 h 37 : 2 M sans effet (cuisines) ;
  - 01/12 22 h 37 à 23 h 15 : 7 sapins mûrs coupés avec la reprise.
- Cause : M au premier contour vert, alors que tout objet utilisable a le même contour.
- Essai du curseur Windows (`tools/essai-curseur.ps1`, lecture seule) : en jeu, le curseur est caché (poignée 0). Le jeu dessine le sien. Point 1 abandonné.
- v0.4.43 (D-097) :
  - survol sans appuyer ;
  - choix du contour par les objets du serveur ;
  - chariot évité (sa position est lue sur le serveur) ;
  - une seule tentative ;
  - petits pas de caméra retirés.
- Tests : 882 sur 882. Le .exe est fabriqué.
- Pas d'essai réel : le jeu était ouvert (le bot ne doit pas se connecter après le jeu).

## Pour la suite
- Essai de Julien : 3 à 5 premiers coups avec le chariot sorti à côté. Lire les lignes « contour en … : refusé / possible ».
- Ajuster les marges (18° et 15°) d'après ces lignes.
- Piste : hache dessinée par le jeu dans la capture (À vérifier).

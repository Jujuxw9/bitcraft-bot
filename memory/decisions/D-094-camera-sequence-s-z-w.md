# D-094 — Caméra remise par S, Z, W (deux fois) avant toute recherche à l'écran ; cône lu en forêt

- **Statut** : Validée
- **Date** : 2026-11-28
- **Validée par** : Julien (essai de la v0.4.38, 28/11 vers 19 h)
- **Liens** : D-093 (premier coup par le bot), D-057 (W), D-052 (visée fiable), Q-031 (chariot)
- **Remplacée en partie** : la séquence S, Z, W est remplacée par W seul (D-104, v0.4.48).

## Contexte
Essai de la v0.4.38 : le bot n'a jamais trouvé l'arbre seul. Deux causes :
- **Le cône de la mini-carte n'a jamais été lu.** En forêt, le fond de la mini-carte est vert sombre, et le lecteur s'attendait au fond olive de la prairie.
- **Le cône ne se met pas à jour après W seul.** C'est le constat de Julien : il ne montre pas où regarde la caméra.

Julien constate aussi :
- La reprise marche tant que la caméra n'a pas bougé (souris déplacée sans clic : OK).
- Après un mouvement de caméra, plus rien ne marche.

## Décision
1. **Avant de chercher quoi que ce soit à l'écran**, le bot fait la séquence de Julien : petit pas S, petit pas Z, W, deux fois. Le personnage bouge un peu, le cône se met à jour, puis la caméra se remet derrière le personnage.
2. **Si l'arbre est hors de vue** : petit pas vers lui (D à droite, Q à gauche, S derrière), puis W. Deux fois au plus.
3. **Lecture du cône** :
   - Le fond sombre de la forêt compte comme du fond.
   - 60 pixels clairs suffisent pour le premier coup (80 ailleurs).
   - Deux lectures de suite doivent être d'accord, à 10° près.
4. **Reprise bloquée par la caméra pendant une tâche du bot** : le bot refait lui-même la recherche, au lieu de demander un clic.

## Alternatives écartées
- Clic molette et souris vers le bas pour recaler la caméra : proposé puis écarté par Julien (« oublie le clic molette »).

## Conséquences
- v0.4.39 : `ActionController.HoldAsync` (touche tenue de 60 à 600 ms), `MainWindow.FirstHit.cs` (`RecenterCameraAsync`, `ReadOffsetAsync`, `RetryFirstHitAsync`), `MinimapCone.Read(..., minPixels)`.
- Réponses de Julien du même message :
  - chariot à faire plus tard, avec soin pour le sortir et le ranger (Q-031) ; bateau toujours interdit ;
  - première nuit sans chariot, inventaire plein = arrêt propre ;
  - le jeu ne réagit pas à F1 à F8.
- **À vérifier en jeu** : la séquence met-elle bien le cône à jour ? Faut-il tenir les touches plus longtemps que 160 ms ?

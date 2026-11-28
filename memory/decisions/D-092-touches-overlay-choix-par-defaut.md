# D-092 — Overlay F1 à F8 (v0.4.37) : choix pris par défaut en l'absence de Julien

- **Statut** : Validée (choix par défaut, à confirmer par Julien à l'essai)
- **Date** : 2026-11-28
- **Validée par** : Julien, par délégation (« propose deux choix et prends celui que tu recommandes », 28/11 vers 18 h)
- **Liens** : D-091 (recadrage), D-089 (premier coup laissé à Julien), D-086 (déplacement), D-052 (sécurité)

## Contexte
Julien part 30 minutes et demande la version de l'overlay (D-091). Pour chaque point non tranché, il demande deux choix et de prendre celui recommandé.

## Décision (choix retenu → choix écarté)
1. **F5 = retour, F6 = changer le palier (T1 à T5, gardé dans les réglages), F7 = pause / reprise** → autre répartition. F1, F2, F3, F4, F8 : comme D-091.
2. **Touches F1 à F8 prises seulement quand le jeu est la fenêtre active** (raccourcis Windows `RegisterHotKey`, rendus dès que le jeu n'est plus devant) → touches prises en permanence (elles auraient manqué au navigateur et aux autres programmes).
3. **F1 à F8 ne comptent pas comme « Julien tape au clavier »** (pas de blocage de 3 s) → elles bloqueraient le bot pendant qu'on navigue dans le menu.
4. **F8 = arrêt propre puis actions du bot bloquées** jusqu'à F7 ou une nouvelle tâche (repas et reprise des récoltes compris) → arrêt du seul trajet (la reprise des récoltes aurait relancé un coup juste après).
5. *(Remplacé par D-093 : le bot donne le premier coup.)* **Premier coup sur l'arbre : toujours donné par Julien** (D-089 inchangée) → coup donné par le bot (question encore à poser après un essai réel).
6. **Arbre choisi : le plus proche, mûr, du palier, atteignable** (30 cases au plus, `PathCheck`) parmi les ressources lues sur le serveur → arbre de la mémoire des 72 h (peut avoir disparu).
7. **Mouvements de souris « pour mesurer la carte » hors de la limite de 20 gestes par minute** (pas de clic, pas de touche) → limite inchangée (le journal du 28/11 montre un trajet bloqué 11 s par la limite puis abandonné).
8. **Zoom le plus fin visé : 0,05 case par pixel** → 0,01 (à 0,02, la mesure sur 200 pixels ne fait que 4 cases : refus « échelles différentes »).

## Alternatives écartées
Voir chaque ligne (choix après la flèche).

## Conséquences
- v0.4.37. Menu : `Core/Overlay/OverlayMenu.cs` ; touches : `App/GameHotkeys.cs` ; tâches : `App/MainWindow.OverlayMenu.cs`.
- À vérifier à l'essai : le jeu ignore bien F1 à F8 ; le menu reste lisible au-dessus de la pastille ; F8 pendant que la grande carte est ouverte.
- Julien peut changer chacun de ces choix : nouvelle question ouverte.

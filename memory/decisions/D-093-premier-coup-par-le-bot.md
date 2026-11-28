# D-093 — Le bot donne lui-même le premier coup sur l'arbre ; objectif d'une nuit en forêt

- **Statut** : Validée
- **Date** : 2026-11-28
- **Validée par** : Julien (« le bot doit donner lui-même le premier coup sur l'arbre », 28/11 vers 18 h 35)
- **Liens** : D-089 (remplacée en partie : premier coup laissé à Julien), D-092 (point 5 remplacé), D-091 (enchaînement), D-052 (visée fiable), Q-031 (chariot)

## Contexte
L'essai de la v0.4.37 montre que le bot arrive bien à côté de l'arbre.

Julien veut qu'il fasse tout seul : approche, premier coup, coups jusqu'à la fin de l'endurance, reprise, jusqu'à ce que l'arbre tombe.

Objectif du week-end : laisser le bot une nuit dans une forêt de T2, et qu'il les abatte tous.

## Décision
1. **Premier coup par le bot (v0.4.38)** :
   - Direction de la caméra lue sur la mini-carte ; position de l'arbre lue sur le serveur.
   - W si l'arbre est hors de vue, puis nouvelle lecture.
   - Survol sans clic de 24 points au plus, du côté de l'arbre ; arrêt dès que le contour vert du jeu apparaît ; M.
   - Le serveur doit confirmer que c'est **cet** arbre qui est frappé. Si c'est une autre ressource : arrêt et actions bloquées.
   - Deux M au plus. Sinon, Julien clique, comme avant.
2. Le point survolé sert ensuite à la reprise des récoltes, comme un clic de Julien.
3. **Enchaînement des arbres** (prochaine version) : une tâche « Récolter la zone » prendra l'arbre suivant. D-091 disait « pas d'enchaînement » ; la tâche d'un seul arbre reste disponible.

## Alternatives écartées
- Prévoir le pixel exact de l'arbre par une formule de la caméra : jamais fiable (analyse du 22/11).
- Clic gauche pour sélectionner l'arbre : effet de ce clic dans le jeu non vérifié.

## Conséquences
- Code : `Perception/Screen/HoverOutline.cs`, `App/MainWindow.FirstHit.cs`.
- Couleur du contour mesurée sur la capture du 22/11 : rouge 0 à 50, vert 160 à 210, bleu 60 à 95. L'herbe claire n'est pas comptée.
- **À vérifier en jeu** : angle de vue (45° supposé), contour sur un arbre T2, temps de la recherche.

# D-113 — Vérification de la ligne 13 : la goutte bleue de la mini-carte passe avant le voile

- **Statut** : Validée
- **Date** : 2026-12-07
- **Validée par** : Julien (propositions validées le 06/12, plan du 07/12), ligne 14
- **Liens** : D-112, D-052, `taches-planifiees/2026-12-07/T14-16h00-verif-ligne-13.md`

## Contexte
D-112 reconnaît le voile du jeu quand 95 % des points de l'écran sont entre 0,8 × `#1D1B22` et 0,8 × `#1D1B22` + 51. Cette plage contient aussi la plupart des couleurs d'une nuit sombre (par exemple 40, 45, 60). Le contrôle du voile venait avant celui de la goutte bleue du personnage sur la mini-carte. Une nuit où les coordonnées sont mal lues (cas fréquent : 20 « écran inconnu » en jeu le 23/11) pouvait donc être prise pour le voile, et le bot s'arrêtait à tort au 2e coup.

## Décision
- Dans `GameScreenClassifier.ClassifyAsync`, la goutte bleue du personnage au centre de la mini-carte est testée **avant** le voile. Si elle se voit, l'écran est « en jeu ».
- Sous le voile, la goutte bleue (21, 86, 126) devient environ (27, 39, 52) : elle n'est plus reconnue (testé). Le vrai voile est donc toujours vu.

## Alternatives écartées
- Resserrer la plage du voile : sans capture réelle du voile, risque de ne plus le voir.
- Laisser tel quel : l'arrêt à tort est sans danger, mais gênant la nuit, et l'objectif est une nuit en forêt (D-093).

## Conséquences
- v0.4.57. Tests : `V0457Tests` (nuit sombre avec goutte bleue ; goutte bleue effacée par le voile).
- Reste du commit de la ligne 13 relu sans autre correction (voir le résumé T14).

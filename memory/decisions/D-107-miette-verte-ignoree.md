# D-107 — Premier coup : miette verte ignorée sous la souris

- **Statut** : Validée
- **Date** : 2026-12-07
- **Validée par** : Julien (vérification prévue au plan du 07/12, validé le 06/12), ligne 6
- **Liens** : D-106, `taches-planifiees/2026-12-07/T06-08h00-verif-ligne-5.md`

## Contexte
Vérification de la ligne 5 (v0.4.50, D-106). La tache « sous la souris » était la plus proche du centre parmi toutes les taches vertes apparues, même minuscules. Une miette verte (herbe ou feuille qui bouge, quelques pixels) près de la souris passait donc avant le contour de l'arbre, dont le centre est loin du tronc survolé. Résultat : arbre manqué (refusé comme « tache trop petite »). Pas dangereux, mais le premier coup ratait.

## Décision
1. Les taches de moins de 30 pixels comptés sont ignorées pour choisir la tache sous la souris. Une fougère (≈ 150) reste au-dessus, pour être refusée ensuite par sa taille (D-106).
2. Une tache dont la boîte contient la souris (sans marge) passe avant les autres ; puis la plus proche, comme avant.

## Alternatives écartées
- Ignorer toutes les taches de moins de 200 : une fougère sous la souris serait sautée et une autre tache voisine pourrait être prise à sa place.

## Conséquences
- v0.4.51. `OutlineScan.Near`, constante `NoiseCount`. Tests : `V0451Tests` (3).
- Le reste de D-106 relu sans autre défaut (voir le résumé T06).

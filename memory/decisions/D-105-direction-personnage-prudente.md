# D-105 — Direction du personnage : action « nouvelle » sans horloge, téléportation

- **Statut** : Validée
- **Date** : 2026-12-07
- **Validée par** : Julien (plan du 07/12 validé le 06/12 : la ligne « Vérif » corrige ce qui est faux ou risqué), ligne 4
- **Liens** : D-104, D-102, `taches-planifiees/2026-12-07/T04-06h00-verif-ligne-3.md`

## Contexte
Vérification de la ligne 3 (v0.4.48). Le suivi de la direction du personnage (D-104) comparait le début de l'action (heure du serveur) avec l'heure du PC où le bot avait vu la marche. Deux défauts :
- le serveur est lu toutes les 0,5 s : si Julien finit sa marche et que la récolte commence dans la même demi-seconde, la récolte paraissait « plus ancienne » que la marche, et la direction était gardée alors que le personnage s'était tourné vers l'arbre ;
- un écart d'horloge entre le serveur et le PC faussait la comparaison ;
- une téléportation (grand saut de position) donnait une « direction » sans rapport avec le personnage.

## Décision
1. Une action tournée vers une cible est « nouvelle » si son début **diffère** de celui vu à la lecture d'avant le dernier pas. Plus de comparaison d'horloges.
2. Un saut de plus de **20 cases** entre deux lectures = téléportation : direction inconnue (le bot lit alors le cône), jusqu'à la marche suivante.

## Alternatives écartées
- Garder la comparaison d'heures avec une marge : dépend toujours de l'horloge du PC.

## Conséquences
- v0.4.49. `Server/Aim/FacingTracker.cs` (`Update` sans heure, `MaxStep`). Tests : `V0449Tests` (4).
- Plus prudent : dans le doute, le bot revient au cône (comme avant D-104).

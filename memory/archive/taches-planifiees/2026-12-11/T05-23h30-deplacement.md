# T05, 23:30 : déplacement (ligne 5)

## Fait
- Fiche [05-deplacement.md](../../../technique/client-profond/05-deplacement.md) : recherche de chemin lue en entier, hauteurs, eau, vitesses, escalade, contrôles du serveur, chariot.
- Comparaison avec trois trajets des journaux du bot : deux cohérents, un plus long que prévu.
- Aucun sous-agent. Aucun changement dans `src/`.

## À retenir
1. Le jeu contourne seul les obstacles et envoie un segment d'environ une case à la fois.
2. La destination du serveur est la fin du segment, pas l'arrivée. Le bot change parfois de but à tort.
3. `is_walking` = marche lente. Le bot le prend pour « en marche » : ses attentes après M ne se déclenchent pas.
4. En marche = position différente de la destination.
5. Marches jusqu'à 6 : passées seules, sans endurance. Le bot refuse dès 5.

## Pas fait
- Rien contrôlé en jeu. Téléportation, portes et ascenseurs : seulement l'essentiel (l'ascenseur n'a pas été lu).
- `LocalPlayerAction.cs` lu jusqu'à la ligne 932 sur 1056 ; `Player.cs` et `DeployableEntity.cs` lus pour le déplacement seulement.

## Pour la suite
- Ligne 6 : coups par arbre et endurance. Pour l'approche d'un arbre, voir 2.8 de la fiche 5.
- Ligne 10 : empreintes et terrain, à relier au module « Chemin ».
- Ligne 11 : fautes de déplacement, 10 permises sur 60 s dans le dépôt.
- Ligne 13 : deux corrections simples et sûres d'abord (`is_walking`, changement de but).

## Questions pour Julien
1. Nager : toujours refuser ? (recommandé)
2. D'accord pour les marches jusqu'à 6, sans jamais grimper de falaise ?

## Quota
Vers 23:35 : 10 % de la limite de 5 h, 35 % de la semaine.

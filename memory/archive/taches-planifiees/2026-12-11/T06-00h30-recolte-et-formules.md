# T06, 00:30 : récolte et formules (ligne 6)

## Fait
- Fiche [06-recolte-et-formules.md](../../../technique/client-profond/06-recolte-et-formules.md) : `extract.rs` lu jusqu'à la pose des cargos, remontée de l'endurance, statistiques, XP, butin, rangement, repousse.
- Tableau des arbres pour Foresterie 57. Contrôle sur les journaux : XP à 0,2 % près, remontée de l'endurance exacte, durée d'une barre à quelques secondes.
- Aucun sous-agent. Aucun changement dans `src/`.

## À retenir
1. Dégâts = hache + Foresterie : 22 mesurés au niveau 54, 23 attendus au niveau 57.
2. L'endurance ne remonte pas pendant la coupe. Au repos : 7,25 par seconde avec le repas, 0,25 sans.
3. Une barre pleine = environ 266 coups en T3, 6 min, puis 41 s de pause.
4. Les outils ne s'usent pas.
5. Sac et chariot pleins : le surplus tombe au sol sans refus. Le bot ne le surveille pas.
6. Un arbre T1 repousse d'abord au hasard dans le morceau, pas sur place.
7. Le bot compte 15 à 20 % de coups en trop.

## Pas fait
- Rien contrôlé en jeu. Animations, liste de butin T3 et recettes hors arbres : pas lues en détail.

## Pour la suite
- Ligne 7 : volumes et cases du sac et des chariots déjà dans la fiche 6, 2.8.
- Ligne 10 : repousse (2.10) et agent général à détailler.
- Ligne 12 : corriger « même endroit » dans les fichiers du 06/12 ; critique 1,21 ou 1,71.
- Ligne 13 : module de prévision de récolte ; contrôle du sac et du chariot avant une nuit.

## Questions pour Julien
1. Ton chariot est-il un « Cart (II) » (12 cases et 3 de cargo) ?
2. As-tu changé l'ordre de remplissage (sac ou chariot d'abord) ?
3. Chariot plein : arrêter (recommandé) ou laisser tomber au sol ?

## Quota
Vers 00:38 : 21 % de la limite de 5 h, 37 % de la semaine.

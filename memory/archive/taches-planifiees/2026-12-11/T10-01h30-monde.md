# T10, 01:30 : le monde (ligne 10)

## Fait
- Fiche [10-monde.md](../../../technique/client-profond/10-monde.md) : tailles de cases, terrain, biomes, où poussent les arbres, repousse, croissance, jour et nuit, régions, intérieurs, fichiers `.gwm`.
- Règles contrôlées sur une copie des données gardées par le bot (214 morceaux, 102 304 ressources). Aucun sous-agent. Aucun changement dans `src/`.

## À retenir
1. Le bot prend la case du HUD pour la grande case du terrain : juste une fois sur deux. Hauteur fausse pour 10 % des ressources. Formule exacte en 2.2.
2. Repousse dans le morceau, presque jamais à la même place. « Revient vers HH:MM » est affiché au mauvais endroit.
3. Bouleau T2 et épicéa T3 : aucun délai de repousse. Un bosquet coupé reste vide longtemps.
4. Bouleau sauvage : Calm Forest par taches, Snowy Peaks, Sapwoods, Autumn Forest. Rare : 320 vus dans 38 morceaux.
5. `GameLight` (heure du jeu) est juste.

## Pas fait
- Le bruit exact (taches de forêt) n'est pas recalculé : les réussites de repousse sont approchées.
- Intérieurs et création du monde : lus en partie, inutiles pour la récolte.

## Pour la suite
- Ligne 12 : la réponse « biome du bouleau » manquait dans la fiche 9 (À vérifier 4) ; elle est en 2.4 ici.
- Ligne 13 : une seule fonction « petite case → grande case » dans le modèle du monde ; choix de zone par morceau (stock, délai, danger).

## Questions pour Julien
1. Première nuit en boucle : T1, qui repoussent en 10 min (recommandé), ou épicéas, plus nombreux mais sans repousse, plutôt que bouleaux ?
2. Interdire au bot les arbres plantés par des joueurs (recommandé : oui) ?

## Quota
Vers 01:38 : 72 % de la limite de 5 h (remise à zéro à 03:30 UTC), 43 % de la semaine.

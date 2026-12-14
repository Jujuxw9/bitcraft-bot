# T04, 22:30 : caméra et projection (ligne 4)

## Fait
- Fiche [04-camera-et-projection.md](../../../technique/client-profond/04-camera-et-projection.md) : formule « position du serveur → pixel », exemple chiffré, capsules des arbres T1 à T4, causes d'erreur.
- Contrôle sur deux captures « après W » du 23/11 : distance, inclinaison et champ de vision bons.
- Aucun sous-agent. Aucun changement dans `src/`.

## À retenir
1. Après W : 53 unités de distance, 32°, champ 60°, point visé 6 au-dessus des pieds.
2. Le bot calcule mal le cap d'un arbre (jusqu'à 4,1°) et surtout sa colonne à l'écran (jusqu'à 600 pixels).
3. Il rejette des arbres « hors de la vue » qui sont à l'écran.
4. Pendant une récolte, le personnage regarde l'arbre à 5,7° près : le cap est donc connu.

## Pas fait
- Cap et capsules pas contrôlés en jeu. Cyprès et saule : modèles pas trouvés à la place attendue.
- Vitesse de rotation lissée : module absent du dépôt.

## Pour la suite
- Correction de T03 : `SpawnColliders` (`Feature.cs:199`) n'est jamais appelé ; ce sont les capsules du modèle lui-même qui comptent.
- Ligne 5 : vitesse de base 18 unités/s ; le cap final est celui du dernier segment.
- Ligne 13 : premier essai simple = afficher les points calculés sur les arbres, sans action.

## Question pour Julien
D'accord pour une version qui affiche seulement les points calculés sur les arbres, avant de viser avec ?

## Quota
Vers 22:40 : 99 % de la limite de 5 h, 34 % de la semaine. Remise à zéro à 23:30.

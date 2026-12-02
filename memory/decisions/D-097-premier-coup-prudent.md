# D-097 — Premier coup prudent : survol sans appuyer, choix par le serveur, chariot évité (v0.4.43)

- **Statut** : Validée
- **Date** : 2026-12-02
- **Validée par** : Julien (points 2 et 3 validés le 02/12)

## Contexte
Journaux v0.4.41 et v0.4.42 : le bot appuyait sur M **au premier contour vert** trouvé. Le jeu entoure du même vert tout objet utilisable (arbre, chariot, cuisine, coffre). Le 01/12 à 18 h 58, M a lancé « déplacement en véhicule » (chariot) ; à 20 h 37, deux M sans effet (cuisines, d'après Julien). Les 2 réussites du 30/11 étaient de la chance. Julien : « il clique dès qu'il voit un truc vert ».

Julien (02/12) : le **chariot est toujours sorti** pendant la récolte (les troncs y vont) : c'est un piège, ne jamais le viser.

## Décision
1. **Survol sans appuyer** : le bot survole les points de l'écran et note chaque contour (boîte englobante des pixels verts). Un même objet n'est noté qu'une fois.
2. **Choix par le serveur** : chaque contour est converti en angle par rapport à la caméra (cône de la mini-carte). Il n'est gardé que si l'objet connu le plus proche dans cette direction (à moins de 20 cases) est un arbre accepté (palier de la tâche), à moins de 18°. **Aucun contour à moins de 15° d'un véhicule de Julien** (position du chariot lue sur le serveur : `mobile_entity_state` du déployable). L'arbre visé passe avant un voisin.
3. Arrêt anticipé seulement si l'arbre visé lui-même est trouvé de façon sûre ; sinon, tout l'écran est survolé puis le meilleur contour est choisi.
4. Avant M, le bot revient sur le contour choisi et vérifie qu'il est toujours là.
5. **Une seule tentative** : si M ne lance pas de récolte, arrêt du bot (bulle « vérifie le jeu »). Pas d'Échap à l'aveugle (sur le jeu sans fenêtre, Échap ouvre le menu).
6. Caméra illisible : **pas de M** (Julien clique lui-même). Les petits pas pour tourner la caméra sont retirés (inefficaces, 2 à 25°).

## Alternatives écartées
- **Forme du curseur (hache) par Windows** : essai du 02/12 : en jeu, le curseur Windows est caché (poignée 0). Le jeu dessine le sien. Piste restante : chercher la hache dans l'image du jeu (À vérifier : le curseur dessiné apparaît-il dans la capture ?).
- **Reconnaître le palier à l'image** : le serveur donne déjà palier et position exacts ; une reconnaissance demanderait des centaines de captures annotées.

## Conséquences
- `Perception/Screen/OutlinePick.cs`, `MainWindow.FirstHit.cs`, `Queries.Vehicles` (3e requête), `PlayerSnapshot.Vehicles`.
- Plus lent si l'arbre visé n'est pas trouvé d'abord (jusqu'à 110 points survolés, environ 2 min).
- Marges de 18° et 15° : **À vérifier** en jeu (le journal donne pour chaque contour son angle et la raison du choix).
- Tests : `V0443Tests`.

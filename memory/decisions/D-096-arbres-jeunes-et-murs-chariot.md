# D-096 — Tâches de bois : jeunes et mûrs, arbre proche sans trajet, chariot et chèvre dans le bilan

- **Statut** : Validée
- **Date** : 2026-11-29
- **Validée par** : Julien (message du 29/11 au soir, après les essais de la v0.4.40)
- **Liens** : D-036 (choix de l'arbre), D-093 (premier coup), D-095 (arbre voisin), Q-031 (chariot)

## Contexte
Essais du 29/11 au soir (v0.4.40, arbres T3 de Riverwood) : la recherche de l'arbre à l'écran n'a jamais tourné.
- Pour 1 case, le bot ouvrait la carte du monde, zoomait trop et abandonnait.
- Les mesures de la carte usaient la limite de 20 actions par minute : le premier coup s'arrêtait avant la recherche.
- Les arbres juste devant Julien étaient jeunes ; le bot ne visait que les mûrs, donc plus loin et souvent cachés.
- Chaque récolte finissait par « aucun objet gagné » : les objets vont d'abord dans le chariot (réglage de Julien).

Réponses de Julien :
- Un clic sur un arbre, même à 20 ou 30 cases, fait marcher le personnage jusqu'à lui, puis il coupe (si le chemin est libre).
- Jeunes et mûrs se visent tous les deux ; les mûrs sont mieux (plus de vie, moins de changements d'arbre).
- Le chariot reçoit les récoltes avant le sac ; la chèvre a deux stockages de cargaison de 100.

## Décision
1. Les tâches de bois visent les arbres **jeunes ou mûrs** du palier choisi. Un mûr est préféré : un jeune compte 4 cases de plus.
2. Arbre à **10 cases ou moins** : pas de trajet par la carte ; le bot cherche l'arbre à l'écran tout de suite.
3. Si la caméra est illisible ou l'arbre hors de vue : recherche sur tout l'écran, au lieu d'abandonner. Un arbre voisin du même palier, jeune ou mûr, est accepté (D-095 élargie).
4. Limite d'actions atteinte : le bot attend qu'elle se libère (60 s au plus).
5. Si M lance autre chose qu'une récolte (chariot, chèvre, objet posé) : arrêt du bot.
6. Si Julien coupe déjà un arbre du palier quand il lance la tâche : le bot suit cet arbre.
7. Le bilan des objets compte le sac, la ceinture, **le chariot et la monture** : les objets du serveur dont Julien est le propriétaire, et leurs stockages. Lecture seule.

## Alternatives écartées
- Garder les mûrs seulement : écarté par Julien.
- Nouvelle méthode (reconnaissance d'image, envoi au serveur) : écartée. Le serveur interdit, l'image est trop incertaine ; la méthode du survol reste, avec moins d'étapes.

## Conséquences
- v0.4.41 : `ResourceNames.IsTreeTarget` et `TreeScore`, `HoverOutline.SearchPoints`, `HarvestWatch.AcceptOther`, `Queries.Vehicles`, `Inventories.OfVehicles`.
- À vérifier en jeu :
  - M sur un arbre éloigné fait-il marcher le personnage, comme le clic ?
  - La table `deployable_state_v2` est-elle acceptée par le serveur ? Si elle est refusée, le chariot est retiré seul de la lecture.
  - Quand le chariot est rangé, ses objets disparaissent du bilan.

# Échange avec le second bot de Julien (12/12/2026)

Julien a un second bot, dans un dépôt **privé**, reparti de zéro après une analyse de celui-ci. Au 12/12 : analyse et cadrage faits, aucun code.

**Règle** : notre dépôt est public. Ne jamais recopier ici ses rapports sur le serveur du jeu. Seulement des idées, réécrites, sans détail sensible.

## Ce que nous prenons
| Idée | Pourquoi | Quand |
|---|---|---|
| **Marcher par clic sur la mini-carte** | Ne dépend pas de la caméra et évite la grande carte. Vérifié dans le code du jeu (`MinimapMove.cs`, réglage « Click to move on minimap », allumé par défaut). Notre fiche 5 disait le contraire : corrigée | Étape « Trajets » |
| **Arriver devant l'arbre en marchant vers lui, puis W** | L'arbre est alors au milieu de l'écran, erreur très faible | Étape 3 |
| **Commande de production** : une quantité voulue par objet | Bon but final, au-delà de « Récolter la zone » | Après la banque |
| **Chaque essai réussit ou échoue sur un chiffre lu au serveur**, en moins de 15 min | Plus clair pour Julien | Dès maintenant |
| **Le périmètre s'est élargi avant que la récolte marche** | Critique juste : pas de nouvelle interface avant la récolte complète | Dès maintenant |

## Ce que nous lui donnons (constaté en jeu le 12/12)
- **La caméra calculée est bonne.** Après une marche puis W, les points tombent sur les troncs (son essai E3).
- **Récolte avec le chariot** : le personnage est aux poignées, 5,42 unités devant le point du chariot. Il se tourne vers l'arbre depuis là : jusqu'à 25° d'écart. Le chariot ne tourne que si l'arbre est à plus de 1,6 petite case (D-117). Essai du 12/12 au soir : règle encore incomplète, viser plutôt après une marche.
- **Dernier pas** : le lire dans chaque message du serveur. Entre deux lectures de 0,5 s, un pas court passe inaperçu.
- **Un instantané complet à chaque message** bloque la lecture à 30 messages par seconde : jusqu'à 8 min de retard (D-116).
- **Capacités** : avec l'heure du serveur et 1,5 s de marge, 10 lancements sur 10 confirmés.
- **Écran de connexion** : « LOG OUT » est 76 pixels sous « ENTER BITCRAFT », et tout est 41 pixels plus haut pendant le chargement. Bouton crème = prêt, doré = souris dessus, gris = pas cliquable.
- Son bilan porte sur notre v0.4.59 : l'écran inconnu, l'heure du serveur, « en marche » et le retard de lecture sont corrigés depuis la v0.5.0.

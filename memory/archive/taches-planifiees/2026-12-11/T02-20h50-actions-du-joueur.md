# T02, 20:50 : actions du joueur (ligne 2)

## Pourquoi à 20:50
La tâche de 19:30, coupée au début, a été relancée. La ligne 1 avait déjà été faite à 20:30 : elle a donc pris la première ligne « À faire », la 2. Le retard d'une heure est **rattrapé** : la tâche de 21:30 trouve la ligne 3, comme prévu au départ.

## Fait
- Fiche [02-actions-du-joueur.md](../../../technique/client-profond/02-actions-du-joueur.md) et sa [suite](../../../technique/client-profond/02-actions-du-joueur-suite.md) (256 reducers, tableau fait par un script, pas relu ligne à ligne).
- 601 appuis de capacités relus dans les journaux du bot.
- Aucun sous-agent utilisé. Aucun changement dans `src/`.

## À retenir
1. Capacités : les 181 appuis faits moins de 60 s après le dernier succès ont tous échoué ; aucun échec entre 60 et 70 s. Le bot compare l'heure du PC à celle du serveur : il faut une marge de 1,5 s ou mesurer l'écart.
2. Échecs du 08 et du 09/12 : autre cause, sans doute le **tiroir** de la barre d'action (retenu par le jeu). Non prouvé.
3. Après deux échecs, le bot pose la pause de 5 min mais rappuie aussitôt : défaut à corriger.
4. Après Échap, `action_type` reste « Extract » : il faut lire `last_action_result`, que le bot ignore.
5. La cible du serveur devient fausse après Échap : elle n'est mise à jour que par un clic qui agit.

## Pas fait
- `RequestManager.cs` (appels directs), `PlayerActionController.cs` et `Player.cs` : lus en partie seulement (détail en fin de fiche).
- `HoldToMoveController` lu ; son effet sur le trajet est laissé à la ligne 5.

## Pour la suite
- Ligne 3 : ordre exact d'un clic en 2.3, messages de récolte en 2.4.
- Ligne 6 : `extract.rs` décrit jusqu'à la ligne 505 ; restent les dégâts, le butin et l'XP.
- Ligne 8 : repérer à l'écran le tiroir courant de la barre, le bandeau d'erreur et un champ de texte actif.
- Ligne 11 : seuils 95 % et 80 % d'un coup, heure −8 s / +1 s ; compteur de fautes à lire en entier.

## Question pour Julien
As-tu changé de page de la barre d'action (Page haut, Page bas ou les flèches) le 08/12 vers 19 h ou 20 h ?

## Quota
Vers 20:55 : 72 % de la limite de 5 h, 30 % de la semaine. Remise à zéro de la limite de 5 h à 23:30. **Les tâches de 21:30 et 22:30 risquent de manquer de quota** ; une ligne coupée est rattrapée par la tâche suivante.

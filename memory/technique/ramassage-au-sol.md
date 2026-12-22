# Troncs laissés au sol par une fuite (22/12)

But : quand le bot fuit en pleine coupe, des troncs peuvent rester au sol. Danger passé, il revient les ramasser. **Option éteinte** (`PickUpAfterFlight`) : le geste à l'écran n'est pas établi, voir [Q-046](../questions-ouvertes/Q-046-ramasser-au-sol.md). Jamais essayé en jeu.

## Règles du serveur (copie du code officiel)
- Un tas appartient au joueur pendant un temps (300 s noté dans `OverflowWatch` ; durée réelle = donnée du jeu, à vérifier), puis à tout le monde, puis il disparaît. Les deux heures sont lues par le bot.
- Ramasser : 1 case au plus du tas, refusé si le tas est à un autre ou si le personnage est à terre (`item_pick_up.rs`, `dropped_inventory_state.rs`).
- « Claim All » range dans le sac ou le chariot à 5 cases au plus du tas. Ce qui ne rentre pas peut finir dans les bras (personnage ralenti) ou retomber : le bot exige donc la place pour **tous** les troncs.

## Ce que fait le moteur (`GroundPickUp`)
1. Danger vu, puis danger passé (abri compris) : il retient les tas à son nom, tombés depuis le début de la tâche. Les tas déjà là, à un autre, ou au sol à la fin d'une pause F7 (Julien a pu les poser) ne sont jamais touchés. Après une mort, il n'y retourne pas.
2. Il revient seulement si : temps restant suffisant, ennemis lus et aucun ennemi agressif à 20 cases du tas ni à 14 du bot, vie d'au moins 50 %, tas au sec, chariot à 4 cases au plus du tas, assez de place. Une chose pas lue = tas laissé.
3. Trajet habituel (jamais nager ni grimper), tout est relu sur place, geste, puis preuve : les troncs sont entrés dans le chariot (serveur). Compteur « troncs ramassés ».
4. Un seul essai par tas. Un échec est une ligne au journal, la nuit continue. Restent des arrêts, comme partout : F8, limite de 8 h, arrêt de sécurité, geste figé.

Option éteinte : aucun geste ; le journal dit « ramassage possible, mais éteint », ou pourquoi le tas serait laissé. Le premier essai montrera donc combien de tas seraient récupérables.

## Pour l'allumer
Réponses à Q-046, puis écrire le geste dans la fenêtre (`IPickUpSkills`) et passer l'option à vrai. Le simulateur ne joue pas encore ce geste.

# E-004 — Faim, famine, sac plein et coups lus sur le serveur, dans le moteur

- **Version visée** : v0.5.9 (avec E-002 et E-003), branche `claude/project-thread-sso23u`, pas sur `main`
- **État** : codée, relue (GO), 1006 tests verts, sur la branche ; **essai en jeu et go de Julien à faire avant la fusion**. Demandée par Julien le 18/12 (« la faim et l'endurance sur le serveur, ouais ») ; plan du week-end du 19/12 (tâche 6). Fiche validée par relecture interne ; **go de Julien nécessaire avant la fusion**.
- Sources : analyses du 19/12 `weekend/04b-faim-endurance-inventaire.md` et `weekend/04b-mouvement-cibles.md` (code officiel lu, pas vu en jeu).

## Point de départ
- La faim est gérée par la fenêtre seule : repas automatique quand la faim passe sous 30 % (Maj + E, refus si une potion est avant la nourriture). Marche en jeu (19/12 : repas à 11:14, faim 40 → 100).
- Le moteur ne regarde pas la faim. **Trou grave** : la garde « attaqué » ignore la vie qui baisse quand la faim est à 0 (famine) ; sans nourriture, le bot continue de couper pendant que la famine le tue.
- Un T4 dure ~75 min et la faim baisse d'environ 1 par minute **seulement connecté**. Le repas automatique à 30 % rattrape en général ; sans nourriture mangeable, rien ne l'empêche d'aller jusqu'à la famine.
- « Sac / chariot plein » attend le message « inventory is full » : **pendant la coupe le serveur ne l'envoie jamais** ; ce qui ne rentre pas tombe au sol dans un tas à ton nom (`dropped_inventory_state`, propriétaire = toi pendant 300 s).
- Les coups sont reconnus par (arbre, dégâts) : deux coups de mêmes dégâts se confondent. Le serveur date chaque coup (`extract_outcome_state.last_timestamp`).

## Ce que fait le bot
1. **Coups datés** : chaque coup lu porte son heure serveur (et « critique »). Deux coups identiques comptent pour deux. L'anti-blocage (E-002) s'en sert déjà comme preuve de progrès : il devient plus juste, rien d'autre ne change. `start_time` n'est pas utilisé par le moteur.
2. **Manger avant de manquer** : avant de frapper un arbre, le moteur estime la durée de la coupe (points de l'arbre ÷ rythme mesuré, 1 000 points/min au départ) et le temps avant la famine (faim ÷ baisse mesurée, 1 par minute au départ). Si la faim ne tient pas la coupe plus 10 min de marge (besoin plafonné à 90 % de la faim maximale) → étape « Manger » d'abord, **seulement si un aliment rentre dans le manque** (sinon pas de repas, pas d'échec : le repas à 30 % mangera pendant la coupe). Le repas passe par le repas automatique de la fenêtre (vrai aliment, jamais une potion, 8 aliments par 10 min au plus) ; le moteur attend la fin de la série avant de reprendre ses clics. Preuve : faim en hausse sur le serveur.
3. **Avant la famine** : si la faim tomberait à 0 pendant cet arbre et que la nourriture manque pour de bon (plus de nourriture, potion devant, repas automatique coupé ; une simple pause du repas automatique ne compte pas) → **arrêt avant le premier coup**, avec la raison. **Famine** (faim à 0, avant un arbre ou pendant la coupe) : un repas, sinon arrêt. **Attention : l'arrêt n'empêche pas le K.O.** (le serveur blesse en famine tant que tu es connecté) ; il évite seulement de continuer comme si de rien n'était.
4. **Tas au sol à ton nom** : au lancement, le moteur note tes tas existants. Pendant la tâche :
   - un nouveau tas (ou un tas qui grossit) **avec des troncs** → fin « chariot plein ou trop loin : troncs tombés au sol » (les troncs tombent autour de l'arbre, un tas par case ; un tas d'avant le lancement reçu en retard ne compte pas : sa minuterie de propriété a démarré avant) ;
   - un tas **sans troncs** (sac plein : écorce, sève…) → alerte une fois au journal, la coupe continue (les troncs vont toujours au chariot). **Question pour Julien** : arrêter aussi dans ce cas ?
5. Repas impossible (repas automatique coupé, potion devant, plus de nourriture) → raison claire au journal ; arrêt seulement en famine.

## Ce qui ne change pas
- Le repas automatique de la fenêtre continue tel quel (faim < 30 %).
- Endurance : repos et reprise inchangés (E-002 s'en sert déjà). Déconnexion par inactivité (30 min sans action) : sans objet, une coupe est une action.
- Rien n'est envoyé au serveur ; aucun nouvel abonnement (colonnes déjà reçues).

## Limites connues
- À faim 0, une vraie attaque passe inaperçue de la garde « attaqué » (elle ignore la vie qui baisse en famine).
- Pendant une marche, la famine n'est pas regardée (seulement avant chaque arbre et pendant la coupe).
- La faim n'est pas prévue quand la coupe est déjà en cours (lancée par Julien ou la reprise) ni après une relance : seuls la famine pendant la coupe et le repas automatique à 30 % protègent (relecture croisée du 19/12).

## Risques et garde-fous
| Risque | Garde-fou |
|---|---|
| Manger trop tôt (gaspillage) | Le repas automatique refuse un aliment qui dépasse le manque |
| Faux « chariot plein » (tas d'avant) | Tas existants notés au lancement ; seuls les nouveaux ou ceux qui grossissent comptent |
| Format de l'heure du coup inconnu | Lu par la même fonction que les autres heures du serveur ; illisible = comme avant (arbre + dégâts) |
| Rythme mesuré faux | Bornes (0,2 à 5 de faim par minute) ; sinon valeur de départ |

## Lots
- Lot 1 : lecture : heure et critique du coup.
- Lot 2 : `HungerRule` (règle pure), mesure de la baisse de faim et du rythme de coupe, étape « Manger », arrêt en famine ; savoir-faire `EatAsync` (fenêtre : demande au repas automatique).
- Lot 3 : `OverflowWatch` (règle pure) branché sur la règle du chariot plein.
- Tests : T4 de 75 min à faim 50 → repas avant ; faim 95 → pas de repas ; famine sans nourriture → arrêt ; repas refusé (potion) ; tas de troncs → fin ; tas d'écorce → alerte seulement ; tas d'avant ignoré ; deux coups identiques comptés deux fois.

## Essai en jeu à faire (Julien, ~10 min)
1. Faim vers 50, F3 sur un Mature T4 : attendu l'étape « Manger » avant le premier coup, faim en hausse.
2. Chariot presque plein : attendu, au premier tronc qui tombe au sol, « chariot plein : troncs tombés au sol » et arrêt.

## Relecture de la fiche
- Relecture critique (sous-agent Opus, 19/12) : GO avec corrections, aucun grave. Confirmé dans le code officiel : tas de troncs à ton nom (autour de l'arbre, dans la zone lue), heure du coup. Corrigé : arrêt **avant** la famine, repas seulement si un aliment rentre dans le manque et besoin plafonné, potion devant vue tout de suite, attente de la fin de la série de repas, tas reçus en retard ignorés, message « plein ou trop loin », limites écrites.

## Relecture du code
- Relecture indépendante (sous-agent Opus, 19/12) : GO avec corrections, aucun grave ; compatibilité avec E-002 et E-003 bonne. Corrigé : série de repas pas finie à temps = échec (plus de Maj + E pendant un clic), arrêt de la tâche pendant un repas = série arrêtée, arrêt avant la famine seulement si la nourriture manque pour de bon (pause passagère du repas automatique : on réessaie à l'arbre suivant), « pas besoin » en famine = arrêt, tas à minuterie illisible ignoré ; tests ajoutés.
- À vérifier en jeu : le rythme de départ de 1 000 points/min (mesuré ensuite à chaque arbre), et le côté fenêtre du repas demandé (non couvert par les tests).
- 1006 tests verts, 0 avertissement. **Pas encore essayé en jeu.**

# E-010 — Cycle complet autour de Riverwood

- **Versions** : v0.5.11 à v0.5.13, branche `claude/cycle-complet` (8a8161f), pas sur `main`
- **État** : codée le 21/12, relue module par module puis en entier (GO, sous réserve de l'essai) ; 1293 tests verts sur le PC. **Jamais essayée en jeu.** Fiche écrite après le code, le 22/12 (Julien a demandé d'avancer sans validation à chaque étape, D-137).

## But
Un seul F3, interrupteur « Cycle complet » allumé : le bot coupe autour de la base, dépose au stash et recommence, 8 h au plus.

## Ce que fait le bot, geste par geste
1. Sortir le chariot (Maj + V) et la chèvre (0), preuve sur le serveur.
2. Choisir un arbre **sauvage** du palier voulu : terrain plat, hors coin dangereux, à plus de 3 cases d'un arbre planté ou fertile, zones de la base vers l'extérieur.
3. Couper, avec repos, repas et capacités, jusqu'au chariot plein ou à 2 cases libres dans le sac.
4. Arrêter la coupe, prendre le chariot (Maj + B), long trajet en tronçons de 20 cases au plus, sans nager ni grimper.
5. Au Settlement Stash : vider chariot et chèvre, puis le sac pile par pile (nourriture et outils gardés), avec preuve sur le serveur.
6. Retour à la même zone, ou à la suivante si elle est vide ; attente de la repousse s'il n'y a plus rien.
7. Ennemi : fuite, abri, reprise ailleurs. À terre : « Get Up ». Panne passagère : relance seule, 6 fois par heure au plus.

## Ce qui manque (8a8161f)
- Une touche Échap après 5 min de fenêtre bloquante (autorisée, D-137).
- Déconnexion par le menu quand la fuite rate : bouton pas repéré ; le bot s'arrête, le personnage reste sur place.

## Risques et garde-fous
| Risque | Garde-fou |
|---|---|
| Arbre planté coupé | Liste blanche de noms, distance de 3 cases, relecture au serveur juste avant chaque coup ; coupe arrêtée aussitôt |
| Objets perdus au dépôt | Preuve à chaque pile, total avant = total après, sinon arrêt définitif |
| Personnage figé, eau, falaise | Tronçons vérifiés, obstacles appris, délai selon la distance |
| Abonnement refusé par le serveur | Requêtes nouvelles retirées en premier, dit au journal |

## Essai prévu (marche à suivre pour Julien)
1. Lancer le bot, puis le jeu. Se placer près de la base, chariot et chèvre rangés et vides, nourriture dans le sac.
2. OPTIONS : « Cycle complet » allumé. F3. Regarder un tour sans toucher (F8 arrête tout).
**Réussi si**, au rapport d'essai : un tour complet sans aide, total déposé = total coupé, 0 arbre planté touché, 0 objet au sol.

## À vérifier en jeu
- Le serveur accepte les nouvelles requêtes (ennemis, objets posés, véhicules).
- Position du stash et de la base ; ouverture du stash ; vidage du chariot avec le stash ouvert ; case du sac bien visée.
- Maj + V et 0 ne font rien de travers sur un véhicule déjà sorti ; la chèvre suit.
- Chariot tiré en eau peu profonde et en pente ; distance où le butin entre dans le chariot.

## Résultat de l'essai
- À faire. Simulation du 21/12 (10 nuits de 8 h) : 7 sur 10 au bout sans Échap, 10 sur 10 avec ; environ 3 300 troncs par nuit.

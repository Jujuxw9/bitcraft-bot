# E-002 — Anti-blocage pendant une action

- **Version visée** : v0.5.9 (branche `claude/project-thread-sso23u`, pas sur `main`)
- **État** : codée, relue (GO), 978 tests verts, sur la branche ; **essai en jeu et go de Julien à faire avant la fusion**. Demandée par Julien le 18/12 (« l'anti-blocage pendant qu'il fait une action, oui ») ; plan du week-end du 19/12 (tâche 3). Julien absent jusqu'au 20/12 17 h : fiche validée par une relecture interne à sa place ; **son go reste nécessaire avant la fusion**.

## Point de départ : essai du 19/12 matin (v0.5.8, bois T4)
- Couper un Mature Pine T4 prend **~75 min** (80 000 points, ~1 050 par minute). L'endurance alterne **6 min de coupe et ~35 s de repos** ; la reprise automatique relance la coupe à chaque fois. **Ce n'est pas un blocage** : les points de l'arbre baissent.
- Ce qui existe déjà : trajet coincé repéré en 5 s (`Travel`), une marche refaite une fois, premier coup raté → replacement (E-001), coupe sans aucun coup pendant 3 min → arbre en liste noire, 3 échecs de suite → arrêt, repas « bloqué » signalé.
- **Trous** :
  1. Un geste (trajet, premier coup, replacement) qui ne rend jamais la main fige la tâche **pour toujours** : aucun délai maximal.
  2. Reprise ratée après le repos (M sans effet, point perdu) : le bot attend 3 min sans rien faire, puis abandonne l'arbre, au lieu de relancer la coupe tout de suite.

## Ce que fait le bot
1. **Délai maximal par geste** : trajet 4 min, premier coup 150 s (il peut déjà attendre 60 s le contrôleur), replacement 90 s. Dépassé → le geste est arrêté par son propre mécanisme (arrêt du trajet, blocage du premier coup), 5 s d'attente pour qu'il se termine, puis échec normal : replacement, autre arbre, ou liste noire (règles d'E-001 inchangées). Compteur « gestes trop longs ». **Geste encore en cours après ces 5 s (figé)** : la tâche s'arrête avec la raison (ses verrous resteraient posés).
2. **Coupe arrêtée repérée vite, sans confondre avec le repos** : la coupe est jugée arrêtée seulement si, **en même temps**, depuis 45 s :
   - les points de l'arbre ne baissent plus et aucun nouveau coup n'est lu ;
   - le personnage ne fait **rien** (aucune action serveur : ni récolte, ni repas, ni fabrication de Julien) ;
   - l'arbre est lu sur le serveur, vivant (hors de la zone lue : seulement la règle des 3 min) ;
   - l'endurance est **pleine** (98 % ou plus) ; les 45 s comptent à partir de ce moment. Endurance qui remonte = repos : jamais un blocage.
   Endurance non lue → seule la règle des 3 min s'applique (comme aujourd'hui).
3. **Réaction** : le bot **relance la coupe** (premier coup calculé sur le même arbre, preuve lue sur le serveur). Au plus **2 relances de suite sans aucun coup lu entre elles** (un coup lu remet le compte à zéro : un T4 passe par ~8 repos) ; ensuite l'arbre part en liste noire et le bot passe au suivant (changement de cible). Compteur « relances ».
4. **Pas de gestes mêlés** : le premier coup du moteur refuse pendant qu'une reprise automatique appuie sur M (la coupe reste suivie). Pendant une tâche du moteur, la fenêtre ne lance plus sa propre « recherche de l'arbre » quand la reprise est impossible (caméra tournée) : **le moteur relance seul**.
5. Le rapport d'essai montre chaque relance et chaque geste trop long (étapes « Relancer la coupe », raisons).

## Ce qui ne change pas
- Les 3 min sans coup restent le dernier filet (récolte « figée » : action récolte affichée mais points qui ne baissent plus).
- 3 échecs de suite → arrêt (couvre une boucle sans progrès : aucun arbre abattu).
- Repas : géré par la fenêtre (« bloqué » si plus de nourriture), pas touché ici. Pendant le repas l'action « Eat » empêche toute relance ; si le repas casse la récolte, la relance la reprend après 45 s endurance pleine (voulu).
- Seuil de reprise à 100 % possible (`HarvestResume`) : sans effet ici, le délai part à 98 %. Faim à 0 (endurance qui ne remonte plus, à vérifier) : seule la règle des 3 min joue.
- Rien n'est envoyé au serveur : gestes souris / clavier seulement, lectures en lecture seule.

## Risques et garde-fous
| Risque | Garde-fou |
|---|---|
| Faux blocage pendant un long T4 | Points qui baissent = progrès ; repos = endurance pas pleine |
| Relance pendant que Julien joue | Le contrôleur refuse les gestes quand il tape ; relance comptée, 2 au plus, puis arbre suivant |
| Délai trop court pour un geste lent mais sain | Délais larges (trajet 4 min pour 30 cases au plus ; premier coup mesuré en 7 s) |
| Geste coupé qui finit après le délai | 5 s d'attente ; un premier coup encore en cours refuse le suivant (« déjà en cours ») |

## Lots
- Lot 1 : délai maximal par geste (`TaskContext.GestureAsync`), geste figé (`ISkills.BusyGesture`).
- Lot 2 : `CutStallWatch` (règle pure, testée seule) + relance dans `HarvestWoodLoop`.
- Lot 3 : fenêtre : pas de premier coup du moteur pendant une reprise en cours ; pas de recherche de l'arbre par la reprise pendant une tâche du moteur.
- Tests : rejouer l'essai du 19/12 (T4 de 75 min, 8 cycles d'endurance, un repas : **0 relance, 0 échec**), reprise ratée → relance → arbre abattu, relances épuisées → arbre suivant, geste qui ne rend jamais la main.

## Essai en jeu à faire (Julien, ~15 min)
1. Bot avant le jeu, chariot sorti près de Young T4, F6 → T4, F3.
2. Laisser passer **deux repos d'endurance** : la coupe doit reprendre seule, sans ligne « Relancer la coupe ».
3. Pendant un repos, tourner la caméra loin de l'arbre puis lâcher : la reprise échoue ; attendu, ~45 s après l'endurance pleine, l'étape « Relancer la coupe » puis la coupe reprise.
4. Envoyer le rapport d'essai.

**Réussi si** : 0 relance pendant les repos normaux, 1 relance qui marche au point 3, 0 mauvais objet.

## Relecture de la fiche
- Relecture critique (sous-agent Opus, 19/12) : NO GO, 3 graves, 5 moyens, 2 faibles. Tous pris en compte ci-dessus : annulation par délai rendue en échec réessayable, geste figé = arrêt, relance de la fenêtre coupée pendant une tâche du moteur, relance seulement sans aucune action, premier coup 150 s, compte des relances remis à zéro par un coup, arbre lu exigé, repas et seuil 100 % notés.

## Relecture du code
- Relecture indépendante (sous-agent Opus, 19/12) : **GO**, aucun défaut grave. Corrections faites : essai du 19/12 rejoué avec l'endurance pleine 40 s sans action à chaque repos (0 relance), test aux bornes (44 s : 0 relance, 46 s : 1), relance refusée pendant une reprise automatique (0 échec), étape fermée avant l'arrêt « geste figé », nom de variable, BOM retiré. Relecture croisée du 19/12 : le temps de pause (F7) ne compte plus dans le délai d'un geste ; les 5 s après un trajet coupé sont peut-être courtes (fermeture de la grande carte) : à voir en jeu, côté sûr (arrêt).
- 978 tests verts, 0 avertissement. **Pas encore essayé en jeu.**

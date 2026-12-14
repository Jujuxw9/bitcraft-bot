# Fiche 12 : contrôle croisé des fiches 1 à 11

Nuit du 11 au 12/12/2026, ligne 12 du [plan](../../archive/taches-planifiees/2026-12-11/plan.md). Les 11 fiches principales ont été relues en entier, puis les points douteux contrôlés dans `references/BitCraftPublic-complet/` et dans les données gardées par le bot. Rien n'a été observé en jeu.

## 1. Résumé

1. Les fiches tiennent ensemble : pas de contradiction sur les mécanismes principaux (caméra, coup de récolte, déplacement, danger).
2. **Piège trouvé : les « cases » ne sont pas toutes les mêmes.** Les 15 cases du chariot sont des **petites** cases : **5 cases du HUD** seulement.
3. Conséquence : autour d'un chariot immobile, il n'y a que 2 à 9 arbres d'une même famille dans les meilleurs endroits connus. **Une longue récolte sans déplacer le chariot n'est pas possible** sans perdre du bois.
4. Autre conséquence : un hêtre mûr donne presque deux fois moins de troncs qu'un chêne mûr.
5. Dix erreurs ou oublis corrigés dans les fiches, six fichiers du 06/12 aussi (cinq pour la repousse « au même endroit », un pour la détection des robots).
6. Trois trous comblés : cyprès et saule mesurés, butin des épicéas, grande case du personnage.
7. La fuite par clic au sol est plus difficile que prévu : après W, on ne voit que 1,5 case derrière soi.
8. Plusieurs recommandations se gênent (touches tenues, requêtes, nuit entière) : tranchées en section 4.
9. Il reste 20 questions pour Julien : classées en section 6, les 6 premières décident de la suite.
10. La première question reste celle de la fiche 11 : la nuit entière, alors que le studio surveille le temps en ligne.

## 2. Ce qui a été corrigé

| Fiche | Avant | Après | Preuve |
|---|---|---|---|
| 2, 3, 6, 7, 8 | « cases » sans dire lesquelles | petites cases ; 3 = 1 case du HUD | `inventory_state.rs:1380`, `MouseHover.cs:1034-1041`, `inventory_helper.rs:72` |
| 3 | capsules copiées par `SpawnColliders`, herbe écartée | fonction jamais appelée ; capsules du modèle lui-même | `Feature.cs:199`, aucune autre mention |
| 1, 6 | deux façons différentes de compter les coups | `was_consumed` passé à vrai, couche `Base` seule (le serveur écrit aussi `UpperBody`) | `player_action_state.rs:90-108` |
| 6 | « mûr T1 : 1,2 % de tronc » | vrai pour le chêne ; **hêtre mûr : 0,6665 %** | `extraction_recipe_desc`, données en ligne |
| 8 | intérieur lu dans `location_state.dimension` | `mobile_entity_state.dimension` | `components.rs:258-270`, fiches 4, 5 et 10 |
| 9 | « de 19 h à 1 h du jeu » | 0 h = lever du soleil : de 5 462 s à 287 s du cycle | `DayNightCycle.cs`, `HerdProximity.cs:165-176` |
| 10 | une formule pour toutes les grandes cases | une pour les ressources, une pour ce qui bouge | `float_hex_tile.rs`, `hex_coordinates.rs:376-404` |
| 1 | requête allégée proposée pour les positions | garder les requêtes du jeu | fiche 11, 2.8 |
| 2, 7, 11 | trois numéros de ligne trop grands | bornes justes | script de contrôle |
| `jeu-open-source/` (6 fichiers) | T1 repousse « au même endroit », pin sans repousse | ailleurs dans le morceau ; pin : 30 min ou 3 h | fiche 10, 2.5 |

**Contrôle des citations** : un script a vérifié que chaque fichier de code cité existe et compte assez de lignes. Il ne prouve pas que la ligne dit bien ce qui est écrit. Deux noms seulement sont hors du dépôt : `WindowsContext.cs` (bibliothèque publique du studio, dit dans la fiche 7) et `FirstHit.cs` (abrégé de `MainWindow.FirstHit.cs`, code du bot).

## 3. Trous comblés

1. **Cyprès et saule** : capsules mesurées, ajoutées à la fiche 4, 2.7.
2. **Butin T3** : un tirage « tronc » donne un tronc 66,7 fois sur 100. Épicéa mûr : 233 troncs attendus.
3. **Grande case du personnage** : formule exacte dans la fiche 10, 2.2. Passer par la petite case se trompe 2 fois sur 3 sur les coins, qui sont 22 % du sol.
4. **Bouleau sauvage** (question de la fiche 9) : répondu par la fiche 10, 2.4.
5. **Temps en ligne** : les colonnes utiles sont dans la ligne `player_state` que le bot demande déjà ; il suffit de les lire.

## 4. Ce que les fiches disent une fois mises ensemble

### 4.1 Le chariot commande la récolte
- Le butin va au chariot si **l'arbre** est à 5 cases du HUD au plus. Au-delà, tout tronc après le premier tombe au sol.
- Un disque de 15 petites cases couvre 721 petites cases, soit environ 80 grandes. Avec les morceaux les plus fournis de la fiche 10, en supposant les arbres répartis également : **9 épicéas, 7 arbres T1, 2 à 3 bouleaux**. Calcul approché : un bosquet serré en contient plus.
- Le Cart (I) tient 500 troncs : environ 14 jeunes hêtres, 7 jeunes épicéas ou **2 épicéas mûrs**.
- Le bot n'a pas le droit de monter sur le chariot aujourd'hui (piège). Donc, soit Julien le place et la tâche s'arrête quand la zone ou le chariot est plein, soit le bot apprend à le déplacer. C'est un choix à faire **avant** « Récolter la zone ».
- Conduire change aussi la visée : distance 56,5 et point visé 7,5 (fiche 4, 2.4).

### 4.2 Fuir par un clic
Après W, sol plat (formule de la fiche 4) :

| Direction | Sol visible jusqu'à |
|---|---|
| Derrière | 1,5 case (1,4 hors de la barre d'action) |
| Sur les côtés | environ 3 cases |
| Devant | plus de 17 cases ; au centre, le panneau de la cible cache le sol au-delà d'environ 13 cases : cliquer à côté de lui |

La fiche 9 demande 17 cases de fuite. Trois façons, à comparer en jeu :
1. ennemi sur le côté ou derrière : un seul clic loin **devant** ;
2. ennemi devant : clic juste derrière soi, attendre que le personnage se retourne (0,4 s), **W** (0,3 s), puis clic loin devant. Environ 1 s ;
3. clic gauche **tenu** vers le bas de l'écran : le personnage court sans s'arrêter, un envoi toutes les 0,2 s, mais il suit une ligne droite, glisse le long des obstacles et ne cherche pas de chemin (`HoldToMoveController.cs`).

Recommandé : 1 quand c'est possible, sinon 2. La précision de la visée ne compte pas ici : inutile d'attendre l'arrêt du personnage.

### 4.3 Touches tenues

| Touche | Effet sur le reste |
|---|---|
| Ctrl | plus aucun objet survolé (fiche 3). Après `Ctrl + 1` (tiroir, fiche 2) : relâcher, puis 150 ms avant tout survol |
| Maj | les capacités de la barre ne partent plus (fiche 2). Suspendre les capacités automatiques pendant un dépôt en Maj + clic (fiche 7) et pendant Maj + E |
| Clic gauche | relâcher en moins de 0,3 s, sinon le personnage suit la souris |

Règle simple : **un seul geste à la fois**, et vérifier Maj, Ctrl et Alt relâchées avant chacun.

### 4.4 Les signaux communs
- **Heure** : la même horloge du serveur sert aux capacités (fiche 2), à la position (1, 5), à l'endurance (6), à la nuit (9, 10) et au temps en ligne (11). Une seule mesure de l'écart avec le PC, utilisée partout. C'est la correction qui sert le plus de fiches.
- **Arrêt du personnage** : position = destination (fiche 5). Attendu par la visée (4), la banque (7) et le trajet.
- **Fin d'un coup** : couche `Base` de `player_action_state`.
- **Écran non reconnu** = aucune action (fiche 8). Seule exception : les deux fenêtres connues pendant un dépôt (fiche 7).
- **Quitter proprement** : même suite de gestes pour une fuite ratée (9), une tâche finie et un chariot plein (11).

### 4.5 Recommandations qui se contredisaient

| Sujet | Fiches | Retenu |
|---|---|---|
| Nuit entière | 9 et 10 la préparent à Safe Meadows ; 11 la déconseille sur le compte principal | **la fiche 11 passe d'abord**. Safe Meadows et T1 restent le meilleur choix pour des sessions courtes |
| Où récolter | 10 : épicéas, stock plus gros ; 9 : Safe Meadows, sans ennemi | l'épicéa pousse dans Pine Woods, le biome le plus dangereux du tableau. Pas avant que le bot sache lire les ennemis |
| Requêtes au serveur | 1 : alléger ; 11 : ne pas se distinguer | requêtes du jeu, mais par morceau |
| Reprise après la pause | 6 : 95 % de la barre ; D-110 : 5 coups au moins | pas de contradiction : le bot exige les deux (`HarvestResume.cs:45-61`). Garder |

## 5. Défauts du bot relevés dans les fiches, par ordre d'utilité

| # | Défaut | Fiche | Taille estimée |
|---|---|---|---|
| 1 | Écran inconnu : le bot peut agir, fenêtres non cherchées | 8 | petite |
| 2 | Heure du PC prise pour celle du serveur (181 appuis trop tôt) | 2 | petite |
| 3 | `is_walking` pris pour « en marche » ; destination prise pour l'arrivée | 5 | petite |
| 4 | Arbre cherché au mauvais endroit de l'écran (jusqu'à 600 pixels) | 4 | moyenne |
| 5 | Ennemis jamais lus ; fuite tardive et dans la mauvaise direction | 9 | moyenne |
| 6 | Sac, chariot et distance au chariot non surveillés | 6, 12 | petite |
| 7 | Pause après deux échecs de capacité ignorée | 2 | petite |
| 8 | Vie en baisse = attaque, alors que ce peut être la faim ou le froid | 9 | petite |
| 9 | Grande case du terrain fausse pour 10 % des ressources | 10 | petite |
| 10 | Arbre annoncé « revient ici » | 6, 10 | petite |
| 11 | Tout redemandé au serveur à chaque zone | 1 | grande |
| 12 | Voile de mort et fenêtres sombres mal reconnus | 8 | moyenne |
| 13 | Touche « 0 » (chèvre) non interdite | 8 | petite |
| 14 | Coups comptés en trop ; bourse comptée en banque | 6, 7 | petite |
| 15 | Temps en ligne du jour jamais affiché | 11 | petite |

## 6. Questions pour Julien, regroupées

**À décider d'abord**
1. Garder l'objectif « une nuit en forêt » sur le compte principal ? (recommandé : non) [11]
2. Plafond de temps en ligne par jour, et sessions ramenées à 1 h au plus ? (recommandé : oui) [11]
3. Chariot : tu le places toi-même, ou le bot apprend à le déplacer ? (recommandé : toi d'abord) [12]
4. Écran non reconnu : plus aucune action ? (recommandé : oui) [8]
5. Une version qui affiche seulement les points calculés sur les arbres, sans action, avant de viser avec ? (recommandé : oui) [4]
6. Étudier un serveur local pour les essais longs ? (recommandé : oui) [11]

**Réglages et sécurité**

7. Décocher « Retaliate when attacked » ? (recommandé : oui) [9]
8. Déconnexion par le menu si la fuite échoue ? (recommandé : oui) [9]
9. À terre avec un ennemi proche : « Go Home » ? (recommandé : oui) [9]
10. Case « 0 » (chèvre) interdite au bot ? (recommandé : oui) [8]
11. Chat automatique coupé pendant la récolte ? (recommandé : oui) [11]
12. Arbres plantés par des joueurs interdits au bot ? (recommandé : oui) [10]

**Récolte, trajets, banque**

13. Premiers essais longs : T1 à Safe Meadows ? (recommandé : oui) [9, 10]
14. Chariot plein : arrêt ? (recommandé : oui) [6]
15. Nager : toujours refuser ? (recommandé : oui) [5]
16. Marches jusqu'à 6, sans jamais grimper ? (recommandé : oui) [5]
17. Lire l'image du curseur par Windows ? (recommandé : oui) [3]
18. Dépôt par Maj + clic, pour garder nourriture et outils ? (recommandé : oui) [7]
19. Le chariot vient-il jusqu'à la banque ? [7]
20. As-tu changé de page de la barre d'action le 08/12 vers 19 h ou 20 h ? [2]

**Retirées, car le serveur peut répondre** : ordre de remplissage du sac (`player_settings_state`) ; même contenu dans deux banques (`regional_bank_state`, `lost_items_state`).

## 7. « À vérifier » regroupés

**A. Par simple lecture du serveur, sans aucune action** (une version qui écrit au journal suffit)
- écart d'horloge entre le PC et le serveur ; présence de `TimingFail` ;
- statistiques réelles de Julien : puissance, vitesse, critique, marche, armure, esquive ;
- `player_settings_state`, `regional_bank_state`, `lost_items_state`, `claim_state.neutral` de Snowrest ;
- `parameters_desc` et `enemy_desc` en ligne, comparées au dépôt ;
- événements (`extract_event`, `resource_depleted_event`) reçus ou non avec le format actuel ; abonnements séparés acceptés ou non ;
- ordre d'arrivée de `target_state` puis `threat_state` quand un ennemi approche.

**B. En 10 minutes de jeu avec Julien, le bot regardant seulement**
1. Après W : points calculés sur les troncs, chêne mûr compris (capsule décalée).
2. Tiroir 2 puis touche 7 : silence attendu ; tiroir 1 : la capacité part.
3. Échap pendant une coupe : `last_action_result` passe à « Cancel », `target_state` ne change pas.
4. Curseur de Windows sur un arbre, le chariot et la banque.
5. Marche de 5 ou 6 : passée seule, sans endurance. Clic à ses pieds : arrêt net ?
6. Banque ouverte, chariot à côté : cadres jaunes (une capture, rien à transférer).
7. S'éloigner à 6 cases du chariot : le contour du chariot disparaît au survol d'un arbre. C'est le contrôle des 5 cases.

**C. Avec du temps** : place de repousse d'un hêtre après 10 min ; compte d'un bosquet de bouleaux sur plusieurs jours ; distance d'abandon d'un Jakyl ; vrai voile de mort.

**D. Sans doute impossible** : seuils de temps en ligne du studio, sens des quatre mesures, limites de l'hébergeur, valeurs officielles du compteur de fautes.

## 8. Ce qui n'a pas été contrôlé

- Les suites des fiches 1 et 2 (cartes des tables et des reducers, faites par script) : citations contrôlées, début relu, pas chaque ligne. Suite de la fiche 3 : début relu.
- Rendu pur de `StateRendering/`, donjons, artisanat détaillé, écrans du marché : non lus, sans effet sur la récolte.
- Le multiplicateur de critique (1,21 déduit d'un seul coup, 1,71 attendu d'après le dépôt) reste inexpliqué : lire la statistique 67 en ligne.
- Le SDK SpacetimeDB et l'hébergeur ne sont pas dans le dépôt.

Failles possibles déjà notées, sans détail et non utilisées, thèmes : rythme des actions (fiche 1), descente de véhicule (2), positions côté serveur (5). Aucune nouvelle.

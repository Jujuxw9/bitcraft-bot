# E-011 — Récolter la pierre avec le même cycle que le bois

- **Version** : v0.5.15 et après, dans `claude/cycle-complet`, éteinte par défaut, pas sur `main`
- **État** : Conception le 22/12 (nuit d'autonomie de Julien : « rajoute des trucs, teste, vérifie »). Go de Julien sur cette fiche : à confirmer. Éteint par défaut.

## But
Un interrupteur « Pierre au lieu du bois » dans OPTIONS : F3 casse les roches sauvages du palier choisi (F6), remplit le chariot, dépose au Settlement Stash et recommence. Éteint : le bois, exactement comme avant.

## Ce qui est vérifié (données officielles 1.1 et code serveur)
- Outil : **pioche** (type 4), palier de la pioche = palier de la roche. Métier Mining 1 / 20 / 30 / 40 / 50 pour T1 à T5.
- Portée, durée d'un coup (1,6 s), endurance : comme un arbre. Rien à consommer, aucun savoir à connaître.
- Butin : **« Stone Chunk », un objet de taille cargo, volume 6 000, comme un tronc** : il va dans le chariot et au stash par le même chemin. En T2 et plus, presque rien dans le sac.
- Repousse : T1 10 min, T2 30 min, T3 3 h. T4 et T5 : pas de repousse sur place programmée (0 dans les données) : quand toutes les roches T4 connues à portée sont cassées, le cycle finit avec la raison.
- Roches : un bloc (« Boulder », 1 petite case) a 2 840 à 5 145 points, un gros rocher 14 200 à 30 000. Un arbre mûr T4 en a 80 000 : il y aura **beaucoup plus de premiers coups** que pour le bois.

## Roches permises (identifiant ET nom ET étiquette ET palier exacts)
| Palier | Roches |
|---|---|
| T1 | Limestone Boulder (40), Outcrop (41), Large Outcrop (42), Large Rock (43), Large Boulder (44), Rock Formation (45) |
| T2 | Shale Boulder (46), Sandstone Boulder (48) |
| T3 | Granite Boulder (50) |
| T4 | Sodalite Outcrop (52) |

**Refusé** : tout le reste. Roches sauvages dont la forme cliquable n'a pas pu être mesurée (outcrops T2, T3, T5, T6, Sodalite Stalagmite, blocs T5 et T6, Rocky Garden) ; « Quarry Rock » (carrières de prospection) ; silex, roche volcanique. T5 et plus : le bot refuse au F3 avec la raison.
Garde des objets posés, garde de la base et « jamais près d'un arbre planté » : les mêmes que pour les arbres.

## Ce qui change dans le bot
1. **Genre de récolte** (bois par défaut) porté par les options de la tâche : choix, zones, preuve du coup, point de reprise. Un point « bois » n'est jamais repris en « pierre », ni l'inverse.
2. **Visée** : les roches sont basses (3 unités pour un bloc, contre 45 pour un pin). La souris vise le centre du volume que le jeu rend cliquable, mesuré dans les modèles officiels.
3. **Contour** : la règle « il monte haut au-dessus de la souris » refuse toute roche. Pour une roche : souris dans le contour, taille proche de la taille calculée, aucune autre ressource collée. Rouge = pioche ou métier insuffisant, refusé. Règle des arbres inchangée. Interrupteur allumé, le clic droit « Récolter » sur une roche de la liste utilise aussi cette visée ; éteint, rien ne change.
4. Tout le reste est repris tel quel : chariot, chèvre, trajets, dépôt, danger, relance, faim, limite de 8 h.

## Risques et garde-fous
| Risque | Garde-fou |
|---|---|
| Arbre planté frappé en mode pierre | Règle absolue inchangée : arrêt définitif au premier coup |
| Mauvais objet sous la souris | Contour contrôlé, puis cible lue sur le serveur ; sinon clic au sol et arrêt |
| Roche cachée derrière le personnage ou le chariot | Aucun point visé là ; replacement, puis roche suivante |
| Visée de gros rocher : la caméra du jeu peut avancer toute seule | À vérifier en jeu ; sans contour, aucun clic |

## Essai prévu
1. Pioche à la ceinture, chariot sorti, près d'un « Boulder » du palier. OPTIONS : « Pierre au lieu du bois » allumé, « Cycle complet » éteint. F3.
2. Laisser casser 3 roches, puis F8. Rapport d'essai lu aussitôt.
3. Puis « Cycle complet » allumé, un seul tour.

**Réussi si** : 3 roches sur 3 cassées, 0 mauvais objet, morceaux de pierre dans le chariot (serveur), puis déposés au stash.

## Relecture indépendante
- Sous-agent Opus, 22/12 : **NO GO**, 1 grave (une chose inconnue frappée en mode pierre n'arrêtait pas tout), 4 moyens (contour des petits blocs refusé, bruit bleu en forêt sombre, relance qui change de récolte, attente inutile en T4). Tous corrigés et testés, sauf la relance et le bruit bleu dans la fenêtre : relus, pas testables sans le jeu.
- Second sous-agent Opus, 22/12 : **GO**, bois inchangé quand la pierre est éteinte. Un moyen corrigé (fin en T4 empêchée par une roche mémorisée trop loin) et le clic droit remis comme avant. F6 pressé pendant une tâche change le palier de la relance, comme pour le bois.
- Connu, laissé : une grosse roche refusée devant la roche visée n'est pas comptée comme cache (contour puis serveur arrêtent) ; quelques lignes du journal disent encore « arbre ».

## Nuits simulées en pierre T2 (22/12)
Copie jetable du simulateur, pas dans le dépôt : 3 nuits de 8 h sur 4 au bout, 118 à 127 blocs cassés et 1 500 morceaux déposés chacune, aucun arbre ni roche interdits cassés, 1 morceau perdu. La 4e s'arrête au bout de 2 h : chariot pas repris en 120 s, code commun avec le bois. La densité de roches est celle des arbres du simulateur : à vérifier en jeu.

## À vérifier en jeu (captures utiles)
- Contour vert autour d'un bloc et d'un gros rocher (le bot garde l'image « premier-coup-vise »).
- La souris tombe bien sur la roche, surtout de près et chariot tiré.
- Quelles roches T1 à T4 existent à moins de 150 cases de Riverwood.
- Case du stash et du chariot : la pierre s'y range comme un tronc.

## Vérification du 23/12 (code et données du jeu 1.1 ; jamais essayée en jeu)
- Conformes : noms, étiquettes, paliers et points de vie des roches permises, pioche, portée, butin, dépôt.
- Corrigé : les objets qui apparaissent en frappant une roche ou un arbre mûr (géode, graine fertile : 120 s et 30 s) étaient pris pour des objets posés par un joueur et finissaient la tâche. Liste fermée `HarvestDrops` : un arbre ou une pousse posés par Julien restent interdits.
- Corrigé : une roche refusée ou un silex devant la roche visée compte maintenant comme cache (taille supposée).
- Simulateur : points de vie, butin, repousse et objets apparus du jeu (`SimHarvest`). La densité des roches et les dégâts par coup restent supposés.
- À vérifier en jeu : la taille réelle d'une géode, et la visée d'une roche entourée d'autres roches.

## Simulation du 24/12 (branche `claude/pierre-cueillette-sim`, toujours éteinte d'office, jamais essayée en jeu)
- Remise sur `claude/cycle-complet` (PR 64 reprise). Les deux gestes nouveaux de la PR 64 (ressource déjà tombée, clic au sol raté jugé par le serveur) sont réservés à la pierre et à la cueillette : le bois garde sa conduite prouvée.
- Corrigé : chariot sans case vide et chargé d'autre chose (troncs de la veille) : la pierre tombait au sol au premier coup. La pierre part maintenant déposer d'abord.
- Choix réversible, à confirmer par Julien (Q-047) : la règle du terrain plat (marche de 5) vaut aussi pour la pierre et la cueillette. Sans elle, le premier coup sur une roche en pente faisait grimper des marches de 14 à 15 (nuit dure, 2 nuits sur 10). Coût : moins de roches permises, une nuit réaliste sur 10 sans aucune roche plate (fin propre).
- Nuits de 8 h, bot sans aide, Échap permise : réaliste 73001-73010 9/10 au bout (avant la règle : 10/10 mais escalades en dur) ; dur 74001-74010 9/10, 0 escalade, 0 pierre au sol, 0 objet perdu. Reste un arrêt « écran pas revenu après Échap » (famille écran, comme le bois).
- Scénarios du simulateur : `pierre`, `pierre-dur`, `cueillette`, `cueillette-dur`.
- Limite connue, pas corrigée : pendant une lecture du serveur en retard, la coupe continue seule et peut remplir le chariot (pierre au sol, 1 nuit réaliste sur 10). Même règle que le bois (aucune action sans lecture fraîche).

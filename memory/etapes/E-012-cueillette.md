# E-012 — Cueillir les plantes sauvages avec le même cycle que le bois

- **Version** : v0.5.15 et après, dans `claude/cycle-complet`, éteinte par défaut, pas sur `main`
- **État** : Conception et code le 22/12 (nuit d'autonomie de Julien ; suite de D-129). Go de Julien sur cette fiche : à confirmer. Éteint par défaut, **jamais essayé en jeu**.

## But
Un interrupteur « Cueillette au lieu du bois » dans OPTIONS : F3 cueille les plantes sauvages du palier choisi (F6), dépose au Settlement Stash et recommence. Éteint : le bois et la pierre, exactement comme avant. Pierre et cueillette ne sont jamais allumées ensemble.

## Ce qui est vérifié (données officielles 1.1 et code serveur)
- Outil : **machette** (type 12), palier de la machette = palier de la plante ; la main ne suffit pas. Métier Foraging 1 / 20 / 30 / 40 pour T1 à T4.
- Portée 1, comme un arbre. Rien à consommer, aucun savoir à connaître.
- **Deux sortes de récolte** : les plantes à fibres donnent des **racines, de taille cargo** (volume 6 000, comme un tronc) : chariot. Les fleurs, baies et champignons donnent des **objets** (volume 120, 50 par case) : **sac ou chariot, jamais la chèvre** (corrigé le 23/12 : elle a 0 case d'objets, seulement 2 de cargo).
- Quantités T2 (points × chance par point) : Ferns ≈ 20 racines, Dandelions ≈ 40 fleurs, Honeyberry ≈ 100 baies (2 cases de sac), Chanterelles ≈ 64 champignons.
- Une plante a 550 à 5 500 points (arbre mûr T4 : 80 000) : beaucoup de premiers coups.
- Repousse sur place : 10 min à 3 h selon la plante ; T4 : seulement la Bluebell (30 min).
- **Rien de planté** : un joueur ne peut poser comme ressource que des pousses d'arbres (`resource_placement_recipe_desc`, 8 lignes). Les cultures sont des objets posés, d'une autre table.

## Plantes permises (identifiant ET nom ET étiquette ET palier exacts, liste `WildPlants`)
| Palier | Fibres (chariot) | Fleurs, baies, champignons (sac) |
|---|---|---|
| T1 | Bush | Daisies, Daisy, Lavender ; Strawberry Bush ; Button Mushrooms |
| T2 | Ferns, Pine Weed | Dandelions, Peppermint ; Honeyberry Bush ; Chanterelles |
| T3 | Ghost Succulent | Aloe, Snowdrop, Marigold, Thyme ; Juniper Berry Bush ; Russala |
| T4 | Jute | Bluebell, Rosemary ; Indigo Milk Cap |

**Refusé** : tout le reste. Forme cliquable pas mesurable (Lavender Cluster, Blueberry, Prickly Pear, Spanish Moss, Bullrushes, Brambles), buissons géants « Bountiful », racines profondes et plantes de caverne, céréales et légumes sauvages (seulement des graines), plantes de saison, T5 et plus.

## Ce qui change dans le bot
1. **Genre « cueillette »** porté par la tâche : choix, zones, preuve du coup, point de reprise à son nom.
2. **Départ au dépôt** : chariot plein (racines) **ou sac à 2 cases libres** (fleurs, baies, champignons), comme pour l'écorce. Même sans « Cycle complet », la cueillette finit à 2 cases libres.
3. **Preuve** : pour une plante à objets, ne rien voir entrer dans le chariot est normal. Pour les racines, règle du chariot inchangée.
4. **Dépôt** : les baies et champignons crus T1 à T4 se mangent, donc le bot les gardait dans le sac. En cueillette, seul **ce que le bot a cueilli** est rangé : la quantité au-dessus de celle relevée au F3. Ce que Julien avait déjà reste dans son sac (règle du 21/12), comme les plats cuisinés et les outils. Le relevé est sauvé : une relance automatique garde celui du premier départ. Sac pas lu ou relevé inconnu : rien de tout cela n'est déposé. Une pile part entière ou pas du tout : il peut rester jusqu'à une pile de trop, jamais trop peu. Pause F7 : ce qui entre dans le sac pendant la pause est compté comme à Julien. Un nouveau F3 refait le relevé : une cueillette encore dans le sac compte alors comme la sienne.
5. **Visée** : même méthode que les roches (centre de la forme cliquable, contour de la taille calculée, rien de collé), avec les mesures des modèles officiels.
6. **Clic droit « Récolter »** : la règle qui choisit roche, plante ou arbre est sortie de la fenêtre et testée (il manquait le test pour les roches).

## Risques et garde-fous
| Risque | Garde-fou |
|---|---|
| Pousse plantée touchée (petite, comme une plante) | Aucune plante à 3 cases ou moins d'une pousse ou d'un arbre planté ; touchée quand même : arrêt définitif |
| Culture ou objet posé à côté | Garde des objets posés, la même que pour les arbres |
| Mauvais objet sous la souris | Contour contrôlé, puis cible lue sur le serveur ; sinon clic au sol et arrêt |
| Plantes basses cachées par l'herbe ou le terrain | Pas de contour = pas de clic, plante suivante |

## Essai prévu
1. Machette à la ceinture, chariot et chèvre sortis, près de fougères ou de pissenlits T2. OPTIONS : « Cueillette au lieu du bois » allumé, « Cycle complet » éteint. F3.
2. Laisser cueillir 3 plantes, puis F8. Rapport d'essai lu aussitôt.
3. Puis « Cycle complet » allumé, un seul tour.

**Réussi si** : 3 plantes sur 3 cueillies, 0 mauvais objet, racines dans le chariot ou fleurs dans le sac ou le chariot (serveur), puis déposées au stash.

## Relecture indépendante
Sous-agent Opus, 22/12 : **NO GO**, 1 grave (« Growing … Sapling » pas reconnu comme plantation), 1 moyen (attente inutile en T4), 3 mineurs. Tous corrigés et testés, sauf les réglages de la fenêtre : relus, pas testables sans elle. Liste des plantes et bois / pierre inchangés : conformes.
Second sous-agent Opus, 22/12, sur toutes les corrections : **GO** pour l'essai supervisé, aucun chemin de panne ou de relance ne dépose une baie du départ. 2 moyens corrigés ensuite et testés, pas relus : un repas automatique pendant le dépôt passait pour une perte ; des baies ajoutées pendant une pause F7 seraient parties.
Connu : si le sac n'est pas lu au F3, tout est gardé et le cycle peut s'arrêter sac plein. Le contour accepté pour Ghost Succulent est large ; la protection y vient du voisinage vide et du serveur.

## Nuits simulées, fleurs T2 (22/12)
Copie jetable du simulateur, pas dans le dépôt : 4 nuits de 8 h sur 4 au bout, 363 à 442 plantes chacune, 9 ou 10 dépôts, tous dus au sac, aucun objet perdu. La densité de plantes est celle des arbres du simulateur : à vérifier en jeu.

## À vérifier en jeu
- Contour vert d'une plante basse (marguerites, champignons), surtout dans l'herbe haute et sur une pente.
- Taille du contour des plantes sans mesure de modèle : supposée 7 unités de large.
- Ordre du butin : sac puis véhicules, ou l'inverse si « Fill deployables first » est coché (`inventory_state.rs`). Les deux marchent.
- Plantes T1 à T4 présentes à moins de 150 cases de Riverwood.

## Vérification du 23/12 (code et données du jeu 1.1 ; jamais essayée en jeu)
- Conformes : noms, étiquettes, paliers et points de vie des plantes permises, machette, portée, butin, dépôt.
- Corrigé : une plante finie juste avant un départ pouvait finir la nuit (clic au sol impossible) ; ressources non mesurées devant une plante basse ; « Récolter » refusé sans chariot pour une plante qui va dans le sac.
- Les champignons cueillis s'appellent « Unidentified … Mushroom » et ne se mangent pas : déposés comme le reste.
- Simulateur : points de vie, butin et repousse du jeu (`SimHarvest`). La densité des plantes et les dégâts par coup restent supposés.
- À vérifier en jeu : la plante se cueille sans que M touche l'herbe ou une plante voisine.

## Simulation du 24/12 (branche `claude/pierre-cueillette-sim`, toujours éteinte d'office, jamais essayée en jeu)
- Règle du terrain plat étendue à la cueillette (voir E-011, Q-047) : la graine 5001 (marche de 18) ne peut plus se produire.
- Nuits de 8 h, bot sans aide, Échap permise : réaliste 73001-73010 10/10 au bout, aucune anomalie ; dur 74001-74010 8/10 (une nuit sans plante plate connue, fin propre ; un arrêt « écran pas revenu après Échap », comme le bois). Morts = ennemis du profil dur.
- Chariot sans case vide : la cueillette garde « un essai pour voir » (fleurs et baies vont au sac).

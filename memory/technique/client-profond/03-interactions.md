# 3. Les interactions : survol, clic, touche Interact

Écrite le 11/12/2026 (tâche de 21:30). Code lu : dépôt `references/BitCraftPublic-complet/`. Liste des 91 classes de capacités : [03-interactions-suite.md](03-interactions-suite.md).

Abréviations : `U/` = `Assets/_Project/Scripts/GameSystems/UserInput/`, `AB/` = `Assets/_Project/Scripts/GameSystems/Abilities/`, `PAC` = `U/PlayerActionController.cs`, `PACI` = `U/PlayerActionController_Internals.cs`, `MH` = `U/MouseHover.cs`, `SD/` = `Assets/_Project/StaticData/ScriptableObjects/`.

**Unité (contrôle du 12/12)** : dans cette fiche, « case » veut dire **petite case**. 3 petites cases = 1 case du HUD (N, E). Donc 15 cases = **5 cases du HUD**, 10 = 3,3 et 2 = 0,7.

## 1. Résumé

1. **L'objet visé par M est celui du dernier calcul de survol**, pas celui d'un nouveau calcul fait au moment de l'appui. Le survol est recalculé quand la souris bouge, sinon toutes les 0,1 s. Après un mouvement de caméra sans bouger la souris, il peut donc avoir 0,1 s de retard.
2. L'objet le plus proche de la caméra gagne. Le type ne compte pas.
3. Une fois l'objet choisi, le jeu prend l'action de plus forte priorité. Bâtiment : 2000. Objets au sol : 1010. Récolter, monter, parler, grimper : 1000. Ouvrir le coffre du chariot : 900.
4. **M et clic droit font la même action.** Une seule différence : sans action possible, le clic droit fait marcher le personnage, M ne fait rien. M est donc le plus sûr.
5. **Un contour rouge n'empêche pas d'agir** : si l'arbre est loin, le personnage y va d'abord, et le refus n'arrive qu'à l'arrivée.
6. **Clic gauche sur un tronc : le personnage ne va pas à l'arbre**, il va au sol **derrière** le tronc, là où tombe le rayon.
7. Sur le chariot du joueur : M = **monter** (à pied), **descendre** (si on est dessus). Jamais « ouvrir le coffre ».
8. Pour ouvrir le coffre du chariot : **Maj + clic droit**, puis la ligne « View Cart Storage ».
9. **Le curseur du jeu dit le type d'objet** : hache = bois, main = chariot, fougère ou objet au sol, marteau de bâtiment = atelier ou banque. Le bot ne le lit pas aujourd'hui. C'est un contrôle simple qui écarterait le chariot et les fougères.
10. Une souche aussi donne la hache et un contour vert : seul le serveur la distingue d'un arbre.

## 2. Ce que fait le jeu

### 2.1 Le survol (`MH:111-304`)

À chaque image si la souris a bougé, sinon toutes les **0,1 s** (`UpdateDelay`, `MH:43`, test `MH:128-132`) :

1. Grande carte ouverte : curseur normal, **rien n'est recalculé** (`MH:113-121`).
2. Menu contextuel ouvert : survol gelé (`_freezeHoverData`, `MH:136`, `MH:1125-1140`).
3. L'ancien objet est oublié, puis un rayon part de la caméra vers la souris.
4. Distance maximale du rayon : celle du sol touché (ou du fond de l'eau, la plus grande des deux).
5. Tous les objets touchés sont listés, un seul impact par objet, du plus proche au plus loin (`U/MainSceneController.cs:362-374`). À distance égale : le plus petit identifiant.
6. Cas qui donnent « aucun objet » et le curseur normal : joueur mort ou assommé, **souris sur l'interface**, mode construction, rien sous la souris.
7. **Ctrl tenue** : mode combat, curseur épée, **aucun objet survolé** (`MH:190`, `MH:214-218`).
8. Flanc de falaise sous la souris, sans objet devant : indicateur d'escalade, aucun objet survolé.
9. Sinon, premier objet de la liste qui accepte le survol. Ordre des essais pour un même objet : chantier, ennemi, objets au sol, véhicule, objet posé, PNJ, joueur, coffre à butin, ressource, compagnon, bâtiment (`MH:306-375`).
10. Aucun : même recherche sur la **case** du sol, dans l'ordre ennemi, objets au sol, **véhicule**, objet posé, PNJ, joueur, coffre, **ressource**, compagnon, bâtiment (`MH:377-440`).

Conséquences :
- Une ressource vide (PV à 0) ou sans recette est **transparente** : l'objet derrière est pris (`AB/AbilityExtract.cs:24-27`).
- Viser le **sol au pied d'un arbre** peut marcher aussi, par la case. Mais si le chariot est sur cette case, il passe avant l'arbre.
- Le feuillage ne compte pas : seules les capsules posées sur le modèle arrêtent le rayon. Corrigé le 12/12 : la copie de `Feature.cs:199-241`, qui écarte l'herbe, n'est appelée nulle part ; ce sont les capsules du modèle lui-même (`Feature.cs:259-280`, mesures dans la fiche [04](04-camera-et-projection.md), 2.7).

**Retard possible.** M lit `HoveredEntityId` (`PAC:653`), calculé avant. Trois cas de retard :

| Cas | Retard | Attente sûre |
|---|---|---|
| Souris bougée | jusqu'à l'image suivante | 50 ms |
| Caméra bougée (W, rotation), souris fixe | 0,1 s au plus | 150 ms après la fin du mouvement |
| Glisser de caméra avec la molette | survol coupé, **ancien objet gardé** (`MH:1147-1152`), puis 0,1 s | 150 ms après le relâchement |

Après un chargement ou une téléportation, le survol ne repart que **0,5 s** après la fin de la barre (`MH:62-72`).

### 2.2 Le contour

- Couleurs et épaisseur : voir [ciblage-et-recolte.md](../jeu-open-source/ciblage-et-recolte.md), section 1. Le contour arrive **une image après** le survol (`OutlineManager.cs`, `SetHighlightNextFrame`).
- **Une seule couleur à la fois** pour tous les objets entourés. Si l'arbre est refusé, le chariot du joueur à moins de 15 cases devient **rouge lui aussi** ; s'il est accepté, les deux sont verts.
- Le chariot est ajouté seulement quand on survole une **ressource** ou un **atelier permis** (`MH:655-659`, `MH:887-890`). Distance comptée depuis l'empreinte de l'objet, 15 cases (`Parameters_Params.asset:96`).
- Contour visible **à travers** le décor : ennemis, joueurs, bateaux, poissons. Pas les arbres ni le chariot : un arbre à moitié caché a un contour incomplet (`OutlineRendersThroughGeometry` dans `Entities/*.cs`, `Feature.cs:153`).

| Objet survolé | Vert | Orange | Rouge | Bleu |
|---|---|---|---|---|
| Ressource | tout est permis | — | un seul refus de la section 2.4 | — |
| Véhicule | le sien, ou un étal | place de passager libre, ou on y est passager | autre | — |
| Bâtiment | atelier, portail public, ou usage permis | sans colonie | usage interdit, portail fermé | — |
| Objets au sol | les siens | sans propriétaire | jamais (ceux des autres ne réagissent pas) | — |
| Chantier | usage permis | sans propriétaire | sinon | — |
| Ennemi | arme de chasse du bon niveau | — | sinon | — |
| PNJ, compagnon | — | — | — | toujours |
| Joueur, coffre à butin, objet posé | toujours | — | — | — |

Correction de l'analyse du 06/12 : les objets au sol orange sont ceux **sans propriétaire**, pas ceux d'un autre (`DroppedInventoryEntity.cs:31-35`).

### 2.3 Le curseur

15 images (`U/DynamicCursor.cs:4-21`). Pour une ressource, il vient du **premier outil** de sa recette (`MH:442-481`), même si le joueur ne l'a pas :

| Curseur | Objets |
|---|---|
| Hache | arbres (54 recettes), arbres infusés, jeunes pousses, bûches, souches à la hache |
| Pioche | pierre, minerai |
| Main | **machette** (fougères, baies, champignons, fleurs, argile, sable), ressource sans outil, **chariot**, objets au sol, objet posé. **Pêche aussi** : le code attend l'outil « Fishing Rod », les données disent « Rod », donc le curseur de pêche ne s'affiche jamais |
| Bâtiment | atelier, **banque**, coffre, chantier, coffre à butin |
| Entrée | portail |
| Parole | PNJ |
| Escalade | falaise franchissable |
| Épée | ennemi, ou Ctrl tenue |
| Normal | rien, joueur, interface |

Le jeu passe par la fonction standard de Unity (`Cursor.SetCursor`, mode automatique) : sous Windows, c'est donc normalement un **vrai curseur du système**. Windows permet à tout programme de demander l'image du curseur affiché, sans toucher au jeu. Elle n'est en général pas dans une capture d'écran. **À vérifier** en jeu.

### 2.4 Du clic à l'action (`PAC:35-277`, `PAC:639-804`)

1. Le jeu fait la liste des actions possibles de l'objet survolé, puis celles de la case.
2. Tri : les actions de l'**objet survolé** d'abord, puis par priorité (valeur absolue) décroissante (`PAC:771-780`).
3. Action par défaut = première de priorité **≥ 0**. Les négatives n'existent que dans le menu.
4. **Une action refusée reste l'action par défaut** : la validité ne regarde que le nom de l'action, pas le refus (`UI/Main/Game/ContextMenu/Entry.cs:98`).
5. La cible est envoyée au serveur si un objet est survolé, **même sans action possible** (`PAC:174-179`).
6. `AB/AbilityBase.cs:122-159` : trop loin, le personnage marche, puis la vérification est faite **à l'arrivée** ; refus = bandeau. À portée : vérification tout de suite.

Donc, avec M sur un arbre rouge à 10 cases : la cible du serveur change, le personnage marche, puis « Requires a Tier 3 Axe equipped to Chop ».

Les vérifications d'une ressource sont dans l'ordre (`AB/AbilityExtract.cs:29-245`) : tutoriel, ressource réservée à ceux qui l'ont trouvée, véhicule (passager, eau ou terre), empire, droit **Build** de la colonie (ou colonie neutre), bonus exigé, outil, niveau, objets consommés, savoir. Le premier refus donne le message. **Ni la nage ni l'endurance ne sont vérifiées** : le contour reste vert.

Outil : le jeu cherche dans la **ceinture**, puis dans la main principale, un outil du bon type et de niveau suffisant (`Scripts/Lib/ProtobufExtensions/PlayerState.cs:203-226`). Niveau de métier : rendement 1 si niveau ≥ exigé, sinon 0 (`Scripts/Lib/Game/ExtractionYield.cs:8-14`).

### 2.5 Les quatre gestes

Touches par défaut lues dans `BitCraft.inputactions` :

| Geste | Nom dans le jeu | Moment | Effet |
|---|---|---|---|
| Clic gauche | Move To Cursor | à l'appui | marche seulement ; ne change ni la cible ni n'agit |
| Clic droit | Target + Move + Interact | à l'appui | action par défaut ; sinon marche |
| **Maj** + clic droit | Target + Context Menu | à l'appui (délai réglable, 0 s par défaut) | menu de toutes les actions, de **tous** les objets sous la souris |
| Interact (M chez Julien) | Interact | **au relâchement** | action par défaut ; sinon rien |

- **Clic gauche** : le rayon ignore arbres, bâtiments et ennemis ; seuls les personnages l'arrêtent (`PACI:405-432`, masque `CharacterCollider`). Le but est donc le sol derrière le tronc (`PAC:114`, `PAC:666`, `PAC:704`).
- **Grande carte ouverte** : clic droit, M et menu sont coupés ; le clic gauche fait marcher vers le point de la carte (`KeybindingsScreen.cs:124-131`).
- Menu : le réglage « Context menu » (0 à 1 s, `UserPrefs.cs:35`) donne le temps d'appui avant son ouverture.
- Menu avec plusieurs objets sous la souris : le nom de l'objet est ajouté entre parenthèses quand deux objets ont la même action (`PAC:754-770`). C'est le seul moyen de choisir un objet **caché derrière un autre**.

### 2.6 Cas du chariot

`PAC:999-1032`, `AB/AbilityDeployable*.cs` :

| Situation | M ou clic droit | Autres actions (menu) |
|---|---|---|
| À pied, sur son chariot | **« Pull … » : il marche jusqu'à la place du conducteur et monte** | voir le coffre (900), le ranger dans le Vault (−600), le sortir de la colonie (−510) |
| Déjà dessus | **« Dismount » : il descend** | idem |
| Sur un autre véhicule, clic sur le chariot | ouvrir le coffre (monter n'est plus proposé) | idem |
| Chariot d'un autre joueur (1 place) | **aucune action** : le clic droit fait marcher | — |

- Ouvrir le coffre : jusqu'à **15 cases**, sans marcher ; au-delà, le personnage s'approche.
- Cart I : récolte permise sur le chariot, rayon 1, 4 cases d'objets et 2 de cargo. Wagon I : récolte **non** permise.
- Sur Cart I, la portée est augmentée du rayon du chariot : 1 + 1 cases.
- Un chariot coincé dans l'empreinte d'un arbre ajoute l'action « Move … Out » au menu de l'arbre (priorité −500).

### 2.7 Arbres, souches, fougères

| Objet | Étiquette | Outil et métier | Curseur | Action |
|---|---|---|---|---|
| Young / Mature Oak, Beech | Tree T1 | hache T1, Foresterie 1 | hache | « Chop » |
| **Large Tree Stump** (id 29) | **Tree** T2, 2 115 PV, repousse 30 min | hache T2, Foresterie 20 | hache | « Chop » |
| Large Stump (id 22) | Stump T3, 600 PV | hache T3, Foresterie 30 | hache | « Chop » |
| Rotten Stump, Rotten Log | Wood Logs T1, 60 PV | hache T1 | hache | « Chop » |
| Thorny Stump (id 133) | Stump T4 | **machette T4**, Cueillette 40 | main | « Gather » |
| Jeunes pousses | Sapling T1, 30 PV | hache T1 | hache | « Chop » |
| Fougères (Ferns, id 125) | Fiber Plant T2 | machette T2, Cueillette 20 | main | « Gather » |

- Un arbre coupé **ne laisse pas de souche** : les souches sont des ressources à part, posées par la carte (les 15 arbres « Mature » et « Young » du dépôt n'ont aucune ressource de remplacement).
- Machette dans la ceinture **et** Cueillette ≥ 20 : fougère verte. Sans l'un des deux : rouge.
- **Aucun contour ni curseur ne sépare un arbre mûr d'un jeune, d'une souche ou d'une pousse.** Seul l'identifiant du serveur le fait.
- Les pousses plantées par un joueur se coupent à mains nues : elles sont vertes pour tout le monde hors colonie.

### 2.8 Banque, atelier, coffre

`AB/AbilityBuildingUse.cs`, `SD/Building/`, `SD/BuildingType/` :

| Bâtiment | Action (M) | Droit d'usage | Où va le personnage |
|---|---|---|---|
| Banque (id 1615467546) | « Open Bank » | tout le monde | une case où l'on peut **marcher**, dans l'empreinte |
| Atelier (Workbench, Carpentry Station) | « Craft » | tout le monde | une case voisine |
| Coffre (Fine Chest…) | « Open Storage » | selon la colonie | une case voisine |
| Portail | « Enter » ou « Leave » | selon la colonie, ou public | la case du portail |

- Priorité **2000**, sauf « Activate Buff » (**3000**) : un bâtiment qui vend un bonus ouvre d'abord une **confirmation de paiement**.
- À l'arrivée : arrêt, annulation de l'action en cours si elle visait autre chose, puis ouverture de la fenêtre. **L'ouverture est locale** : aucun appel au serveur n'est fait par cette classe.
- Survoler un atelier permis met aussi le chariot en vert. **Survoler la banque, non.**
- Étal des marchands avec un PNJ : le bâtiment n'a pas d'action, il faut viser le PNJ.

## 3. Tableau final : objet × geste

À pied, mode par défaut, objet non caché. « Marche » = déplacement seul.

| Objet | Survol | Clic gauche | Clic droit | M (Interact) |
|---|---|---|---|---|
| Arbre permis | vert, hache (+ chariot à ≤ 15 cases) | marche derrière le tronc | va et coupe | va et coupe |
| Arbre refusé | rouge, hache | marche derrière | va, puis bandeau | va, puis bandeau |
| Souche à la hache | comme un arbre | marche | va et coupe | va et coupe |
| Fougère, machette et niveau 20 | vert, main | marche | va et cueille | va et cueille |
| Fougère sans machette | rouge, main | marche | va, puis bandeau | va, puis bandeau |
| **Son chariot** | vert, main | marche | **monte** | **monte** |
| Son chariot, en étant dessus | vert, main | déplace le chariot | **descend** | **descend** |
| Chariot d'un autre | rouge, main | marche | marche | cible seulement |
| Ses objets au sol | vert, main | marche | ouvre (1010) | ouvre |
| Banque | vert (orange hors colonie), bâtiment | marche | va et ouvre | va et ouvre |
| Atelier | vert, bâtiment (+ chariot) | marche | va et ouvre | va et ouvre |
| Bâtiment interdit | rouge, bâtiment | marche | va, puis bandeau | va, puis bandeau |
| PNJ | bleu, parole | va vers lui | va (7 cases) et parle | idem |
| Autre joueur | vert, normal | va vers lui | marche | cible seulement |
| Ennemi | vert ou rouge, épée | marche | **attaque** | **attaque** |
| Falaise à franchir | flèche, escalade | marche (trajet : fiche 5) | grimpe (1000) | **grimpe** |
| Sol vide | rien | marche | marche | **rien** |

**Touche de capacité** (Hewing Strikes, Heavy Swings, Let It Run) : agit sur soi, sans regarder l'objet survolé (fiche [02](02-actions-du-joueur.md), 2.5). **Maj + clic droit** : menu sur tout objet. **Q (US)** : cible locale seulement.

## 4. Ce que le bot fait, ce qu'il devrait faire

| Sujet | Aujourd'hui | À faire |
|---|---|---|
| Type de l'objet visé | couleur, taille et direction de la tache verte (`OutlinePick.Choose`) | lire aussi le **curseur de Windows** : hache exigée avant M. Écarte chariot, fougères, banque, ateliers |
| Attente avant M | 100 ms après la souris, deuxième image 50 ms après (`MainWindow.FirstHit.cs`) | suffisant. Garder 150 ms après tout mouvement de caméra |
| Contour rouge | refusé (D-106) | bien : le jeu marcherait jusqu'à l'arbre. Le rouge peut venir d'une seule raison : lire outil, niveau, colonie et bonus sur le serveur pour l'expliquer |
| Chariot coloré par erreur | tache la plus proche de la souris | bien. Le chariot prend la **même** couleur que l'arbre, rouge compris : compter le rouge **sous la souris** seulement. `OutlineScan.RefusedColor` compte le rouge de toute l'image (sans effet grave : il refuse trop, jamais pas assez) |
| Directions interdites | 15° autour du chariot | avec le curseur, cette zone pourrait devenir plus petite : un arbre devant le chariot est bien visé |
| Souches | « Large Tree Stump » écartée par son nom (`ResourceNames.Age`) | bien. Ajouter les souches proches aux objets qui trompent l'écran : même curseur, même vert |
| Cible après M | comparée à l'arbre (`InteractCheck`) | bien. Savoir que la cible change aussi sur un simple joueur ou un objet refusé |
| Objet caché | autre point de vue, ou arrêt | plus tard : Maj + clic droit donne le choix par nom (lecture de texte) |
| Coffre du chariot (Q-031) | — | Maj + clic droit, « View … Storage », à ≤ 15 cases |
| Banque (v0.5) | — | M sur la banque : le personnage y va seul ; confirmer par la fenêtre |
| Clic gauche | — | jamais sur un arbre pour s'en approcher |
| Ctrl | — | vérifier qu'elle est relâchée : sinon aucun objet n'est survolé |

## 5. Données à lire, et ce que l'écran doit confirmer

| Donnée | Sert à |
|---|---|
| `resource_state`, `resource_health_state`, `location_state` | ressource encore vivante, case, identifiant |
| `extraction_recipe_desc` : outil, niveau, bonus, portée | prévoir vert ou rouge avant de viser |
| `inventory_state` (ceinture), `experience_state`, `active_buff_state` | idem |
| `claim_tile_state`, `claim_member_state` | droit de couper dans une colonie |
| `deployable_state_v2`, `mobile_entity_state`, `mounting_state` | chariot : place, distance à l'arbre, monté ou non |
| `target_state` | objet réellement pris par M |

À l'écran : curseur, couleur **sous la souris**, fenêtre ouverte, bandeau.

## 6. À vérifier en jeu

1. Curseur : l'image lue par Windows change-t-elle entre un arbre, le chariot et la banque ? Un simple relevé sans agir suffit.
2. Arbre refusé (palier trop haut) près du chariot : le chariot devient-il rouge ?
3. Maj + clic droit sur le chariot : texte exact et ordre des lignes.
4. Clic gauche sur un tronc proche : le personnage finit-il derrière ?
5. Banque de Snowrest : case d'arrivée du personnage, couleur du contour.

Non lu en entier : les classes de l'inventaire, du marché, des sièges et du maître de jeu (action, priorité et refus principaux seulement, voir la suite) ; `AbilityCombatAction.cs` est laissé à la ligne 9, `AbilityTransfer.cs` à la ligne 7.

## Question pour Julien

- D'accord pour que le bot lise l'image du curseur par Windows, comme il lit déjà l'écran ? Rien n'est lu dans le jeu lui-même.

Aucune faille repérée dans ce sujet.

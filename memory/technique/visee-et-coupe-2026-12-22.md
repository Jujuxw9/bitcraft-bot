# De l'arrivée près d'un arbre à sa chute : règles du jeu, bot, écarts (22/12)

Lu dans notre copie du code officiel (`references/BitCraftPublic`, 1.1 : ces règles n'ont pas changé) et dans les données du jeu. Rien n'a été essayé en jeu. `UI/` = `Assets/_Project/Scripts/GameSystems/UserInput/`.

| Geste | Règle exacte du jeu | Bot avant | Écart |
|---|---|---|---|
| Clic gauche au sol | Le rayon ne s'arrête que sur les personnages ; arbres, roches et bâtiments sont traversés ; ne lance qu'une marche (`UI/PlayerActionController_Internals.cs` : `_moveCollidersLayerMask` ; `UI/PlayerActionController.cs` : `OnSelect`, type Move) | Refusait toute place avec un contour, ou une ressource à 55 pixels ; comptait le bleu sur tout l'écran | **Oui.** Aucun clic possible en forêt serrée, même pour arrêter une coupe interdite. Corrigé : `GroundClick` |
| Ce que M touche | La forme la plus proche de la caméra sous la souris, sans regarder le type (`UI/MouseHover.cs`, `MainSceneController.RaycastEntitiesForPlayerAction`) | Les arbres sans modèle mesuré (plantés, fertiles, érables, arbres morts), les pousses plantées (étiquette « Sapling », pas « Tree ») et les objets posés n'étaient pas comptés comme obstacles | **Oui, grave.** Un arbre planté sur la ligne de visée, à plus de 3 cases de l'arbre voulu, pouvait recevoir le coup. Corrigé : `TrunkAim` (silhouette interdite, devant et derrière) |
| Chèvre ou chariot sous la souris | M monte le véhicule (priorité 1000) | Places lues une fois, avant la visée ; pas du tout à la reprise après un repos | **Oui.** La chèvre bouge. Corrigé : relu à chaque point, juste avant M, et à la reprise |
| Où va le bois | Véhicule sorti à **15 petites cases au plus de l'arbre, en pas d'hexagone** (`extract.rs` `get_distance`, `inventory_state.rs`, `parameters_desc`) | 5 cases de l'écran à vol d'oiseau : jusqu'à 17 pas en biais | **Oui.** Troncs au sol, puis arrêt. Corrigé : `LootRange`, `TreeChooser.InCartReach` |
| Chariot assez près au premier coup | Même règle : la place du personnage ne compte pas | Mesuré depuis le personnage | **Oui.** Bons arbres refusés. Corrigé |
| Voisin pris à la place de l'arbre | — | Sans contrôle du chariot ni des 3 cases d'un arbre planté | **Oui.** Corrigé : `NearPlanted`, `LootRange.SameVehicles` |
| Portée de la hache | Le jeu marche seul jusqu'à côté du tronc ; serveur : 1 + rayon du véhicule tiré (1) + 1 petite case (`extract.rs`) | M à 4 cases au plus, puis attente de la marche (20 s) | Non |
| Coups suivants | Le client enchaîne seul tant que la vérification passe (`ExtractHandler.React`) | Un seul M | Non |
| Endurance vide | Le serveur refuse le coup, la chaîne s'arrête, rien ne reprend seul | Reprise à 95 %, sinon nouveau premier coup | Non |
| Chute | La ressource disparaît, action remise à zéro ; un arbre à 0 est traversé par la souris | Absence confirmée 1 s, à 10 cases au plus | Non |
| Sac ou chariot plein | La récolte continue ; surplus d'objets aux pieds du personnage, troncs autour de l'arbre | Surveillé (tas au sol, cases libres) | Non |

## Plantations : autres trous bouchés (2e relecture)
- Reprise après un repos : M repartait sur une pousse plantée (étiquette « Sapling ») ou une ressource sans étiquette frappée par Julien (`HarvestResume`).
- Pousse plantée touchée en bois ou en pierre : arrêt définitif, comme en cueillette (`HarvestWoodLoop`).
- À vérifier : dans les données du jeu, « Growing Oak Sapling » devient « Young Oak Tree », même nom et même identifiant qu'un arbre sauvage. Le bot ne peut pas les distinguer ensuite, sauf si un objet posé est à 3 cases ou moins.

## Règles utiles au simulateur
- Portée du butin : `LootRange.Steps(arbre, véhicule) <= 15`, empreinte de l'arbre comprise (0 pour le pin, 1 ou 2 pour hêtre et chêne mûrs).
- Ordre de remplissage : le personnage d'abord, puis les véhicules **du plus proche de l'arbre au plus loin** ; avec le réglage « remplir d'abord le véhicule », le personnage passe en dernier.
- **La chèvre prend des troncs, pas des objets** : 0 case d'objets, 2 de cargo (`deployable_desc`, Goat I à IV). Le simulateur fait l'inverse. Chariots : I = 4 objets et 2 cargo, II = 12 et 3, III = 18 et 3.
- Clic gauche : ne lance qu'une marche, traverse arbres et roches ; case pleine = le trajet peut échouer ; si la souris survole un arbre, le personnage va sur une case voisine du but (une petite case d'écart).
- M : premier objet sur la ligne de la souris, sinon la case du sol (véhicule avant ressource). Survol recalculé toutes les 0,1 s.

## Reste connu, pas corrigé
- Chariot entre 16 et 17 pas en biais du dernier arbre : le trajet se dit arrivé, aucun arbre n'est à portée, la zone est écartée pour un temps (`WoodCycleLoop`). Ni boucle ni arrêt ; existait déjà au-delà de 5 cases.

## À voir en jeu
- Forme supposée des arbres plantés (rayon 4, hauteur 48) : assez large ? Près d'une plantation, le bot renonce plus souvent.
- Clic à travers un arbre : le personnage arrive-t-il bien sur la case voulue ?
- Un autre joueur devant l'arbre : M le viserait, et le bot s'arrête (inchangé).

## Vue bouchée par le feuillage (essai du 23/12, v0.5.22)
- Premier coup raté 4 fois sur 6, de nuit en Bois de pins. **Ni la nuit ni la couleur du vert** : les 2 contours réussis, les mêmes minutes, ont le vert habituel (0, 193, 78).
- 2 ratés (21:04:40 et 21:04:59) : caméra dans le feuillage d'un arbre. Visée juste, mais le jeu ne dessine pas le contour d'un arbre à travers le décor. Les 2 essais venaient de la même place aveugle.
- 2 ratés (21:04:32 et 21:09:00) : arbre choisi derrière le personnage, au bas de l'écran ou sous la barre d'action. Le replacement prévu l'a réglé une fois ; l'autre fois, il a mené à la place aveugle.
- Corrigé : `ViewBlock` reconnaît l'image unie ; le premier coup renonce tout de suite ; le replacement contrôle la vue, retient la place 30 min (`BlockedViews`) et en essaie une autre, 3 au plus. Contour vert et confirmation du serveur toujours exigés.
- **Ne pas utiliser la touche X du jeu (« Hide Nearby Trees »)** : elle cache aussi les troncs et éteint leur forme cliquable jusqu'à 15 petites cases (`FadeDitherOpaque.cs`, `SetHiddenByHotkey`). Si elle est restée active, le bot ne peut viser aucun arbre proche.
- À voir en jeu : la seconde place a la vue libre ; vue bouchée de jour reconnue aussi.

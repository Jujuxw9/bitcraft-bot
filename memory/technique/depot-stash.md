# Dépôt au Settlement Stash (chantier 6, 21/12/2026)

Demande de Julien (21/12 soir) : à Riverwood, tout ce qui est dans le sac, le chariot et la chèvre va dans **son Settlement Stash** ; la **nourriture et les outils restent dans le sac** ; en cas de doute, tout dans le stash.

## Ce qui est vérifié (données du jeu, code serveur)
- `Settlement Stash` (building_desc 985246037) : catégorie **Bank**, **64 cases d'objets + 16 cases de cargo** de 60 000 000 de volume : **il accepte les troncs** (10 000 par case). Le Cargo Stockpile n'est donc pas nécessaire : premier jet = tout dans le stash.
- C'est un inventaire **personnel** (`inventory_create_personal`) : une seule ligne `inventory_state` (owner = bâtiment, player_owner = Julien), créée à la première ouverture. **Déjà lue par le bot** (abonnement player_owner) ; le bâtiment est dans `bank_state` (déjà lu).
- Distances serveur (`inventory_helper.rs`) : bâtiment à 2 cases de son empreinte ; véhicule à soi à 10 cases (15 depuis le jeu 1.1 ; le bot garde 10).

## Comment ça marche
1. Trouver le stash : banque où Julien a son inventaire personnel, la plus proche.
2. Lister : sac (inventaire 0 ; la ceinture n'est jamais touchée) + véhicules **sortis et à 10 cases au plus** ; nourriture et outils du sac gardés.
3. Aller au stash s'il est à plus de 6 cases du centre ; ouvrir ; ranger **pile par pile** ; preuve lue sur le serveur à chaque pile (la source baisse, le stash monte) ; fermer.
4. Bilan : pour chaque objet, total avant (sources + stash) = total après, et aucun nouveau sac au sol. Sinon arrêt (objets peut-être perdus).
- Ok seulement si tout est rangé et prouvé. Partiel = échec réessayable ; stash introuvable ou perte = échec définitif. Temps : 8 min au plus (la boucle coupe à 10).

## Repas au stash (22/12, ticket #16, éteint par défaut, jamais vu en jeu)
Interrupteur « Repas au stash » dans OPTIONS. Julien doit laisser des plats cuisinés dans le Settlement Stash.
- **Quand** : tout est rangé, le stash est encore ouvert, et la faim plus les repas du sac tiennent moins de 3 h (1 point par minute). Le bot reprend jusqu'à 6 h, 4 clics au plus, 60 s au plus.
- **Quoi** : seulement des plats qui donnent le bonus de nourriture ; jamais une potion ni un aliment cru. Le plat déjà dans le sac d'abord, puis le plus nourrissant.
- **Geste** : un clic **simple** sur la case du stash. Le jeu en met au plus une case dans le sac (client officiel, `AbilityTransfer.cs`). Pas de Maj + clic : il remplirait le sac. Le bot ne clique jamais une case du sac : la nourriture ne peut pas en sortir.
- **Avant le clic** : sac et stash seuls en jaune, 64 cases à l'écran = serveur, plat toujours dans la case, 6 cases libres dans le sac. Un écart = pas de clic.
- **Raté** : écrit au journal, le dépôt réussit quand même. Deux ratés de suite, ou un autre objet pris : plus d'essai avant le prochain démarrage du bot.
- **Mesuré** sur la capture de Julien du 21/12 (`StashGrid`) : 16 colonnes, première case à (+24, +24) du cadre ; les 35 cases pleines et les 29 vides sont bien reconnues.
- **À voir en jeu** : l'ordre des cases, le clic sur les titres qui met sac et stash en jaune, le plat qui arrive dans le sac.

## Chariot trop loin du stash (22/12, jamais vu en jeu)
- Passage bloqué devant le stash : le bot essaie les autres côtés (3, 90 s au plus en tout), puis lâche le chariot. Si aucun ne passe, il revient à la place d'avant : jamais plus loin qu'au début.
- Encore hors de portée au dépôt : la nuit ne finit plus. Pause (3 min deux fois, puis 10 min), chariot rapproché de nouveau, 8 dépôts au plus (56 min de pauses).
- Fin tout de suite, comme avant : objets peut-être perdus, ou dépôt raté avec un chariot à portée (stash plein).
- Simulateur : essai 4116, 0 tronc avant, 3 439 après ; essai 4101 à 4140 : 40 nuits sur 40 au bout.

## Retour et dépôt repris dans l'ordre d'aujourd'hui (24/12, jamais vu en jeu)
Depuis D-139, le chariot reste tiré pendant la coupe et n'est lâché qu'au stash, chèvre à côté. Défauts trouvés en relisant chaque geste, et ce qui change :
- **Dépôt raté, interrompu ou relancé** : le bot voulait reprendre le chariot chargé avant de réessayer. Impossible si la chèvre chargée est plus près (Maj + B la monterait) : la nuit finissait, chariot plein devant le stash. Le chariot garé à portée du stash y reste ; le personnage le rejoint à pied (`LongTrip.JoinCartAsync`). Au lancement du cycle, un chariot chargé garé au stash est vidé d'abord.
- **Chariot pas ramené ou pas repris** : le personnage va au stash à pied, la chèvre et le sac sont vidés quand même ; la chèvre vide ne gêne plus la reprise du chariot.
- **Fenêtres restées ouvertes** (délai, danger, panne, bot relancé) : elles sont cherchées et fermées avant tout clic au sol, trajet ou touche de véhicule (`CloseLeftoverDepositAsync`) ; avant, seulement avant une fuite.
- **Fenêtres qui se chevauchent** : celle du véhicule posée sur le stash, la source, le bouton ou la case est fermée par sa croix (`StashScreen.VehicleToClose`), jamais le sac ni le stash. Elle se rouvre au dépôt suivant.
- **Étiquette du stash cachée** (joueur, bâtiment) : 11 points survolés au lieu de 5, à gauche et à droite aussi ; à l'essai suivant, un petit pas vers le stash change la vue.
- **Fausses pertes**, qui arrêtaient la nuit pour de bon : un vieux sac au sol vu en arrivant ne compte plus ; un total trop petit est relu pendant 15 s.
- **Stash plein d'objets** : chariot vidé et sac avec 6 cases libres ou plus : la récolte continue au deuxième raté, avec une alerte. Sac presque plein, ou plus de place pour les troncs : fin, comme avant.
- **Chèvre coincée en route** : attendue deux fois (20 s), puis le trajet continue sans elle. Avant, chaque trajet échouait.
- **Centre de Riverwood pas atteint** : essai droit vers le stash.
- **Arrêt de la coupe au départ** : trois clics au sol avant l'arrêt de sécurité, au lieu d'un.

À voir en jeu : « rejoint à pied », « fermer … qui cache », « petit pas vers le stash ».

## Règles exactes du client et du serveur (relues le 22/12 dans `references/BitCraftPublic`)
| Geste | Règle du jeu | Ce que fait le bot |
|---|---|---|
| M sur le bâtiment | `AbilityBuildingUse.cs` : agit sur ce qui est **sous la souris**, jamais sur le plus proche. Fait marcher jusqu'à une case voisine, puis ouvre | Étiquette « Settlement Stash » lue avant M ; attend 4 s après le dernier pas, 15 s au plus (`StashOpenWait` ; avant : 4 s en tout) |
| Fenêtre du stash | `InteriorModal.cs` : se ferme seule à plus de 2 petites cases de l'empreinte | Ne marche pas pendant le dépôt |
| Fenêtres du chariot et de la chèvre | `Inventory/Content.cs` (`OpenOtherInventories`) : ouvertes **une fois, quand la fenêtre du sac s'ouvre**, si « Open nearby deploy storage » est coché et le véhicule à 15 petites cases au plus | Avertit si le réglage est décoché |
| Véhicule utilisable | Client (`DeployableModal.cs`) et serveur (`inventory_helper.rs`) : 10 petites cases (serveur 1.1 : 15). Au-delà, boutons inertes | Garde 10 (distance hexagonale du jeu) ; ne lâche le chariot qu'à 8 petites cases du centre du stash, le reprend une fois s'il est à plus de 10 (`LongTrip.ParkAsync`) ; attend la chèvre 20 s |
| Où va un transfert | `UIState.FocusInventory` : le jeu retient les inventaires touchés, les **deux derniers** sont jaunes ; un transfert va vers celui des deux qui n'est pas la source | Clic sur le titre du stash **puis** de la source ; rien n'est envoyé tant que ces deux-là ne sont pas les seuls jaunes (`StashScreen.StashFacing`) |
| TRANSFER | `InventoryState.TransferAll` : un envoi par numéro d'objet, tout le véhicule | Chariot et chèvre seulement, jamais le sac |
| Maj + clic | `item_stack_move_all.rs` : **toutes** les piles du même **numéro**, objet et cargo confondus | Clic simple (une seule pile) s'il faut en garder, ou si un objet et un cargo du sac ont le même numéro (`BagPick.OnlyThisPile`) |
| Stash plein | « Target inventory is full » ; un transfert partiel est accepté, le reste demeure dans la source, **rien ne tombe au sol** | Refus comptés à part pour les objets (64 cases) et le cargo (16 cases) |
| Fermeture | Fermer le stash ferme aussi le sac et les véhicules ouverts avec lui, sauf une fenêtre qui retient encore le sac | Croix une par une, jusqu'à ne plus rien voir |

Place d'une fenêtre : retenue par véhicule (`Modal.cs`, 2 s après l'avoir déplacée). La fenêtre de la chèvre, jamais déplacée, peut s'ouvrir sur une autre : la ranger une fois à la main. Une autre fenêtre touche la source : son titre est cliqué une fois (`StashFacingSteps`), puis l'image doit prouver que la source est devant (`StashScreen.IsInFront` : ses deux bords entiers, aucun autre bord entre eux) ; sinon aucun clic. Un titre se clique à son début, jamais au milieu, et ni un titre ni une croix ne sont cliqués s'ils sont sous une autre fenêtre (`TitleClick`, `NextToClose`) : le clic pourrait tomber sur une case du sac. Que le clic sur le titre mette bien la fenêtre devant : à vérifier en jeu. Chèvre impossible à vider deux fois (fenêtre, titre pas lu, ou trop loin) : le dépôt est accepté sans elle (alerte au journal) ; le chariot, jamais.

## Code
`src/BitcraftBot.Engine/Deposit/` : `DepositProcedure` (le dépôt), `DepositPlanner` + `SettlementStash` (calculs), `ServerDepositWorld` (lecture serveur prête), `DepositTask` (essai seul, sans la boucle). Les gestes à l'écran (`IDepositSkills`) sont dans l'application depuis la v0.5.12 : `MainWindow.Stash.cs` (ouvrir, TRANSFER du chariot et de la chèvre, fermer) et `MainWindow.StashBag.cs` (sac, Maj + clic pile par pile). **Jamais essayés en jeu.** Tests : `tests/BitcraftBot.Tests/Engine/EngineDepositTests.cs`.

## À vérifier en jeu
- Position du stash : `bank_state.coordinates` converti (x + z/2) dans la même unité que la position du personnage ? Mesurer devant le stash.
- Taille de l'empreinte du stash (marge d'arrivée 6 cases).
- Maj + clic depuis la fenêtre du chariot ou de la chèvre, stash ouvert en même temps.
- Nourriture ou outils trouvés dans le chariot ou la chèvre : rangés au stash (Julien, D-137).

## Captures de Julien du 24/12 (gardées hors de Git)
- Fenêtres à leur place d'origine : sac à gauche, stash au centre (64 cases d'objets, 16 de cargo « 0/10000 »), « CHATGPT CART (I) » à droite
  (4 cases + 2 de cargo « 0/250 »), « CHATGPT GOAT (I) » dessous (2 cases de cargo « 0/100 »). Titre de la chèvre : **vérifié**.
- Juste après l'ouverture, cadres jaunes sur le **chariot et le stash** (le sac gris) ; le 21/12 c'était le sac et le stash. Le bot ne suppose
  ni l'un ni l'autre : il clique les titres jusqu'à « stash + source » (`StashFacingSteps`).
- Le **Sturdy Stockpile** (troncs T3 et T4 de Julien aujourd'hui) est juste à côté. Jamais confondu : titre sans « STASH », étiquette
  « Sturdy Stockpile » refusée, et côté serveur seul un bâtiment de banque (`bank_state`, un par colonie) peut être le stash. Le lieu de dépôt
  reste le Settlement Stash. Test : `DepotSimTests.TheStockpileIsNeverTakenForTheStash`.

## Tests corsés du dépôt (24/12, famille `depot`)
Le simulateur joue maintenant le dépôt fenêtre par fenêtre avec la vraie procédure (`src/BitcraftBot.Sim/Depot/`) : voir `tests-corses.md`.
Défaut corrigé : stash sans case d'objets libre → les objets refusés (écorce, sève…) restaient « dépôt partiel » à chaque essai et la nuit
finissait vers 300 troncs alors que les troncs rentraient. Maintenant traité comme un sac pas vidé : au deuxième raté, la récolte continue si
le sac a encore 6 cases libres ; jamais si un tronc reste dehors (`EngineDepositTests.ObjectsRefusedByAStashWithNoFreeItemPocketDoNotEndTheNight`).
Limites connues : un clic tombé sur une case de nourriture la range et le bot ne sait pas la reprendre (panne éteinte dans la famille) ; le
stash fermé tout seul en plein dépôt n'est pas rouvert dans le même essai (le dépôt suivant le rouvre).

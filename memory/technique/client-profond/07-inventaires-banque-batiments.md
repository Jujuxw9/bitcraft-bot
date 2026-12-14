# Fiche 7 : inventaires, banque, bâtiments

Nuit du 11 au 12/12/2026, ligne 7 du [plan](../../archive/taches-planifiees/2026-12-11/plan.md). Code lu : `references/BitCraftPublic-complet/` (instantané du 04/12). Contrôle : captures du 16/11 et journaux du bot.

Abréviations :
- serveur (`BitCraftServer/packages/game/src/game/`) : `MA` = `handlers/inventory/item_stack_move_all.rs`, `MV` = `handlers/inventory/item_stack_move.rs`, `IH` = `handlers/inventory/inventory_helper.rs`, `INV` = `entities/inventory_state.rs`, `LOST` = `entities/lost_items_state.rs`, `CR` = `handlers/player_craft/craft.rs` ;
- client (`Assets/_Project/Scripts/`) : `UIS` = `UI/Main/UIState.cs`, `SM` = `UI/Main/Views/Storage/StorageModal.cs`, `DM` = `UI/Main/Views/Storage/DeployableModal.cs`, `IC` = `UI/Main/Views/Inventory/Content.cs`, `CIS` = `Lib/ProtobufExtensions/InventoryState.cs`, `PA` = `UI/Main/Old/PocketActions.cs`, `AT` = `GameSystems/Abilities/AbilityTransfer.cs`.

**Unité (contrôle du 12/12)** : dans cette fiche, « case » veut dire **petite case**. 3 petites cases = 1 case du HUD (N, E). Donc 15 cases = **5 cases du HUD**, 10 = 3,3 et 2 = 0,7.

## 1. Résumé

1. Ouvrir la banque ouvre aussi le sac, tout seul. Si le chariot est à 15 cases ou moins, sa fenêtre s'ouvre aussi.
2. Le bouton « Transfer » envoie vers **l'autre inventaire actif**. Les deux inventaires actifs sont les deux dernières fenêtres d'inventaire touchées.
3. **Piège : avec le chariot à côté, « Transfer » du sac part très probablement dans le chariot, pas dans la banque.** Il faut cliquer d'abord sur la fenêtre de la banque.
4. « Transfer » vide **tout** le sac, **nourriture comprise**. Sans nourriture, plus de repas : la pause d'endurance passe de 41 s à 18 min (fiche 6).
5. Mieux pour le bot : **Maj + clic** sur un objet. Toutes les piles de cet objet partent, le reste ne bouge pas.
6. Un clic sur un objet sans autre inventaire actif fait autre chose : **manger, équiper, utiliser**. Un objet glissé hors des fenêtres **tombe au sol**.
7. Distance : 2 cases de la banque au plus, 10 cases du chariot au plus.
8. La banque a 64 cases d'objets et 16 de cargo, presque sans limite de quantité. La vraie limite est de 64 objets différents.
9. **Les banques deviennent régionales** : un seul coffre commun à toute la région. L'ancien contenu part dans « Lost Items ». Le bot ne lit pas la nouvelle table. Rien ne prouve que ce soit déjà fait en ligne.
10. La carte ouverte cache toutes ces fenêtres. Cela explique la règle D-030.
11. Le chariot de Julien est un **Cart (I)** : 4 cases et 2 de cargo. La fiche 6 supposait un Cart (II), c'est corrigé.
12. Le bot range la bourse dans « BANQUES » par erreur.

## 2. Ce que fait le jeu

### 2.1 Les inventaires

Une seule table, `inventory_state` (`messages/components.rs:634-648`). Une ligne = un inventaire.

| Inventaire | `owner_entity_id` | `player_owner_entity_id` | `inventory_index` | Cases (objets + cargo) |
|---|---|---|---|---|
| Sac | joueur | 0 | 0 | 25 + 1 |
| Ceinture | joueur | 0 | 1 | une par type d'outil |
| Bourse | joueur | 0 | 2 | Hex Coin, monnaie d'empire |
| Banque d'un bâtiment | bâtiment | joueur | 0 | 64 + 16 |
| **Banque régionale** | **0** | joueur | 0 | 64 + 16 |
| Objets perdus | joueur | joueur | **−1** | 32 + 16, doublé si besoin |
| Chariot | véhicule | — | 0 | Cart (I) : 4 + 2 |
| Coffre de colonie | bâtiment | 0 | 0, 1… | selon le modèle |
| Objets au sol | sac au sol | — | 0 | variable |

- `cargo_index` : rang de la première case de cargo. Les cases de cargo sont toujours à la fin.
- Une case contient un seul type d'objet. Quantité au plus = volume de la case ÷ volume de l'objet (`entities/pocket.rs:25-30`). Volume 0 (pièces) : sans limite.
- **Rangement** (`INV:231-300`) : d'abord les piles du même objet, puis les cases vides, dans l'ordre. Un objet qui s'use (outil) ne s'empile pas.

### 2.2 Combien tient dans la banque

Données du dépôt, `Building_Bank.asset` : 64 cases d'objets et 16 de cargo, 60 000 000 de volume chacune. La capture du 16/11 montre bien 4 rangées de 16, 2 rangées de 8 et « 256/10000 ».

| Objet | Volume | Une case du sac | Une case du Cart (I) | Une case de la banque |
|---|---|---|---|---|
| Tronc | 6 000 | 1 | 250 | 10 000 |
| Écorce | 120 | 50 | 5 000 | 500 000 |
| Sève | 60 | 100 | 10 000 | 1 000 000 |

Les troncs sont acceptés en banque et dans le chariot : `cannot_store_in_buildings` et `cannot_store_in_deployables` sont faux pour les 10 troncs des données en ligne. 61 cargos sur 689 sont refusés en bâtiment, aucun n'est du bois.

### 2.3 Banques régionales

- Le bâtiment « Bank » (id 1615467546) est décrit ainsi : « Personal storage connected to all Banks in the region ». Son type est « Regional Bank ».
- Le serveur a deux tables : `bank_state` (ancien) et `regional_bank_state` (nouveau). Mêmes colonnes (`messages/components.rs:2051-2062`).
- Une commande réservée aux administrateurs fait le passage (`handlers/migration/migrate_regional_banks.rs`) : chaque banque quitte `bank_state` pour `regional_bank_state`, puis **tout le contenu des anciens coffres part dans les objets perdus**, au nom du joueur.
- Pour les reprendre : bâtiment « Recovery Chest », fenêtre « Lost Items », bouton « Claim All », à 2 cases au plus. La portée entre l'ancien lieu et le coffre est de 1 000 000 de cases dans le dépôt, donc sans limite utile.
- **En ligne** : les journaux du 07 au 11/12 montrent toujours 7 inventaires pour Julien. Le passage n'a sans doute pas eu lieu, mais ce seul nombre ne le prouve pas. À vérifier.

### 2.4 Qui a le droit, et à quelle distance

Avant chaque déplacement d'objet, le serveur contrôle **les deux** inventaires (`IH:109-155`) :

| Inventaire | Distance maximale | Droit |
|---|---|---|
| Le sien (sac, ceinture, bourse) | aucune | — |
| Banque, coffre | **2 cases de l'empreinte** du bâtiment (`IH:18-25`) | banque : tout le monde ; coffre : membre de la colonie |
| Banque régionale | 2 cases d'**une** banque régionale | coffre à soi |
| Son chariot | **10 cases** (`IH:72`), aucune si on est dessus | propriétaire seulement |
| Sac au sol, coffre à butin | 3 et 2 cases | on peut prendre, jamais déposer |

À terre (« Knocked Out »), tout est refusé. Chaque dépôt remet à zéro le compteur d'inactivité (`PlayerTimestampState::refresh`).

Ne pas confondre trois distances : **15 cases** pour le butin qui va au chariot et pour l'ouverture de sa fenêtre, **10 cases** pour déplacer des objets à la main, **2 cases** pour la banque.

### 2.5 Ouvrir la banque

1. M ou clic droit sur la banque : le personnage marche, s'arrête, la fenêtre s'ouvre (fiche [03](03-interactions.md), 2.8). Rien n'est envoyé au serveur.
2. La fenêtre de la banque ouvre le sac (`SM:43`, `UIS:238-254`).
3. Première visite de cette banque : le client demande la création du coffre (`SM:223-226`). La fenêtre reste absente tant que le serveur n'a pas répondu.
4. Le sac ouvre à son tour la fenêtre de chaque véhicule du joueur à 15 cases ou moins (`IC:128-159`). Réglage « Open nearby deploy storage », **actif par défaut** (`Config/UserPrefs.cs:57`).

Fermeture :
- La banque se ferme seule au-delà de 2 cases (`UI/Main/Game/Modal/InteriorModal.cs:98-137`). Le sac ouvert par elle se ferme avec elle, sauf si le chariot est encore ouvert.
- La fenêtre du chariot reste ouverte au loin, mais grisée au-delà de 10 cases (`DM:76-78`).
- Carte du monde ouverte : toutes ces fenêtres sont cachées (`InteriorModal.cs:49`).
- Échap ferme d'abord la carte si elle est ouverte. Ensuite, soit toutes les fenêtres à touche (sac, personnage…), soit la dernière fenêtre de lieu ouverte (`GameSystems/UserInput/InputActions/HotkeysActions.cs:106-209`). **Il faut donc souvent plusieurs Échap.** Un Échap de trop annule l'action en cours ou la cible, ou ouvre le menu Options s'il n'y a plus rien à fermer (même fichier). Les croix sont plus sûres.

### 2.6 Vers où part « Transfer »

Le jeu garde la liste des inventaires touchés et prend les **deux derniers** (`UIS:551-586`). Une fenêtre est « touchée » quand elle s'ouvre ou quand on appuie dessus. Ce point est lu dans le composant de fenêtres du studio (dépôt public `clockworklabs/Roots`, version 1.0.3, `WindowsContext.cs`), absent du dépôt du jeu.

La cible du bouton est « l'autre » des deux (`IC:115`, `SM:132`, `DM:87`). Les deux fenêtres actives ont une **bordure jaune** ; les autres, une bordure foncée (`Modal.cs:156`).

| Situation | Ordre des ouvertures | « Transfer » du sac part vers |
|---|---|---|
| Chariot à plus de 15 cases | banque, sac | **banque** |
| Chariot à 15 cases ou moins | banque, sac, chariot | **chariot** (déduit du code, à vérifier) |
| Même cas, après un clic sur la fenêtre de la banque | chariot, banque, puis sac | **banque** |

**Règle sûre : cliquer sur le bandeau de la fenêtre de destination, puis agir dans la fenêtre de départ.** La bordure jaune de ces deux fenêtres, et d'elles seules, confirme.

Le bouton « Transfer » (`CIS:851-878`) envoie une demande par objet différent, case de cargo comprise. Il n'a ni filtre ni confirmation.

### 2.7 Les gestes sur une case

| Geste | Effet | Référence |
|---|---|---|
| Clic gauche | une pile vers l'autre inventaire actif, dans la limite d'une case d'arrivée | `AT:102-130` |
| **Maj + clic gauche** | **toutes les piles de cet objet** | `AT:91-95`, `MA` |
| Ctrl + clic gauche | 1 seul | `AT:96-100` |
| Clic droit | menu : « Transfer », « Transfer All », « Drop », « Split »… | `PA:75-99` |
| Glisser vers une case | déplace ou échange | `StoragePocket.cs:39-55` |
| **Glisser dans le vide** | **objet jeté au sol** (refusé dans un bâtiment) | `StoragePocket.cs:58-61` |

**Le clic gauche change de sens s'il n'y a pas d'autre inventaire actif.** Le jeu prend la première action possible de cette liste (`PA:75-99`, `PA:111-132`) : échanger, transférer, équiper, mettre à la ceinture, ajouter au Vault, **manger**, convertir, lire, **se téléporter**, ravitailler la colonie. Cliquer sur un repas après la fermeture de la banque le mange.

Le bot doit donc appuyer et relâcher sans bouger la souris, et seulement après avoir vérifié les deux fenêtres.

### 2.8 Ce que fait le serveur

`item_stack_move_all` (`MA`), utilisé par « Transfer » et Maj + clic :
1. joueur debout, inventaires différents, distances et droits (2.4) ;
2. les pièces destinées au joueur vont dans la bourse ;
3. cargo interdit en bâtiment ou en véhicule : refus ;
4. pas de place pour **un** objet : « ~Target inventory is full ». Le « ~ » rend le message **muet à l'écran** ;
5. chaque pile du même objet est rangée, jusqu'à ce que rien ne rentre plus ;
6. les deux inventaires sont mis à jour **ensemble**.

Un dépôt peut donc être **partiel** sans erreur. Seule la lecture du sac dit ce qui reste.

Trace : un dépôt dans un coffre de colonie est noté dans `storage_log_state`, visible dans l'onglet « Logs » du coffre. Un dépôt en banque personnelle ne l'est pas (`entities/action_log_state.rs:56-58`).

### 2.9 Séquence exacte du dépôt (pour la v0.5)

Avant : en jeu, chat et carte fermés, aucune fenêtre, pas d'action en cours, chariot à 10 cases au plus si on veut le vider.

| Étape | Geste du bot | Réussite lue |
|---|---|---|
| 1 | M sur la banque, contour vérifié | position du serveur immobile, à 2 cases au plus de la banque |
| 2 | attendre | fenêtre « BANK » (908 px de large) **et** « INVENTORY » (314 px) |
| 3 | clic sur le bandeau « BANK » | bordure jaune autour de la banque |
| 4 | Maj + clic sur une pile à déposer | sac : 0 de cet objet ; banque : + la même quantité |
| 5 | refaire 3 (contrôle) et 4 pour chaque objet, dans la liste permise | idem ; rien en 2 s = arrêt, pas de deuxième essai à l'aveugle |
| 6 | chariot : clic sur « BANK », puis « Transfer » de la fenêtre « CART (I) » | chariot vide sur le serveur |
| 7 | fermer par les croix : banque, chariot, puis sac s'il reste | plus aucune fenêtre à l'écran |
| 8 | bilan | total avant = total après, objet par objet (sac + chariot + banque) |

- **Liste permise**, jamais « tout sauf » : écorce, sève, graines, troncs, objets de récolte. Nourriture, outils et objets de valeur restent.
- Le chariot se vide en un seul « Transfer » : il ne contient que de la récolte. Le vérifier avant.
- Les cases changent après chaque dépôt : relire le sac avant chaque clic.
- Ne pas cliquer « Sort » : inutile, et l'ordre change.

### 2.10 Où cliquer

Mesuré sur deux captures en 1920 × 1080 (`banque-interface-info-bulle_001`, `inventaire-plein-chariot_001`). Décalages depuis le **coin haut gauche du cadre** de la fenêtre, à ± 3 px. Les fenêtres bougent : trouver d'abord leur cadre.

| Fenêtre | Largeur | Première case | Pas (x, y) | « Transfer » |
|---|---|---|---|---|
| INVENTORY | 314 | (49, 206) | 54, 68 ; 5 colonnes | (224, 541) |
| BANK, objets | 908 | (47, 126) | 54, 68 ; 16 colonnes | (669, 521) |
| BANK, cargo | — | (75, 398) | 108, 68 ; 8 colonnes | — |
| CART (I) | 368 | (48, 138) | 54, 68 | (264, 261) |

- Case numéro i du sac (rang dans `pockets`, à partir de 0) : colonne i mod 5, rangée i ÷ 5. Le serveur donne le rang, le calcul donne le pixel.
- Case de cargo du sac : au centre, en haut, vers (157, 126).
- La largeur vient du nombre de cases (`StorageUtils.cs:8-23`, `modal.uss`), en unités de l'interface divisées par 2. Banque, 80 cases : 1816 ÷ 2 = **908**. Cart (I), 6 cases : 736 ÷ 2 = 368. Le sac est fixe : 628 ÷ 2 = 314. Contrôlé sur les captures.
- L'info-bulle d'un objet couvre les cases voisines. Éloigner la souris avant de relire l'écran.
- Captures en thème clair. En thème sombre, couleurs différentes, mêmes tailles attendues (fiche 8).

### 2.11 Artisanat

Deux sortes de recettes, champ `is_passive` :

**Artisanat actif** (`CR`), coup par coup, comme un arbre :
- durée d'un coup = temps ÷ (`CraftingSpeed` + vitesse du métier − 1) (`CR:37-44`) ; progrès = outil + métier, critique possible ; XP sans le critique ;
- à 2 cases au plus du bâtiment, ou dans le bâtiment s'il est ouvert (`CR:453-470`) ;
- **fait descendre du chariot** (`CR:383-385`), coûte de l'endurance à chaque coup ;
- les matériaux sont pris **au départ, en une fois** : bourse, sac, puis véhicules à 15 cases. **Jamais dans la banque** ;
- nombre de projets limité par bâtiment et par joueur ; 1 seul en cours dans un bâtiment partagé ; place gardée 300 s.

**Artisanat passif** (`handlers/player_craft/passive_craft_queue.rs`) : on dépose, le bâtiment travaille seul, on revient. Nombre limité par bâtiment.

**Récupérer** : à 2 cases au plus. Le produit va au sac, puis aux véhicules, et **le surplus tombe au sol**.

Tables : `progressive_action_state` (actif), `passive_craft_state` (passif, états Queued, Processing, Complete). Fenêtre au nom du bâtiment, 1 124 px de large d'après le code.

### 2.12 Marché

- Agir exige d'être à 2 cases au plus du bâtiment du marché (`entities/auction_listing_state.rs:33-63`).
- Vendre prend dans le sac, puis dans les véhicules à 15 cases. La banque n'est pas utilisée.
- Une vente sert les ordres d'achat de **toute la région**, du plus cher au moins cher (`handlers/player/order_post_sell_order.rs:78-167`).
- L'argent et les objets attendent dans `closed_listing_state`. Il faut les retirer au marché de la **même colonie**.
- Aucune taxe dans ce code de vente.
- Le bot lit déjà les ordres. Il ne vend ni n'achète : rien à changer sans décision de Julien.

### 2.13 Colonies et droits

- `claim_member_state` : quatre droits par membre (inventaire, construction, officier, copropriétaire).
- Banque : ouverte à tous (`interactPermission` = 3). Coffre de colonie : droit d'inventaire.
- Une colonie consomme ses réserves toutes les heures. À zéro, ses bâtiments s'abîment, puis disparaissent (`agents/building_decay_agent.rs`). Les colonies neutres ne sont pas concernées.
- Snowrest est-elle neutre ? `claim_state.neutral` le dit. À vérifier.

## 3. Ce que le bot fait, ce qu'il devrait faire

| Sujet | Aujourd'hui | À faire |
|---|---|---|
| Position des banques | lit `bank_state` seul (`Queries.cs:38`) | lire aussi `regional_bank_state` ; sans elle, plus aucune banque après le passage |
| Banque régionale | reconnue par le propriétaire 0 (`Inventories.cs:17`) | garder ; dépôt possible dans n'importe quelle banque de la région |
| Bourse | index 2 affiché « Inventaire personnel n° 2 », compté dans **BANQUES** (`MainWindow.Inventory.cs:150`, `:231`) | l'afficher à part |
| Objets perdus | index −1 serait aussi compté en banque | lire `lost_items_state`, afficher « Objets perdus » et prévenir Julien |
| Rang des cases | perdu : seules les cases pleines sont gardées (`ParsePockets`) | garder le rang, le volume et le verrou : nécessaires pour cliquer |
| Place restante | non calculée | calcul de 2.1 : « combien de coups avant plein » |
| Dépôt | absent | séquence 2.9 |
| Fenêtre ouverte | bloque toute action (D-052) | exception pendant le dépôt : seulement les clics prévus, dans les deux fenêtres reconnues |
| Bordure jaune | pas lue | contrôle obligatoire avant chaque clic |
| « Transfer » du sac (D-030) | méthode validée à la main | remplacer par Maj + clic par objet, pour garder la nourriture (accord de Julien) |

## 4. Données à lire, et ce que l'écran doit confirmer

| Table | Colonnes | Sert à |
|---|---|---|
| `inventory_state` | `pockets`, `cargo_index`, `inventory_index`, les deux propriétaires | contenu, place, rang à cliquer, preuve du dépôt |
| `regional_bank_state`, `bank_state` | `building_entity_id`, `coordinates` | où sont les banques |
| `lost_items_state` | `inventory_entity_id`, `location` | objets à reprendre |
| `building_state`, `building_desc` | direction, empreinte, cases | distance à l'empreinte, taille des coffres |
| `deployable_state_v2`, `mobile_entity_state` | propriétaire, position | chariot à 10 ou 15 cases |
| `player_settings_state` | les deux réglages de remplissage | où va le butin |
| `progressive_action_state`, `passive_craft_state` | état, propriétaire | artisanat en cours |

**À l'écran** : les titres « BANK », « INVENTORY », « CART (I) », la bordure jaune, l'absence de carte et de menu. Le serveur ne connaît pas les fenêtres : leur état ne se lit qu'à l'écran.

## 5. À vérifier

1. Chariot à côté, banque ouverte : quelles fenêtres ont la bordure jaune ? Une seule capture suffit, sans rien transférer.
2. Banque régionale en ligne : `regional_bank_state` est-elle remplie ? Une lecture suffit.
3. Maj + clic avec le clavier simulé du bot : le jeu voit-il Maj tenu ?
4. Décalages de 2.10 en thème sombre : **vérifiés** pour le sac et le chariot ([fiche 8](08-carte-de-l-ecran.md), 2.4).
5. Nombre de pixels avant qu'un clic devienne un glisser.

Non lu en détail : recettes d'artisanat, écrans du marché, échange entre joueurs, locations.

## Questions pour Julien

1. Dépôt : es-tu d'accord pour garder la nourriture et les outils dans le sac (Maj + clic par objet) au lieu de « Transfer » ? (recommandé : oui)
2. Le chariot vient-il avec toi jusqu'à la banque ? S'il reste en forêt, le bot ne peut déposer que le sac.
3. Vois-tu le même contenu dans deux banques différentes, ou des objets dans « Lost Items » ?

Aucune faille notée sur ce sujet.

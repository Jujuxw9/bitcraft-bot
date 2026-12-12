# 2. Les actions du joueur : file d'actions, vérifications, refus

Écrite le 11/12/2026 (tâche de 19:30, reprise à 20:50). Code lu : dépôt `references/BitCraftPublic-complet/`. Tableau de tous les reducers : [02-actions-du-joueur-suite.md](02-actions-du-joueur-suite.md).

Abréviations : `U/` = `Assets/_Project/Scripts/GameSystems/UserInput/`, `RM` = `U/ActionQueue/RequestManager.cs`, `AB/` = `Assets/_Project/Scripts/GameSystems/Abilities/`, `G/` = `BitCraftServer/packages/game/src/game/`, `PAS` = `G/entities/player_action_state.rs`, `BC/` = `BotClient/Source/Bots/`.

**Unité (contrôle du 12/12)** : dans cette fiche, « case » veut dire **petite case**. 3 petites cases = 1 case du HUD (N, E). Donc 15 cases = **5 cases du HUD**, 10 = 3,3 et 2 = 0,7.

> **Correction du 12/12 (v0.5.0, D-116)** : les échecs du 08/12 (19 h 50) et du 09/12 ne viennent pas d'un autre tiroir. La lecture du serveur avait des secondes à des minutes de retard (défaut de la v0.4.59) : la confirmation arrivait après les 6 s d'attente. Deux captures du 09/12 (19 h 22 et 21 h 05) montrent la page 1. Le point 5 du résumé et la fin de 2.6 sont donc à lire avec cette réserve.

## 1. Résumé

1. Le jeu a **deux files d'actions** : le bas du corps (marcher, récolter, fabriquer) et le haut du corps (attaquer, emote en marchant). Une nouvelle action différente dans la même file annule l'ancienne.
2. Presque toute action longue part en deux appels : « début », puis « fin » quand la durée est écoulée.
3. **Capacités qui ne prennent pas, cause n° 1 trouvée dans les journaux : le bot appuie trop tôt.** La recharge de Hewing Strikes dure 60 s. Les 181 appuis faits moins de 60 s après le dernier succès ont tous échoué. Entre 60 et 70 s, les 275 appuis ont tous réussi.
4. Raison : le bot compare l'heure du **PC** à une heure écrite par le **serveur**. Un écart d'environ 1 s suffit.
5. Les échecs du 08/12 (19 h 50) et du 09/12 sont **d'une autre nature** : la recharge était finie depuis longtemps. Piste la plus probable : la barre d'action du jeu était sur un **autre tiroir**. À vérifier en jeu.
6. Le jeu retient le tiroir choisi, même après un redémarrage. Le bot suppose toujours le premier.
7. Après une annulation (Échap), le serveur laisse « récolte » écrit et met seulement le résultat à « annulé ». **Le bot ne lit pas ce résultat** : il croit que la récolte continue.
8. Manger, changer de cible ou lancer une capacité instantanée n'arrête pas la récolte.
9. Les robots de test du studio suivent une boucle simple : une action, attendre **la réponse du serveur**, relire l'état, recommencer.

## 2. Ce que fait le jeu

### 2.1 Les deux files

- Deux files indépendantes : `Base` et `UpperBody` (`RM:26-30`). La couche vient de la table `player_action_desc`. Le dépôt n'y met que deux lignes, `Attack` et `MobileEmote`, toutes deux en `UpperBody` ; tout le reste est en `Base` (`G/entities/player_action_type.rs:5-11`).
- Ajout d'une action (`RM:165-199`), dans l'ordre :
  1. reconnexion en cours : demande **ignorée sans message** ;
  2. même type et même cible que la dernière de la file : **ignorée** (un double clic droit sur le même arbre ne fait rien de plus) ;
  3. autre type ou autre cible : `PlayerCancel()`, puis la nouvelle action entre ;
  4. l'appel « début », puis l'appel « fin » entrent dans la file.
- Traitement (`RM:201-245`) : à chaque image, la tête de file part si son heure est passée. Connexion perdue : file vidée.
- Heure de fin (`RM:247-256`) :

```
début_serveur = fin du coup précédent, sinon heure du serveur estimée
fin_serveur   = début_serveur + durée
fin_client    = min(maintenant + (fin_serveur − heure_serveur) ; maintenant + durée)
```

Les coups s'enchaînent donc à partir de la fin **théorique** du coup précédent : le temps de réponse du réseau ne s'ajoute pas. Exemple : coup de 1,6 s, réponse reçue en 0,1 s, le coup suivant part 1,5 s après la réponse.

### 2.2 Qu'est-ce qui met fin à une action

| Cause | Effet dans le jeu | Écrit par le serveur | Source |
|---|---|---|---|
| Échap pendant une action interruptible | les deux files vidées, animation arrêtée | `last_action_result` = Cancel, `client_cancel` = vrai, **`action_type` inchangé** | `HotkeysActions.cs:202-205`, `RM:999-1005`, `G/handlers/player/player_action_cancel.rs:14-36` |
| Le joueur se met à marcher | file du bas vidée, sans appel d'annulation | le `player_move` remplace l'action | `Player.cs:1488-1501`, `player_move.rs` |
| Autre action (autre cible) | annulation, puis la nouvelle | Cancel, puis la nouvelle action | `RM:173-185` |
| Refus du serveur sur l'action en cours | file de cette couche vidée, bandeau | `action_type` None, résultat Fail (ou TimingFail) | `TransactionHandler.cs` (`OnTransactionError`), `player_action_helpers.rs` (`fail_action`, `fail_timing`) |
| Refus d'un **autre** appel (manger…) | bandeau seulement, la récolte continue | rien | `RM:235-238` |
| Vie à 0 | les deux files vidées | action de mort | `RM:115-123` |
| Arbre fini | progression cachée, pas de coup suivant | `action_type` None | `ExtractHandler.cs` (`React`) |

- Échap suit une **cascade** (`HotkeysActions.cs:106-210`) : voyage, menu contextuel, carte, plein écran, fenêtres, capacité préparée, pavage, **action en cours**, puis **cible**. Sans rien de tout cela, Échap ouvre les **Options**. Deux Échap pendant une récolte : le premier l'arrête, le deuxième enlève la cible, un troisième ouvrirait les Options.
- Le client ne peut pas annuler une escalade ni un ascenseur (`player_action_cancel.rs:20-23`).

### 2.3 Un clic, de la souris à l'action

Ordre exact (`U/PlayerActionController_Internals.cs`, `PlayerActionController.cs`) :

1. Le contrôleur doit être actif : connecté, personnage ni mort ni assommé.
2. La souris ne doit pas être sur l'interface (`Interact_OnPerformed`, lignes 339-347 ; `MoveInteractRecognizer`). Sinon : **rien, aucun message**.
3. `Interact` est aussi ignoré dans l'image où se termine un glisser de caméra.
4. Si la position du serveur et celle du client diffèrent de plus de **25** cases : bandeau « Your position is out of sync… », rien d'autre.
5. Rayon depuis la souris, liste des actions, action par défaut.
6. Cible : `target_update` part seulement si la cible **change** (`TargetManager.cs:77-92`).
7. Transition bloquante en cours (escalade, saut) : l'action est **mise de côté**, une seule place, et rejouée à la fin de l'animation.
8. Si l'objet est hors de portée : marche d'abord, puis l'action est **évaluée de nouveau** à l'arrivée (`AB/AbilityBase.cs`, `TryExecute`).
9. `Extract` entre dans la file : `extract_start` tout de suite, `extract` à la fin de la durée.

`Interact` envoie donc la même chose qu'un clic droit, sans le déplacement libre : sur une case vide, il ne fait pas marcher.

Clic gauche ou droit tenu : après **0,3 s**, le personnage suit la souris, avec un envoi toutes les **0,2 s** (`HoldToMoveController.cs`). Relâché avant **0,8 s** : le jeu garde le point visé à l'appui. Pour un clic net, le bot doit donc relâcher en moins de 0,3 s.

### 2.4 Vérifications d'une récolte : client puis serveur

**Client**, avant l'envoi (`AB/AbilityExtract.cs`, `U/PlayerActionClientValidation.cs:9-187`) : ressource avec des PV, droit de récolter, véhicule compatible, empire, droits de la colonie, bonus exigé, outil, niveau de métier, objets consommés, connaissances. **L'endurance n'est pas vérifiée** : c'est voulu, pour que le message vienne du serveur (`ExtractHandler.cs`).

**Serveur** (`G/handlers/player/extract.rs:181-480`), au début **et** à la fin de chaque coup, dans cet ordre :

| # | Vérification | Message |
|---|---|---|
| 1 | ni mort ni assommé | — |
| 2 | heure : pas plus de 8 s dans le passé, 1 s dans le futur, ni avant l'action précédente | `~Invalid timestamp` (**invisible**) |
| 3 | à la fin seulement : même action, même cible, pas déjà consommée | « Invalid action type… », « Invalid action target », « Invalid repeat action » |
| 4 | à la fin seulement : ≥ 95 % de la durée ; de 80 à 95 % une faute est comptée ; sous 80 % refus | « Tried to Extract too quickly » |
| 5 | endurance ≥ coût du coup | « Not enough stamina! » |
| 6 | ressource encore là | « Deposit already depleted. » (jamais affiché par le jeu) |
| 7 | pas à la nage, sauf sur un véhicule | « Action disallowed while swimming » |
| 8 | distance ≤ portée + rayon du véhicule + 1 | « You are too far. » |
| 9 | droits de la colonie | « You don't have permission to forage on this claim. » |
| 10 | outil, empire, connaissances, bonus exigé | « Requires active buff: … » etc. |

Véhicule : si le modèle n'autorise pas le conducteur à récolter, le serveur le fait **descendre** au lieu de refuser (`extract.rs`, `allow_driver_extract`). Les chariots (Cart I à III) l'autorisent.

Un coup refusé au début n'a rien coûté : l'endurance n'est prise qu'à la fin.

### 2.5 Capacités de la barre d'action

Trajet d'un appui sur « 7 » (`U/InputActions/HotkeysActions.cs:75-104`) :

1. Les raccourcis doivent être actifs : aucun champ de l'interface n'a la main (chat, recherche), pas en mode construction.
2. Le nombre de modificateurs tenus (Maj, Ctrl, Alt) doit être **zéro** (`OneOptionalModifierComposite.cs`).
3. Grande carte fermée.
4. Maj pas tenue (deuxième contrôle, direct).
5. Case lue dans `action_bar_state` pour **le tiroir courant**. Case vide : **rien, aucun message**.
6. Vérifications du client (`AB/AbilityCustom.cs:67-211`), puis envoi.

**Tiroir courant** : 4 tiroirs de 12 cases. Il change par `Ctrl + 1` à `Ctrl + 4`, `Page haut`, `Page bas` ou les flèches à l'écran. Il est **enregistré dans les réglages du jeu** (`UserPrefs.ActionBarIndex`, `ActionBar.cs:14-23`) et garde sa valeur au lancement suivant. Il n'est dans aucune table : le bot ne peut le voir qu'à l'écran.

Les trois capacités utiles (`StaticData/ScriptableObjects/AbilityCustom/`) :

| Capacité | Endurance | Recharge | Lancement | Portée |
|---|---|---|---|---|
| Hewing Strikes | 0 | 60 s | instantané | soi-même |
| Heavy Swings | 25 | 120 s | instantané | soi-même |
| Let It Run | 10 | 1 s | instantané | soi-même |

- Instantanée = un seul appel, hors file. Elle vide seulement la file du haut du corps (`RM:1667-1677`) : **la récolte continue**.
- Aucune des trois n'exige qu'une récolte soit en cours.
- Le client ne vérifie **pas** la recharge des capacités spéciales : son calcul renvoie toujours 0 pour elles (`AbilityState.cs`, `RemainingCooldownPercent`). Un appui trop tôt part donc au serveur, qui refuse : « Ability is under cooldown ».
- Après ce refus, le jeu a déjà relancé sa recharge **à l'écran** (`ApplyLocalTimestamps`, défaut noté par le studio dans le code). La case peut paraître en recharge alors que la capacité est prête : ne pas se fier à l'image.
- Une capacité instantanée ne remet **pas** à zéro le compteur d'inactivité : le code revient avant cette étape (`ability_custom_activate.rs:33-38`). Récolter, cibler, marcher, manger et annuler le font.

### 2.6 Pourquoi une capacité ne prend pas : toutes les raisons

| Raison | Message à l'écran | Le bot peut la voir ? |
|---|---|---|
| Recharge pas finie à l'heure du serveur | « Ability is under cooldown » | oui, avec la bonne heure |
| Autre tiroir affiché | aucun | à l'écran seulement |
| Maj, Ctrl ou Alt tenue | aucun | oui, état du clavier |
| Champ de texte actif (chat, recherche) | aucun | à l'écran |
| Mode construction | aucun | à l'écran |
| Grande carte ouverte | aucun | à l'écran |
| Jeu sans le focus | aucun | oui, déjà vérifié |
| Reconnexion du jeu | variable | en partie |
| Endurance trop basse (Heavy Swings : 25) | « Not enough stamina » | oui |
| Niveau de métier trop bas | message de déblocage | oui |
| Heure du jeu décalée (> 1 s en avance, > 8 s en retard) | aucun (`~Invalid timestamp`) | non ; le jeu se remet à l'heure seul (une fois par minute au plus) |

**Ce que disent les journaux** (toutes les versions, 601 appuis suivis, chacun rapproché de sa confirmation) :

| Temps depuis le dernier succès de Hewing Strikes | Réussis | Ratés |
|---|---|---|
| 58,8 à 60 s | 0 | **181** |
| 60 à 70 s | 275 | 0 |
| plus de 70 s | 106 | 5 |

Le reste : 3 premiers appuis réussis, et les autres capacités (26 réussis, 5 ratés). Le bot appuie donc jusqu'à environ 1,2 s trop tôt. (Les 5 ratés au-delà de 70 s : 4 sont ceux de la v0.4.59, voir plus bas ; 1 est plus ancien, non expliqué.) Chaque raté coûte 6 s d'attente et un bandeau d'erreur dans le jeu. La v0.4.45 en compte 162 à elle seule.

**Les 9 ratés de la v0.4.59** : 4 de Hewing Strikes et 5 de Heavy Swings, tous longtemps après la recharge.
- 08/12 : réussite à 19 h 05, ratés à partir de 19 h 50.
- 09/12 : ratés de 20 h 27 à 20 h 57, aucune réussite dans la soirée.
- Le journal ne dit pas si le jeu a affiché un message : à regarder au prochain échec.
- L'autre tiroir expliquerait tout : deux capacités touchées, durée longue, effet gardé d'un jour à l'autre. Un modificateur coincé ou un problème d'heure ne dure pas 30 minutes. **Ce n'est pas prouvé** : le journal n'enregistre pas le tiroir.
- Les deux séries suivent de près une sortie du chariot et un retour dans la fenêtre du jeu. Lien possible, non démontré.

### 2.7 Autres actions rapides

| Touche par défaut | Action | Règle exacte | Source |
|---|---|---|---|
| Maj + E | mange | **premier** aliment du sac, dans l'ordre des cases ; refusé en dormant, et en combat pour certains aliments | `Player.cs:1781-1793`, `eat.rs` |
| Maj + V | sort ou range le véhicule par défaut | range s'il est dehors et à ≤ 10 cases ; plus loin : **rien** | `Player.cs:1686-1716` |
| Maj + B | monte ou descend | véhicule le plus proche à ≤ 5 cases, les siens d'abord | `Player.cs:1718-1778` |
| Tab | cible suivante | 20 cases au plus, surtout des ennemis | `TargetManager.cs:108` |
| Q (US) | cible l'objet sous la souris | **sans marcher ni agir** (A en AZERTY) | `TargetRecognizer.cs` |

« Cancel Move » existe mais n'a pas de touche par défaut. **La cible du serveur n'est pas toujours celle de l'écran.** `target_update` n'est envoyé que par un clic qui agit (gauche, droit, Interact), par Tab ou par l'ouverture d'un échange avec un joueur (`ServerTargetChange`). La touche Q (US), le menu contextuel, Échap et la mort de la cible ne changent que la cible **locale** (`TargetManager.cs:35-75`). Après Échap, `target_state` garde donc l'ancienne cible. La touche Q permet de contrôler l'objet visé avant d'agir, mais seulement **à l'écran**.

### 2.8 Les robots de test du studio (`BotClient/`)

Sept rôles : promeneur, récolteur, artisan, constructeur, paveur, voyageur, promeneur de ville. Le récolteur (`BC/Archetypes/Gatherer.cs`) :

1. attend **3 à 6 s** au hasard ;
2. cherche une ressource **déjà à côté** (rayon 1), sinon la plus proche d'un type tiré au hasard ;
3. marche jusqu'au bord de son empreinte ; échec : il se promène et recommence ;
4. boucle : outil équipé, manger si endurance < **50** ou satiété < **30**, un coup, **attendre la réponse**, relire la ressource ;
5. s'arrête quand la ressource n'existe plus, puis vide le sac au-delà de **20** cases pleines.

Ce qu'on peut en retenir :
- une seule action à la fois, et chacune rend **vrai ou faux** ;
- l'échec d'une étape fait repartir toute la boucle, sans insister ;
- l'état est relu sur le serveur après chaque action ;
- un échec au début annule l'attente de la fin.

Ce qui ne sert pas : ces robots utilisent des commandes de triche internes pour l'outil, la nourriture et le vidage du sac, et parlent directement au serveur. Le bot de Julien garde clavier et souris.

## 3. Ce que le bot fait, ce qu'il devrait faire

| Sujet | Aujourd'hui | À faire |
|---|---|---|
| Recharge des capacités | `AbilityInfo.RemainingSeconds` compare l'heure du PC à celle du serveur (`src/BitcraftBot.Server/World/ActionBar.cs`) | mesurer l'écart d'horloge, ou au minimum ajouter **1,5 s** de marge. Correction petite, gain net |
| Tiroir de la barre | « Seule la première barre est affichée » (`AbilityPlanner.cs`, `MaxSlot`) : faux | lire le tiroir à l'écran, ou revenir au premier par `Ctrl + 1` avant une capacité (à valider par Julien) |
| Pause après deux échecs | la pause de 5 min est posée, mais la touche repart **au même instant** : la décision a été calculée avant (`MainWindow.Abilities.cs`, vu le 08/12 à 19:51:11) | recalculer la décision après la pause |
| Fin d'une récolte | `CurrentAction` ne lit que `action_type` (`PlayerActivity.cs`) | lire aussi `last_action_result` : seul `Success` veut dire « en cours ». `Cancel` = arrêtée par le joueur |
| Cible | la cible du serveur est affichée comme « sélectionnée dans le jeu » | la croire seulement juste après un clic qui agit ; après Échap elle est périmée |
| Durée d'une action | avancement calculé avec l'heure du PC | même correction d'horloge |
| Raison d'un échec | « mauvais outil ? touche différente ? » | donner la raison selon 2.6, et noter les modificateurs tenus |
| Clic | — | relâcher en moins de 0,3 s |
| Arrêt propre | — | un Échap suffit pendant une récolte ; **jamais** Échap sans action en cours (il ouvre les Options) |
| Boucle de récolte | étapes liées à l'écran | modèle 2.8 : action, réponse du serveur, état relu |

## 4. Données à lire, et ce que l'écran doit confirmer

| Donnée | Colonnes | Sert à |
|---|---|---|
| `player_action_state` | `action_type`, `last_action_result`, `client_cancel`, `was_consumed`, `start_time`, `duration`, `target` | savoir si l'action vit, finit ou a été annulée |
| `ability_state` | `cooldown.timestamp` (ms, heure du **serveur**), `cooldown.cooldown` (s) | recharge exacte |
| `action_bar_state` | `action_bar_index` (tiroir 0 à 3), `local_ability_index` | trouver le tiroir et la case |
| `active_buff_state` | bonus et fin | confirmer la capacité |

À l'écran : tiroir courant (repère à côté des 4 pages), bandeau d'erreur, champ de texte actif.

Les erreurs des reducers ne sont envoyées qu'à la liaison qui a appelé, donc au jeu. Le bot ne les voit que par le bandeau à l'écran ou par `last_action_result`.

## 5. À vérifier en jeu

1. Se mettre sur le tiroir 2, appuyer sur 7 pendant une coupe : silence complet attendu, comme le 09/12.
2. `Ctrl + 1` puis 7 : la capacité doit partir.
3. Après Échap : `action_type` reste « Extract » et `last_action_result` passe à « Cancel ».
4. Écart entre l'heure du PC et celle du serveur (attendu : PC en avance d'environ 1 s lors des ratés).
5. Après Échap (cible enlevée à l'écran) : `target_state` garde l'ancienne cible.

Non lu en entier : `PlayerActionController.cs` après la ligne 420, les 2 000 lignes de `RequestManager.cs` sans rapport avec la récolte (appels directs, listés dans la suite), `Player.cs` hors des passages cités.

## Question pour Julien

- As-tu changé de page de la barre d'action (Page haut, Page bas, ou les flèches à côté de la barre) le 08/12 vers 19 h ou 20 h ? Cela confirmerait la cause des échecs du 08 et du 09.

Faille possible, thème : descente de véhicule.

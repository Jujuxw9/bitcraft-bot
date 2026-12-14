# Fiche 6 : récolte et formules

Nuit du 11 au 12/12/2026, ligne 6 du [plan](../../archive/taches-planifiees/2026-12-11/plan.md). Code lu : `references/BitCraftPublic-complet/` (instantané du 04/12). Données : celles du dépôt et celles gardées par le bot (`artifacts/release/donnees-jeu/`, version du 10/12). Contrôle : journaux du bot.

Abréviations (serveur, `BitCraftServer/packages/game/src/`) : `EX` = `game/handlers/player/extract.rs`, `CS` = `game/entities/character_stats.rs`, `PS` = `game/entities/player_state.rs`, `RA` = `agents/player_regen_agent.rs`, `INV` = `game/entities/inventory_state.rs`, `PAS` = `game/entities/player_action_state.rs`, `RR` = `game/handlers/resource/respawn_resource_in_chunk.rs`.

**Unité (contrôle du 12/12)** : dans cette fiche, « case » veut dire **petite case**. 3 petites cases = 1 case du HUD (N, E). Donc 15 cases = **5 cases du HUD**, 10 = 3,3 et 2 = 0,7.

## 1. Résumé

1. **Dégâts d'un coup = puissance de la hache + puissance de Foresterie.** Julien faisait 22 par coup au niveau 54 (lu dans les journaux).
2. Nombre de coups = vie de l'arbre ÷ dégâts, arrondi au-dessus. Un jeune hêtre : environ 135 coups. Un jeune épicéa : 500.
3. Un coup dure 1,6 s de base, environ **1,37 s** pour Julien.
4. Un coup coûte 0,75 d'endurance en T1, 0,89 en T2, 1,03 en T3. Ce coût ne dépend pas du niveau.
5. **L'endurance ne remonte pas pendant la coupe.** Il faut 3 s sans dépense.
6. Au repos : 0,25 par seconde, **7,25 avec le repas de Julien**. Le plein prend 41 s au lieu de 18 minutes.
7. Barre pleine (275) : environ 266 coups en T3, soit 6 minutes. Les journaux donnent 6 min 12.
8. XP : proportionnelle aux dégâts, donc presque fixe par arbre. Un coup critique ne rapporte pas d'XP en plus.
9. Les outils **ne s'usent pas** : usure 0 dans toutes les recettes.
10. Hewing Strikes : environ + 3 % de coups sur une minute. Gain faible.
11. Le butin tombe à chaque coup, pas à la fin. Un tronc est un cargo : 1 sur le joueur, puis le chariot, puis le sol.
12. Sac plein : la récolte continue et le surplus tombe au sol **sans refus**. Le bot ne le surveille pas.
13. **Un arbre T1 ne repousse pas d'abord à sa place** : le serveur essaie 20 cases au hasard du morceau avant. La carte du bot l'annonce à tort « sur place ».
14. Le bot compte 15 à 20 % de coups en trop (cause trouvée, 2.9).

## 2. Ce que fait le jeu

### 2.1 Ordre exact d'un coup

Les vérifications sont dans la [fiche 2](02-actions-du-joueur.md), 2.4. Une fois le coup accepté (`EX:475-720`) :

1. endurance retirée ;
2. objets consommés retirés, si la recette en demande ;
3. usure de l'outil, si la recette en prévoit ;
4. vie de la ressource ramenée à son maximum si elle le dépasse ;
5. critique tiré, dégâts calculés ;
6. butin tiré, puis butin de quête ;
7. XP ajoutée ;
8. bonus consommés, objets apparus (cachette de nourriture), bonus de l'équipement ;
9. résultat écrit dans `extract_outcome_state` et `extract_event` ;
10. vie retirée ; à 0 : ressource supprimée, action remise à « None » ;
11. butin rangé ;
12. action marquée « consommée ».

`extract_start` fait les mêmes vérifications mais ne change rien de tout cela (`EX:113-136`).

### 2.2 Durée d'un coup

```
durée = temps_de_la_recette ÷ (GatheringSpeed + vitesse_du_métier − 1)
```
(`EX:93-109` ; même calcul côté client, `RequestManager.cs:319-326`)

- Temps de la recette : **1,6 s** pour tous les arbres, veines et plantes utiles à Julien.
- `GatheringSpeed` : base 1. Repas « Plain Deluxe Fish and Bulbs » : + 8,2 % pendant 60 min ; « Plain Fish and Bulbs » : + 4,1 % pendant 30 min.
- `ForestrySpeed` : base 1, + 0,001 tous les deux niveaux environ (1,028 au niveau 57), × 1,1 avec Hewing Strikes.
- Les bonus en pourcentage d'une même statistique s'additionnent entre eux, puis multiplient la somme des bonus fixes (`PS`, `collect_stats_with_uncommited_buffs`).

Exemple, niveau 57, repas Deluxe, sans autre équipement : 1,6 ÷ (1,082 + 1,028 − 1) = **1,44 s** ; avec Hewing Strikes : 1,6 ÷ (1,082 + 1,131 − 1) = **1,32 s**.
Mesuré dans les journaux (XP ÷ XP par coup) : 1,36 à 1,38 s en moyenne. L'écart d'environ 2 % viendrait d'un vêtement qui donne de la vitesse de récolte. À vérifier.

### 2.3 Dégâts

```
puissance = puissance_outil + puissance_métier
dégâts    = arrondi(puissance × critique), au plus la vie restante
```
(`EX:366-396`, `EX:519-542`)

- Outil : celui de la **ceinture**, dans la case de son type. Son niveau doit suffire, et le niveau de métier exigé par l'objet aussi (`game/static_data/tool.rs:8-43`). Un meilleur outil que demandé garde toute sa puissance.
- Niveau de métier sous l'exigence : **0 dégât, mais l'endurance part quand même** (`EX:539-541`). Le client bloque avant.
- `ForestryPower` : + 1 au niveau 5, puis + 1 tous les 10 niveaux (15, 25, 35, 45, 55) : 5 au niveau 54, **6 au niveau 55**.

| Hache | Niveau | Puissance commune | Puissance « Uncommon » |
|---|---|---|---|
| Flint | 1 | 8 | — |
| Ferralith | 2 | 12 | — |
| Pyrelite | 3 | 13 | **16** |
| Emarium | 4 | 14 | 17 (Rare : 20) |

Pour Julien : 22 mesuré au niveau 54. 16 + 5 = 21 ; le point qui manque vient sans doute d'un objet porté (À vérifier). Au niveau 57, on attend donc **23**.

**Critique** : chance `ForestryCritChance` (base 0), multiplicateur 1 + `ForestryCritMultiplier` (`CS:56-86`). Un seul coup à 27 a été vu directement : 22 × 1,21 = 26,6, arrondi à 27. Or le dépôt donne une base de 0,5, donc 1,71 attendu. Le serveur en ligne a sans doute une autre valeur. À vérifier.

### 2.4 Endurance

**Dépense** : fixe par coup, selon le palier. T1 0,75 ; T2 0,89 ; T3 1,03 ; T4 1,16 ; T5 1,28 ; T6 1,41. Aucune statistique ne la réduit. Il faut avoir au moins le coût entier (`EX:211`).

**Remontée** (`RA:117-144`), une fois par seconde (`playerRegenTickMillis` = 1000) :

```
gain = ActiveStaminaRegenRate
     + PassiveStaminaRegenRate, si la dernière baisse date de 3 s entières ou plus
```

| Situation | Gain par seconde |
|---|---|
| Pendant la coupe (un coup toutes les 1,4 s) | 0 (seulement la part « active », base 0) |
| Repos, sans repas | 0,25 |
| Repos, « Level 1 Food Regen » | 5,25 |
| Repos, **« Level 2 Food Regen »** (Plain) | **7,25** |
| Repos, « Level 3 Food Regen » (Savory) | 9,25 |

- Contrôle : le 07/12 le journal montre 1, 8, 16, 23, 30, 37… jusqu'à 255. C'est + 7,25 par seconde.
- **Marcher n'empêche pas la remontée** : seule une baisse d'endurance remet le compteur à zéro. Aller d'un arbre à l'autre recharge donc.
- Heavy Swings (25) ou une escalade relancent l'attente de 3 s.
- Maximum : base 100, **275** pour Julien.

Temps d'attente = 3 à 4 s + (endurance voulue − endurance actuelle) ÷ gain. Barre vide à pleine : environ 41 s avec le repas, **18 min 20 sans**. Reprendre plus tôt ne fait rien gagner : chaque pause ajoute ses 3 s.

**Barre pleine (275)** :

| Palier | Coups | Durée de coupe |
|---|---|---|
| T1 | 366 | 8 min 20 |
| T2 | 308 | 7 min 00 (journaux : 7 min 16) |
| T3 | 266 | 6 min 05 (journaux : 6 min 12) |

### 2.5 Faim

- − 1 point par minute (`SatiationRegenRate` = − 1/60 par seconde), maximum 100. Contrôle : 100 → 40 en 60 min dans les journaux.
- À 0 : état « affamé », **1 point de vie perdu par seconde** (`starving_agent.rs`, `starvingDamage`). Risque réel pour une nuit entière.
- Manger n'arrête pas la récolte. Un bonus plus fort, ou égal, remplace l'ancien du même type ; un plus faible est ignoré (`active_buff_state.rs:60-68`). Manger avant la fin **remet** la durée, sans l'ajouter.

### 2.6 XP

```
XP du coup = arrondi_au_dessus(XP_par_point × min(puissance, vie restante)) × ExperienceRate ÷ 100
```
(`EX:562-580`, `experience_state.rs:19-36`)

- XP par point : T1 1,25 ; T2 1,375 ; T3 1,5 ; T4 1,625 ; T5 1,75 ; T6 1,875 (Foresterie, minage et cueillette). Les chiffres 1,5 / 1,725 / 1,98 de `Extraction_ExperiencePerProgress.cs` ne servent que de valeur par défaut de l'éditeur.
- Les dégâts critiques en plus ne donnent pas d'XP.
- Niveau N : `floor(52 × (g^N − g) ÷ (g² − g)) × 10`, avec g = 2^0,158. Le bot a déjà cette formule, exacte.
- Contrôle, jeune épicéa du 07/12 : vie 9 614, puis deux tâches, + 9 084 et + 5 359 XP. Soit 14 443 ÷ 1,5 = 9 629 points. **Écart : 0,2 %.**

### 2.7 Tableau des arbres, Foresterie 57

Hypothèses : 23 de dégâts, 1,37 s par coup, 275 d'endurance pleine au départ, 7,25 par seconde au repos, sans critique, seul sur l'arbre.

| Arbre | Palier | Vie | Coups | Coupe seule | Endurance | Pauses | Temps total | XP |
|---|---|---|---|---|---|---|---|---|
| Young Beech Tree | T1 | 3 000 | 131 | 2 min 59 | 98 | 0 | 2 min 59 | 3 783 |
| Young Oak Tree | T1 | 3 000 | 131 | 2 min 59 | 98 | 0 | 2 min 59 | 3 783 |
| Mature Beech Tree | T1 | 12 000 | 522 | 11 min 55 | 392 | 1 | 12 min 37 | 15 131 |
| Mature Oak Tree | T1 | 12 000 | 522 | 11 min 55 | 392 | 1 | 12 min 37 | 15 131 |
| Young Birch Tree | T2 | 5 500 | 240 | 5 min 29 | 214 | 0 | 5 min 29 | 7 653 |
| Mature Birch Tree | T2 | 22 000 | 957 | 21 min 51 | 852 | 3 | 23 min 55 | 30 609 |
| Young Spruce Tree | T3 | 11 000 | 479 | 10 min 56 | 493 | 1 | 11 min 38 | 16 739 |
| Mature Spruce Tree | T3 | 40 000 | 1 740 | 39 min 44 | 1 792 | 6 | 43 min 52 | 60 870 |
| Large Fallen Tree | T3 | 100 000 | 4 348 | 1 h 39 | 4 478 | 16 | 1 h 50 | 152 174 |
| Young Pine Tree (*) | T4 | 20 000 | 870 | 19 min 52 | 1 009 | 3 | 21 min 56 | 33 044 |
| Mature Pine Tree (*) | T4 | 80 000 | 3 479 | 1 h 19 | 4 036 | 14 | 1 h 29 | 132 174 |
| Mature Cypress Tree (*) | T5 | 160 000 | 6 957 | 2 h 38 | 8 905 | 32 | 3 h 00 | 285 217 |
| Ferns (machette) | T2 | 2 000 | voir note | | | | | |

- (*) Calcul de comparaison : la hache de Julien est de niveau 3, il ne peut pas couper ces arbres aujourd'hui. Avec une hache Emarium, les coups seraient un peu plus forts.
- Fougère : compter avec la puissance de la **machette** et le métier **Foraging** (niveau 20 exigé), pas avec la hache.
- À 22 de dégâts (niveau 54), compter 4 à 5 % de coups en plus.
- Mesuré : jeune hêtre du 08/12, 3 min 03 ; calcul 3 min 00.
- **XP par minute, pauses comprises : T3 rapporte environ 15 à 20 % de plus que T1**, et un jeune arbre vaut à peu près un arbre mûr. Un arbre mûr évite seulement de marcher.

### 2.8 Butin, sac, cargo, chariot

**Tirage** (`probabilistic_item_stack.rs:6-26`) : pour chaque **point de dégât**, un tirage par ligne. Quantité attendue = vie × chance. Un critique augmente donc le butin du coup, mais pas le total de l'arbre.

| Arbre | Tronc | Écorce | Sève | Graine |
|---|---|---|---|---|
| Jeune T1 | 1,2 % | 1,4 % | 1,2 % | — |
| Chêne mûr T1 | 1,2 % | 1,4 % | 0,48 % | 0,48 % |
| **Hêtre mûr T1** | **0,6665 %** | 1,4 % | 0,48 % | 0,48 % |
| Jeune T2 | 1,008 % | 1,176 % | 1,008 % | — |
| Mûr T2 | 1,008 % | 1,176 % | 0,403 % | 0,403 % |
| Jeune T3 | 0,875 % | 1,021 % | 0,875 % | — |
| Mûr T3 | 0,875 % | 1,021 % | 0,35 % | 0,167 % |

- Jeune hêtre : 36 troncs attendus ; journaux : 32 et 40.
- En T3, le tronc et l'écorce passent par une liste de butin : les journaux donnent environ 0,8 tronc par tirage réussi. Liste lue le 12/12 dans le dépôt : **66,7 % d'un tronc, sinon rien** (`ItemList_Tier3WoodLogDrop`) ; écorce 94,5 %, résine 5,5 %. Attendu : 64 troncs pour un jeune épicéa, **233** pour un mûr (280 avec le 0,8 des journaux). L'écart reste à expliquer.
- Hêtre mûr : 80 troncs attendus, contre 144 pour un chêne mûr, à vie égale.
- Butin de fin d'arbre : le code **ignore les cargos** (`EX:647-649`). Le tronc prévu à l'abattage n'est donc pas donné. Cela corrige l'analyse du 06/12.
- Cachette « Basic Tree Food Stash » : 0,5 % par point de dégât sur le chêne mûr du dépôt. La ramasser donne un bonus court de Foresterie (+ 2 de puissance, 20 s).

**Rangement** (`INV:1338-1449`), pour chaque objet :
1. bourse, pour la monnaie seulement ;
2. sac du joueur ;
3. véhicules **du joueur**, sortis, à 15 cases ou moins de l'arbre, du plus proche au plus loin ;
4. le reste tombe : objets aux pieds du joueur, troncs autour de l'arbre.

Deux réglages du jeu changent l'ordre : `fill_player_inventory` (non = le sac est sauté, **bourse comprise**) et `fill_deployable_inventory_first` (oui = véhicule avant le sac). Ils sont dans `player_settings_state`.

**Places** :

| Contenant | Cases objets | Cases cargo | Volume case objets | Volume case cargo |
|---|---|---|---|---|
| Joueur | 25 | 1 | 6 000 | 6 000 |
| Cart (I) | 4 | 2 | 600 000 | 1 500 000 |
| Cart (II) | 12 | 3 | 600 000 | 3 000 000 |
| Cart (III) | 18 | 3 | 600 000 | 4 500 000 |

- Volumes : tronc 6 000, écorce 120, sève 60.
- Joueur : **1 tronc**, 50 écorces ou 100 sèves par case.
- Cart (I) : 250 troncs par case cargo, donc **500 troncs** d'un ou deux types. Cart (II) : 1 500. Cart (III) : 2 250.
- Julien a un **Cart (I)** : titre « CART (I) » sur la capture du 16/11, 6 cases dans les journaux jusqu'au 06/12. Les « 15 cases » du plan sont la **distance** (`depositToDeployablesRange` = 15). Corrigé par la [fiche 7](07-inventaires-banque-batiments.md).
- Objets tombés : à Julien seul pendant 300 s, puis à tous, puis effacés après 3 600 s (`dropped_inventory_state.rs`). Ramassage à 3 cases au plus. Un tronc au sol disparaît après 24 h (`despawn_time`).
- Tant que le chariot est à 15 petites cases (5 cases du HUD) de l'**arbre** et a de la place, rien ne tombe. **S'éloigner du chariot est le vrai risque de perte.**

### 2.9 Usure, Hewing Strikes, compte des coups

- **Usure** : `tool_durability_lost` vaut 0 pour les 815 ressources lues dans les données en ligne. Aucun remplacement d'outil à prévoir.
- **Hewing Strikes** : + 10 % sur `ForestrySpeed` pendant 20 s, toutes les 60 s, 0 endurance. Coup de 1,44 à 1,32 s. Sur une minute : + 3 % de coups. La durée est fixée au **début** du coup : le bonus agit à partir du coup suivant. Comme l'endurance limite la coupe, le gain sur une heure est un peu plus faible encore.
- **Compte des coups du bot** : après chaque coup, le serveur avance `start_time` de 90 % de la durée (`PAS:90-108`, `mark_as_consumed`). Le journal du bot compte les `start_time` différents (`TaskJournal.cs:97`). Il voit donc parfois deux débuts pour un coup. Exemple : 327 coups affichés, 275 réels d'après l'XP.

### 2.10 Repousse

À l'abattage, si `scheduled_respawn_time` > 0 (T1 : 600 s), un minuteur part pour le même morceau de carte, 96 × 96 cases (`resource_deposit.rs`, `delete_one_by_entity_id_with_type`). À l'échéance (`RR:62-90`, `resources_regen.rs:392-426`) :

1. le serveur tire **20 cases au hasard** dans le morceau ;
2. il ajoute l'ancienne place **en dernier** ;
3. il prend la **première** case valable (biome, bruit, hauteur, place libre).

L'arbre revient donc là où un essai réussit d'abord, rarement à sa place si le morceau est boisé. L'entité est nouvelle. Bouleau et épicéa (0 s) : seulement l'agent général, quand la région passe sous 95 % de sa cible.

Cela corrige [donnees-statiques-suite.md](../jeu-open-source/donnees-statiques-suite.md) et [resume-technique.md](../jeu-open-source/resume-technique.md), qui disent « même endroit ».

### 2.11 Autres ressources

- Mêmes règles pour la pierre (pioche, Mining) et les plantes (machette, Foraging) : 1,6 s, endurance et XP du palier. Attention, la Ferralith Vein coûte 0,75 : le palier du coût ne suit pas toujours le nom du minerai. Lire la recette.
- Contrôle : « Granite Outcrop », + 6 460 XP en une barre, à 1,5 XP par point.
- 17 recettes en ligne exigent un bonus actif (dépôts d'événement « Rumbagh » dans le dépôt) ; 156 consomment un objet. Aucun arbre ordinaire n'est concerné.
- Certaines ressources ont `ignore_damage` : leur vie ne baisse jamais (`EX:634`). Ne pas attendre leur fin.

## 3. Ce que le bot fait, ce qu'il devrait faire

| Sujet | Aujourd'hui | À faire |
|---|---|---|
| Prévision | lit endurance et outil par coup, ne calcule ni coups, ni temps | module de calcul : coups, durée, pauses, XP, butin avant de partir |
| Dégâts | lus après coup (`extract_outcome_state`) | utiliser le dernier dégât réel hors critique, sinon outil + métier |
| Statistiques | `character_stats_state` n'est pas utilisée pour prévoir | la lire : vitesse, puissance, remontée, maximum, tout y est déjà additionné |
| Reprise | attend 95 % du maximum (`HarvestResume.cs`) | garder. Afficher l'heure de reprise calculée |
| Repas | mange quand le bonus est fini | garder ; **pas de coupe longue sans bonus** : la pause passe de 41 s à 18 min |
| Sac plein | `BagFull = false` en dur (`MainWindow.Resume.cs:79`) | lire le sac **et** le chariot ; prévoir la place avec 2.8 ; arrêter avant de perdre |
| Chariot loin | pas contrôlé pendant la coupe | exiger 15 **petites** cases ou moins (5 cases du HUD) entre l'empreinte de l'arbre et le chariot |
| Repousse | « Repoussent sur place » et heure sur la carte | écrire « repousse dans le morceau » ; ne pas y retourner sans voir l'arbre |
| Compte des coups | `start_time` différents | compter les passages de `was_consumed` à vrai sur la couche `Base` (fiche [01](01-boucle-et-tables.md), 2.6) ; contrôle par l'XP. `extract_outcome_state` change aussi pour un coup donné par une capacité |
| Choix de l'arbre | distance et palier | XP ou troncs par minute, marche et pauses comprises |
| Anomalie | pas de durée attendue | alerte si aucun coup après 2 durées de coup, endurance suffisante |

## 4. Données à lire, et ce que l'écran doit confirmer

| Table | Colonnes | Sert à |
|---|---|---|
| `character_stats_state` | `values` (rang = numéro de la statistique) | 1 endurance max, 3 remontée au repos, 16 vitesse de récolte, 21 vitesse et 34 puissance de Foresterie, 48 remontée active, 50 taux d'XP, 55 et 67 critique |
| `stamina_state` | `stamina`, `last_stamina_decrease_timestamp` | heure exacte de la reprise |
| `resource_health_state` | `health` | coups restants |
| `extract_outcome_state` | `damage`, `is_crit`, `last_timestamp` | un changement = un coup |
| `extraction_recipe_desc` | temps, endurance, XP, chances, outil, niveau | toutes les formules |
| `inventory_state` | sac et chariot | place restante |
| `player_settings_state` | les deux réglages de remplissage | où va le butin |
| `active_buff_state`, `satiation_state` | repas, faim | remontée et famine |

À l'écran : rien d'indispensable pendant la coupe. Le bandeau « Not enough stamina! » confirme seulement l'arrêt.

## 5. À vérifier

1. Dégâts au niveau 57 : 23 attendus.
2. Multiplicateur critique en ligne (1,21 déduit, 1,71 dans le dépôt) et origine de la chance de critique.
3. L'objet qui donne + 1 de puissance, et celui qui donne environ 2 % de vitesse. Dans le dépôt, deux équipements donnent exactement + 1 en Foresterie : « Rickety Wooden Wedge », et « Nubi Fur Gloves [Verdant] » (qui donnent aussi + 3 % d'XP, non vus dans le contrôle de 2.6). `character_stats_state` tranche sans chercher.
4. Un arbre T1 abattu revient-il ailleurs dans le morceau ? Les journaux n'ont pas permis de le contrôler.
5. ~~Liste de butin des troncs et écorces T3~~ : lue le 12/12 (2.8). Reste l'écart 0,667 (dépôt) et 0,8 (journaux).
6. ~~Modèle exact du chariot~~ : Cart (I) (fiche 7).

Non lu : animations de récolte, `YieldCalculator`, détail des recettes hors arbres (seulement des comptages).

## Questions pour Julien

1. ~~Ton chariot est-il un « Cart (II) » ?~~ Répondu par la capture du 16/11 et les journaux : Cart (I).
2. Dans le jeu, as-tu changé l'ordre de remplissage (sac d'abord ou chariot d'abord) ?
3. Quand le chariot est plein, préfères-tu que le bot s'arrête ou qu'il laisse tomber au sol ? (recommandé : s'arrêter)

Aucune faille notée sur ce sujet.

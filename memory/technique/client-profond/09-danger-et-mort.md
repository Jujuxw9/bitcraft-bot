# Fiche 9 : danger, combat et mort

Nuit du 11 au 12/12/2026, ligne 9 du [plan](../../archive/taches-planifiees/2026-12-11/plan.md). Code lu : `references/BitCraftPublic-complet/`. Rien n'a été observé en jeu : tout ce qui suit vient du code et des données du dépôt, les durées sont **calculées**.

Abréviations : `MM` = `MobMonitorClient/MobMonitor/` (l'IA des ennemis, un programme à part du serveur) ; `SRV` = `BitCraftServer/packages/game/src/` ; `CLI` = `Assets/_Project/Scripts/` ; `DATA` = `Assets/_Project/StaticData/ScriptableObjects/`.

Unités : le jeu compte en **petites cases** (pc). **3 pc = 1 case** du HUD. Vitesses en unités par seconde : le joueur marche à 18, sprinte à 25,2 (fiche [05](05-deplacement.md)).

## 1. Résumé

1. Dans **Safe Meadows** (zone notée dans presque tous les journaux), les données ne prévoient **aucun ennemi agressif** : seulement des Sagi Birds, qui fuient. Dès Calm Forest, il y a des Jakyls jour et nuit.
2. Un ennemi **remarque** le joueur à 10 cases le jour, 13,3 la nuit. Il **attaque** à 5 cases le jour, 6,7 la nuit.
3. Un ennemi qui a remarqué le joueur erre plutôt vers lui. Rester à couper un arbre à 8 cases d'un Jakyl finit donc souvent par une attaque.
4. Tous les ennemis agressifs attaquent le joueur, quel que soit son niveau ou son armure.
5. Sans armure, 100 de vie : un Jakyl tue en 28 s environ, un Alpha Jakyl en 16 s, un King Jakyl en 7 s.
6. Le serveur **prévient avant le premier coup** : `target_state` (il m'a remarqué), puis `threat_state` (il me poursuit). Le bot ne lit ni l'un ni l'autre.
7. Le bot attend que la vie baisse, puis fuit par la grande carte (25 s mesurées le 01/12) : **trop tard**. Il fuit à l'opposé de l'**arbre**, pas de l'ennemi.
8. Un ennemi abandonne à plus de 16,7 cases de son dernier point de repos. Partir dès `threat_state` suffit, sur le papier, contre un Jakyl, même à pied.
9. La **lumière** protège : aucun ennemi n'attaque un joueur éclairé. « Nearby Flame » veut dire exactement cela.
10. Mort : 15 s à terre, puis « Go Home » (vie pleine, à la maison) ou « Get Up » (10 de vie, sur place). **Le sac est gardé**, seul le cargo porté tombe.
11. Chaque mort donne « Concussed » : vie, endurance et vitesse en baisse pendant 30 min ou plus, de pire en pire si l'on remeurt avant la fin.
12. La vie peut aussi baisser **sans ennemi** : faim à zéro, froid, chaleur. Le bot croit alors à une attaque.
13. L'option « Retaliate when attacked » est **active par défaut** : le jeu riposte seul quand le joueur est immobile. C'est contraire à D-072 (ne jamais combattre).

## 2. Ce que fait le jeu

### 2.1 Qui décide
L'IA tourne dans `MobMonitorClient`, un programme par région, environ 10 tours par seconde (`MM/../Program.cs:58`, pause de 100 ms par défaut). Il lit les tables et envoie des ordres réservés aux administrateurs (`enemy_move`, `attack_start`, `target_update`). Le client du joueur ne décide rien.

À chaque tour, pour chaque ennemi (`MM/States/StateMachine.cs:67-128`) : regarder autour, agir, avancer, changer d'état.

| État | Entrée | Ce qu'il fait |
|---|---|---|
| Repos (`IdleState`) | départ | en pratique immobile : seule sa position de repos est notée (`IdleState.cs:48-57`) |
| Éveil (`AwarenessState`) | une cible intéressante à portée de détection | erre de 10 à 20 unités, à vitesse minimale, toutes les 1 à 5 s ; refuse les directions qui éloignent de la proie (`AwarenessState.cs:57-85`) |
| Combat (`CombatState`) | cible à portée d'agression, ou menace > 0 | poursuite à vitesse maximale, attaque |
| Retour (`EvasionState`) | trop loin de son point de repos | rentre à vitesse maximale ; **ne réagit plus** tant qu'il n'est pas arrivé (monde ouvert) |
| Fuite de la lumière (`AvoidingLightState`) | il est éclairé | court vers la case sombre la plus proche |

### 2.2 Qui est attaqué
Intérêt pour une cible (`MM/MobEntity.cs:59-78`, `AIState.cs:91`) :

`intérêt = poids × (niveau d'attaque − niveau de défense du joueur) × 100 × (portée de détection − distance) × (1 000 000 si distance < portée d'agression)`

- Niveau d'attaque des ennemis agressifs : **5**, tous. Niveau de défense du joueur (`DefenseLevel`, statistique 20) : base **3** (`DATA/CharacterStat/CharacterStat_DefenseLevel.asset`). Aucun équipement, bonus ni savoir du dépôt ne cite la statistique 20. L'écart reste donc positif : **tous attaquent**.
- L'intérêt tombe à zéro si la cible est **éclairée**, protégée par « Inner Light », ou **inaccessible** à pied (contrôle toutes les secondes) (`AIState.cs:99-149`).
- Gibier (`huntable`, matrice « passiveEnemy ») : n'attaque jamais, fuit.
- Entre plusieurs cibles : la plus grande menace, sinon le plus grand intérêt (`MobEntity.cs:318-343`).
- L'ennemi ne connaît que les joueurs proches du centre de sa horde : rayon = plus grande détection + rayon d'errance, soit 80 à 90 pc, **27 à 30 cases** (`HerdProximity.cs`, `UpdateFromStaticData`).

### 2.3 Ennemis agressifs du monde ouvert
Portées en cases (jour / nuit). Coup moyen avant armure. « Mort » = temps calculé depuis l'agression de jour, joueur immobile, 100 de vie, sans armure (2.5).

| Ennemi | Vitesse max | Vie | Coup | Détection | Agression | Mort |
|---|---|---|---|---|---|---|
| Jakyl | 20 | 150 | 8-16 | 10 / 11,7 | 5 / 6,7 | 28 s |
| Alpha Jakyl | 24 | 280 | 15-27 | 10 / 13,3 | 5 / 6,7 | 16 s |
| King Jakyl | 24 | 680 | 36-66 | 10 / 13,3 | 5 / 6,7 | 7 s |
| Umbura | 35 | 400 | 21-39 | 10 / 13,3 | 5 / 6,7 | 16 s |
| Alpha / King Umbura | 35 | 560 / 760 | 29-55 / 40-74 | 10 / 13,3 | 5 / 6,7 | 12 s / 7 s |
| Drone / Soldier / Queen | 24 (volant) | 320 / 440 / 600 | 17-31 / 23-43 / 32-58 | 10 / 13,3 | 5 / 6,7 | 16 / 13 / 10 s |
| Skitch (RockCrab) | 20 | 60 | 13-23 | 10 / 13,3 | 5 / 6,7 | 19 s |
| Desert / Frost Crab | 20 | 100 / 140 | 21-39 / 29-55 | 10 / 13,3 | 5 / 6,7 | 13 / 10 s |
| Terratoad | **0** (crache à 3 cases) | 360 | 19-35 | 10 / 13,3 | 6,7 / 6,7 | reste hors de portée |

Tous abandonnent à 50 pc (16,7 cases). Sources : `DATA/Enemy/*.asset`. Les ennemis de donjon ne sont pas listés : en intérieur, un ennemi **ne perd jamais** sa cible et alerte toute sa horde (`AIState.cs:70`, `CombatState.cs:28-50`).

### 2.4 Où et quand ils apparaissent
- Nombre de hordes = `arrondi supérieur(morceaux du biome × herds_per_chunk)`, placées dans le bon biome, hors de l'eau, aussi loin que possible les unes des autres (`SRV/game/location_cache.rs:53-146`). Un morceau = 32 × 32 cases.
- Errance : 50 pc (16,7 cases) autour du centre pour les agressifs.
- **Jamais d'apparition** : à moins de portée d'agression + 5 pc d'un joueur (6,7 cases le jour, 8,3 la nuit), sur une case éclairée, dans l'eau, ou sur une colonie non neutre (`HerdProximity.cs`, `ReturnToEquilibrium`, `enemy_spawn.rs:43-77`). Un ennemi peut donc apparaître **à 7 cases** d'un arbre en cours de coupe. Il peut aussi **entrer** dans une colonie en errant ou en poursuivant.

Hordes agressives par morceau (`DATA/EnemyAI/*.asset`), un seul ennemi par horde sauf crabes (1 à 4) :

| Biome | Jour et nuit | En plus la nuit | Ennemis |
|---|---|---|---|
| **Safe Meadows** | **0** | **0** | aucun |
| Calm Forest | 0,6 | 0,7 | Jakyl, Alpha Jakyl |
| Breezy Plains | 0,7 | 1,25 | Jakyl, Alpha Jakyl, Drone |
| Autumn Forest | 1,3 | 1,15 | Jakyl, Alpha Jakyl, Umbura |
| Pine Woods | 1,6 | 2,65 | Jakyl, Alpha Jakyl, Terratoad, Umbura |
| Sapwoods | 1,2 | 1,85 | Alpha et King Umbura, Soldier |
| Swamp | 1,0 | 1,5 | Drone, Swamp Terratoad |
| Snowy Peaks | 0,9 | 1,4 | Alpha Umbura, Frost Crab |

- **Nuit des hordes** : de 19 h à 1 h du jeu (Calm Forest : 20 h à 0 h). Le cycle dure 6 900 s : environ **29 min** de danger en plus toutes les 1 h 55 (19 min en Calm Forest). Heure du jeu = `(heure du serveur en s mod 6900) ÷ 6900 × 24`. Les portées « nuit » s'appliquent de 19,8 h à 24 h.
- **Attention (contrôle du 12/12)** : dans cette échelle, 0 h est le **lever du soleil**, pas minuit. En secondes du cycle (fiche [10](10-monde.md), 2.7), les hordes de nuit vont de **5 462 s** (4 min avant le coucher) à **287 s** après le lever suivant ; Calm Forest : de 5 750 à 6 900 s. Le moment le plus sombre, 6 300 s, est « 21,9 h ».
- Passé l'heure, l'ennemi de nuit disparaît, sauf s'il se bat (`StateMachine.cs:44-57`).
- Repousse : un essai toutes les 60 ou 120 min par horde (Queen et Soldier de jour : 15 min).

### 2.5 L'attaque
1. Portée de départ : distance entre centres − 0,5 − rayon de l'ennemi < `range` (1 pour Bite ; 2 pour Umbura ; 9 pour Terratoad) (`CombatState.cs:222-224`).
2. `attack_start` : contrôles, puis coup programmé après `lead_in_time` (0,7 s pour Bite, 1 s pour Spit) (`SRV/game/handlers/attack.rs:37-78`).
3. À l'échéance, portée contrôlée de nouveau avec `max_range` (5 pc, 11 pour Spit) **entre les bords**. Au départ d'une morsure, courir ne suffit pas : à 25,2 unités/s on ne gagne que 3 pc en 0,7 s. Le coup part.
4. L'ennemi s'arrête pour mordre. Même attaque toutes les 3 s (Umbura 4,5 s).

**Dégâts** (`attack.rs:997-1178`) :
- esquive si `hasard(0 ; précision)` ≤ `hasard(0 ; esquive × 0,1)`. Avec l'esquive de base 100 contre un Jakyl (précision 235) : environ 2 %. Négligeable.
- `dégâts = partie entière((hasard(min ; max) + arrondi supérieur(force ÷ 15)) × (1 − armure ÷ (armure + 2000)))`. Force 0 pour les ennemis du monde ouvert. Armure 2000 = moitié des dégâts. Aucun coup critique.

**Temps avant le premier coup**, joueur immobile, agression de jour (15 pc = 87 unités) : Jakyl 4,3 s, Alpha 3,7 s, Umbura 2,7 s.

**La récolte n'est pas coupée** par une attaque côté serveur : aucun contrôle de combat dans `extract.rs`. C'est le client qui l'arrête s'il riposte (2.7).

### 2.6 La poursuite, et comment elle finit
L'ennemi refait son chemin toutes les 0,5 s. Il abandonne si :
- sa position est à plus de **50 pc (16,7 cases, 289 unités)** de son dernier point de **repos** (`CombatState.cs:276-282`) ;
- la cible sort de sa portée de détection (monde ouvert, `AIState.cs:70-77`) ;
- la cible est éclairée, protégée ou inaccessible. S'il a déjà attaqué, il s'éloigne alors 5 s, puis réessaie (`CombatState.cs:181-208`).

Chemins qu'il ne peut pas prendre (`DATA/Pathfinding/Pathfinding_LightAvoiding*.asset`) : eau de profondeur > **2**, marches > **6** (comme le joueur ; volants : 20), cases éclairées. Nager est donc un refuge, mais on ne peut pas y récolter.

**Fuite en ligne droite** (calcul) : le joueur n'est pas rattrapé si son avance dépasse `289 × (1 − vitesse joueur ÷ vitesse ennemi)`. Avance de départ à l'agression de jour, portée de morsure déduite : environ 72 unités (69 pour Umbura).

| Ennemi | À pied (18) | Sprint (25,2) |
|---|---|---|
| Jakyl, crabes (20) | avance utile 29 : **passe** | passe |
| Alpha, King Jakyl, volants (24) | 72 : juste | **passe** |
| Umbura (35) | 140 : rattrapé | 81 : un coup probable |

Chaque demi-seconde de retard coûte 10 à 17 unités d'avance. Le point de départ est le point de **repos** de l'ennemi : s'il a déjà erré vers le joueur, il abandonnera plus tôt. Le sprint coûte 50 d'endurance : souvent impossible en pleine coupe.

### 2.7 Les signaux du serveur, dans l'ordre

| Étape | Ligne | Sens |
|---|---|---|
| 1 | `enemy_state` + `mobile_entity_state` | un ennemi existe, type et position |
| 2 | `target_state` : `entity_id` = ennemi, `target_entity_id` = moi | **il m'a remarqué** (`AwarenessState.cs:96`, sans menace) |
| 3 | `threat_state` : `owner` = ennemi, `target` = moi, `threat` = 0 | **il me poursuit** (`target_update.rs:41-44`) |
| 4 | même ligne, `threat` > 0 (5 par morsure) | il a déjà frappé, touché ou non (`attack.rs:736-741`) |
| 5 | `entity_attack_start_event` | morsure en préparation : 0,7 s |
| 6 | `attack_event` | dégâts, esquive ; puis `health_state` |
| fin | suppression de la ligne `threat_state` | il a abandonné, ou je suis mort ou déconnecté |

`threat_state` avec `owner` = moi signifie **en combat** pour le serveur. Alors : pas de téléportation, pas d'échange ni de comptoir, pas de vie qui remonte toute seule, et 116 aliments sur 413 refusés (`consumableWhileInCombat`).

**Côté client** :
- Losange et épées du portrait : nombre de `threat_state` qui visent le joueur (`Portrait.cs:146-168`).
- Dès l'étape 3, si le joueur n'a pas de cible, le jeu **choisit l'ennemi comme cible** (`TargetManager.cs`, `PassiveTargetChange`) : le panneau de la cible change sans clic. Le serveur n'en sait rien.
- **Riposte** : option « Retaliate when attacked », vraie par défaut (`UserPrefs.cs:71`). Après un coup reçu avec dégâts, joueur **immobile** : le jeu attaque en boucle et marche vers l'ennemi (`TargetManager.cs`, `AttackEvent_OnInsert` ; `CombatManager.cs`). Un déplacement demandé par le joueur l'arrête.
- Triangles rouges de la mini-carte : `enemy_state` dont la portée d'agression est > 0 (`EnemyTrackers.cs`).

### 2.8 Lumière et protections
- `light_source_state` : rayon en petites cases autour de l'objet, en disque, sans ombre (`MM/Lib/Game/LightCache.cs`). Campfire **4**, Sturdy Campfire **15**, lampadaires 5 à 13, Bonfire 10, ruines 10 à 20, Ruined Town 80, murs 2.
- L'effet « Nearby Flame » est un faux bonus affiché par le client quand la case du joueur est éclairée (`NearbyFlameFakeBuff.cs`). Il n'est **pas** dans `active_buff_state`.
- **Inner Light** (bonus 9) : aucun ennemi ne vise le joueur. 15 s à la connexion, 30 s après une réapparition ou une téléportation, 300 s pour un nouveau compte. Perdu si le joueur attaque.

### 2.9 La vie baisse sans ennemi
| Cause | Perte | Condition |
|---|---|---|
| Faim à 0 | 1 par seconde | `starving_agent.rs` ; bonus 1547415845 « Starving » |
| Froid (Snowy Peaks) | 2 par seconde, sol et eau | `ColdProtection` < 10 |
| Chaleur (Desert) | 2 par seconde, au sol | `HeatProtection` < 10 |
| Concussed | le plafond de vie baisse | 2.11 |

La faim et le climat peuvent tuer. Remontée : 0,25 par seconde de base, 3 s après le dernier coup et hors combat, plus les bonus de nourriture (`player_regen_agent.rs:82-115`).

### 2.10 La mort, pas à pas
1. Vie à 0 : `health_state.died_timestamp`, plus aucune cible ni menace (`health_helpers.rs:29-118`). Exception : pas de mort pendant une escalade.
2. Descente du véhicule, action `Death` de 15 s, **cargo porté posé au sol** (`player_death.rs:34-74`). Sac, outils et équipement **gardés**. Événement `player_death_event`.
3. Après 15 s, le client ouvre le voile « Knocked Out », « Go Home » et « Get Up » (`Player.cs:914-939`). **Aucune réapparition automatique.** Le bouton de validation est « Go Home », celui d'annulation « Get Up ».
4. `player_respawn` (`player_respawn.rs`) :

| | Go Home | Get Up |
|---|---|---|
| Lieu | maison (point de téléportation) | sur place |
| Vie | pleine | **10** |
| Endurance | 1 | 1 |
| Faim | pleine | pleine |
| Inner Light | 30 s | 30 s |
| Énergie de téléportation | 1 | 0 |
| Chariot | reste sur place | reste sur place |

Après « Get Up », la vie remonte de 0,25 par seconde : environ **7 points** pendant les 30 s de protection, donc 17 de vie au moment où l'ennemi voisin peut revenir. Un Jakyl tue alors en deux coups. « Get Up » près d'un ennemi = risque de mourir encore, et d'aggraver Concussed.

### 2.11 Séquelles
- **Incapacitated**, 5 min : −40 % de vitesse de récolte, de fabrication et de combat.
- **Concussed**, cinq niveaux. Une nouvelle mort pendant l'effet passe au niveau suivant (`health_helpers.rs:79-89`) :

| Niveau | Durée | Vie max, endurance max, marche |
|---|---|---|
| 1 | 30 min | −2,5 % |
| 2 | 45 min | −5 % |
| 3 | 60 min | −10 % |
| 4 | 75 min | −18 % |
| 5 | 90 min | −30 % |

### 2.12 Se déconnecter
`sign_out` efface aussitôt toutes les menaces et retire le personnage de la liste des joueurs connectés (`sign_out.rs:87-94, 182`) : l'IA l'oublie. Aucune pénalité ni délai de combat dans ce code. Retour : 15 s d'Inner Light, au même endroit.

## 3. Le bot : aujourd'hui et demain

| Sujet | Aujourd'hui (`src/`) | À faire |
|---|---|---|
| Ennemis | aucune lecture de `enemy_state`, `threat_state`, `target_state` des autres | lire les étapes 1 à 4 de 2.7 ; réagir à l'étape 3, au plus tard |
| Détection d'attaque | vie en baisse d'un relevé à l'autre, toutes les 500 ms (`MainWindow.Harvest.cs:145`, `Travel.cs:332`) | `threat_state` = attaque ; baisse sans menace = faim ou climat : **manger ou partir**, pas fuir |
| Première réaction | après le premier coup | avant : 2,7 à 4,3 s d'avance |
| Direction de fuite | opposée à l'**arbre** ou au but du trajet (`FleePoint`, `Travel.cs:375`) ; peut mener droit sur l'ennemi | opposée à l'**ennemi**, d'après sa position calculée (formule 2.6 de la fiche 5) |
| Distance de fuite | 10 cases | 17 cases ou plus depuis l'ennemi, ou une zone éclairée, ou une case sans chemin pour lui |
| Geste de fuite | grande carte (environ 25 s le 01/12) | **clic gauche au sol**, visé par calcul : immédiat. Garder la carte fermée. Limite (contrôle du 12/12) : après W on ne voit que 1,5 case derrière et 3 sur les côtés ; pour fuir vers l'arrière, voir la fiche [12](12-controle.md), 4.2 |
| Sprint | touche 4 sans contrôle de l'endurance | seulement si endurance ≥ 50 et recharge finie ; sinon courir tout de suite |
| Suite de la fuite | arrêt sur place | arrêt **quand `threat_state` a disparu** et qu'aucun ennemi n'est à moins de 14 cases ; sinon continuer |
| Choix d'un arbre | aucun contrôle d'ennemi | refuser si un ennemi agressif est à ≤ 12 cases (jour) ou ≤ 15 (nuit) ; recontrôler à chaque coup |
| Biome | connu par le terrain, pas utilisé | Safe Meadows d'abord ; afficher le risque du biome (table 2.4) |
| Nuit | heure du jeu au journal | calculer 19 h à 1 h et prévenir avant |
| À terre | trajet : cherche « Get Up », jamais « Go Home » (`MainWindow.Travel.cs:604-675`) ; récolte : arrêt seul | un seul comportement ; avant « Get Up », vérifier qu'aucun ennemi agressif n'est proche |
| Riposte du jeu | ignorée | demander à Julien de couper l'option |
| Cible à l'écran | peut devenir l'ennemi tout seul | si la cible est un ennemi : alerte, jamais « mauvais arbre » |

**Règle simple pour la feuille de route**, niveaux d'alerte :
1. **Vigilance** : ennemi agressif à ≤ 15 cases, ou `target_state` sur moi. Ne plus commencer d'arbre, préparer la direction de fuite.
2. **Fuite** : `threat_state` sur moi, ou ennemi à ≤ portée d'agression + 2 cases. Clic au sol à l'opposé, tout de suite.
3. **Échec** : menace toujours là après 20 s, ou vie < 50 %. Déconnexion par le menu (D-095), si Julien est d'accord.
4. **Réussite** : plus de menace, plus d'ennemi à ≤ 14 cases, vie stable 5 s.

## 4. Données à lire, et ce que l'écran doit confirmer

Requêtes du jeu lui-même (`SubscriptionQueries.cs:606, 649-688`), à copier telles quelles ; `{c}` = morceau, 3 × 3 :

```sql
SELECT * FROM threat_state WHERE target_entity_id = {moi}
SELECT enemy_state.* FROM enemy_state JOIN mobile_entity_state ON enemy_state.entity_id = mobile_entity_state.entity_id WHERE mobile_entity_state.chunk_index = {c}
SELECT target_state.* FROM target_state JOIN mobile_entity_state ON target_state.entity_id = mobile_entity_state.entity_id WHERE mobile_entity_state.chunk_index = {c}
SELECT * FROM mobile_entity_state WHERE mobile_entity_state.chunk_index = {c}
SELECT light_source_state.* FROM light_source_state JOIN location_state ON light_source_state.entity_id = location_state.entity_id WHERE location_state.chunk_index = {c}
SELECT * FROM enemy_desc
```

| Table | Colonnes | Usage |
|---|---|---|
| `enemy_desc` | portées, vitesses, dégâts, `huntable`, `attack_level` | ne rien écrire en dur. Agressif = portée d'agression > 0 **et** `attack_level` > 0 |
| `active_buff_state` | 9, Concussed, Starving | protection, séquelles, faim |
| `health_state` | `health`, `died_timestamp` | mort, fin des 15 s |
| `player_action_state` | `Death` | à terre |

Attention : beaucoup de gibier a une portée d'« agression » > 0, qui sert à **fuir**. Sans le contrôle de `attack_level`, le bot aurait peur des Sagi Birds. Le client a ce défaut pour ses triangles rouges (les oiseaux et cerfs y entrent aussi d'après le code, À vérifier).

Le centre des hordes est dans `herd_state` et `enemy_mob_monitor_state` (tables publiques), mais le client du jeu ne les demande pas. À ne pas lire sans décision (fiche 11 : rester identique au jeu).

Écran : seulement pour savoir si l'on peut cliquer, et pour les boutons du voile.

## 5. À vérifier en jeu
1. Les lignes `target_state` puis `threat_state` arrivent bien avant le premier coup, avec combien d'avance.
2. Un Jakyl abandonne vers 17 cases.
3. Au bord de Safe Meadows : des Jakyls venus de Calm Forest entrent-ils (errance de 16,7 cases) ?
4. Biomes où pousse le bouleau **sauvage** (T2, objectif « nuit en forêt ») : non trouvés dans les données lues ; seules les plantations le disent (Calm Forest, Sapwoods, Autumn Forest, Snowy Peaks). **Répondu** : fiche [10](10-monde.md), 2.4 (mêmes quatre biomes).
5. Armure et esquive réelles de Julien (`character_stats_state` 7 et 13) : les temps de 2.3 sont sans armure.
6. Les valeurs du serveur officiel (`enemy_desc`) sont-elles celles du dépôt ?

## Questions pour Julien
1. Peux-tu décocher « Retaliate when attacked » (Options, Gameplay) ? Recommandé : oui, sinon le jeu combat à la place de fuir.
2. Si la fuite échoue, le bot peut-il déconnecter le personnage par le menu ? Recommandé : oui.
3. À terre : « Get Up » toujours, ou « Go Home » quand un ennemi agressif est proche ? Recommandé : Go Home dans ce cas (vie pleine, mais le chariot reste sur place).
4. D'accord pour limiter les premières nuits complètes à Safe Meadows (chênes et hêtres T1) avant la forêt T2 ?

Aucune faille notée sur ce sujet.

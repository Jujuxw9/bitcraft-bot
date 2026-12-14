# Fiche 11 : règles du serveur (contrôles, traces, modération)

Nuit du 11 au 12/12/2026, ligne 11 du [plan](../../archive/taches-planifiees/2026-12-11/plan.md). Code lu : `references/BitCraftPublic-complet/`. Rien n'a été observé en jeu.

Abréviations : `SRV` = `BitCraftServer/packages/game/src/` ; `GLO` = `BitCraftServer/packages/global_module/src/` ; `CLI` = `Assets/_Project/Scripts/` ; `API` = `ApiServer/Source/` ; `MV` = `SRV/game/reducer_helpers/move_validation_helpers.rs` ; `PAS` = `SRV/game/entities/player_action_state.rs`.

## 1. Résumé

1. **Le plus important, et nouveau** : le studio a un outil qui repère les robots par le **temps en ligne**. Le code le dit : seuils « que le portail du support utilise pour signaler un robot probable ».
2. Chaque connexion et chaque déconnexion du personnage est enregistrée et gardée **30 jours**.
3. La fiche du 06/12 disait « seul le signalement par les joueurs existe ». C'est **faux** : corrigé ici.
4. Les seuils (en heures) ne sont pas dans le dépôt. On ne peut pas les connaître.
5. Un signalement de joueur a une raison toute prête, la première de la liste : « Macroing/Use of Bots ».
6. Dans le code publié, **rien ne bannit tout seul** pour un temps de jeu ou une cadence. La sanction demande un compte modérateur. Les outils du studio hors dépôt ne sont pas visibles.
7. Le compteur de fautes sert à refuser une action trop rapide, pas à punir : 10 fautes tolérées sur 60 s dans les données du dépôt.
8. Le bot passe par le vrai jeu : c'est le jeu qui donne le rythme. Le bot ne peut pas créer de faute en cliquant vite.
9. Déconnexion après 30 min sans action. Un coup refusé compte aussi comme une action.
10. Presque tout ce que fait un personnage est **public** : position, action, cible, heure de connexion, temps total. Un autre joueur ou un site peut le suivre.
11. Les réponses automatiques du bot dans le chat sont une trace écrite, jointe à un signalement.
12. **Conclusion honnête** : aucun réglage ne rend le bot sûr. Le bot est interdit par les règles du jeu. Une nuit entière est justement ce que l'outil du studio cherche. Seul jouer moins longtemps réduit l'exposition.

## 2. Ce que fait le jeu

### 2.1 Le temps en ligne (nouveau)

**Enregistrement** (`SRV/game/handlers/player/sign_out.rs:60-75`), à chaque sortie du personnage :
- une ligne dans `player_session_log` : joueur, heure d'entrée, heure de sortie (`SRV/messages/region.rs:52-63`) ;
- `player_state.time_signed_in` augmente de la durée de la session ;
- `player_state.time_played` augmente de la durée où la fenêtre du jeu avait le focus (`pause_play_timer.rs`, appelé par `CLI/GameSystems/UserInput/MainSceneController.cs:641, 658`).

**Durée de garde** : 30 jours, « un peu plus que les 4 semaines que regarde le portail du support » (commentaire, `SRV/agents/player_session_log_cleanup_agent.rs:11-12`). Ménage toutes les heures.

**Seuils** (`GLO/messages/moderation_config.rs:163-175`, `GLO/game/handlers/admin/admin_moderation_config.rs:446-473`) : table privée `mod_playtime_threshold_state`.

| Colonne | Sens |
|---|---|
| `metric` | numéro de mesure, 0 à 3 : **quatre** mesures |
| `threshold_hours` | seuil en heures, 1 au moins |
| `alert_enabled` | alerte active ou non |

Ce que mesurent les quatre numéros n'est pas écrit. Le portail n'est pas dans le dépôt. Durée de la plus longue session, total par jour ou par semaine : suppositions, À vérifier (sans doute impossible).

Conséquences sûres :
- couper une longue session en morceaux ne l'efface pas : chaque morceau est enregistré, la somme se calcule ;
- une reconnexion pendant que le personnage est encore en ligne **continue** la même session (`SRV/game/handlers/player/sign_in.rs:54-57`) ;
- rester connecté sans rien faire compte autant que récolter.

### 2.2 Le compteur de fautes

Table privée `move_validation_strike_counter_state` : une liste d'heures de fautes par joueur (`SRV/messages/components.rs:282-289`). **Un seul compteur** pour les déplacements et les actions.

Réglages dans `private_parameters_desc`, table privée. Les valeurs sont pourtant dans le dépôt (`StaticData/ScriptableObjects/PrivateParameters/PrivateParameters_PrivateParams.asset`) : **10 fautes, fenêtre de 60 s**. Serveur officiel : À vérifier, non lisible.

Étapes (`MV:480-519`) :
1. retirer les fautes plus vieilles que la fenêtre ;
2. ajouter la nouvelle ;
3. 10 ou moins : action **acceptée**, avertissement dans le journal du serveur ;
4. 11 ou plus : action **refusée**, erreur dans le journal du serveur avec l'identifiant du joueur.

Ce qui compte une faute :

| Cas | Règle | Suite au-delà de 10 |
|---|---|---|
| Marche (`player_move.rs:141-166`) | temps écoulé < 0,9 × temps de trajet − 0,05 s | remis à la dernière position, actions effacées |
| Véhicule (`deployable_move.rs:216`) | même principe, vitesse du véhicule | idem |
| Action minutée (`PAS:129-136`) | entre 80 % et 95 % de la durée | « Tried to Extract too quickly », résultat `TimingFail` |

Ce qui est refusé **sans** compter de faute : action sous 80 % de la durée, heure du message hors limites (plus de 8 s de retard, plus de 1 s d'avance, ou antérieure à la précédente, `MV:279-316`), segment de plus de 7 petites cases (`MV:227-277`).

Actions soumises au contrôle de durée : récolte, artisanat, construction, réparation, démolition, terrassement, pavage, escalade, prospection, conversion d'objets, objets posables, capacités avec temps d'incantation. Pas les repas ni les capacités instantanées comme Hewing Strikes.

Aucun lien dans le code entre ce compteur et un bannissement. Il n'est pas remonté au module global ; il suit seulement le personnage d'une région à l'autre (`SRV/inter_module/transfer_player.rs:126, 381`). Les lignes du journal du serveur restent lisibles par le studio.

### 2.3 La cadence

- **Aucune limite du nombre d'appels** par seconde dans le code du jeu. L'hébergeur peut en avoir une : À vérifier.
- Le vrai rythme vient de la durée des actions et des recharges.
- Seul le chat Région a un plafond : 3 messages par 15 s par défaut, sauf avec un titre actif (`SRV/messages/moderation_config.rs:18-20`, `chat_post_message.rs:79-122`). 250 octets par message.
- Aucun code ne mesure la régularité des clics, les mouvements de la souris ou les pauses. Le serveur ne reçoit **ni souris ni clavier**, seulement les actions. Imiter la main d'un humain ne change donc rien à ce que voit le serveur.

### 2.4 L'inactivité

- Contrôle toutes les 30 s ; déconnexion si la dernière action a plus de **30 min** (`SRV/agents/auto_logout_agent.rs:14-53`). Texte du jeu : « You have been signed out for being inactive for over 30 minutes. » (`MainSceneController.cs:145`).
- Action = tout appel qui rafraîchit `player_timestamp_state` : 122 fichiers du serveur (marche, coup, cible, repas, inventaire, chat, artisanat…). Pas la caméra ni la lecture.
- **Réponse au « À vérifier » du 06/12** : une erreur annule bien l'appel, donc son rafraîchissement. Mais un coup de récolte refusé lance un nettoyage séparé, `player_clear_action_state`, qui rafraîchit l'heure lui-même (`SRV/game/handlers/server/player_clear_action_state.rs:17`). Un coup refusé compte donc comme une action. Le compteur du bot, plus strict, reste prudent.
- Le personnage sort aussi quand la connexion active se ferme (`SRV/lib.rs:178-193`).

### 2.5 Les signalements

1. Un joueur clique « Report » (`CLI/UI/Main/Views/Takeover/PlayerReport/PlayerReport.cs:10-28`) : 16 raisons, « Macroing/Use of Bots » en premier, plus 1 000 caractères libres.
2. Le serveur crée un `player_report_state` (`SRV/game/handlers/player/report_player.rs:64-136`) : qui signale, qui est signalé, raison, texte.
3. Il joint le **dernier message de chat** du joueur signalé, avec jusqu'à 5 messages avant, les siens et ceux du canal.
4. Le rapport part au module global, avec l'heure. La copie de la région est effacée.
5. Un modérateur le marque traité (`admin_mark_user_report_actioned`). Ses actions sont notées dans `moderation_action_log_entry`.

Le joueur signalé n'est pas prévenu. Les tables sont privées : le bot ne peut pas savoir qu'un rapport existe. La configuration contient aussi une adresse Discord où partent les rapports et des noms de modèles d'analyse de texte (`GLO/messages/moderation_config.rs:102-117`). Elle prévoit des points par infraction, des seuils et des conséquences. Le programme qui les applique n'est **pas** dans le dépôt.

### 2.6 Les sanctions

`user_moderation_create`, rôle modérateur exigé (`GLO/game/handlers/gm/user_moderation.rs:14-83`) :

| Sanction | Effet |
|---|---|
| `TemporaryBlockLogin` | déconnexion immédiate, chat effacé, « Your account is blocked from logging in. » jusqu'à la date |
| `PermanentBlockLogin` | idem, sans fin |
| `BlockChat`, `PermanentBlockChat` | chat effacé, « Your chat privileges have been suspended » |
| `BlockConstruct` | plus de construction |

La sanction vise l'**identité** du compte et est copiée dans toutes les régions. Contrôle à l'entrée dans le monde (`sign_in.rs:86-98`). Il existe aussi une liste `blocked_identity` qui refuse la connexion elle-même (`SRV/lib.rs:149`).

Signe visible par le bot : `player_signed_out_event` avec la raison `AdminAction`.

### 2.7 Ce qui est visible, et par qui

| Donnée | Table | Qui peut lire |
|---|---|---|
| Position et trajet | `mobile_entity_state`, `player_move_event` | **tout le monde** |
| Action, cible, coup | `player_action_state`, `target_state`, `extract_event` | **tout le monde** |
| En ligne, depuis quand, temps total | `signed_in_player_state`, `player_state` | **tout le monde** |
| Niveaux, sac, chat de région | `experience_state`, `inventory_state`, `chat_message_state` | **tout le monde** |
| Historique des sessions | `player_session_log` | studio |
| Fautes, dernière action | `move_validation_strike_counter_state`, `player_timestamp_state` | studio |
| Signalements, sanctions, seuils | `player_report_state`, `user_moderation_state`, `mod_*` | studio |
| Entrées et sorties, avec l'identité | journal du serveur (`sign_in.rs:30`, `sign_out.rs:23`) | studio |
| Coupure anormale du **jeu** : heure, identité, erreur, système, version, adresse IP | `API/Services/ClientDisconnectService.cs:18-72` | studio |

Le dernier point sert à étudier les pannes, d'après le commentaire de `DisconnectReporter.cs`. Une fermeture propre n'envoie rien. « Logged in elsewhere » vient d'une règle du jeu, pas d'une coupure réseau.

### 2.8 La connexion de lecture du bot

- Le bot ouvre une connexion avec la même identité que le jeu. Le serveur retient la plus récente (`SRV/lib.rs:164-176`).
- Quand le bot se ferme après le lancement du jeu, le serveur écrit « Stale connection disconnected » avec l'identité (`SRV/lib.rs:186`). Le même message apparaît lors d'une reconnexion normale.
- Deux connexions ouvertes longtemps pour un même joueur, et des requêtes que le jeu ne fait pas, sont donc **visibles côté hébergeur** en principe. Aucun code publié ne les cherche. Les journaux de l'hébergeur sont inconnus.
- Réponse à la fiche [09](09-danger-et-mort.md) : lire `herd_state` ou `enemy_mob_monitor_state` n'est pas contrôlé par le code du jeu. Mais c'est inutile pour fuir : s'en passer.

## 3. Ce que le bot fait aujourd'hui, ce qu'il devrait faire

| Sujet | Aujourd'hui | À faire |
|---|---|---|
| Durée d'une session | 15 min par défaut, réglable de 1 à 240 min (`MainWindow.xaml.cs:125`) ; case pour la désactiver | durée toujours limitée ; afficher le **total du jour et sur 28 jours** |
| Total par jour | aucun compteur ; `time_played` est lu, pas `time_signed_in` (`PlayerSnapshot.cs:169`) | lire `time_signed_in` et `sign_in_timestamp`, plafond choisi par Julien |
| Après la session | le bot s'arrête, le jeu reste connecté jusqu'à 30 min | quitter le jeu par son menu (D-095) : sinon jusqu'à 30 min de plus en ligne pour rien |
| Cadence | 20 actions par minute au plus (`ActionController.cs:168`) | garder : protège d'un emballement du bot |
| Coup refusé | raison lue dans les messages du jeu | `TimingFail` ou retour en arrière de la position : arrêt, c'est un PC ou un réseau qui rame. Jamais de relance en boucle |
| Déconnexion par un administrateur | reconnue, arrêt (`PlayerEvents.cs:96-100`) | garder ; **aucune** reconnexion, message clair à Julien |
| Chat automatique | 20 réponses par heure, 100 par jour (`ChatGuard.cs:12-14`) | **coupé** quand le bot récolte : une réponse automatique est une trace écrite, et trompe les autres joueurs |
| Gestes « humains » | trajets de souris courbes, pauses au hasard | suffisant pour l'interface. Ne pas y passer plus de temps : le serveur ne voit pas la souris |
| Inactivité | alerte à 25 min | garder. Ne **pas** faire d'action inutile pour rester en ligne : cela allonge le temps compté |

### Règles de prudence proposées
1. Sessions courtes, Julien présent, comme accepté dans D-001.
2. Le bot quitte le jeu dès que la tâche est finie ou bloquée.
3. Un plafond par jour, décidé par Julien, compté sur le temps en ligne **total** (bot et Julien).
4. Toute anomalie arrête le bot. Pas de reprise automatique après une déconnexion.
5. Pas de chat automatique, ne pas gêner les autres (colonies, arbres plantés).

Ces règles limitent les dégâts et la durée d'exposition. Elles **ne garantissent rien** : les seuils sont inconnus, et un modérateur peut regarder à tout moment. Cette fiche ne propose pas de moyen de passer sous l'outil du studio ou de se déguiser : ce serait contourner un contrôle fait pour appliquer les règles. Le choix de Julien est de jouer moins avec le bot, ou d'accepter le risque en le connaissant.

**Terrain sans risque pour le compte** : le dépôt permet de faire tourner le jeu et son serveur sur le PC (`DEVELOP.md`). Les essais longs, dont la nuit entière, pourraient s'y faire. Faisabilité sur le PC de Julien : À vérifier (Unity, assets payants manquants).

## 4. Données à lire, et ce que l'écran doit confirmer

| Table | Colonnes | Usage |
|---|---|---|
| `player_state` | `time_signed_in`, `sign_in_timestamp`, `time_played` | temps en ligne du jour (différence entre deux lectures) |
| `signed_in_player_state` | présence | personnage vraiment sorti |
| `player_signed_out_event` | `reason` | `Inactivity`, `AdminAction`, `ServerAction` |
| `player_action_state` | `last_action_result` | `TimingFail` = trop tôt |
| `mobile_entity_state` | position | retour en arrière = déplacement refusé |

`time_signed_in` n'augmente qu'à la **sortie** : pendant une session, ajouter `maintenant − sign_in_timestamp`.

Écran : le voile de fin (« Signed out », « You were signed out ») et le retour à l'écran titre après la sortie par le menu.

## 5. À vérifier
1. `time_signed_in` et `sign_in_timestamp` de Julien arrivent bien par la requête `player_state` déjà faite par le bot. Contrôle du 12/12 : les deux colonnes sont dans cette table publique (`components.rs:794-796`), le bot demande toute la ligne ; il reste à les lire.
2. Après la sortie par le menu, `signed_in_player_state` disparaît tout de suite.
3. Un `TimingFail` apparaît-il parfois dans une récolte normale ? Aucun refus de ce type trouvé dans les journaux du bot, mais le bot ne note pas `TimingFail` : cela ne prouve rien.
4. Valeurs du serveur officiel pour les 10 fautes et 60 s : non lisibles.
5. Sens des quatre mesures de temps : non publié.

### Corrections de l'étude du 06/12
- « Seul le signalement par les joueurs existe » : faux, voir 2.1. Le client, lui, n'a bien aucune détection.
- « Valeurs de `private_parameters_desc` inconnues » : elles sont dans le dépôt (10 et 60 s).

### Questions pour Julien
1. **L'objectif « une nuit en forêt » (D-093) reste-t-il, en sachant que le studio cherche justement les longs temps en ligne ?** Recommandé : non sur le compte principal ; sessions courtes avec toi devant.
2. Quel plafond de temps en ligne par jour, toi et le bot ensemble ? Aucune valeur n'est sûre. À décider avant « Récolter la zone ».
3. D-072 permet des sessions de 4 h : ramener à 1 h ? Recommandé : oui.
4. Couper le chat automatique pendant la récolte ? Recommandé : oui.
5. Veux-tu qu'on étudie le serveur local pour les essais longs ? Recommandé : oui.

### Faille
Aucune nouvelle faille notée sur ce sujet.

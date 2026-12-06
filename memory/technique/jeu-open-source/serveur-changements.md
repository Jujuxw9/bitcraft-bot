# Serveur : changements depuis le 13/11 et vérifications (agent 6, 06/12)

Source : `references/BitCraftPublic-complet/BitCraftServer/` (commit `2b54b02`, 04/12). Lecture seule, rien compilé ni lancé. Suite : [serveur-changements-suite.md](serveur-changements-suite.md) (déplacement, récolte, abonnements, agents, tables, « Pour le bot »).

## Résumé (10 lignes)

1. Le « diff de 81 fichiers » est surtout **faux** : la copie du 13/11 avait des fichiers dupliqués dans `global_module/` ; le dépôt officiel y met des **liens symboliques** vers `game/`. Les lignes « supprimées » ne sont pas des suppressions du serveur.
2. Vrais changements du serveur : **2 versions**, 27/11 (15 fichiers) et 04/12 (53 fichiers, presque tous des textes d'erreur).
3. Aucune table du bot n'est retirée ni renommée. **Une seule colonne de table utile à la lecture a changé** : index `chunk_index` sur `distant_visible_entity` (27/11).
4. Colonnes ajoutées dans les données statiques : `ClaimTechDesc.destroy_multiplier` (27/11), `ItemDesc/CargoDesc.cannot_list_on_marketplace` et `ExtractionRecipeDesc.required_buffs` (04/12).
5. Récolte : nouvelle condition « buff actif requis » sur certaines recettes (consommé au coup qui touche). Aucun changement de portée, d'endurance ni de cadence.
6. Le 04/12, les marqueurs de traduction `{{0}}|~…` des messages d'erreur ont disparu : les erreurs sont maintenant du texte simple.
7. Connexion : « la connexion la plus récente gagne » (déjà là le 13/11). L'ancienne connexion n'est pas coupée ; ses **appels** sont refusés (« Stale connection »), et le jeu se ferme alors tout seul.
8. Déconnexion automatique : **30 minutes** sans action ; le serveur vérifie toutes les 30 s.
9. Authentification : 1 h côté global, 24 h côté région (inchangé). Nouveau (27/11) : le global remet l'heure à zéro à chaque déconnexion.
10. Aucune limite d'abonnement (« 20 millions ») dans ce dépôt : elle est dans l'hébergeur SpacetimeDB (à vérifier). Seul garde-fou visible : les abonnements du jeu filtrent par `chunk_index` indexé.

## 1. Méthode et premier constat

- Commande demandée : `git diff --stat ffb2af6 HEAD -- references/BitCraftPublic/BitCraftServer` : 118 fichiers. Les 118 viennent de trois causes :
  - **Liens symboliques** (`global_module/src/messages/*.rs`, `coordinates/`, `build_shared.rs`, `i18n.rs`…) : dans Git du jeu ce sont des liens (mode 120000) vers `game/`. Notre ancienne copie les avait copiés comme vrais fichiers, la nouvelle les garde comme petits fichiers « chemin ». Aucun changement de contenu serveur. Pour le bot : le schéma des tables est **identique** dans global et région.
  - **Fichiers non copiés** (copie « code seul ») : `config/*.json`, `.github/`, `.gitignore`, `rustfmt.toml`. Ils existent dans le clone complet. `config/default.json` contient un mot de passe de développeur : non recopié ici.
  - **Vrais changements**, retrouvés avec le clone complet (`git diff 85c972d db6b12f` puis `db6b12f 2b54b02`) : section 2 et 3.
- SpacetimeDB utilisé : **2.10** (`Cargo.toml`, version figée). Le code serveur utilise des tables « événement » (`event`) et des vues (`#[view]`) : voir suite.

## 2. Changements du 27/11 (release 1.0 bis), 15 fichiers

| Fichier | Ce qui change | Impact lecture seule |
|---|---|---|
| `messages/components.rs` | `DistantVisibleEntity.chunk_index` reçoit un index btree (commentaire : nécessaire pour les jointures avec filtre) | Un abonnement `… JOIN distant_visible_entity … WHERE distant_visible_entity.chunk_index = N` devient possible sans erreur de cardinalité. Voir suite § 8. |
| `messages/static_data.rs` | `ClaimTechDesc.destroy_multiplier` (f32, défaut 1.0) | Donnée statique : multiplicateur des dégâts quand on **dégage** une ressource sur une colonie. Pas la récolte. |
| `entities/claim_tech_state.rs` | `destroy_multiplier()` : le plus fort des multiplicateurs appris (valeurs invalides ignorées), non cumulatif | Aucune table nouvelle. |
| `handlers/player/extract.rs` | « Dégager depuis une colonie » (`clear_from_claim`) : dégâts × `destroy_multiplier` de la colonie ; la récolte normale n'est pas touchée | Aucun pour la récolte du bot. |
| `entities/resource_deposit.rs` | Compteur `resource_count` (table privée) : début à 1 (bug 0), décrément à la suppression, et les « dépôts » passent par `insert_one` (comptés dans l'écosystème et la régénération) | Aucune table lue par le bot. Effet : les dépôts comptent dans le seuil de 95 % de la régénération (suite § 9). |
| `entities/vault_state.rs`, `reducer_helpers/deployable_helpers.rs` | Activer une collection « déployable » **réutilise** le déployable déjà possédé du même type au lieu d'en créer un neuf ; désactiver une collection non possédée ne bloque plus | `deployable_state_v2` : une ligne par propriétaire et par type, qui persiste. Le chariot du bot garde donc le même `entity_id`. |
| `handlers/player/deployable_move.rs` | Vitesse d'une **monture** : dans l'eau peu profonde elle compte comme sol | Aucun table. Vitesse des montures un peu plus haute près des berges. |
| `handlers/admin/admin_recount_resources.rs`, `admin_resources_delete.rs` | Deux reducers d'administration (recompter, supprimer par dimension) | Aucun (réservés admin). |
| `global_module/.../sign_in.rs` | À la déconnexion, le module global remet à `now` l'heure de `user_authentication_state` du compte et la copie dans les régions | Voir § 4. |
| `global_module/.../empires.rs` | Rangs d'empire : le palier est pris par le plus grand seuil atteint (le parcours de table n'est pas trié) ; `empire_craft_supplies` accepte l'identité du serveur | Aucun. |
| `global_module/.../admin_deduct_shards.rs` (+ `mod.rs`) | Nouveau reducer admin (retirer des éclats) | Aucun. |
| `game/migration.sh` | Une ligne d'affichage | Aucun. |

## 3. Changements du 04/12 (full open source), 53 fichiers

- **Environ 45 fichiers** : seulement le texte des erreurs (`format!("… {{0}}|~{}")` → `format!("… {}")`). Une erreur garde un « ~ » en tête quand elle ne doit pas s'afficher (le jeu ignore les messages qui commencent par `~`). Une erreur d'inventaire plein dit maintenant « You don't have enough space in your inventory ».
- `entities/auction_listing_state.rs`, `order_post_buy_order.rs`, `order_post_sell_order.rs` : un nouvel ordre **persistant** (achat ou vente) est refusé si l'objet ou la cargaison a `cannot_list_on_marketplace`. Les ventes ou achats instantanés restent permis. Impact : ordres du marché lus par le bot inchangés ; certains objets n'auront plus d'ordre.
- `messages/static_data.rs` : `CargoDesc.cannot_list_on_marketplace`, `ItemDesc.cannot_list_on_marketplace` (défaut false), `ExtractionRecipeDesc.required_buffs` (liste de `{buff_id, consume}`) et le type `ExtractionBuffRequirement`.
- `handlers/player/extract.rs` : si la recette a des `required_buffs`, la récolte exige chaque buff actif (message « Requires active buff: … »). Contrôle au début **et** à la fin du coup. Les buffs marqués `consume` sont retirés quand le coup fait des dégâts. Sans effet pour « dégager depuis une colonie ». Impact : sur les recettes concernées, l'état `active_buff_state` du joueur (déjà lu par le bot) décide.
- `empire_entities.rs`, `npc_empire.rs`, `reducers.rs` (inter-module) : textes seulement.
- `game/migration.sh` : affichage seulement.

## 4. Connexion, session, authentification (vérifié dans le code)

**Dernière connexion gagne** (`lib.rs` du module région, `game_state::ensure_signed_in`, table privée `active_connection_state`) :
- À chaque connexion d'une identité, la table retient l'identifiant de connexion le plus récent.
- Un reducer appelé avec « doit être connecté » par une **autre** connexion est refusé : « Stale connection ». Le client du jeu reconnaît ce texte (`TransactionHandler.cs`, constante `StaleConnectionError`), se déconnecte seul et affiche « Logged in elsewhere ».
- Le serveur **ne coupe pas** l'ancienne connexion lui-même. Une connexion qui ne fait que lire (abonnements) continue à recevoir ses lignes. Le jeu est éjecté au **prochain appel** (déplacement, récolte, cible…), donc presque tout de suite quand on joue. À vérifier : le comportement des abonnements d'une connexion « périmée » (le code ne les touche pas).
- À la **déconnexion** : si la connexion qui part est la plus récente, la ligne est supprimée et `sign_out` est lancé (le personnage est déconnecté du monde, avec le délai de grâce de la file). Si elle est périmée, la déconnexion est **ignorée**.
- Conséquence : bot connecté **avant** le jeu, puis jeu lancé : le jeu devient la connexion active, la déconnexion du bot est ignorée. Bot connecté **après** le jeu : le jeu est éjecté, et la fermeture du bot déconnecte ensuite le personnage. C'est la règle du CLAUDE.md, ici confirmée et expliquée.

**Authentification** (`is_authenticated`) :
- Région : 24 h (`86 400` s) depuis la dernière authentification ; global : **1 h** (3 600 s). Tout est vrai « à l'ouverture de la connexion » ; une connexion déjà ouverte n'est pas coupée à l'expiration.
- Les identités `developer` ou rôle `SkipQueue` passent sans cette vérification, ainsi que tout si la config serveur est en mode `dev`. Les services officiels (cartes, mobs, relais) utilisent sans doute une telle identité (à vérifier).
- La table `user_authentication_state` est privée. L'heure est posée par le reducer `authenticate(identity)` du global, appelé par le ApiServer (voir [services.md](services.md)).
- Nouveau (27/11) : `identity_disconnected` du **global** remet cette heure à `now` (commentaire du code : un joueur qui chute après une longue session doit pouvoir se reconnecter).

**File d'attente et connexion** : `user_state.can_sign_in` ; `player_queue_join` ; `sign_in` crée `signed_in_player_state`. Quand la région est pleine, il y a une file (`region_sign_in_parameters` : `max_signed_in_players`, `max_queue_length`, `grace_period_seconds` ; `region_population_info` : joueurs connectés et en file, mis à jour toutes les 5 s). Valeurs réelles : à vérifier (données serveur).

## 5. Déconnexion automatique (`agents/auto_logout_agent.rs`)

- Boucle toutes les **30 secondes** (le commentaire dit « 5 min » : il est faux). Elle ne tourne que si `config.agents_enabled`.
- Pour chaque ligne de `player_timestamp_state` (table **privée**) : si l'heure est plus vieille que **30 minutes**, le joueur est déconnecté (`sign_out_internal`) et un événement public `player_signed_out_event {identity, reason}` est émis (raison `Inactivity`; autres : `AdminAction`, `ServerAction`).
- Ce qui compte comme activité = tout reducer qui appelle `PlayerTimestampState::refresh` : `player_move`, `extract_start`, `extract`, `target_update`, attaques, artisanat, construction, déplacement de véhicule, chat, emote, manger, téléportation, sommeil, inventaire (déplacer, jeter, équiper), échanges, colonies, quêtes, etc. (121 fichiers du dossier `handlers`). Ce qui **ne** compte **pas** : lire/s'abonner, bouger la caméra, la souris, et (vérifié) les ordres du marché (`order_post_*`, `order_cancel`, `closed_listing_collect`) et `player_respawn`.
- Pas de signal de vie séparé. Un appel qui échoue (erreur) annule normalement la transaction, donc ne rafraîchit pas : **à vérifier** (comportement de SpacetimeDB).
- À l'inactivité, le jeu reçoit la déconnexion ; le bot peut le savoir en lisant l'événement public `player_signed_out_event` (jamais lu par le bot aujourd'hui) ou par la disparition de `signed_in_player_state`.

(Suite : déplacement, récolte, visibilité, agents, tables, « Pour le bot » : [serveur-changements-suite.md](serveur-changements-suite.md).)

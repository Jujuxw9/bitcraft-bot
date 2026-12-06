# Services : ApiServer, RelayServer, OpenSource (agent 6, 06/12)

Source : `references/BitCraftPublic-complet/` (commit `2b54b02`). Lecture seule, rien lancé, aucun jeton ni e-mail réel recopié (les fichiers de config du dépôt contiennent seulement des champs vides ou « TODO »). Suite : [services-suite.md](services-suite.md) (WorldMapClient, MobMonitorClient, BotClient, « Pour le bot »).

## Résumé (10 lignes)

1. Le jeu complet tourne avec **5 petits services .NET 8** en plus des modules SpacetimeDB : ApiServer, RelayServer, WorldMapClient (2 programmes), MobMonitorClient, BotClient.
2. **ApiServer** = la porte d'entrée du compte : code reçu par e-mail, vérification Steam, puis il appelle le reducer `authenticate` du module global (qui ouvre la fenêtre de 1 h / 24 h).
3. Le « jeton » du joueur est un **jeton d'identité SpacetimeDB** créé une fois (`POST /v1/identity` de l'hébergeur), gardé chiffré en base, et **renvoyé tel quel** à chaque connexion. L'ApiServer ne le renouvelle jamais. Durée de validité propre du jeton : à vérifier (hébergeur).
4. Le jeu appelle 5 routes avant de se connecter : `config-get`, `authentication/*`, `status/can-sign-in`, `global-module/get-connection-info`, puis `client-disconnect/report` en cas de coupure.
5. **RelayServer** = le facteur entre modules : il lit la table `inter_module_message_v5` de chaque module et appelle le reducer du module destinataire (changement de région, empires, etc.).
6. Les services officiels se connectent avec un jeton de service (le code serveur laisse passer les identités `developer` sans l'authentification 1 h / 24 h ; à vérifier que c'est leur cas). Le bot a une identité de joueur.
7. `ApiServer.Tests` : 3 fichiers de tests sur la vérification de jeton (le jeton doit être validé par l'hébergeur, sinon refus).
8. `OpenSource/` : outils de publication du dépôt (retrait des paquets payants). Aucun intérêt pour le bot.
9. Version SpacetimeDB : **2.10** pour tout (modules et clients .NET).
10. Rien dans ces services n'est à réutiliser contre les serveurs officiels ; ils expliquent surtout comment le compte, la région et les abonnements sont reliés.

## 1. ApiServer (`ApiServer/`, ASP.NET minimal, 47 fichiers)

**Démarrage** (`Program.cs`) : lit `Config/appsettings.json` (+ `Development`, variables d'environnement, ligne de commande), valide la config, se connecte au **module global** (`GlobalModuleService`, identité de service) et s'y abonne. Si le global se déconnecte, le service **s'arrête** (redémarré par l'orchestrateur). Métriques Prometheus (`/metrics`). Postgres facultatif (sans lui : fichier JSON local `LocalJsonService`, pour le développement).

**Abonnements du service au global** : `hexite_exchange_entry_desc`, `signed_in_player_state`, `user_state`, `region_sign_in_parameters`, `identity_role`, `collectible_desc`, `premium_item_desc`, `premium_purchase_state`, `minimum_client_version` (neuf requêtes `SELECT *`).

**Routes** (toutes sans session ; le jeton est un paramètre de la requête) :

| Route | Rôle |
|---|---|
| `GET config-get` | indique si l'e-mail et Steam sont activés |
| `POST authentication/request-access-code?email=` | génère un code de **6 caractères** (alphabet sans 0, 1, I, O), le range en base et l'envoie par e-mail (SendGrid, modèle fixe) |
| `POST authentication/authenticate?email=&accessCode=` | compare le code ; si le compte existe, renvoie le **jeton stocké** ; sinon crée une identité (`POST {global}/v1/identity`), lie le compte et renvoie le nouveau jeton. Les adresses `@clockworklabs.io` reçoivent le rôle `SkipQueue` |
| `POST authentication/authenticate-without-email?authTicket=` | compte lié directement à Steam (billet Steam validé par l'API Steam, propriété du jeu vérifiée) |
| `POST authentication/authenticate-steam?email=&authTicket=` | **à chaque lancement du jeu** : retrouve l'identité du compte, vérifie le billet Steam (appartenance du jeu, lien Steam ↔ e-mail unique), puis appelle le reducer **`authenticate(identity)`** du global ; celui-ci pose `user_authentication_state.timestamp = maintenant` et le copie dans les régions. |
| `POST authentication/impersonate` | réservé aux comptes GM (support) |
| `GET status/can-sign-in?authToken=&platform=&buildNumber=` | refuse si le jeton n'est pas validé par l'hébergeur, si **toutes** les régions bloquent la connexion (`region_sign_in_parameters.is_signing_in_blocked`), ou si la version du jeu est inférieure à `minimum_client_version` de la plateforme |
| `GET global-module/get-connection-info` | adresse et nom du module global |
| `POST hexite-exchange/item-purchase-start / -finish`, `website-user/update-email`, `support-portal/get-url` | achats Steam (hexite), changement d'e-mail, portail d'aide (Helpshift) |
| `POST client-disconnect/report` | le **jeu** envoie la raison d'une coupure (erreur, code de fermeture WebSocket, code natif, durée de connexion, module, plateforme, build, état du réseau, « envoyé après reconnexion ») ; stocké en base et compté par raison |

**Jeton** (`AuthTokenValidator`) : un jeton est un JWT avec une revendication `hex_identity`. Pour le valider, le service demande à l'hébergeur : `GET {global}/v1/identity/{identité}/verify` avec le jeton en en-tête ; **204** = valide, tout autre résultat = refus. Un jeton incohérent, falsifié, expiré ou illisible est refusé sans même appeler l'hébergeur quand le format est faux.

**Étapes de connexion du jeu** (confirmées côté client, `ApiServerManager.cs`) : `config-get` → (première fois) `request-access-code` + `authenticate` → jeton gardé sur le PC → à chaque lancement `authenticate-steam` → `can-sign-in` → `get-connection-info` → connexion WebSocket au global avec le jeton → `user_region_state` donne la région → connexion à la région avec le même jeton.

**Base** (`Psql/CreateTables.sql`, schéma `bitcraft_beta`) : `email_access_code`, `account_identifiers` (identité, **jeton chiffré** par `pgp_sym_encrypt`, Steam), `steam_microtransactions`, `client_disconnect_reports`, `deleted_account_identifiers` ; plus, dans un autre schéma (`bitcraftonline`), `hub_account`, `website_user`, `account_item_balances`, `account_item_descriptions` (comptes du site et objets « Hub » ; leur création n'est pas dans `CreateTables.sql`).

**Autres tâches en fond** : `GrantHubItemsService` (à chaque nouvelle ligne `signed_in_player_state` du global, copie les objets « Hub » du compte dans le jeu via un reducer d'administration), `PremiumPurchaseService` (achats premium, toutes les heures), `SteamService` (API Steam : billet, propriété, microtransactions), `HexiteExchangeService`.

## 2. ApiServer.Tests (`ApiServer.Tests/`, 4 fichiers, lu en entier)

- `AuthTokenValidatorTests` : jeton valide → identité ; l'hébergeur doit répondre 204 (tout autre code = refus, hôte injoignable = refus) ; identité falsifiée refusée ; jeton mal formé ou sans revendication refusé **sans appeler l'hébergeur** ; barre oblique finale dans l'adresse acceptée.
- `CallSiteTests` : les routes `status/can-sign-in`, `impersonate`, achats, portail d'aide refusent un jeton non validé ; le portail d'aide signe l'identité **vérifiée** et reste utilisable anonymement.
- `TestTokens` : fabrique de faux jetons de test (forme du jeton rendu par `POST /v1/identity`) et fausse l'hébergeur (204 pour l'identité émise, 400 pour une autre, 401 sinon). Aucun vrai jeton.
- Enseignement : la vérification du jeton se fait **toujours** auprès de l'hébergeur (aucune validation locale de signature).

## 3. RelayServer (`RelayServer/`, 14 fichiers, lu en entier)

- Rôle (`README.md` : « Inter-module message relay »).
- Connexion (commentaire de `SpacetimeService.cs`) : 1) se connecter au module global (adresse en configuration ; variables `BITCRAFT_RELAY_…`) ; 2) s'abonner à `region_connection_info` ; 3) se connecter à **toutes** les régions annoncées ; 4) s'abonner à `inter_module_message_v5` de chaque module (`SELECT * FROM inter_module_message_v5`). Déconnexion → reconnexion avec attentes de 5, 10 puis 30 s ; sans connexion après 5 min, le processus se tue pour être relancé.
- Boucle (toutes les 10 ms) : lit les nouveaux messages, les **trie par numéro**, appelle le reducer `process_inter_module_message` du module destinataire et attend le retour `on_inter_module_message_processed`. Les messages non acquittés sont gardés et renvoyés après une reconnexion ; les modules évitent de traiter deux fois un même message.
- `TypeConverter.cs` convertit les types « région » en types « global » (mêmes données, classes différentes). `autogen/` : deux liens vers le code C# généré (global et région). `Metrics.cs` : Prometheus.
- Côté serveur, ces messages (`inter_module_message_v2` à `v5`) sont des **tables publiques** : un lecteur peut en principe les observer. Ils portent les transferts de joueurs entre régions, les actions d'empire, etc. Contenu exact : voir `code-genere-reducers.md`. À vérifier : intérêt pour le bot (a priori aucun).

## 4. OpenSource (`OpenSource/`, 24 fichiers, survolé)

README lu. Scripts Python de **publication** (`publish.py`, `publish_transform.py`, `commit_in_batches.py`…), listes (`publish-allowlist.txt`, `publish-exclude.txt`), correctifs des paquets payants (`VendorPatches/*.patch`), remplacements de textures. Il explique comment le dépôt public est fabriqué à partir du dépôt privé (paquets payants retirés, sauts de défines Unity). Aucun code de jeu ni de serveur. Ignoré en détail : sans intérêt pour le bot.

## Pour le bot (ApiServer, RelayServer, OpenSource)

**Confirme** : un compte doit être « authentifié » (global 1 h, région 24 h) **à l'ouverture** de la connexion ; c'est le lancement du jeu (`authenticate-steam`) qui pose l'heure. Le bot ne peut pas se connecter si le jeu n'a pas été lancé récemment : règle déjà connue.

**Explique** : le jeton de Julien est un jeton d'identité permanent, vérifiable par l'hébergeur ; il n'expire pas par l'ApiServer. Il ne doit toujours jamais apparaître dans un journal, dans Git ni dans une réponse (règle D-039). Le bot n'a **aucune** raison d'appeler l'ApiServer : Julien lance le jeu, le jeu authentifie.

**Contredit** : rien.

**Propositions** :
1. Garder la règle « le bot ne parle jamais à l'ApiServer ». Son seul usage utile serait de **lire** `status/can-sign-in` (serveur bloqué, version trop vieille) : possible mais demande le jeton dans l'adresse ; alternative sans jeton : lire `region_sign_in_parameters` et `region_population_info` dans le global (tables publiques).
2. `client-disconnect/report` montre les causes de coupure que le jeu mesure (code WebSocket, état réseau) : s'en inspirer pour le journal de connexion du bot (code de fermeture de sa propre connexion).

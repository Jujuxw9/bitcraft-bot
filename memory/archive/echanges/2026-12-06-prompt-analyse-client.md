# Prompt : analyse complète du jeu BitCraft open source (06/12)

À coller dans une **nouvelle session Claude Code**, ouverte dans `C:\Users\throj\Desktop\bitcraft-bot`.

---

## Prompt

Tu travailles sur le bot BitCraft de Julien. Julien n'est pas technique : réponds en français, phrases courtes, et rappelle en fin de message les questions encore sans réponse.

### 0. Avant tout
1. Lis `CLAUDE.md`, puis `memory/README.md`, `memory/echanges/resume-global.md`, `memory/decisions/README.md`.
2. Lis `memory/technique/architecture.md`, `memory/technique/architecture-suite.md`, `memory/technique/analyse-bitcraftpublic.md`, `memory/technique/hybride/constats.md` et `references/README.md`.
3. Parcours `memory/journal/README.md` et les journaux des versions (v0.1 à v0.4.45) pour savoir ce que le bot fait, ce qui a marché et ce qui a échoué.

### 1. Le sujet
Le 4 décembre 2026, Clockwork Labs a publié **tout le jeu** BitCraft : client Unity, serveur SpacetimeDB (Rust) et services.
- `references/BitCraftPublic-complet/` : clone complet (≈ 172 000 fichiers, ≈ 11 Go avec les assets : prefabs, scènes, textes, données statiques). Hors Git.
- `references/BitCraftPublic/` : le code seul (≈ 7 700 fichiers : 6 829 `.cs`, 746 `.rs`).
- Ancienne copie du serveur seul (13/11) : dans l'historique Git du bot (`git show ffb2af6:references/BitCraftPublic/...`). 81 fichiers du serveur ont changé depuis.

**But** : comprendre à fond comment le jeu est fait et fonctionne (client, serveur, services), ce qu'il affiche et ses mécaniques. Ensuite, confronter ce savoir à tout ce que le bot a fait depuis le début, pour l'améliorer. **Ne rien rater.**

### 2. Règles (non négociables)
- **Analyse seulement.** Tu ne modifies pas le code du bot (`src/`) dans cette session. Tu écris seulement dans `memory/` (et `references/README.md` si besoin).
- Ne compile pas et ne lance pas le client, le serveur, `BotClient` ni aucun service du dépôt. Rien ne se connecte aux serveurs officiels.
- Interdits du projet : pas d'exploit, pas de modification du client, pas de lecture mémoire du processus, pas d'injection, pas d'action envoyée au serveur officiel par un client tiers (lecture seule permise, D-039).
- **Exploit trouvé** (faille, contournement d'une vérification du serveur) : ne l'écris nulle part et ne t'en sers pas. Dis seulement à Julien qu'il y a une faille à signaler à Clockwork Labs (`SECURITY.md` du dépôt). Le README du dépôt interdit d'en parler à d'autres.
- **Assets** (prefabs, scènes, textures, sons, textes, données statiques) : tu peux les lire pour comprendre. Ne les copie jamais dans Git. Cite des noms et des valeurs utiles, pas des fichiers entiers.
- Jamais le jeton ni l'e-mail de Julien.
- **Sous-agents** : interdits sans l'accord de Julien (quota). Avant de commencer, propose-lui un plan de lecture : par toi seul, ou avec des sous-agents (combien, quel modèle, quelles parties). Attends son « oui ».
- Ne suppose rien : ce qui n'est pas vérifié est marqué « À vérifier ».

### 3. Méthode : exhaustivité contrôlée
1. **Inventaire d'abord** : liste chaque dossier du dépôt (jusqu'au 3e ou 4e niveau pour `Assets/_Project/`), avec le nombre de fichiers par type. Écris-le dans `memory/technique/jeu-open-source/00-inventaire.md`, avec une colonne « statut » : lu en entier / survolé / ignoré (et pourquoi, ex. « textures, sans intérêt pour le bot »).
2. Lis dossier par dossier et mets le statut à jour **au fur et à mesure**. À la fin, aucune ligne ne doit rester sans statut.
3. Code généré (`autogen/`, `autogen-global/`) : liste complète des tables et des reducers, sans relire chaque fichier.
4. Sauvegarde ton travail souvent (fichiers dans `memory/`) : la session peut être coupée ou résumée.

### 4. Ce qu'il faut comprendre (au minimum)
**Client Unity (`Assets/_Project/`)**
- Démarrage, scènes, connexion : authentification (`ApiServer`), connexion à SpacetimeDB, **abonnements** (quelles requêtes, quelles tables, quel rayon autour du joueur).
- Boucle du jeu : comment l'état du serveur devient ce qui est affiché.
- **Entrées** : toutes les touches et leur rôle (déplacement ZQSD/WASD, caméra, rotation, zoom, interaction, barre d'action 1-9, M, Tab, etc.). Fichiers de configuration des touches.
- **Caméra** : rotation, angles, zoom, recentrage, comment elle suit le joueur. Comment tourner la caméra sans bouger le personnage.
- **Ciblage et sélection** : survol, contour vert (shader, couleurs, épaisseur), choix de la cible, priorités entre objets proches, distance d'interaction, curseurs (hache, pioche…).
- **Récolte** : séquence complète (clic, reducers appelés, durée, endurance, outil requis, barre de progression, fin, butin), et coupe d'arbre en plusieurs coups.
- **Capacités** (Let It Run, Hewing Strikes, Heavy Swings…) : effets, recharge, coût, affichage dans la barre.
- Déplacement : chemin, validation par le serveur, vitesse, obstacles, eau, pente, chariot et véhicules (`deployable`).
- Inventaire, sac, ceinture d'outils, banques, cargaison, artisanat, bâtiments, marché (ordres de vente et d'achat, prix à l'unité ?), colonies (claims), voyageurs et tâches.
- **Interface** (`Scripts/UI`, 1 331 fichiers) : chaque panneau, ce qu'il affiche, d'où viennent les données. HUD, mini-carte, carte (M), barre d'action, bulles, chat, notifications, textes d'erreur.
- **Rendu des ressources** : modèles et matériaux par ressource et par biome, LOD, couleurs, tailles. Tout ce qui aide à reconnaître un arbre ou un filon à l'écran.
- Coordonnées : hexagones, cases, chunks, régions ; conversion monde → écran ; hauteur du terrain.
- Jour/nuit, météo, effets visuels qui gênent la lecture de l'écran.
- Textes et traductions (français présent ?).
- **Données statiques** : sont-elles enfin dans le dépôt (`StaticDataSOs`, JSON, etc.) ? Ça répond à Q-004.

**Serveur (`BitCraftServer/`)**
- Ce qui a changé depuis la copie du 13/11 (les 81 fichiers) et ce que ça implique.
- Les vérifications du serveur qui concernent le bot (déplacement, récolte, cadence, déconnexion automatique).

**Services** (`ApiServer`, `RelayServer`, `WorldMapClient`, `MobMonitorClient`, `BotClient`)
- Rôle de chacun. Pour `BotClient` (bots de test internes) : comment il se connecte et agit, ce qu'il apprend sur le protocole. **Rien à réutiliser contre les serveurs officiels.**

### 5. Confronter au bot
Pour **chaque fonction du bot**, version par version (journaux, décisions D-001 à D-099, `architecture-suite.md`) :
- ce que le code du jeu confirme, contredit ou explique ;
- en particulier les échecs connus : premier coup (contour vert, M, chariot), rotation de la caméra, lecture de la mini-carte, paliers et outils (`tool_desc`), rayon de lecture, marché, capacités, déplacement ;
- les tables ou champs du serveur que le bot ignore encore et qui l'aideraient.

### 6. Livrables (dans `memory/`)
- `memory/technique/jeu-open-source/` : un fichier par grand thème (inventaire, client-architecture, entrées-et-caméra, ciblage-et-récolte, interface, rendu-des-ressources, données-statiques, serveur-changements, services…).
- `memory/technique/jeu-open-source/README.md` : index et **compte rendu** (ce qu'on a appris, en 30 lignes).
- `memory/technique/jeu-open-source/impact-sur-le-bot.md` : le tableau « fonction du bot / ce qu'on fait / ce que dit le code du jeu / proposition », puis une **liste de propositions classées** (gain, difficulté, risque). Aucune n'est appliquée : Julien choisit.
- Nouvelles questions ouvertes `memory/questions-ouvertes/Q-NNN-*.md` si besoin (après `git pull --rebase --autostash`, pour prendre le bon numéro).
- Mettre à jour `memory/technique/analyse-bitcraftpublic.md` (lien vers la nouvelle analyse), `memory/technique/sources.md` et `memory/technique/liens-utilises.md`.

### 7. Fin de session
- Journal dans `memory/journal/`, `resume-global.md` (10 lignes max), index des dossiers modifiés.
- `tools/agent-memoire/verifier-memoire.ps1` : 0 erreur.
- `git status` avant `git add` ; ne commite que tes fichiers (jamais `.claude/`, `website-recipes/`, `memory/site-recettes/`, ni `references/BitCraftPublic-complet/`) ; commit en français, puis push.
- Dernier message à Julien : le compte rendu en mots simples, les 5 propositions les plus utiles, et les questions sans réponse.

---

## Phrase à coller

Lis le fichier `memory/echanges/2026-12-06-prompt-analyse-client.md` et suis le prompt qu'il contient, du début à la fin.

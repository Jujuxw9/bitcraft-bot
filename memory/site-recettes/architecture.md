# Architecture du site des recettes (2026-11-26, à jour v0.1.7 du 28/11)

Explication du fonctionnement, sans lignes de code (D-023). Code : dossier `website-recipes/` du dépôt.

## Les trois morceaux
1. **Le fabricant de données** (`tools/build_data.py`, `tools/recipes_core.py`, Python) :
   - télécharge les tables publiques du jeu (`BitCraftToolBox/BitCraft_GameData`, branche `cereal/cs`) dans `build/raw/<commit>/` ;
   - les transforme en **un seul fichier** `build/data.json` (≈ 3,2 Mo, ≈ 520 Ko compressé) : objets, recettes gardées, recette la plus facile de chaque objet, autres recettes, sources de récolte, « used in », supplies ;
   - récupère les images : d'abord celles déjà téléchargées par le bot, sinon brico.app, sinon bitjita. Rangées dans `build/icons/` (≈ 1 600 images, 53 Mo). Les images introuvables sont notées pour ne pas les redemander.
   - `build/` n'est **pas** suivi par Git (données et images tierces).
2. **Le serveur web** (`serve.py`, Python, bibliothèque standard seulement) : sert la page, le fichier de données (compressé), les images et l'icône de l'onglet (`favicon.svg`, v0.1.6). Refuse tout fichier hors de ces dossiers. En-têtes de sécurité, pas d'indexation par les moteurs de recherche. 20 connexions servies en même temps, les suivantes attendent leur tour (coupées après 10 s). Sur le PC : `http://127.0.0.1:8790`.
   - **Seule entrée de données** (v0.1.4, DS-001) : les demandes « Feedback », vérifiées par `feedback.py` puis ajoutées au fichier `feedback/requests.jsonl` (jamais servi). Détail et sécurité : [demandes.md](demandes.md).
3. **La page** (`public/`, HTML + JavaScript + CSS, sans bibliothèque extérieure) : charge le fichier de données une fois, puis tout se passe dans le navigateur (recherche instantanée, calculs). Textes en anglais (D-077).

## Comment est choisie la recette la plus facile (D-077)
- Chaque objet reçoit un **coût** = nombre de matières premières pour en fabriquer un. Le calcul est refait jusqu'à ce que plus rien ne bouge ; une boucle de recettes ne peut jamais baisser un coût.
- Coût d'une matière récoltée = 1 ÷ sa meilleure chance d'obtention ; ×50 si la seule source est rare (ruines, épaves, coffres, quêtes…). Objet acheté à un voyageur (« Trade Good », ex. Metalworking Flux de Rumbagh) ou gibier : 1. Objet sans recette ni récolte (butin, événement) : 1 000.
- Recettes écartées d'office : recyclage (Salvage), amélioration (Recraft), mise en paquet (Package / Unpack).
- Les objets « … Output » du jeu (ex. « Ferralith Ingot Output ») s'ouvrent en leur résultat le plus probable (95 % : un lingot).
- À égalité : la machine de plus bas tier, puis le moins d'ingrédients.
- Les variantes de rareté d'un objet (5 « Emarium Axe ») sont regroupées en un seul objet.

## Ce que calcule la page
- **Arbre** : chaque case = un objet, la quantité, les stacks, la machine, le métier, le nombre de fabrications. Une case cochée grise toute sa branche. Un nombre « have » réduit la branche. Zoom (molette, boutons), déplacement (glisser), « Fit », branches repliables.
- **Still needed** et **Craft order** : totaux **mis en commun** sur tout l'arbre (un même objet demandé par deux branches est fabriqué en une fois, sans double arrondi).
- **Stacks** : 6 000 ÷ volume de l'objet (case d'inventaire du joueur, code serveur `player_create.rs`) ; 1 cargo par case. Confirmé par Julien le 2026-11-26 (planches : 10 par case).
- **Where to get it** : ressources qui donnent l'objet (outil, niveau du métier, chance par action, ou « when fully harvested » pour un arbre abattu), puis un lien vers la carte de bitjita.
- Coches, nombres, quantité, recette choisie, vue : gardés **dans le navigateur** (pas de compte).
- **Copy** (v0.1.2) : « Still needed » en texte (une ligne par matière, tier, stacks), copié pour Discord ; si le navigateur refuse, le texte s'affiche déjà sélectionné.
- **Lien à partager** (v0.1.3) : l'adresse de la page porte l'objet, la quantité et la recette choisie (seulement si ce n'est pas la plus facile) ; mise à jour à chaque changement ; bouton « Share link ». Une adresse abîmée est ignorée, la quantité est bornée (1 à 100 000).
- **Craft order par machine** (v0.1.5) : les étapes sont regroupées par machine (nom + tier ; « By hand » sans machine). On choisit d'abord une machine qu'on peut terminer d'un coup, sinon celle qui a le plus d'étapes possibles. Un objet ne passe jamais avant ses ingrédients ; les boucles du jeu (graine ← plante ← graine) sont ignorées comme dans l'arbre. Bascule « By machine / Step by step ». Chaque machine a son image (champ `ic` de la machine dans les recettes, téléchargée avec les images des objets).
- **Projet** (v0.1.6) : gardé dans le navigateur (`rr:project` : objets et quantités, choix de recettes, coches, « have »). Les arbres des objets sont mis sous une **racine virtuelle** « My project » : les mêmes calculs (totaux mis en commun, ordre par machine, progression) marchent pour un objet ou pour tout le projet. Coches et « have » sont rangés par chemin « objet/… », donc propres à chaque objet du projet ; retirer un objet les efface.
- **Récents** (v0.1.7) : `rr:recent` dans le navigateur (12 objets au plus, le dernier en tête, sans doublon) ; ajouté à chaque ouverture d'une page d'objet ; rien n'est envoyé au serveur.
- **Fluidité** (v0.1.8) : l'ordre par machine précalcule la machine de chaque étape et le score de chaque machine (un seul passage suffit, les ingrédients étant toujours plus tôt dans l'ordre) ; la recherche note chaque mot différent une seule fois ; les nombres utilisent un format préparé une fois (`fmtNum`) ; le CSS `content-visibility` ne fait dessiner que les cases visibles de l'arbre et de la liste. Chaque dessin reconstruit toujours toute la page de l'objet (simple et sûr) : sur le plus gros objet (1 861 cases), une coche prend environ 0,3 s en arbre et 0,6 s en liste sur le PC, contre 1,5 s et 1,2 s avant.
- **Still needed par métier** (v0.1.9) : `jobOf` prend la première source qui a un métier (sinon la première) : métier + outil + tier de l'outil ; sans source : Hunting (chasse), Bought (marchand), Other. `groupNeeded` range les matières dans un ordre fixe (Forestry, Mining, Foraging, Fishing, Hunting, Scholar…, Bought, Other) et garde l'outil du tier le plus haut. Bascule « By profession / All » (`rr:need-view`) ; le texte copié suit la bascule.
- **Comparer les recettes** (v0.1.10) : `compareRecipes` refait l'arbre et les totaux mis en commun pour chaque recette proposée (12 au plus, les mêmes que la liste), sans coches ni « have », en gardant les autres choix de recette de l'arbre ; rend unités, sortes, cases, fabrications et marque la (ou les) moins chère(s). Tableau ouvert par « Compare recipes », redessiné avec la page.
- **Vue « Grouped » du projet** (v0.1.11) : troisième bouton à côté de Tree / List, page Projet seulement. `groupedRows` donne chaque objet une seule fois, toutes les branches additionnées (mêmes totaux que « Still needed » et « Craft order ») : d'abord « To craft » (des objets finaux vers les intermédiaires), puis « Raw materials ». La coche et « have » de cette vue valent pour l'objet entier : gardés dans `checkedKey` et `ownedKey` du projet. La coche vaut partout où l'objet apparaît dans l'arbre ; le nombre « have » est réparti sur les branches dans l'ordre de l'arbre. Tree et List les montrent donc aussi ; décocher l'objet dans l'arbre retire la coche de l'objet entier. Reset et « Clear project » les effacent.
- **Cache** (v0.1.8) : le serveur envoie une étiquette (`ETag`) et la date de modification de chaque fichier ; un navigateur qui revient reçoit « 304, rien n'a changé » (Chrome se sert de la date). Les mises à jour arrivent quand même tout de suite (« no-cache » : le navigateur redemande à chaque visite). Images : gardées une semaine.
- **Feedback** (v0.1.4) : page Bug / Idea, message (2 000 caractères), pseudo facultatif, texte seulement. Le site n'affiche jamais de HTML venant des données.

## Tests
- `node --test website-recipes/tests/test_calc.mjs` : 45 tests (arbre, coches, « have », totaux mis en commun, ordre de fabrication, autre recette, boucles, stacks, recherche, cas réels de Julien, texte copié, lien à partager, regroupement par machine dont un contrôle sur 474 objets réels, projet à plusieurs objets, image des machines, récents, format des nombres, vitesse de l'ordre par machine et de la recherche sur les vraies données, rangement par métier, comparaison des recettes, vue « Grouped » du projet).
- `py -3 -B -m unittest discover -s website-recipes/tests -p "test_*.py"` : 36 tests (règles de D-077 sur des tables inventées, cas réels ; `test_feedback.py` : 21 tests de sécurité des demandes et du serveur, dont le « 304 »).

## Sur le serveur Unraid (étape 4, voir [mise-en-ligne.md](mise-en-ligne.md))
- `container.py` : lanceur du conteneur (image officielle python:3.13-slim) : droits root abandonnés, données fabriquées au premier démarrage puis vérifiées chaque nuit à 5 h, relance seule après un déploiement (repère `.redemarrer`).
- `tools/deploy.py` : copie depuis le PC par le partage réseau, sauvegarde de l'ancienne version, attente de `/version.txt`, retour arrière. Adresses dans `deploy.local.json` (ignoré par Git).
- Version du site : fichier `VERSION` (0.1.11), affichée par `/version.txt`.
- `tools/demandes.py` : lit les demandes sur le serveur par le partage réseau, ne montre que les nouvelles (`--vu` : tout marquer lu).

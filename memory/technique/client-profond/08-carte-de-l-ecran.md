# Fiche 8 : carte de l'écran

Nuit du 11 au 12/12/2026, ligne 8 du [plan](../../archive/taches-planifiees/2026-12-11/plan.md). Deux sources : le code de l'interface (`references/BitCraftPublic-complet/`, instantané du 04/12) et les captures du bot en thème sombre, du 24/11 au 11/12 (234 images mesurées, aucune ajoutée).

Abréviations, sous `Assets/_Project/Scripts/UI/` : `V/` = `Main/Views/`, `G/` = `Main/Game/`, `GV` = `Styles/global-variables.uss`. `GI` = `GameSystems/Initialization/GameInitializer.cs`.

Toutes les positions sont en pixels, pour 1920 × 1080, échelle 1, depuis le coin haut gauche. « Mesuré » = lu sur une capture. « Code » = calculé (valeur du code ÷ 2).

> **Complément du 12/12 (v0.5.0)**, mesuré sur 340 captures :
> - sept groupes de pixels toujours blancs prouvent le HUD (100 % sur toutes les vues de jeu ; 18 % au plus ailleurs pour les quatre du centre) ;
> - sous le voile, ces pixels valent 115 à 136 : le voile se reconnaît ainsi sans calcul de couleurs ;
> - le voile de mort a bien des captures réelles (25/11 23:51, 26/11 20:33, 28/11 16:14, 29/11 12:50, 09/12 20:14) ;
> - le même voile sert aux questions « oui / non » (téléportation, ranger le véhicule, annuler une fabrication) ;
> - page de la barre : quatre points en x 1315, y 996, 1008, 1020, 1031 ; celui de la page est blanc.

## 1. Résumé

1. Le HUD est **fixe au pixel près** : mêmes positions sur toutes les captures comparées. Les fenêtres, elles, bougent.
2. Les couleurs du thème sombre sont connues exactement. Fond des fenêtres : `#2E2B3B`.
3. **Défaut important du bot : un écran « inconnu » ne bloque pas les actions, et il coupe en même temps la détection des fenêtres.** Une fenêtre posée sur les coordonnées laisse donc le bot agir.
4. Le jeu mélange les couleurs en **espace linéaire**. Le bot calcule le voile de mort autrement : sur 49 vues de jeu réelles, son test n'aurait reconnu le voile que 9 fois.
5. Chaque fenêtre a un cadre de 4 px d'une couleur exacte : gris `#828286`, ou **jaune `#BA9B17`** pour les deux inventaires actifs. Chercher ce cadre a trouvé des fenêtres dans 26 images, toujours avec une largeur officielle.
6. Le bot actuel manque la fenêtre du chariot 9 fois sur 10, coupe le sac en deux et colle ensemble deux fenêtres voisines.
7. Sept états ne sont pas reconnus : construction, intérieur, dialogue, reconnexion, file d'attente, mode arrière-plan, menu du clic droit.
8. Une capture du 29/11 montre banque et chariot en jaune, sac en gris. Les inventaires actifs peuvent donc exclure le sac : le bot doit lire la couleur des cadres avant tout transfert (fiche 7).
9. La case 10 de la barre (touche « 0 ») contient maintenant la **chèvre**. Le bot n'interdit que les cases 11 et 12.

## 2. Ce que fait le jeu

### 2.1 Échelle et couleurs

- Grille de référence 3840 × 2160, échelle selon la hauteur (`Config/BitCraft.asset`) : **1 px = 2 unités**.
- Marge générale du HUD : 16 px (`V/HUD/HUD.cs`, classe `m-3`).
- Le thème sombre remplace les couleurs des éléments marqués `themed` (`Styles/tint-color.uss`) :

| Rôle | Clair | Sombre |
|---|---|---|
| Fond de fenêtre | `#E9DFC4` | **`#2E2B3B`** |
| Texte | `#15567E` | **`#E9DFC4`** |
| Cadre normal | — | **`#828286`** (blanc à 20 % sur le fond) |
| Cadre d'un inventaire actif | — | **`#BA9B17`** (jaune `#CCAA00` à 80 %) |
| Panneaux du HUD | blanc à 60 % | `#1D1B22` à 95 % |

- Le HUD non thémé ne change pas : texte blanc avec ombre, vie `#12B64A`, endurance `#CCAA00`, rouge `#CC2951`.
- **Mélange linéaire** : `m_ActiveColorSpace: 1` (`ProjectSettings/ProjectSettings.asset:50`). Pour une couche d'opacité *a* : `résultat = S(a × L(dessus) + (1 − a) × L(dessous))`, avec L = passage sRGB → linéaire et S = l'inverse. Contrôle : la formule donne `#828185` et `#BA9B17` ; les captures montrent `#828286` et `#BA9B17`. Un mélange simple donnerait 88 au lieu de 130 pour le gris.
- Opacité des fenêtres : réglage « Windows Opacity », 1 par défaut. Sur les captures de Julien le fond est opaque. Un autre réglage casserait toute détection par couleur.
- Polices : titres en Josefin Sans (H3 = 26 px, H5 = 14 px), textes en Lexend (14 px), chat en Noto Sans.

### 2.2 HUD fixe (mesuré)

| Élément | Position | Détail |
|---|---|---|
| Portrait de la cible | x 641-721, y 17-100 | pastille de niveau en haut à gauche |
| Panneau de la cible | x 722-1279, y 16-101 | fond `#262430`, liseré `#3C394A` en y 20-23 et 94-97 |
| Nom / info de la cible | y ≈ 33, depuis x 749 / jusqu'à x 1248 | « Russala », « Tier 3 - Mushroom » |
| Santé de la cible | y 50-67, x 749-1248 | vert, texte centré « 968/1500 » |
| Outil / niveau requis | y ≈ 82, à gauche / à droite | coche verte ou croix rouge |
| Jauge de métier | x 1534-1551, y 25-246 | icône vers y 275, niveau vers y 305 |
| Heure | centre (1753, 22) | **heure du PC**, pas celle du jeu (`V/Minimap/Clock.cs`) |
| Boutons de la mini-carte | x 1603-1667 et 1840-1904, y 16-80 | téléportation rapide, bordures, étiquettes, carte, +, − |
| Mini-carte | centre (1753, 167), rayon ≈ 118 | bord gris `#6F7178` |
| Vent / jour et nuit | centres (1633, 288) / (1874, 288) | le second affiche le temps restant (« 2h », « 30m ») |
| Coordonnées, biome, région | centrés x 1753, y 313, 340, 367 | « N 9367, E 6852 », « PINE WOODS », « KELDAN (R18) » |
| Suivi (quête, piste) | x 1603-1904, dès y 398 | fond `#1D1B22` presque opaque |
| Objets gagnés | x 16-405, par lignes de 47 px | dernière ligne y 474-521 ; la pile monte ; 3 s, 5 lignes au plus |
| Chat | x 16-597, bas vers y 973 | dépend de la taille choisie par le joueur |
| Action en cours | x 710-1210, y 819-867 | 500 px : nom, verbe, barre bleue, puissance, durée du coup |
| Bonus / malus | centres y 912, texte y 880 | verts vers la gauche depuis x 899, rouges vers la droite depuis x 1021 |
| Portrait du joueur | centre (960, 932) | **en combat : losange rouge et épées** sous le portrait |
| Faim | y 943, x 638-917 | se vide par la **gauche** ; rouge à 20 % ou moins |
| Énergie de téléportation | y 943, x 1002-1283 | se vide par la droite |
| Vie / endurance | y ≈ 964, x 637-907 / 1012-1282 | texte centré en x 772 / 1147 |
| Barre d'action | case *i* (1 à 12) : x = 615 + 52 × (*i* − 1), largeur 46, y 984-1044 | touches écrites en y 1060 |
| Cadenas, flèches | centres (1253, 1014), (1290, 998), (1290, 1030) | point blanc de page vers (1315, 996) = barre 1 |
| Boutons du bas | y 1026-1062, 36 px de large | gauche : x 18, 66, 124, 172, 230, 278 ; droite : x 1424, 1472, 1520, 1568, 1616, 1664, 1712, 1770, 1818, 1866 |

Les six boutons de gauche : chat, social, colonie, construire, recherche de marché, nouvelles (le bouton d'empire apparaît selon le joueur). À droite : capacités, personnage, sac, Vault, tâches, quêtes, succès, Compendium, Hexite, options.

Cases de la barre sur la capture du 11/12 : « 0 » = chèvre, « - » = chariot, « = » = radeau. Le 29/11 au matin, « 0 » était encore une capacité. **Le contenu change : le lire sur le serveur**, jamais le supposer. Une case en recharge est assombrie et affiche son temps (« 2m »).

### 2.3 Ce qui apparaît puis disparaît

| Élément | Position (code) | Durée | Cache quoi |
|---|---|---|---|
| Bandeau d'erreur | centré, y 241, 722 × 163 | 3 s ; les anciens remontent de 50 px | la vue du monde |
| Montée de niveau, succès | centré, haut de l'écran, 500 × 280 | 5 s | **la cible** |
| Entrée dans un lieu | centré, dès y 116 | quelques secondes | vue du monde |
| Demande d'échange | en haut à gauche, x 16, y 36, 441 px de large | jusqu'à la réponse | le coin gauche (sac) |
| Nouvelle recette, ordre de marché | gauche, vers y 526-592 | 3 s chacun | vue du monde |
| Perte de connexion | icône 80 × 80 au centre, clignotante | dès 10 s de coupure | le personnage |

Source : `V/Notifications/notifications.uss` et fichiers voisins ; `G/ReconnectWarning.cs`.

Un message de chat reste affiché 90 s, sur un fond `#1D1B22` à 30 % (`V/Chat/MessagesScrollView.cs:12`). Chat ouvert : 90 % (valeurs par défaut du jeu). Les textes d'expérience et les dégâts flottent près du personnage.

### 2.4 Fenêtres

Construction d'une fenêtre (`G/Modal/Modal.cs`, `modal.uss`), vérifiée au pixel sur le sac du 11/12. X, Y = coin haut gauche, L = largeur :

- bord du fond : x = X à X + L − 1 ;
- **cadre de 4 px** : X + 4 à X + 7 à gauche, X + L − 8 à X + L − 5 à droite. Entre le cadre et les bords, 4 px de fond ;
- bandeau bleu de 70 px (84 avec sous-titre), titre centré en Y + 37 ;
- croix : losange bleu `#15567E`, croix crème. **Centre = (X + L − 6, Y + 4)** : sac (11, 50) → croix (319, 54) ; chariot (1522, 406) → croix (1884, 411) ;
- fenêtre cochée « désactivée » (chariot à plus de 10 petites cases, soit 3,3 du HUD) : boutons « SORT » et « TRANSFER » gris au lieu de crème. Vu le 29/11 à 11:57.

Largeurs : 314, 368, 476, 584, 692, 908, 1124, 1340. Titres (anglais, toujours en majuscules à l'écran) :

| Largeur | Fenêtres |
|---|---|
| 314 | INVENTORY |
| 368 | CART (I), menu Options, GOAT (I) |
| 476 | TRADE OFFER, PROJECT SITE, RENTAL TERMINAL, WELCOME |
| 584 | Abilities, Social, VAULT, WAYSTONE, PLAYER HOUSING, conseils du tutoriel |
| 692 | boutique, tour de guet |
| 908 | BANK, CHARACTER, colonie, TRADE FINDER, tâches, SETTINGS |
| 1124 | établi (nom du bâtiment), MARKETPLACE, COMPENDIUM, succès, empire |
| 1340 | QUEST LOG, News |

- Position mémorisée par fenêtre. Les coffres sans clé s'ouvrent décalés de 50 à 250 px, en tournant (`G/Modal/InteriorModal.cs:21`).
- Grande carte, construction ou dialogue : les fenêtres sont cachées, pas fermées (`Main/App.cs`, `hideAllWindows`).
- Une fenêtre peut sortir de l'écran : le cadre droit manque alors (« CHARACTER » du 11/12).

**Cases du sac et du chariot en thème sombre** : les décalages de la fiche [07](07-inventaires-banque-batiments.md), 2.10 restent justes (contrôle : case 1 du sac en (60, 254) pour X, Y = (11, 50)). Case vide : dégradé `#33303F` en haut → `#605F66` en bas, contour `#646269`. Boutons crème `#E9DFC4`.

**Quels inventaires sont actifs ?** (question 1 de la fiche 7)
- Sac + chariot, sans banque : les deux en jaune (11/12 à 22:09, 08/12 à 19:24).
- Banque + sac + chariot, 29/11 à 15:24 : **banque et chariot en jaune, sac en gris**. Les bulles montrent un gain de 27 minerais et 70 troncs dans le chariot : Julien venait de déplacer des objets. Cela ne dit pas l'état juste après l'ouverture, mais prouve que le cas existe et que la couleur se lit bien.

### 2.5 États de l'écran

| État | Signe sûr | Reconnu par le bot ? |
|---|---|---|
| En jeu | coordonnées + barres de vie et d'endurance | oui |
| Accueil | « PRESS ANY BUTTON TO START » | oui, mais trop large (voir 3) |
| Connexion | « ENTER BITCRAFT », « LOG OUT » | oui |
| File d'attente | « SERVER IS FULL », « POSITION IN QUEUE » | **non** |
| Chargement | « LOADING » vers (228, 898) ; messages « Connecting... », « Initializing player... » | oui |
| Reconnexion | après 10 s : icône au centre ; après **180 s** : écran plein « Reconnecting... », bouton « Disconnect » (`GI:86-87`) | **non** |
| Grande carte | gris `#2D2D2D` et `#262626`, croix crème en (1874, 46), barre x 589-1331, y 996-1048, « MAP OPTIONS » à droite | oui si coordonnées lues |
| Construction | panneau sombre y 0-223 sur toute la largeur, barre du bas x 611-1313, y 1012-1064 (« End Construction ») ; **ni coordonnées, ni vie, ni barre d'action** | **non** |
| Intérieur | boussole blanche à la place de la mini-carte, petites coordonnées (« N 3, E 1 ») | **non** |
| Dialogue | boîte 900 × 200 en bas, barres de vie cachées, plein écran cliquable | **non** |
| Chat ouvert | cadre blanc de la saisie | oui |
| Mort | voile + « KNOCKED OUT », « Go Home », « Get Up » | mal (voir 3) |
| Compte ailleurs | voile + « LOGGED IN ELSEWHERE », « Logout » | mal |
| Arrière-plan | « BACKGROUND MODE ACTIVE », « Return to game » | **non** |
| Autre voile | « FAILED TO CONNECT », « APP UPDATE », « SET QUICK TELEPORT », « PLAYER NOTIFICATION »… | mal |

Le panneau du voile fait 500 px de large, au centre. Son texte est posé **au-dessus** du voile : il reste crème et lisible.

### 2.6 Couleurs sous le voile

Voile `#1D1B22` à 80 %, avec le mélange linéaire de 2.1 :

| Couleur d'origine | Sous le voile (rouge) | Limite du bot |
|---|---|---|
| noir | 25 | 21 |
| gris 64 | 39 | 76 |
| gris 128 | 65 | 76 |
| gris 192 | **95** | 76 |
| blanc | **126** | 76 |

Tout ce qui dépasse un gris d'environ 150 sort de la plage du bot. Simulation sur 49 vues de jeu réelles : 9 auraient atteint ses 95 %. Bornes justes, par canal : **23 à 128 pour le rouge, 21 à 128 pour le vert, 28 à 129 pour le bleu**.

Ces bornes plus larges acceptent aussi plus de scènes sombres. Le voile ne doit donc jamais se reconnaître par la couleur seule, mais par **les trois ensemble** : barres de vie et d'endurance assombries (pixels connus, à couleur connue), panneau central de 500 px, mot lu.

## 3. Ce que le bot fait, ce qu'il devrait faire

| Sujet | Aujourd'hui | À faire |
|---|---|---|
| **Écran inconnu** | n'empêche pas d'agir (`MainWindow.Actions.cs`, `ScreenNotReady`) ; en plus `ClearView` efface fenêtres et chat (`MainWindow.Screen.cs`) | **bloquer** tant que « en jeu » n'est pas prouvé ; chercher les fenêtres dans tous les cas |
| Preuve « en jeu » | texte des coordonnées, puis goutte bleue | ajouter les signes fixes : bords des barres de vie et d'endurance, cases de la barre d'action. Sans lecture de texte, en moins d'une milliseconde |
| Voile | bornes calculées sans le mélange linéaire (`ScreenVeil.cs`) | bornes et méthode de 2.6 ; la mort reste lue d'abord sur le serveur |
| Fenêtres sombres | taches de fond par carrés de 24 px (`GameWindows.cs`) : chariot vu 1 fois sur 10, sac coupé en « INVENTORY » et « SORT TRANSFER », échange et personnage collés | chercher les **lignes verticales de 4 px** `#828286` ou `#BA9B17` bordées de fond, puis une largeur officielle |
| Inventaire actif | pas lu | couleur du cadre : gris ou jaune |
| Croix | pas calculée | (X + L − 6, Y + 4) |
| « Accueil » | mot « to start » : le journal de quêtes a été pris pour l'accueil le 29/11 à 12:38 | exiger « press any button », et aucune barre de vie |
| Intérieur | coordonnées à 1 chiffre refusées (3 chiffres exigés) | état « intérieur », lu aussi sur le serveur (`mobile_entity_state.dimension` ≠ 1 ; le personnage n'est pas dans `location_state`) |
| Construction, dialogue, file, reconnexion, arrière-plan | inconnus | un état nommé pour chacun, tous bloquants |
| Touches interdites | « - », « = », V, B | ajouter toute case contenant un déployable, d'après `action_bar_state` ; aujourd'hui « 0 » = chèvre |
| Mélange de couleurs | simple | une seule fonction linéaire pour tous les calculs |
| Captures d'« écran inconnu » | certaines montrent une autre fenêtre de Julien posée sur le jeu (11/12 à 21:49 et 22:11) | ne garder et ne lire que si le HUD fixe est présent ; rien écrire du texte sinon |

Essai de la méthode des lignes, hors du bot, sur les 234 captures : 26 images avec au moins une fenêtre. Les 10 fenêtres de chariot et les 2 de chèvre sont toutes trouvées ; la méthode du bot, refaite à l'identique, n'en voit qu'une. Aucune ligne trouvée hors d'une fenêtre. Une fenêtre en partie hors écran ou cachée par une autre n'a qu'un seul bord visible : une ligne seule doit déjà bloquer l'action.

Le panneau de la cible est bien lu : les quatre points du bot (`HudLayout.cs`) ont exactement leurs couleurs sur les captures des 9 et 11/12.

## 4. Données à lire, et ce que l'écran doit confirmer

| Question | Serveur | Écran |
|---|---|---|
| Vie, endurance, faim, bonus, niveau, coordonnées | `health_state`, `stamina_state`, `satiation_state`, `active_buff_state`, `experience_state`, `mobile_entity_state` | rien à lire |
| Contenu de la barre | `action_bar_state`, `ability_state` | page affichée (point blanc) |
| Mort, combat | `health_state`, `player_action_state`, `threat_state` | voile, losange rouge |
| Intérieur | `mobile_entity_state.dimension` | boussole |
| File d'attente | `player_queue_state` | « POSITION IN QUEUE » |
| **Fenêtre ouverte, chat, carte, construction, dialogue, menu** | **rien** | **seule source** |

Conclusion pour l'architecture : l'écran ne sert qu'à deux choses, dire si l'on peut agir, et confirmer l'objet survolé.

## 5. À vérifier

1. Voile de mort : aucune capture réelle. Les bornes de 2.6 sont calculées, pas observées.
2. Bandeau d'erreur, montée de niveau, dialogue : positions du code, pas mesurées en thème sombre.
3. Couleur des cadres juste après l'ouverture de la banque, chariot à côté, sans rien toucher.
4. Menu du clic droit : fond, taille et fermeture non mesurés.
5. Cadre quand la fenêtre est cachée en partie par une autre.

## Questions pour Julien

1. La case 10 (touche « 0 ») contient-elle toujours la chèvre ? Faut-il l'interdire au bot comme les cases 11 et 12 (recommandé : oui) ?
2. D'accord pour que le bot n'agisse plus du tout quand il ne reconnaît pas l'écran (recommandé : oui) ? Il s'arrêtera plus souvent, mais ne cliquera plus à l'aveugle.

Aucune faille notée sur ce sujet.

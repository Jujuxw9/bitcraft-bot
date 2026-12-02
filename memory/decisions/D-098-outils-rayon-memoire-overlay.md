# D-098 — La ceinture d'outils décide, rayon de 40 cases, mémoire de 30 jours, overlay à 4 pages (v0.4.44)

- **Statut** : Validée
- **Date** : 2026-12-02
- **Validée par** : Julien (message du 02/12 au soir, pendant ses essais de la v0.4.43)

## Contexte
Julien : « tout part de l'inventaire ». Une pioche T2 récolte T1 à T3, pas T4 : inutile de chercher ou de montrer le reste. Il veut voir plus loin (rayon 30 → 40 cases), garder les ressources vues « même si ça prend 3-4 Go », et un overlay plus utile : le Journal est illisible (texte coupé par « … »), Système est toujours vide, État et Inventaire ne lui servent pas. Il veut aussi une couleur par palier.

Journal de la v0.4.43 (02/12, 18 h 55 et 19 h 04) :
- l'arbre visé était derrière la caméra (140° et 91°), et 110 points ont été survolés pendant 2 min 42 s ;
- les 4 contours vus ont été refusés à cause des 772 fougères et lichens autour : il y en avait dans toutes les directions ;
- les boîtes faisaient jusqu'à 795 × 327 px, parce que les pixels verts déjà là avant le survol étaient comptés.

## Décision
1. **Outils** : règle du serveur (`static_data/tool.rs`) : il faut un outil du bon type, de niveau au moins égal à celui de la recette d'extraction.
   - Données du jeu (`tool_desc`, téléchargée) : une hache en Pyrelite, objet de palier 2, est un outil de **niveau 3**. Elle coupe donc le bois T1 à T3, ce qui confirme les exemples de Julien.
   - La carte (points et compteurs des pastilles) ne montre que ce que la ceinture permet de récolter.
   - Dans l'overlay, F6 ne propose pas de palier plus haut que celui de la hache.
   - Outils pas encore lus : rien n'est caché.
2. **Rayon lu** : 90 → 120 petites cases, soit **40 cases**. RAM du bot à surveiller : alerte à 1 031 Mo au démarrage le 02/12.
3. **Mémoire des ressources** : gardées **30 jours** au lieu de 72 h, jusqu'à 2 millions de ressources. Elle existait déjà depuis la v0.4.27 : 27 559 ressources le 02/12, 4 Mo.
4. **Overlay** :
   - 4 pages : **Tâches, Réglages, Journal, Système** (État et Inventaire retirés) ;
   - les lignes d'information passent à la ligne au lieu d'être coupées ;
   - Système est rempli : version, serveur, rayon, ressources gardées, outils, CPU et RAM ;
   - Tâches montre le palier à droite, dans sa couleur.
5. **Couleur par palier** : celles du site des recettes (`style.css`), dans l'overlay et sur les pastilles de la carte. **À vérifier** : sont-ce exactement celles du jeu ?
6. **Bulles de notification** (Julien : « j'adore », mais elles gênent toujours au même endroit et sont difficiles à lire) :
   - plus petites, à droite, juste sous la mini-carte et le nom de la région (« KELDAN (R18) ») ;
   - si le menu est à droite, elles vont en haut à gauche ;
   - chaque bulle a une barre de couleur, un titre court en gras et le détail dessous en plus petit, coupé proprement ;
   - la phrase entière reste dans la page Journal.
7. **Premier coup** :
   - la souris ne va que dans la direction des arbres acceptés devant la caméra (60 points au plus, jamais du côté du chariot) ;
   - aucun arbre devant la caméra : pas de M ;
   - les autres ressources ne sont plus des concurrentes ;
   - la boîte du contour est calculée par différence avec l'image prise avant le survol ;
   - arrêt au premier contour sûr.

## Alternatives écartées
- Filtrer les ressources dès la requête au serveur (par numéro de ressource) : il faudrait une condition sur des centaines de numéros, et le refus de la requête n'est pas testé. Pour l'instant, le bot reçoit tout puis filtre l'affichage et les cibles.
- Analyse d'image pour trouver les arbres (Julien, « 3 positions de caméra ») : le serveur donne déjà leur direction. La rotation de la caméra par le bot reste à régler (**question à Julien**).

## Conséquences
- Fichiers : `GameData/HarvestReach.cs`, `App/MainWindow.Reach.cs`, `OutlinePick.TreePoints`, `OutlinePick.Box(frame, baseline)`.
- Fichiers retirés : `Core/Overlay/OverlayInfo.cs` et ses tests.
- Ancienne règle remplacée : D-073 (« tiers d'une seule couleur ») pour les pastilles de la carte.
- Tests : `V0444Tests`.

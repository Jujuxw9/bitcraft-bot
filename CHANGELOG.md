# Historique des versions

Une ligne par version, du plus récent au plus ancien. Le détail de chaque version est dans le message de son commit, et les décisions citées (D-NNN) dans [memory/decisions/](memory/decisions/README.md).

Tags GitHub (`.exe` publié dans les Releases) : `v0.3.17` et `v0.4.21` seulement. Les autres versions sont fabriquées sur le PC (`tools/publier-version.ps1`).

## En préparation (`claude/cycle-complet`, pas encore dans `main`, jamais essayé en jeu)

- **v0.5.34** (2026-12-27) : après l'essai du 27/12 à 0h05 (chariot et chèvre en va-et-vient, puis 20 petits clics devant une falaise, 0 arbre). **Arbres choisis un par un** : onglet NUIT, « Choisir mes arbres », puis « Couper ces arbres » : le bot va au premier, le coupe jusqu'au bout, passe au suivant, dépose au stash quand il n'y a plus de place et à la fin. **Trajets** : chemin calculé sur le relief connu, puis le point le plus loin que le jeu atteint seul en un clic sur la grande carte (vrai relief de l'essai : 5 clics au lieu de 20) ; délai selon la vraie longueur du chemin ; une marche courte réussie n'est plus prise pour un obstacle. **Départ** : chèvre, s'écarter d'elle (vérifié), chariot, Maj+B, sans va-et-vient (#138). **Carte Nuit** : tous les arbres sont relus en direct à l'ouverture de l'onglet ; coordonnées du jeu et date de lecture au survol (#139). Pas vu en jeu
- **v0.5.33** (2026-12-26) : 40 gestes par minute pendant une fuite au lieu de 20 (choix de Julien, D-145) ; 20 le reste du temps, repas et capacités compris (#137) ; attente de la limite portée de 30 à 60 s pour les gestes de trajet et de dépôt. Pas vu en jeu.
- **v0.5.32** (2026-12-26) : après l'essai du 26/12 à 21h41 et 21h48 (fuite en rond devant un Alpha Jakyl au repos, 0 arbre). Fuite : chemin à pied le plus court vers une case sûre face à un ennemi au repos, clic sans survol ; tronçons de 3 à 6 cases par clic au sol avant la grande carte ; un pas pour se tourner ne marque plus de case bloquée ; un tour de zoom de carte en moins (#136). Ennemis : le relief dit s'ils peuvent venir jusqu'au joueur (#134) et, sur la carte de l'onglet NUIT, seules les cases où ils peuvent venir sont teintées en rouge (#135). Onglet NUIT : carte fluide peinte hors du fil de l'interface, bouton « Lancer dans ces cases », paliers aux couleurs du jeu (T1 gris, T3 vert, T4 bleu), raison écrite sur une case choisie dont l'arbre ne sera pas coupé (#133). Souris immobile sur l'interface du jeu : écartée sans clic, et toute attente de plus de 3 s avant un geste est dite (#132). Rien vu en jeu
- **v0.5.31** (2026-12-26) : après l'essai du 26/12 vers 21 h (deux F3 sans aucun geste) : bulle « Open Map » de la mini-carte plus prise pour une fenêtre posée sur le jeu ; raison écrite au journal et sur l'overlay quand le bot attend l'écran plus de 3 s ; carte de l'onglet Nuit ouverte sur le stash au lieu d'être noire
- **v0.5.30** (2026-12-26) : attente à l'abri après une fuite arrêtée après 20 s de panne du serveur au lieu de 15 min sans yeux sur une image figée (#128) ; grande série 444/540 (437 en v0.5.29, mêmes graines)
- **v0.5.29** (2026-12-25) : Plantation relue avant chaque coup et chaque relance, arbre écarté pour la nuit sans compter d'échec (#121) ; plan B qui garde les arbres écartés pour la nuit (#122) ; jeu planté relancé par Steam 6 fois étalées sur 1 h (0, 5, 10, 20, 35, 60 min) au lieu de 3 en 10 min (#125, D-144) ; simulateur : cases de l'onglet Nuit et point de reprise comme la fenêtre (#123), premier coup bloquant et touche 0 refusée (éteints), vrai dépôt dans la grande série (#124), repas automatique de la fenêtre (#125)
- **v0.5.28** (2026-12-25) : Coupe arrêtée après une reprise ratée relancée en 20 s (5 s après une relance ratée) au lieu de 45 s, 6 relances au plus avec replacement toutes les deux, compte des relances corrigé (#119) ; chariot trop loin de l'arbre mais pas plein ramené au lieu de partir déposer (#118) ; détour autour du chariot caché par la végétation, après deux places pas atteintes (#115) ; contours pas vus et faim pendant une attente (#114) ; mort ou seconde panne pendant l'attente d'une relance (#113) ; étape ratée gardée avec l'état et l'image (#112) ; essai court : 2 pauses de 5 min (#116) ; simulateur comparé au vrai jeu : endurance, vitesses, famine, repousse (#117)
- **v0.5.27** (2026-12-24) : Grande carte : un seul responsable de la touche, jamais une seconde touche sans voir l'effet de la première, carte ouverte en retard par le bot refermée, une seule touche à l'aveugle (#110, défaut 1 de la v0.5.26) ; jeu planté pendant un trajet reconnu dans la seconde et relancé par Steam sans pause (#109) ; voisin frappé par erreur sur une pente laissé, retour à l'arbre choisi (#109)
- **v0.5.26** (2026-12-24) : **Essai court d'un tour** (case de l'onglet Nuit, bilan de 11 gestes, #106) ; reprise de la coupe après l'endurance, le bot vise l'arbre lui-même (#93) ; départ annulé s'il n'y a pas 8 h de nourriture dans le sac, jamais de repas au stash (#94, #98) ; onglet Nuit : estimation du bois et bilan (#98) ; usure de la hache lue au F3 (#100) ; jeu planté en pleine nuit relancé par Steam (#99, D-144) ; grande carte zoomée refermée à l'aveugle (#102) ; Échap attend les 3 croix (#104) ; fuite par le chemin à pied, même ennemi collé (#105, #107) ; arbre frappé par erreur, chariot presque plein, fuite sans relief (#96) ; case longée (#95) ; écran qui refuse les gestes (#97) ; pierre et cueillette remises à jour, éteintes (#103) ; simulateur : loups comme dans le jeu, hache qui ne casse plus, plantages du jeu (#101, #105)
- **v0.5.25** (2026-12-24) : Onglet **NUIT** : carte hexagonale de la colonie autour du stash, cases de coupe proposées par le bot et retouchées à la main, arbres et palier par case, trait rouge où le chariot ne passe pas, claim, chemins et bâtiments lus sur le serveur (#79, #85, #89) ; F3 lance toujours le cycle complet, réglages recommandés remis une fois ; onglets Personnage et Marché masqués. Tests corsés par familles de pannes (écran, trajets, coupe, dépôt, dangers, serveur : #80 à #88, #90, #91) et défauts trouvés corrigés : marche figée à tort carte ouverte (#81), stash sans case libre (#86), attentes qui ne regardaient les gardes que toutes les minutes, 10 fuites par heure qui finissaient la nuit, coins dangereux et pente qui bloquaient des heures (#84), relance toujours après une panne du serveur (#83), chemin du chariot vérifié case par case (#90), obstacles appris gardés, arrêt de la coupe qui attend le relief 4 min au plus (#91)
- **v0.5.24** (2026-12-24) : Après l'essai raté du 24/12 vers 1 h (arrêt au premier trajet) : grande carte zoomée reconnue, trajets et fuite relus (#72, #73) ; relief attendu avant de sortir les véhicules, chèvre sortie même chariot chargé, chariot chargé garé au stash vidé d'abord (#76) ; lancement plus rapide, option « Démarrer tout seul » éteinte par défaut (#70, D-141) ; Échap après une déconnexion (#69) ; reprise seule après une vraie maintenance, voile « Signed out » plus pris pour « Logged in elsewhere », mort pendant une attente relevée, compteurs et heure de fin gardés (#71, D-142) ; compte joué ailleurs = arrêt, annonces du serveur et fenêtres inconnues fermées par leur bouton ou leur croix avant Échap (#77, D-143) ; écran mal reconnu plus jamais pris pour un arrêt définitif (#74) ; retour et dépôt fiabilisés (#75) ; entrée dans le jeu essayée 6 fois par attente de relance au lieu de 3
- **v0.5.23** (2026-12-23) : Cycle complet allumé d'office et mode écrit sur le panneau (#61) ; onglet BOT simplifié, carte « ce que F3 va lancer » (#65) ; chèvre toujours sortie, chariot tiré pendant la coupe (#56, D-139) ; choix de l'arbre rapide et attentes injustifiées en moins (#58) ; vue bouchée par le feuillage (#62) ; petits objets apparus en frappant (jeu 1.1) plus pris pour une plantation (#59) ; fuite corrigée (#60) ; le personnage se relève après une mort (#57) ; un coup réussi remet les ratés à zéro, dépôt raté réessayé (#66), six ratés de suite = pause de 5 min au lieu de finir la nuit (#67) ; simulateur plus sévère (#63)
- **v0.5.22** (2026-12-23) : Chariot trop loin du stash : rapproché par un autre côté, puis nouvel essai au lieu de finir la nuit (#54) ; retour à la base plus jamais refusé par un coin dangereux (#53)
- **v0.5.21** (2026-12-22, sans exe) : Prise du chariot corrigée après le premier essai en jeu, visée, trajets, dépôt et simulateur comparés au code du jeu (#44, #46 à #52)
- **v0.5.20** (2026-12-22) : Une touche Échap après 5 min de fenêtre bloquante (D-138), limite de zones sans passage sûr
- **v0.5.19** (2026-12-22) : Coins dangereux contournés (#40)
- **v0.5.18** (2026-12-22) : Relief attendu avant le premier arbre (3 min au plus, #36), arbre tombé pendant un arrêt plus pris pour une chose inconnue (#37), zones sans chemin écartées sans finir la nuit (#39) ; 1661 tests verts
- **v0.5.17** (2026-12-22) : Deux arrêts définitifs à tort corrigés : ressource que le bot vient d'abattre (#34), vieux tas de troncs au sol (#35) ; 1655 tests verts
- **v0.5.16** (2026-12-22) : Arbres sur terrain plutôt plat, bois seulement (#33) ; bilan en pierre et cueillette, repas repris au stash, éteint par défaut (#31) ; dépôt rejoué sur les vraies captures, un mauvais bouton TRANSFER possible corrigé ; 1647 tests verts
- **v0.5.15** (2026-12-22) : Nuits dures (retour en jeu après toute déconnexion d'une panne, bord de l'eau, chariot resté loin, repas pendant les attentes, nouvelle recherche quand il n'y a plus d'arbre) ; bilan du matin en mots simples ; vie qui baisse : froid ou ennemi ; avertissement avant le départ si la neige est allumée ; pierre (E-011) et cueillette (E-012), éteintes par défaut ; simulateur de nuit dans le code et sur GitHub ; 1603 tests verts
- **v0.5.14** (2026-12-22) : Relecture du cycle : 7 défauts entre les morceaux corrigés (chariot tout près, arrivée au stash, compteurs après un danger, chariot loin, zone vide trop tôt, double fuite), arbres ratés écartés 20 min au lieu d'arrêter la nuit, arbre planté ou inconnu touché = arrêt définitif ; 1383 tests verts
- **v0.5.13** (2026-12-21) : Nuit seule : relance du cycle après une panne passagère (serveur, déconnexion, fenêtre inconnue), coupe arrêtée par un clic au sol avant chaque départ, délai de trajet selon la distance, retour en jeu une fois après une déconnexion ; 1293 tests verts
- **v0.5.12** (2026-12-21) : Zones autour de la base, arbres sauvages seulement (jamais planté ni fertile), dépôt du sac pile par pile, départ à 2 cases libres, abri après une fuite, 8 h par jour comptées pour le bot seul (D-137) ; 1249 tests verts
- **v0.5.11** (2026-12-21) : Cycle complet (E-010) : chariot et chèvre, longs trajets, dépôt au Settlement Stash, danger ; premier coup corrigé en forêt sombre

## Série 0.5

- **v0.5.10** (2026-12-21) : Sac qui déborde = alerte et arrêt propre, session de 6 h (E-009, D-136), « Durée max » décochée par défaut ; 1049 tests verts
- **v0.5.9** (2026-12-19) : Anti-blocage, point de reprise, faim et endurance lues sur le serveur, arbre pris cédé, gardien Windows, contrôle avant départ, objectif et plan B, estimation du temps de coupe (E-002 à E-008) ; 1048 tests verts
- **v0.5.8** (2026-12-18) : Récolte en chaîne fiable (fiche E-001) : premier coup raté = replacement face à l'arbre par clics au sol (Move To Cursor, survol contrôlé, chariot surveillé) puis second essai ; arbre collé à la cime cachée accepté si le serveur ne voit rien d'autre ; liste noire après deux essais ; rapport d'essai automatique ; deux relectures indépendantes (GO) ; 963 tests verts
- **v0.5.7** (2026-12-14) : Revue du moteur (faux arbre abattu, voisin hors de portée du chariot, gestes mêlés), chariot plein à 250 par case, premier coup direct jusqu'à 10 cases, reprise retenue en pause et après un chariot plein ; état, passation et architecture à jour
- **v0.5.6** (2026-12-14) : Socle qui ne meurt pas (lecteur du serveur surveillé, filet global d'erreurs, touches toujours relâchées, veille bloquée), ménage du code ; passation et état à jour
- **v0.5.5** (2026-12-13) : Premier coup de hache calculé (tronc, contour vert, un seul M, confirmation du serveur), chariot tiré = cas normal et jamais visé (D-124)
- **v0.5.4** (2026-12-13) : Après une marche, direction lue sur la goutte de la mini-carte (points décalés à l'approche d'un arbre) ; souris et entrée dans le jeu plus rapides (D-123)
- **v0.5.3** (2026-12-13) : Entrée dans le jeu sans attente de couleur, direction corrigée pendant une coupe avec le chariot (distance hexagonale), tous les réglages du jeu notés à chaque lancement (D-121) ; sous-agents Sonnet permis (D-122)
- **v0.5.2** (2026-12-12) : Le bot entre seul dans le jeu qu'il a lancé, réponses « @GPT » retirées (D-119) ; clic sur la mini-carte corrigé (fiche 5) ; échange avec le second bot (Q-037)
- **v0.5.1** (2026-12-12) : Points sur les arbres justes pendant une coupe avec le chariot (direction prise depuis les poignées, D-117), dernier pas lu dans chaque message, README à jour
- **v0.5.0** (2026-12-12) : Socle sûr (lecture du serveur sans retard, heure du serveur, écran prouvé et appris, barre d'action relue, 2 h / 8 h) et points calculés sur les arbres (D-116)

## Série 0.4

- **v0.4.59** (2026-12-07) : Données du jeu lues sur le serveur (P8), ressources par morceaux entiers comme le jeu (P15), réponses de Julien
- **v0.4.58** (2026-12-07) : Lecture des données du jeu sur le serveur préparée, pas encore branchée (P8, D-114)
- **v0.4.57** (2026-12-07) : goutte bleue de la mini-carte testée avant le voile (D-113)
- **v0.4.56** (2026-12-07) : Voile plein écran = arrêt, fenêtres par largeur et thème sombre, lumière du jeu (P12 + P13, D-112)
- **v0.4.55** (2026-12-07) : Coordonnées exactes, couleurs officielles, barre de la carte (P9 + P17 + P18 + D-100, D-111)
- **v0.4.54** (2026-12-07) : Niveau de métier, reprise après l'endurance, repousse sur place (P6 + P10 + P14, D-110)
- **v0.4.53** (2026-12-07) : Arrêt gardé si le serveur se coupe (D-109)
- **v0.4.52** (2026-12-07) : Raison de chaque arrêt lue sur le serveur (P5, D-108)
- **v0.4.51** (2026-12-07) : Miette verte ignorée sous la souris (D-107)
- **v0.4.50** (2026-12-07) : Premier coup par taches vertes séparées, couleurs refusées, fougère, bas du tronc (P3, D-106)
- **v0.4.49** (2026-12-07) : Direction du personnage sans horloge, téléportation écartée (D-105)
- **v0.4.48** (2026-12-07) : Caméra par W seul et sens du personnage, alerte d'inactivité (P4, P7, D-104)
- **v0.4.47** (2026-12-07) : Fenêtre du contrôle après M à 1,5 s (D-103)
- **v0.4.46** (2026-12-07) : Premier coup contrôlé par le serveur après M (P2, D-102)
- **v0.4.45** (2026-12-02) : Capacités auto à part, onglet Marché, vignettes, carte sans filons T4+, recherche du centre vers les bords, @GPT coupé au démarrage
- **v0.4.44** (2026-12-02) : La ceinture d'outils décide, rayon de 40 cases, mémoire de 30 jours, overlay à 4 pages, couleurs des paliers, premier coup vers les arbres devant la caméra (.exe à fabriquer)
- **v0.4.43** (2026-12-02) : Premier coup prudent (survol sans appuyer, choix par le serveur, chariot évité, une seule tentative)
- **v0.4.42** (2026-12-01) : Nouvel overlay (menu vertical à 6 pages, pastille, bulles, taille S à XL)
- **v0.4.41** (2026-11-29) : Premier coup simplifié, jeunes et mûrs, chariot et chèvre dans le bilan (D-096)
- **v0.4.40** (2026-11-29) : Recherche de l'arbre plus serrée, arbre voisin du même palier accepté, onglet CHAT retiré (archive gardée), zone des ressources gardée dans un bâtiment ; journal v0.4.39 lu ; mémoire vérifiée
- **v0.4.39** (2026-11-28) : Caméra remise par S, Z, W (deux fois) avant de chercher l'arbre, petit pas Q / D / S + W pour tourner vers lui, cône de la mini-carte lu en forêt sombre, reprise bloquée par la caméra = nouvelle recherche par le bot ; D-094, réponses de Julien (Q-031, liste de l'agent mémoire)
- **v0.4.38** (2026-11-28) : Le bot donne lui-même le premier coup sur l'arbre (survol du côté de l'arbre, contour vert du jeu, M, confirmation par le serveur), deuxième trajet si le premier s'arrête avant l'arbre, distance des arbres corrigée ; D-093, Q-031 (chariot)
- **v0.4.37** (2026-11-28) : Menu de l'overlay commandé par F1 à F8 (navigation horizontale, F7 pause, F8 arrêt propre), tâches « Récolter du bois · palier » et « Aller à l'arbre le plus proche », zoom de la carte borné à 0,05, mesure hors limite par minute ; mémoire vérifiée (D-092)
- **v0.4.36** (2026-11-28) : Zoom de la grande carte à la molette selon la distance, cible jamais collée à l'icône du personnage, arrivée jugée sur la destination du jeu, blocage « carte restée ouverte » levé si elle est vue fermée
- **v0.4.35** (2026-11-28) : « Se déplacer ici » accepte le zoom habituel de la grande carte (1,5 case/pixel), centre à 8 cases, visée en 5 essais
- **v0.4.34** (2026-11-28) : Touche de la grande carte corrigée (« , » AZERTY) ; recadrage par tâches et overlay F1 à F8 (D-091, Q-030)
- **v0.4.33** (2026-11-27) : Contrôle complet du dépôt, aucun changement de comportement
- **v0.4.32** (2026-11-27) : « Aller à cette ressource » et « Récolter jusqu'à épuisement »
- **v0.4.31** (2026-11-27) : Cible lue sur le nouveau panneau sombre, barre de fabrication jusqu'au bout, conseil pêche / minage
- **v0.4.30** (2026-11-27) : « Se déplacer ici » corrigé après relecture
- **v0.4.29** (2026-11-27) : « Se déplacer ici » depuis la carte du bot, sécurités, mode d'essai
- **v0.4.28** (2026-11-27) : Carte, affichage : carte grande, tableau étroit, fond calculé en arrière-plan
- **v0.4.27** (2026-11-27) : Carte, données : zoom 200, zones noires, ressources gardées 72 h
- **v0.4.26** (2026-11-27) : Onglet Recettes retiré, livre des recettes et images gardés
- **v0.4.25** (2026-11-27) : Reprise des récoltes à la souris, overlay plus étroit
- **v0.4.24** (2026-11-26) : Reprise automatique des récoltes (Tab vérifié par le serveur, puis M), ceinture en bandeau et banque plus grande (D-080)
- **v0.4.23** (2026-11-26) : Carte corrigée (zoom 10 à 100, + et − remis, cadre, vraies proportions, zones découvertes gardées), ressource recherchée, ceinture réparée, overlay CPU / RAM (D-079)
- **v0.4.22** (2026-11-26) : Carte à 30 cases avec zoom et mémoire, vraie progression des fabrications, ceinture en vignettes, RAM (D-078) ; Releases par palier (D-076)
- **v0.4.21** (2026-11-26) : Zone lue et carte à 25 cases, boutons de tier T1 à T5 ; Release demandée par Julien (D-075) ; demande « Se déplacer ici » notée
- **v0.4.20** (2026-11-26) : Carte en hexagones, filtres simplifiés, images agrandies, chat en direct, activité stable (D-073) ; déplacements (D-074)
- **v0.4.19** (2026-11-26) : Ressources demandées par morceau de carte, repli qui ne retire que la partie en trop (D-071)
- **v0.4.18** (2026-11-26) : Onglet CARTE refait, fond de carte du serveur et filtres en pastilles (T-03, D-070)
- **v0.4.17** (2026-11-26) : Capacités automatiques de la barre d'action (T-02, D-069)
- **v0.4.16** (2026-11-26) : Archive du chat en local (T-01, D-068)
- **v0.4.15** (2026-11-26) : Démarrage automatique en séquence (serveur, écran, jeu par Steam), voyageurs (portraits, matières premières), personnage (images, logos, Tier, tris), overlay déplacé, zone lue 20 cases ; analyse de la carte de bitjita ; D-066
- **v0.4.14** (2026-11-25) : Barres animées, PERSONNAGE (banques regroupées, lieux au survol, flèches de tri), curseur main seulement sur le cliquable, CARTE filtrée par palier, PARAMÈTRES refait, overlay collé en bas, touche tenue comptée une fois ; D-065
- **v0.4.13** (2026-11-24) : Écrans épurés, arbre de recettes en rectangles, images en local, overlay au-dessus de la barre d'action, colonies lues ; D-063
- **v0.4.12** (2026-11-24) : Recettes simples sans paquets avec arbre et plan d'actions, onglet VOYAGEURS en trois listes, listes triables, interrupteurs, Paramètres compactés ; D-062
- **v0.4.11** (2026-11-24) : Onglet VOYAGEURS (tâches de voyageur comparées au stock), onglets PERSONNAGE et CARTE réparés
- **v0.4.10** (2026-11-24) : Chat avec plafonds, pause quand Julien écrit, amis et liste noire, ton selon canal et heure, infos du jeu, onglet CHAT ; D-061
- **v0.4.9** (2026-11-24) : Chat dans la langue du message, style relâché, faute corrigée, autres bots ignorés ; D-060
- **v0.4.8** (2026-11-24) : Chat vérifié avant chaque lettre, réponses par thème, fautes volontaires 5 % ; D-059
- **v0.4.7** (2026-11-23) : « @gpt » et « @chatgpt » dans Local, Région, LFG et Trade, réponse par les commandes du jeu ; D-058
- **v0.4.6** (2026-11-23) : Recettes en logigramme avec info-bulles, boutons Rechercher, Effacer et Retour ; journal v0.4.5 lu
- **v0.4.5** (2026-11-23) : Réponses « @GPT » envoyées dans le chat Région, chat ouvert reconnu ; D-056
- **v0.4.4** (2026-11-23) : Barre d'action, sprint et sacs au sol lus sur le serveur ; étude « @GPT » (Q-027)
- **v0.4.3** (2026-11-23) : Direction de la caméra (cône de la mini-carte), fenêtres du jeu, écran de connexion ; D-053
- **v0.4.2** (2026-11-22) : Réglages du jeu vérifiés au démarrage ; D-051, D-052, Q-026
- **v0.4.1** (2026-11-22) : Le bot dit ce qu'il voit ; analyse de l'essai R1 ; agent mémoire
- **v0.4.0** (2026-11-19) : R1 : le bot apprend la caméra en regardant Julien

## Série 0.3

- **v0.3.20** (2026-11-19) : Image du jeu et icônes réparées, écran = cible seulement
- **v0.3.19** (2026-11-19) : Num 5 supprimée, journal des niveaux et des tâches, moins de CPU
- **v0.3.18** (2026-11-19) : Contrôleur d'actions commun, thème BitCraft, déconnexion garantie
- **v0.3.17** (2026-11-19) : Tableau de bord, jauge de métier lue sur le serveur
- **v0.3.16** (2026-11-19) : Onglets regroupés, bonus actifs, serveur d'abord
- **v0.3.15** (2026-11-19) : Repas automatique (Maj + E), images des objets, .exe nommé avec la version
- **v0.3.14** (2026-11-19) : Onglets Personnage, Recettes et Paramètres, overlay, sac et banques
- **v0.3.13** (2026-11-19) : Lecture de l'écran en pause quand une autre fenêtre cache le jeu
- **v0.3.12** (2026-11-18) : Onglet Carte séparé, filtres par famille, cible à l'écran stable
- **v0.3.11** (2026-11-18) : Carte des arbres avec santé, âge, distance et direction
- **v0.3.10** (2026-11-18) : Rangement release/old, copie de BitCraftPublic, contrôle de la mémoire
- **v0.3.9** (2026-11-18) : Connexion au serveur refusée si le jeu est lancé
- **v0.3.8** (2026-11-18) : Journaux de liaison détaillés, fichier de tous les liens utilisés
- **v0.3.7** (2026-11-18) : Modules du monde 1.0 (idc-18, idc-global)
- **v0.3.6** (2026-11-18) : Recherche de la région du personnage avant la lecture
- **v0.3.5** (2026-11-18) : Onglet Serveur : lecture seule du serveur officiel
- **v0.3.4** (2026-11-16) : Montée de niveau : vie, faim et cible ignorées 8 s ; cible confirmée sur 2 lectures
- **v0.3.3** (2026-11-16) : Jauge de métier lue de jour comme de nuit, icônes Foraging et Mining, faim confirmée
- **v0.3.2** (2026-11-16) : Capture du jeu avec Num 0, région confirmée, images de diagnostic
- **v0.3.1** (2026-11-16) : Lecture de la jauge de métier (métier, niveau, pourcentage)
- **v0.3.0** (2026-11-16) : Coordonnées lues par modèles de chiffres et données du jeu BitCraft_GameData

## Série 0.2

- **v0.2.2** (2026-11-16) : Banc d'essai des mouvements humains souris et caméra (désactivé par défaut)
- **v0.2.1** (2026-11-16) : Fenêtre agrandie, onglets Journal et Système, surveillance CPU/RAM avec seuils
- **v0.2.0** (2026-11-16) : Lecture du HUD (position, zone, vie, endurance, faim, cible) et cadence stable

## Série 0.1

- **v0.1.0** (2026-11-16) : Jeu affiché en direct, arrêt d'urgence Num 5, durée max et journaux

Avant la v0.1.0 (15-16/11/2026) : création du dépôt, structure .NET, mémoire du projet.

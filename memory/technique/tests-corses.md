# Tests corsés : familles de pannes dans le simulateur de nuit

Créé le 24/12 (v0.5.24). Code : `src/BitcraftBot.Sim/Corses/`. Tests du cadre : `tests/BitcraftBot.Tests/Sim/CorsesTests.cs`.
But : chercher les défauts du bot famille par famille, sur des nuits rejouables, avec un rapport comparable d'une version à l'autre.
**Un test vert ne prouve rien en jeu** : toutes les fréquences sont inventées tant qu'un essai ne les a pas mesurées.

## Principe
- **Nuit calme** (`NuitCalme.cs`) : l'objectif de Julien (8 h, T4, relief, forêts et arbres plantés autour du stash de Riverwood) sans AUCUNE panne.
- **Famille** = un fichier dans `Corses/Familles/`, qui allume SES pannes sur la nuit calme. Une famille seule montre ce qu'elle casse ;
  plusieurs ensemble (`ecran+serveur`, `toutes`) montrent les mélanges.
- **Profils** : `realiste` (ce qu'on croit vrai), `dur` (bien plus souvent, pour chercher les défauts), `extreme` (dur × 2 : voir où ça casse).
- **Graines** : même graine = même nuit, à l'octet près. Une famille qui tire elle-même reçoit `Random(Profils.GrainePour(graine, Nom))`.
- **Bot sans aide** du simulateur (relances comme le vrai bot), Échap permise (D-138).
- **Règles à chaque nuit** (`Regles.cs`) : aucun coup sur un arbre planté (ni à < 2,5 cases), aucun objet perdu (ni nourriture/outils déposés),
  pas de bot figé (> 25 min sans rien, ou tâche plantée), tout arrêt expliqué, aucune autre anomalie (escalade, nage, palier, 8 h/jour…).
  Une famille peut ajouter les siennes (`Regles`). **Réussie** = nuit au bout + aucune règle violée.

## Lancer
Sous Linux : `apt install dotnet-sdk-10.0`, `export TZ=Europe/Paris`, puis
`dotnet build src/BitcraftBot.Sim -c Release -p:EnableWindowsTargeting=true` et
`dotnet run --project src/BitcraftBot.Sim -c Release --no-build -- corses --familles chacune --profil dur --nuits 5 --graine 74001 --sortie rapports`.
- `--familles` : un nom, `a+b`, `chacune` (chaque famille seule à la suite), `toutes`. `--lister` : noms des familles.
- `--heures H` : nuits plus courtes. `--journal` : journal complet de chaque nuit (pour rejouer une graine ratée).
- Environ 5 s la nuit de 8 h. Une nuit à la fois par processus (mémoire du danger partagée) : pour le parallèle, plusieurs processus avec
  des `--sortie` différentes, ou GitHub.
- **GitHub Actions** (`.github/workflows/tests-corses.yml`) : petite série (chaque famille seule, réaliste, 2 nuits) à chaque demande de
  fusion qui touche le bot ou le simulateur ; grande série avec l'étiquette **« tests corsés »** : chaque famille seule et `toutes`, 3 profils,
  2 machines × 10 nuits chacune, une machine par case. Graines FIXES : réaliste 73001…, dur 74001…, extrême 75001….
  Pièges : l'étiquette ne déclenche rien sur une demande qui ne touche ni le bot ni le simulateur ; « Run workflow » n'existe que quand
  ce fichier est sur `main` (alors : grande série sur la branche choisie).

## Ajouter une famille (sans gêner les autres)
1. Copier `Corses/Familles/Ecran.cs` (l'exemple) en `Corses/Familles/<Nom>.cs`, nom court en minuscules (`serveur`, `danger`, `chariot`…).
2. Remplir `Imite`, `AttenduDuBot`, `Reprend` (noms EXACTS des réglages de SimConfig qu'elle allume, avec `nameof`), `Allumer` (valeurs
   par profil avec `p.Choisir(realiste, dur)`), `Evenements` (début des noms d'événements qu'elle injecte, pour les compter) et, si utile, `Regles`.
   Un test vérifie que la famille ne change RIEN hors de `Reprend` et que deux familles ne prennent pas le même réglage.
3. Panne qui n'existe pas encore : de préférence `Brancher` (crochet `world.FaultHooks`, appelé à chaque pas de temps quand le bot tourne),
   sans toucher à SimWorld ; sinon un réglage dans SimConfig lu par le monde (fichiers partagés : petit changement, le signaler).
4. Rien à retirer de `Heritage.cs` : un réglage déclaré dans `Reprend` en sort tout seul. Aucun fichier partagé à toucher d'office.
5. Un test dans `tests/BitcraftBot.Tests/Sim/` ; lancer `corses --familles <nom> --profil dur --nuits 5`. Le registre, la ligne de commande,
   le rapport et GitHub prennent la famille tout seuls.
Famille `trajets` (24/12, fil « Corser les tests de trajets ») : voir l'en-tête de `Corses/Familles/Trajets.cs` (ce qu'elle imite, réglages repris, crochets `world.Trajets` dans SimSkills et `world.GoatHeld` dans SimWorld).
- Défaut trouvé par elle et corrigé (24/12, fil « Corriger la vérification du chemin du chariot ») : `PathCheck` échantillonnait le
  tronçon toutes les demi-cases et sautait le coin d'une case (dur 74014 : marche de 5 passée avec le chariot). Le trajet lui-même est
  maintenant parcouru case par case, exactement (`PathCheck.CellsCrossed`), avec les cases seulement effleurées (sommet, bord longé) et
  le passage près d'un sommet (deux cases voisines séparées par une case à peine touchée). Les marges (± 1 case, ± une demi-case)
  restent échantillonnées comme avant (en exact, elles refusaient des pas sûrs au bord de l'eau). Rien vu en jeu.
- Deux autres défauts corrigés (24/12, même fil, coupe+trajets dur 74010-74041 : 20/32 → 26/32) :
  1. Butées sans fin contre le même obstacle caché (74021, 74023, 74025, 74031, 74035) : `LongTrip` oubliait TOUTES les cases bloquées
     quand plus aucun tronçon n'était possible, puis rebutait au passage suivant. Maintenant `Forget` oublie d'abord les bordures
     (voisines marquées par prudence) et garde les cases où la marche a vraiment buté ; tout n'est oublié qu'ensuite.
  2. Arrêt de la coupe avant le départ, chariot ou sac plein (74022, 74024, 74034) : relief perdu un moment sous le personnage, les cinq
     clics au sol refusés dans la même seconde, arrêt de sécurité. Maintenant attente du retour du relief (4 min au plus EN TOUT) avant un
     nouvel essai ; les autres refus restent des essais de suite puis l'arrêt de sécurité.
- Suite v0.5.25 (24/12, même fil) : grande série, coupe dur 74014 : encore une marche de 5. Le trajet LONGEAIT le bord entre deux cases ;
  la case longée était comparée à celle d'avant et à celle-ci, pas à la suivante. Corrigé (`carried` dans `PathCheck.CheckLine`) ;
  coupe dur 74001-74016 : 13/16 → 14/16, plus aucune escalade (74007 rate ensuite sur « contour vert pas vu », profil dur) ; autres séries identiques.
  Restent : 5 nuits « contour vert pas vu » (bruit du profil dur) et 74017 (tronc tombé au sol, chariot 250/250 : pas étudié).
Famille `depot` (24/12) : dépôt joué fenêtre par fenêtre par la VRAIE procédure (`Sim/Depot/SimDepot.cs`, réglage `DepositWindows`) ;
pannes : stash qui ne s'ouvre pas ou se ferme seul, fenêtres absentes ou superposées, TRANSFER ou Maj + clic sans effet, geste pendu,
inventaires lus en retard, stash presque plein, chariot garé trop loin. Gestes de la fenêtre RECOPIÉS dans SimDepot : à reporter si la
fenêtre change.
Familles au 24/12 : `ecran` (exemple), `dangers` (voir plus bas), `depot` et `heritage` (toutes les pannes d'avant, pas encore rangées : serveur, gestes, ennemis, chariot,
autres joueurs, zone vidée, sac plein, premier coup raté). Familles à écrire : reprendre ces morceaux d'héritage, une par fil.

## Famille `serveur` (24/12)
`Corses/Familles/Serveur.cs` : reprend lecture en retard, coupure, serveur lent, rafales, retour en jeu raté, maintenance ; ajoute par crochets
la liaison muette (3 à 40 min), la panne visée pendant un coup / un trajet / un dépôt, la coupure longue (jeu revenu avant le bot ou à l'écran
de connexion), le retour en jeu refusé (file d'attente 10 à 60 min) et la seconde panne PENDANT l'attente d'une relance (`world.WaitHooks`,
seul ajout à SimWorld avec `ElsewhereVeil`). Compte pris ailleurs : jamais tiré au hasard, joué par `ServeurTests` (arrêt définitif).
Pas imité ici : jeu planté (famille `plantage`), vrai serveur. Toutes les fréquences INVENTÉES.
Avec `--journal`, un fichier `evenements-*.log` donne aussi la vérité du monde (pannes, anomalies datées, compteurs).

## Famille `plantage` (24/12, D-144)
`Corses/Familles/Plantage.cs` : le jeu qui plante (au hasard, au début d'un coup / trajet / dépôt), Steam qui n'ouvre rien ou met à jour
longtemps, replantage pendant le chargement, descente du chariot et de la chèvre 60 s après (véhicules cachés, délai INVENTÉ). Réglage repris :
`GameCrashPerHour` (le reste par crochets) ; ajouts à SimWorld : `CrashGame`, `LaunchGame`, `GameClosed`, `QuietSignOut` (sortie sans
raison : lecteur sain, instantané à jour), `SteamLaunch`. Gestes refusés « jeu introuvable » (durable) dans SimSkills, comme la fenêtre.
Règles propres : pas plus de 12 lancements par Steam dans la nuit ; anomalie « deux jeux » si le bot lance un jeu qui tourne.
Avant → après (mêmes graines, 12 nuits) : réaliste 12 → 12, dur 4 → 11 ; autres familles identiques.
Pas imité : dépôt coupé en plein milieu (la procédure simulée finit), écran réel à l'ouverture du jeu.

## Lire le rapport
`rapport-*.md` par machine, résumé réuni dans l'onglet « Summary » de GitHub, `corses.json` à garder (90 jours).
- `toutes` garde ce nom dans les rapports même quand on ajoute une famille (composition à part) : comparable d'une version à l'autre.
- Tableau : réussies / au bout / médiane des troncs déposés / pannes injectées, par familles et profil.
- Règles violées : combien de nuits, une graine d'exemple. Causes des arrêts : regroupées sans les chiffres.
- **Nuits ratées à rejouer** : la commande exacte. Rejouer avec `--journal`, lire le journal, corriger, un test par défaut.
- Comparer deux versions : `python3 tools/simulation/corses.py comparer AVANT.json APRES.json` (taux, troncs, graines corrigées et RECULS).
- Une nuit ratée en `extreme` n'est pas forcément un défaut ; en `realiste`, si.

## Ce que le simulateur n'imite pas
Le vrai écran (images, couleurs, lumière, neige : seules les règles d'écran du bot sont jouées sur un écran simulé), la vraie souris et
la caméra du jeu, la vraie physique et les collisions, le vrai serveur (délais, files d'attente), les autres joueurs réels, les vrais
monstres. Fréquences et durées des pannes : INVENTÉES. Monde : forêts, relief et stash inventés à partir des données du jeu.
Rendement : `ChooseSeconds = 11` sûrement périmé. Voir aussi `simulateur-nuit-github.md`.

## Famille `dangers` (24/12, fil « Corser les tests de dangers »)
Fichier `Corses/Familles/Dangers.cs`. Reprend `EnemyPerHour`, `KillerShare`, `GetUpLostChance` (nouveau : « Get Up » sans effet).
Crochets : meute de 2 à 4 (une fois sur trois tout autour = fuite cernée), ennemi posté sur l'arbre, le stash ou le chariot (10-25 min),
attaque pendant la coupe, le dépôt ou une attente, nid de tueurs (EXTRÊME seulement : morts à répétition, arrêt attendu à la 5e),
faim et endurance vidées, plus de nourriture dans le sac, coup de froid (2 de vie par seconde, `ClimateDamage`). Fréquences INVENTÉES.
Petit ajout aux fichiers partagés : `SimWorld.Pack` (ennemis en plus), `Hurt`, `Drain`, `ClimateDamage` lu par le bot.
Règles en plus : au plus 5 morts, arrêt expliqué à la 5e, jamais à terre plus de 3 min (« à terre trop longtemps »).
Défauts trouvés et corrigés : attentes du cycle qui ne regardaient les gardes que toutes les minutes (mort pendant « Attendre la repousse ») ;
10 fuites en une heure arrêtaient la nuit (maintenant : changement de coin, 3 fois en 3 h) ; coins dangereux (3 h, 6 h) + relief = plus
aucune zone pendant des heures (maintenant : rouverts après 30 min, 1 h après une mort, quand plus rien n'est prêt).
Comportements laissés à Julien : sac sans nourriture = arrêt expliqué (famine) ; le bot ne fait rien contre le froid ; meute cernée = morts possibles.
- Fil « Corriger les nuits dures encore ratées » (24/12, branche `claude/bois-solide`, après la v0.5.25) :
  1. Coup sur un autre arbre (frappé par erreur) : sa cargaison était « apprise » comme celle du bois voulu ; sa case (1 tronc)
     passait pour une place, la case du bon bois débordait au sol (coupe+trajets dur 74017). Le point de départ de l'apprentissage est
     relu après un tel coup (`learnCart`).
  2. Chariot et chèvre pleins au milieu d'un arbre (trajets réaliste 73016) : le dernier tronc remplissait la dernière case et le suivant
     tombait avant que la lecture du serveur montre le plein. Plein dès qu'il ne reste que `CartRule.NearlyFullLogs` (3) places pour ce bois.
  3. Loup avant que le relief soit lu sous le personnage (trajets+dangers dur 74006, aussi relief relu en retard) : aucune place de fuite
     permise, mort sur place. Fuite seulement : relief pas lu SOUS le personnage = fuite à l'aveugle (`WalkRule.FleeTargets`), ligne
     « fuite à l'aveugle » au journal. Relief lu : règle de l'eau inchangée. À voir en jeu.
  4. Contour vert pas vu (coupe dur 74018) : c'était la hache cassée simulée ; le bot ne lit pas la durabilité des outils (à vérifier en
     jeu). La raison d'arrêt « N échecs de suite » dit maintenant de regarder la hache. **24/12, après la PR 100** : aucune hache ne s'use en 1.1, panne remise à 0 et conseil remplacé (voir tests-corses-coupe.md).
  Avant → après (mêmes graines) : coupe+trajets dur 74010-74041 26→28/32 ; trajets réaliste 73001-73020 19→20 ; trajets+dangers dur
  74001-74012 1→3 ; coupe dur 74011-74022 9→9. Aucun recul. Reste : un tronc d'un AUTRE arbre touché par erreur quand toutes les cases
  sont prises tombe au sol (coupe dur 74017, 1 tronc ; inévitable sans visée parfaite). Grande carte ouverte (74019) : c'est la carte
  zoomée mal lue de la famille écran, pas la fuite ; laissé au fil écran.

## Grande carte zoomée mal lue (24/12, fil « Corriger la grande carte mal reconnue », branche `claude/carte-zoomee`)
Graine `toutes` dur 74019 : la carte ouverte par le bot pour un tronçon, zoomée, est lue « jeu sans ses barres » (famille `ecran`,
`ZoomMisreadChance`, jusqu'à 2 min). ScreenGate refusait toutes les touches, MapCloser n'appuyait que sur une carte VUE : bot figé
carte ouverte, tronçons « pas parti » toutes les 20 s ; un loup arrivait, l'attente de 60 s avant de lâcher le chariot ne refermait
pas la carte redevenue visible, mort (même chose que l'essai réel du 24/12 à 1 h). Défaut du BOT. Corrigé :
1. `MapCloser` : carte vue ouverte par le bot, écran lu « jeu sans ses barres » 5 s de suite, aucune touche ordinaire partie : touche
   de la carte « à l'aveugle » (`ActionController.PressMapBlindAsync`, seul chemin, sans le contrôle de l'écran, autres sécurités
   gardées). 2 au plus, 10 s d'écart (extrême 75002 : la première avalée). Jamais sur chargement, connexion, image manquée, arrêt F7/F8.
2. `ActionReadiness.WaitAsync(..., between)` : l'attente d'un geste (fenêtre : WaitGestureAsync, départ d'un trajet) referme la carte
   oubliée toutes les 2 s, plus seulement au début.
Simulateur (fidélité, pas adouci) : la lecture fausse de la carte ZOOMÉE s'arrête quand la carte se ferme ; l'attente de la carte après
la touche va au bout comme dans la fenêtre (avant, un arrêt du moteur pendant cette attente laissait une carte ouverte inconnue du bot,
graine toutes dur 74001 : « Échap sans effet », faute du simulateur). Ces deux corrections sont dans l'« avant » des comparaisons.
Avant → après, mêmes graines, même simulateur : écran+dangers dur 74001-74010 réussies 0→2, morts 25→9, troncs 7 568→10 679 ;
toutes dur 74001-74030 au bout 4→11, morts 78→69 ; écran dur 29→30/30 ; écran réaliste 20/20 et 10/10 ; écran extrême 10→10/20,
troncs 49 096→56 074. Restent en extrême : « 32 min sans rien faire » et carte ouverte à la fin (des deux côtés, pas étudiés).
À voir en jeu : la touche à l'aveugle ferme bien la carte zoomée (ligne « fermer la carte à l'aveugle » au journal).

### Échap après une seule croix (24/12 soir, branche `claude/echap-apres-croix`)

Arrêt « écran pas revenu en jeu après Échap » de toutes dur 74021 : fenêtre de quête pendant une liaison du serveur muette 18 min.
Le décompte de l'écran bloqué avançait pendant la panne ; à la guérison, la croix (1 min) et Échap (5 min) étaient permises ensemble :
une croix ratée, puis Échap 5 s après, ratée aussi = arrêt définitif. Correction : Échap attend que les 3 croix aient été essayées
tant que la croix est encore trouvée et cliquée (`CycleRestart.CrossPending`, 30 s après le dernier clic au plus). Échap elle-même
ne change pas (une seule, 5 min au moins, 15 s pour revenir en jeu : D-138, D-140). Mêmes graines avant → après :
toutes dur 74001-74030 : 74021 ne s'arrête plus là (finit plus tard par une mort, profil dur), le reste identique ;
toutes réaliste 73001-73030 identique (26/30) ; écran+serveur dur 74001-74040 40/40 des deux côtés ;
écran+serveur+héritage extrême 75001-75025 13→15/25 ; toutes extrême 1/25 des deux côtés. Aucun autre arrêt « après Échap » vu
dans ces 210 nuits. À voir en jeu : jamais vu (croix puis Échap).
Grande carte (24/12 soir, fil « Empêcher la grande carte de se rouvrir », pour la v0.5.27) : défaut 1 de la grande série v0.5.26 corrigé.
La touche de la carte est un interrupteur ; un seul responsable (`Perception/Screen/MapKeyOwner.cs`) reçoit toutes les lectures de l'écran
et toutes les touches (ouverture, fermeture, aveugle, carte oubliée) : jamais une touche tant que l'effet de la précédente n'est pas vu
(ou 21 s sans effet : jeu très lent du simulateur extrême), jamais sur une image contredite depuis moins de 6 s (image en retard), une
seule touche à l'aveugle par fermeture, carte ouverte en retard par une touche du bot surveillée puis refermée, heures en UTC.
L'attente de cet effet ne compte pas dans le délai d'un geste. Relu par un agent neuf (GO, délai de 12 s porté à 21 s).
Mêmes graines avant → après : écran extrême 75001-75020 10 → 20/20 ; écran dur 20 → 20 ; écran réaliste 20 → 20 ; toutes réaliste
16 → 19/20 (reste 73012 : famine, choix de Julien) ; ancien simulateur 8 h avec Échap : dur sans ennemis 74001-74040 34 → 40/40
(médiane 2 842 → 3 098 troncs), réaliste 73001-73030 30 → 30 (3 090 → 3 083) ; 0 objet perdu. Rien vu en jeu.

## Grande série v0.5.28 : nuits ratées réaliste et dur (25/12, fil « Corriger les nuits dures ratées en v0.5.28 »)
- 34 nuits ratées (3 réaliste, 31 dur) classées : froid (5, rien à faire, décidé) ; famine « repas disparus du sac » (6, arrêt correct) ; stash plein (2, arrêt correct) ; morts par ennemis (13 : meutes « fuite cernée » où la déconnexion par le menu n'est pas codée, profil « toutes » à ~300 pannes) ; coupe dur 74005 (déjà corrigée, PR 121) ; **jeu planté puis 3 relances par Steam ratées en 10 min, puis 2 h sans rien (5 : défaut du bot)** ; **mort de faim pendant un trajet (2 : faute du simulateur)**.
- Bot : 6 relances par Steam étalées sur 1 h (D-144 mis à jour). Simulateur : repas automatique de la fenêtre imité (`SimConfig.AppAutoEat`, hors coupe) ; reprise de la fenêtre après l'endurance plus faite pendant une panne du serveur (la fenêtre décide sur la lecture du serveur ; serveur dur 74008 : sac débordé pendant l'attente).
- Mêmes graines : plantage dur 15 → 19/20 ; 12 familles × 20 autres nuits (240) : aucun recul (toutes réaliste 19 → 20, serveur dur 20 → 20). « toutes » sur 80 nuits : 46 → 42 (nuits qui dormaient pendant 2 h après un plantage et comptaient « réussies » reviennent et meurent sous les loups ; effet papillon, pas de cause commune).
- Écarts connus laissés (relecture du 25/12) : le simulateur ne fait pas manger la fenêtre pendant une coupe (en jeu, Maj+E peut tomber en pleine coupe : effet jamais vu, à vérifier) ; le plafond de 8 aliments en 10 min ne compte pas les repas demandés par le moteur ; règle « plus de 12 lancements par Steam dans la nuit » de la famille plantage écrite au temps des 3 essais (13 lancements en plantage dur 74004 et toutes dur 74008).

## Grande série v0.5.29 : nuits ratées réaliste et dur (26/12, fil « Corriger les nuits ratées en v0.5.29 »)
- Source : run 51805256496 (437/540) ; rejeu local des mêmes graines identique. 33 nuits classées (4 réaliste, 29 dur) : morts par ennemis 19 (dont 7 « déconnexion par le menu pas codée », 3 meutes, 6 bot aveugle pendant une panne du serveur ou un écran qui refuse les gestes, 1 abri aveugle = **défaut du bot**, voir ci-dessous) ; famine « repas disparus » 7 ; froid 1 ; stash plein 3 ; plus de 12 lancements par Steam 2.
- **Défaut corrigé** (toutes dur 74016) : l'attente à l'abri après une fuite ne regardait pas la panne du serveur. Liaison coupée à 22:54, instantané figé (ennemi « encore là »), le bot a attendu 15 min sans yeux, panne vue à 23:08 seulement ; mort entre-temps. Désormais, après 20 s de panne (même seuil que pendant la fuite), l'abri rend la main : les gardes de la boucle attendent la panne (2 min) puis la relance. Une panne plus courte ne termine pas l'abri. Tests : `ShelterHandsOverToTheServerOutageAfterTwentySeconds`, `AShortServerHiccupDoesNotEndTheShelter`.
- Mêmes graines (local) : toutes dur 2 → 6/20 (74004, 74011, 74015, 74017, 74018 gagnées ; 74020 perdue : bot aveugle pendant 224 s de serveur en retard, ennemi : effet papillon) ; dangers dur 11 → 11, serveur dur 20 → 20, toutes réaliste 17 → 17, dangers réaliste 19 → 19.
- Extrêmes regardés, rien de neuf corrigé : dépôt extrême (stash plein, fenêtres superposées + chariot garé loin à chaque essai : densité du profil) ; écran extrême 75010 (plafond de 8 h atteint carte ouverte et lue « jeu sans ses barres ») ; coupe extrême 75015 (6 contours verts pas vus). **À étudier** : dangers extrême 75019, après deux fuites le chemin vers le chariot est introuvable (« pas de chemin sans nage ni escalade, relief connu et cases bloquées ») alors que la fuite est passée : arrêt au bout de 3 essais.

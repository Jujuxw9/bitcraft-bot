# Simulateur de nuit sur GitHub

Tests par famille de pannes (cadre réutilisable, 24/12) : `tests-corses.md`.

`.github/workflows/simulateur.yml` fait tourner le simulateur de nuit sans le PC, sous Linux : scénario « objectif » (8 h, Pine T4), relance comme le vrai bot, une touche Échap après 5 min d'écran bloqué.

| Série | Quand | Nuits | Rouge si |
|---|---|---|---|
| Petite | demande de fusion ou envoi sur `claude/cycle-complet` qui touche le moteur | 2 machines × 4 | une nuit s'arrête avant la fin, ou manque |
| Grande | à la main | 10 machines × 20 | des nuits manquent (panne du simulateur) |

- **Lancer la grande série** : poser l'étiquette « grande simulation » sur une demande de fusion qui touche le moteur (la retirer puis la remettre pour recommencer). Le bouton « Run workflow » de GitHub n'apparaîtra que lorsque ce fichier sera aussi sur `main`.
- **Lire le résultat** : page de l'essai, « Résumé des nuits » (nuits au bout, troncs, anomalies, arrêts avec leurs graines). Les rapports complets sont joints, gardés 14 jours. Une graine donnée rejoue la même nuit.
- **Les anomalies ne mettent pas en rouge** : certaines sont déjà connues (eau profonde, troncs au sol). Elles sont comptées dans le résumé ; à comparer d'un essai à l'autre.
- Le simulateur est dans le code (`src/BitcraftBot.Sim`) depuis la v0.5.15 ; il suit donc la version testée.
- Une nuit simulée réussie ne prouve rien en jeu.

## Gestes que le jeu peut refuser (23/12)
Avant, le simulateur les jugeait réussis d'office. Actifs dans « realiste » et « dur » ; « objectif » (les nuits de GitHub) ne les a pas. **Fréquences estimées, aucune mesurée**, sauf mention.

| Geste | realiste | dur |
|---|---|---|
| Touche Maj+B, Maj+V ou 0 sans effet | 3 % | 10 % |
| Effet d'une touche en retard | jusqu'à 1,5 s | jusqu'à 2,5 s |
| Lâcher refusé (encombré, dénivelé) | 2 % | 8 % |
| Stash qui ne s'ouvre pas, pile qui ne part pas | 2 % ; 0,2 % | 5 % ; 1 % |
| Premier coup raté (vu en jeu le 23/12 au soir : 4 sur 6) | 50 % | 67 % |
| Arbre jamais frappable | 5 % | 15 % |
| Arrivée à côté du point visé | 0,5 case | 1 case |
| Échap, croix d'une fenêtre, « Okay », menu « Logout » ou retour en jeu sans effet | 5 % | 15 % |

- **Fenêtre inconnue : 0,2 par heure, soit 1 à 2 par nuit (inventé).** Le nombre est plausible, un peu haut : dans le code du jeu, une demande d'échange n'est qu'une notification ; restent surtout les annonces du serveur. Le détail était faux : Échap ferme une fenêtre ordinaire presque toujours, mais **jamais** une annonce (un voile du jeu). Corrigé le 24/12 : l'annonce a son bouton « Okay », les autres leur croix (D-143). À mesurer dans les journaux.
- Choix d'un arbre : 11 s (vu en jeu le 23/12).
- Déconnexion par le menu **pour finir une fuite** : échoue toujours, **dans tous les scénarios**, comme dans la fenêtre du bot, où elle n'est pas codée. La mort de faim fait lâcher le chariot, partout aussi.
- Petits objets apparus autour d'un arbre mûr frappé (jeu 1.1) : 0,45 % par point de dégât, 30 s, à 1,5 case au plus (distance supposée).
- `--maintenance 0.3` : vraies maintenances (fréquence par heure, inventée ; 10 à 90 min), liaison du bot fermée ; une fois sur deux le jeu revient seul en jeu, bot aveugle.
- `--gestes-parfaits` : l'ancien banc. Les petits objets passent par la vraie liste du bot (`HarvestDrops`) : inconnu d'elle, un objet arrête la coupe.
- Corrigé : chaque nuit commençait par une fausse déconnexion pour inactivité. Les chiffres d'avant le 23/12 ne se comparent pas aux nouveaux.
- Encore réussi d'office : reprise du chariot chargé loin du personnage, chèvre qui suit partout, taille du chariot entre les arbres, repas, « Get Up ».

## Pannes d'écran (24/12, `SimScreen.cs`)
Avant, l'écran était toujours bien lu et la grande carte ouverte et refermée du premier coup. Maintenant, chaque geste passe par les **vraies règles d'écran du bot** (ScreenGate, ActionReadiness, MapOpener, MapCloser, StrayMap), dans l'ordre de la fenêtre (ouvrir la carte, mesurer, zoomer, mesurer, cliquer, refermer, attendre le départ). Seul le jeu est simulé. Actif dans « realiste » et « dur » ; éteint dans « objectif » (nuits de GitHub), avec `--gestes-parfaits` ou `--sans-pannes-ecran`. **Toutes les fréquences sont INVENTÉES, aucune mesurée.**

| Panne | realiste | dur |
|---|---|---|
| Écran pris pour un autre (« jeu sans ses barres », inconnu, couvert, chargement) | 4 par heure, 1 à 12 s | 12 par heure, 1 à 40 s |
| Carte zoomée pas reconnue (l'essai du 24/12), par tronçon par la carte | 5 %, 2 à 36 s | 20 %, 2 à 120 s |
| Image lue en retard | jusqu'à 1 s | jusqu'à 2,5 s |
| Texte de la carte illisible (barre, coordonnées), par lecture | 5 % | 15 % |
| Touche de la carte sans effet ; effet en retard | 3 % ; 0,3 à 1,5 s | 10 % ; 0,3 à 2,5 s |
| Destination posée, le personnage ne part pas | 3 % | 10 % |
| Caméra bouchée ou mal tournée au premier coup | 5 % | 15 % |
| Jeu ralenti (2 à 10 min, gestes et marche 1,5 à 3 fois plus lents) | 0,5 par heure | 2 par heure |
| Grande carte ouverte sans le bot (fermée par l'Échap de la relance) | 0,05 par heure | 0,3 par heure |

- Un geste refusé par l'écran ne part pas (« pas envoyé ») : vraie attente de la fenêtre (20 s avant un trajet, 60 s avant un autre geste), puis échec réessayable.
- Carte pas prouvée refermée : aucun geste tant qu'elle est vue ; elle est refermée avant le geste suivant ou pendant l'attente d'une relance, sinon l'Échap au bout de 5 min.
- **Rejeu de l'essai du 24/12** : `--scenario depart --graine 0 --carte-zoomee-mal-lue 90 [--troncons-touches N]` (vrai départ, carte zoomée mal lue 90 s, plus que les 45 s de la fermeture). Test : `ScreenFaultSimTests`.
- **Campagne du 24/12** (graines 73001-73060 et 74001-74040, `--sans-aide --echap`) : réaliste 60/60 au bout, médiane 3 030 troncs ; dur **26/40** (avant les pannes d'écran : 40/40). Défaut trouvé dans 11 des 14 nuits perdues : le temps passé avec l'écran qui refuse les gestes comptait comme « marche figée », blocage ou « geste trop long » → zone abandonnée puis arrêt définitif. Corrigé (LongTrip, TaskContext : ce temps ne compte pas, 10 min au plus par trajet et par geste). Contrôle : dur 37/40 (74001-74040), réaliste 19/20 (73001-73020, médiane 3 079). Restent : Échap sans effet sur la carte pendant une panne du serveur (74005, 74022, limite connue D-138), 6 relances en 1 h (74028), chèvre plus près que le chariot (73018).
- **Pas imité** : l'image elle-même (couleurs, nuit, neige, souris devant un repère) : les règles qui lisent les pixels sont testées à part sur des images dessinées (`ScreenTourTests`, `WorldMapMarksTests`) ; la caméra elle-même (le cône de la mini-carte, W) ; le chat ouvert, la boîte « oui / non », le voile pendant un geste ; un écran mal lu pendant l'attente d'une relance ; les clics au sol refusés (sol couvert, contour) ; le dépôt fenêtre par fenêtre (cadres jaunes, TRANSFER).

## Départs variés (24/12)
- `--scenario depart` : du F3 au premier arbre, 2 h. La graine choisit le lieu (reste de la division par 6) : 0 vrai départ du 24/12 (arbres plantés tout autour, aucun arbre permis à portée, mare, chariot 1/2), 1 près du stash, 2 en forêt, 3 en pente, 4 au bord de l'eau, 5 chariot à 25 à 45 cases. Chariot chargé environ 2 fois sur 3.
- Chaque nuit dit le temps jusqu'au premier coup et si la chèvre est sortie. Frapper à 2,5 cases ou moins d'un arbre planté est une anomalie.
- Graines 0 à 35 : 36 départs sur 36, aucune anomalie, premier coup en 1,3 min (médiane), 2 à 3 min en général, 5,1 au plus (panne de serveur simulée) ; chariot chargé : chèvre sortie 20 fois sur 26 (avant : 0 sur 26). Les 6 autres partent sans elle.
- Petites marches (3 cases au plus) : refusées sans relief lu, par l'eau ou une escalade ; une demi-case trop courtes 1 fois sur 4 (estimé).
- Pas joué : clic au sol refusé (sol couvert, contour). Les écrans sont joués depuis le 24/12 (« Pannes d'écran » ci-dessus).

# Gestes du cycle : prouvés en jeu ou pas (22/12, après l'essai de la v0.5.20)

Relevé fait sur tous les journaux réels du PC (`artifacts/release/journaux/`, v0.1 à v0.5.20) et les captures d'analyse.
« Preuve attendue » = la ligne que le journal doit montrer pendant le prochain essai.

## Prouvés en jeu
| Geste | Quand | Preuve vue |
|---|---|---|
| Premier coup calculé (M sur le tronc) | 14/12 (5 sur 5), 18/12, 21/12 | « récolte de … vue sur le serveur » |
| Coupe suivie jusqu'à la chute, relance après l'endurance | 18/12, 21/12 | « … abattu (plus dans l'instantané, ou santé à 0) » |
| Entrée seule dans le jeu (accueil, ENTER BITCRAFT) | v0.5.4, D-123 ; jeu 1.1 : 22/12 et 23/12, en 30 s environ | « ENTER BITCRAFT » doré puis clic |
| Sortir la chèvre (touche 0) | 22/12 19:38 | « Chèvre sortie : … sorti à N …, E … » |
| Maj+B envoyée et reçue par le jeu | 22/12 19:38 | capture `points-arbres_193836` : monté sur la chèvre (mauvaise cible, mais la touche passe) |
| Objets posés lus (arbres plantés et fertiles) | 22/12 19:36 | « Objets posés lus autour du personnage … : 75 » |
| Terrain plat mesuré sur le relief | 22/12 19:38 | « Terrain plat : … permis, … écarté(s) pour la pente » |
| Zone suivante quand il n'y a plus d'arbre | 22/12 19:38 | « zone notée vide, zone suivante » |
| Lâcher le chariot tiré (Maj+B) | 24/12 00:58:38 | « Chariot lâché. » (serveur : plus « tiré ») |
| Prendre le chariot (Maj+B) à 1,1 petite case | 24/12 00:58:42 et 00:59:45 | « Maj+B : chariot à 1,1 petites cases. » puis « Chariot pris. » |
| Troncs reçus par le chariot pendant la coupe | 23/12 21:05:29 | « Le chariot reçoit la cargaison n° 1003 » |
| Se replacer face à l'arbre (clic au sol court) puis second premier coup | 23/12 21:04 à 21:09 | « Se placer face à … réussie : à 2,1 cases de l'arbre, arrêté (serveur) » puis « récolte … vue sur le serveur » |

## Après un échec (25/12)
Chaque étape ratée écrit aussi une ligne « État à l'échec de « … » » (position, marche, véhicule monté, endurance, santé, écran lu,
fenêtres ouvertes, véhicules) et, au plus toutes les 30 s, une image `images\analyse\…_analyse_etape-ratee_….png`. Avec le rapport
d'essai, cela doit suffire à trouver la cause sans refaire l'essai.

## Essai court d'un tour (24/12)
La case « Essai court : un seul tour » de l'onglet Nuit fait un tour puis s'arrête ; à la fin, le journal et le rapport d'essai donnent
le bilan des 11 gestes du tour (`Engine/TourCheck.cs`) : vu, raté (heure, raison) ou pas essayé. La chute d'un T4 (~50 min) reste souvent « commencé, pas fini » : déjà prouvée le 18/12. Recopier ici ceux qui passent à « vu ».

## Jamais prouvés en jeu
| Geste | Preuve attendue au journal |
|---|---|
| Sortir le chariot (Maj+V) | « Chariot sorti » / Déployables : chariot « sorti à … » |
| Prendre le chariot (Maj+B) quand la chèvre est sortie tout près | « Maj+B : chariot à X petites cases, chèvre à Y. » puis « Chariot pris. » |
| Chèvre qui suit pendant un trajet | Déployables : chèvre « suit : oui » et à ≤ 6 du personnage à l'arrivée |
| Long trajet tiré (tronçons, chemin, relief) | « Trajet vers … » puis « arrivé (N …, E …) » sans « aucun tronçon vérifiable » |
| Arrivée à Riverwood | « Étape « Aller à Riverwood » réussie … arrivé à Riverwood (serveur) » |
| Ouvrir le Settlement Stash (étiquette lue, M) | fenêtre « SETTLEMENT STASH » vue |
| Cible du Transfer (clic sur le titre, cadre jaune) | « stash cible du Transfer » avant le clic TRANSFER |
| TRANSFER du chariot et de la chèvre | « dépôt prouvé sur le serveur » (source baisse, stash monte) |
| Maj+clic pile par pile dans le sac | « pile … rangée (serveur) », nourriture et outils jamais visés |
| Fermer les fenêtres (croix) | plus aucune fenêtre du dépôt à l'écran |
| Retour à la zone de coupe après le dépôt | « Cycle : tour n° … : la coupe reprend à … » |
| Attente de la repousse | « Attendre la repousse (jusqu'à HH:mm) » puis reprise |
| Clic au sol pour arrêter une coupe (départ, arbre interdit) | « Coupe de … arrêtée (serveur) » |
| Fuite (sprint, clic au sol) et Get Up | « Fuite vers … » à la suite, sans arrêt entre les pas, puis « Danger passé » |
| Relance seule après une panne du serveur ou une déconnexion | « relance du cycle dans … » puis tâche relancée |
| Retour en jeu après une déconnexion (entrée seule) | « ENTER BITCRAFT » pendant une attente de relance |
| Nouvel essai d'entrée dans le jeu, 10 puis 20 min après un refus (maintenance), 3 au plus | plusieurs « le bot entre dans le jeu » pendant une attente de relance |
| Voile « Signed out » / « Failed to connect » quitté par son bouton (D-142) | « Voile du jeu (signed out) : clic sur son seul bouton … clic fait », puis écran de connexion |
| Lecteur reconnecté avant le jeu après une maintenance (D-142) | « Lecteur du serveur reconnecté », puis « ENTER BITCRAFT », jamais « Logged in elsewhere » |
| Partie quittée par le menu du jeu (D-143) | « Relance : « Logout » de la question … clic fait », puis écran de connexion |
| Annonce du serveur fermée (D-143) | « Voile du jeu (okay) : clic sur son seul bouton », puis écran en jeu |
| Fenêtre inconnue fermée par sa croix (D-143) | « Relance : croix de la fenêtre qui bloque … clic fait », puis écran en jeu |
| Coup pas parti sur le bon arbre : simple échec | « le serveur dit que M a bien visé … » puis un nouvel essai |
| Échap unique (fenêtre qui bloque 5 min) | « Échap : écran de nouveau en jeu (2 lectures de suite) » |
| Gardien qui relance le bot planté | `--reprise-gardien` au journal du nouveau bot |
| Bilan d'une vraie nuit | fichier `bilan_….md` avec des troncs déposés |
| Pierre, cueillette | (éteintes par défaut) |

# Trajets avec le chariot : règles du jeu, gestes du bot, écarts (22/12)
Lu dans le code publié du jeu (`references/BitCraftPublic`) et ses données. Corrigé dans le code, **jamais essayé en jeu**.
Chemins client abrégés depuis `Assets/_Project/Scripts/`, serveur depuis `BitCraftServer/packages/game/src/game/`.

| Geste | Règle exacte du jeu | Ce que faisait le bot | État |
|---|---|---|---|
| Clic gauche au sol | Vise seulement le sol, à travers arbres et bâtiments ; l'interface l'arrête, un personnage sous la souris attire le but sur sa case ; il ne récolte et n'ouvre rien (`MoveRecognizer.cs`, `PlayerActionController.cs`) | Refusait tout sol à moins de 55 px d'une ressource, et toute place avec un contour sous la souris | Corrigé : places libres d'abord, sinon place encombrée, si les touches lues confirment que le clic gauche ne fait que marcher. Contour orange ou bleu (véhicule, personnage) : jamais. Le chariot, la chèvre et le personnage restent interdits, recontrôlés juste avant le clic |
| But dans le dos | La caméra est derrière le personnage : à plus de 1,5 case, ce qui est dans son dos est hors de l'écran ou sous la barre | Échec « aucune place sur du sol libre » | Corrigé : un petit pas vers le but tourne le personnage, puis nouvel essai (une fois) |
| Se tourner, chariot tiré | Le chariot cache le sol jusqu'à 1,25 case devant | Pas de 0,5 à 0,8 case seulement : tous cachés | Corrigé : 1,3 et 1,5 case en plus |
| Case du relief | Arrondi hexagonal (`coordinates/hex_coordinates.rs`, `from_position`) ; rangées impaires décalées d'une demi-case | Partie entière de E et N : case voisine lue 6 fois sur 10 (mesuré sur 100 000 points) | Corrigé partout pour les trajets (`PathCheck.CellOf`, `CenterOf`). Corrigé aussi pour la règle du terrain plat (`ZoneCircuit.Measure`, arrondi des ressources `CellOfFixed`) ; part des arbres gardés avant et après : pas mesurée, la carte lue est sur le PC de Julien |
| Position en tirant | Le serveur met à jour la position du joueur avec celle du chariot (`reducer_helpers/deployable_helpers.rs`, `move_deployable`) | Lit la position du joueur | Bon |
| Limites du chariot | Cart I à III : marche ± 5, eau ≤ 4, vitesse 15 (joueur : 18). **Wagon : ± 2, eau ≤ 2, vitesse 10. Trader Cart : ± 3, eau ≤ 2, vitesse 13** | Marche ± 4 et eau ≤ 4 pour tous | Bon pour un Cart ; à revoir avant d'utiliser un Wagon ou un Trader Cart |
| But occupé | Le jeu va à la case libre voisine, sans message (`AbilityMove.cs`) ; but impossible : case atteignable la plus proche (`WorldPathFinder.cs`, 2 000 cases au plus) | Arrivé à 3 cases du but | Bon |
| Dépôt vers le chariot | 15 petites cases = 5 cases de l'écran (`withdraw_from_deployables_range`) | 4,5 cases au plus | Bon |

## À vérifier en jeu
- Une étiquette du jeu sous la souris (nom de bâtiment, icône de la carte) compte-t-elle comme de l'interface ? Le clic serait perdu sans message ; le bot le voit (« n'a pas bougé ») et échoue proprement.
- À pied, le jeu peut choisir un détour par de l'eau profonde ou une marche de 5 à 6 : le bot ne contrôle que la ligne droite. En tirant le chariot, impossible (eau ≤ 4, marche ≤ 5).

- Un autre joueur sous la souris a un contour vert, comme un arbre : en dernier recours, le clic peut mener vers sa case. À plus de 5 cases environ, un contour orange est trop petit pour être reconnu.
- Fuite ou arrêt de coupe avec demi-tour : 7 à 10 s estimées pour les deux clics (délai du geste : 15 s).

## Pour le simulateur
- Il ne modélise pas l'écran : un clic au sol y réussit toujours. À ajouter : refus sans demi-tour si le but est à plus de 1,5 case dans le dos, zone du chariot, sol encombré.
- Vitesse : 15 en tirant, 18 à pied. Position du joueur = celle du chariot tiré.

## Essai réel du 24/12 (v0.5.23) : corrigé, à revoir en jeu

- **Grande carte zoomée pas reconnue** (23 % de gris au lieu de 45 %) : elle est reconnue par ses éléments fixes, à tout zoom (bandeau « Map Options », croix, barre du bas ; `WorldMapMarks`). La fermeture attend un refus passager (10 s) et rappuie une fois si la touche s'est perdue.
- **30 s d'attente d'un relief déjà lu** : le bot n'attend plus que si du relief manque vraiment. Sinon il part par une autre case, vérifiée comme les autres (« dégagement »), ou abandonne tout de suite. Les règles d'eau et de falaise n'ont pas changé. Le journal donne la raison du refus et le relief autour. Cause exacte de l'essai 1 : **À vérifier** (le relief de ce moment n'a pas été gardé).
- **Tronçon parti pendant que le serveur dit encore « marche »** : attente de l'arrêt avant W (8 s au plus). Un tronçon dont aucun clic n'est parti ne marque plus de case bloquée.
- **Point de reprise « chariot déplacé de 11597,6 cases »** : pas de comparaison quand le chariot n'a pas été enregistré.
- **Seconde relecture (24/12)** : les cinq corrections sont justes. Ajouté : un tronçon arrêté par son délai sans avoir bougé (limite de gestes par minute, carte lente) ne marque plus de case bloquée ; un pas que le serveur ne finit jamais (prise du chariot) ne dit plus « marche » après 4 s (`MoveStale`), sinon chaque arbre serait refusé jusqu'à la marche suivante.

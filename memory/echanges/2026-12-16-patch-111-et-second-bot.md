# Mise à jour 1.1.1 du jeu et second bot de Julien (16/12/2026)

Session Opus. Rien codé. Julien n'a pas encore essayé la version en cours (v0.5.7 ; il parlait de la v0.5.5).

## 1. Mise à jour 1.1.1 « The Start of Snowfall » (16/12, 15 h 32)
Source : [notes de version Steam](https://store.steampowered.com/news/app/3454650/view/703288005436113244?l=french).

| Changement | Effet possible sur le bot | À faire |
|---|---|---|
| Corrigé (« likely ») : monde rendu noir quand le **brouillard atmosphérique** était coupé d'une connexion à l'autre | Explique le décor noir du 13/12 : la cause était le brouillard, pas les nuages | Fait : `technique/reglages-du-jeu.md` corrigé |
| **Météo d'hiver** : neige qui tombe, neige sur les ressources, couche de neige au sol (« Enhanced ») ; réglages Disabled / Standard / Enhanced | Neige blanche à l'écran : peut gêner le contour vert, les repères du HUD et la lecture des troncs. Neige sur les ressources : couleur des arbres changée | **À vérifier en jeu.** Conseil à Julien : météo sur Disabled, neige coupée. Ajouter ces réglages au contrôle des réglages (chantier 4) : ils manquent au relevé, venu du code du 04/12 |
| **Nouveaux repères de suivi** : icônes bleues par catégorie sur la mini-carte et le HUD | Risque pour la lecture de la goutte bleue (D-123) et du cône : une icône bleue collée au personnage peut fausser la forme | **À vérifier en jeu** : la goutte doit rester lue (le journal dit « goutte pas lue » sinon) |
| Boutons « épingle » ajoutés aux quêtes suivies et au compendium du HUD | Nouveaux boutons : peuvent changer les zones d'interface ou les repères du HUD | À vérifier sur une capture |
| Traces de pas, de sabots, de roues | Aucun | — |
| Correctif de sécurité poussé le 15/12 | Inconnu pour la lecture du serveur | Vérifier au prochain lancement que la connexion marche toujours |

## 2. Second bot de Julien (dépôt privé, lu le 16/12)
Dépôt privé de son ancien compte professionnel ; projet arrêté sur ce PC le 15/12, peut-être repris sur son PC personnel. Julien : « prends exemple dessus, il y a beaucoup de choses qui méritent d'être faites ». **Rien de ses rapports n'est recopié ici** (dépôt public, D-120) : seulement des idées, réécrites.

État vu : beaucoup de conception, d'analyses et de tests hors ligne (plus de 1 300) ; essais en jeu limités à la lecture du serveur, à quelques touches et à l'affichage. Pas de récolte en jeu.

### Idées à proposer à la session Fable (maître, D-126)
1. **Marquer chaque entrée envoyée par le bot** (champ prévu par Windows à cet effet) : le crochet distingue alors à coup sûr Julien, le bot et un autre logiciel (macro, prise en main à distance). Arrêt d'urgence plus fiable que « souris bougée ».
2. **Surveiller le crochet clavier et souris** : Windows peut le retirer sans prévenir ; sans lui, plus d'arrêt d'urgence.
3. **Commande de production** : Julien donne une liste « objet → quantité » à atteindre dans son coffre ; un calcul pur choisit la prochaine tâche (récolter, transformer, déposer, manger, se reposer), en relisant tout sur le serveur après chaque tâche. Au-delà de « Récolter la zone » (déjà notée le 12/12).
4. **Simulateur de nuit** : rejouer des milliers de nuits avec le moteur, sans le jeu, pour trouver les blocages (le second bot y a trouvé 4 défauts de planification). Complète le moteur de tâches (chantier 3).
5. **Chaque essai en jeu produit un rapport automatique** : chaque geste, le signal du serveur attendu, le délai mesuré, réussi ou non. Julien n'a qu'à envoyer le fichier.
6. **Peu de questions, posées juste après l'action** pendant un essai (leçon du second bot : seize questions à la fin ont donné une réponse fausse).
7. **Overlay dans un programme à part**, relié au bot par un canal local : s'il plante, le bot continue. À peser contre D-133 (overlay simple).
8. **Déplacement par clic sur la mini-carte avec apprentissage passif** (Julien clique, le bot apprend où est la mini-carte) : déjà prévu au chantier 5.

## 3. Réponses de Julien (16/12)
- **Second bot** : il continue, sur son PC personnel, à partir du 17/12 au soir (dépôt dupliqué). **À terme, fusion des deux** : garder le meilleur des deux dépôts, ou en créer un troisième à partir des deux (confirme D-120).
- **Météo d'hiver : coupée pendant que le bot tourne** (accord de Julien). Le contrôle des réglages (chantier 4) devra la vérifier ; noms exacts des lignes du menu : **à relever** (absents du code du 04/12).
- Rappel : même compte de jeu pour les deux bots, **jamais en même temps** (D-120).

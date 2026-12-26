# PASSATION — fichier roulant (réécrit en fin de chaque session)

- **Dernière session** : 26/12 nuit, projet Claude « BOT BITCRAFT » (plusieurs fils, Julien absent jusqu'au 26/12 vers 18 h).
- **Version** : **v0.5.32** sur `claude/cycle-complet`, exe à faire sur le PC ; avant : v0.5.31 (exe fait, essayé le 26/12 à 21h41 et 21h48). Le cycle n'a encore jamais fait un tour en jeu. `main` : inchangée.

## Fait le 24/12 au soir : v0.5.26 (93 à 107)
- 93 reprise de coupe après l'endurance, 94 et 98 nourriture 8 h (jamais de repas au stash) et onglet Nuit (estimation, bilan), 95 case longée, 96 nuits dures, 97 écran qui refuse les gestes, 99 jeu planté ([D-144](decisions/D-144-jeu-plante.md)), 100 usure de la hache, 101 simulateur sans hache cassée, 102 grande carte à l'aveugle, 103 pierre et cueillette (éteintes), 104 Échap après les croix, 105 loups comme le jeu et fuite à pied, 106 essai court d'un tour, 107 relecture croisée. Grande série et comparaison : [E-010](etapes/E-010-cycle-complet.md), « Résultat de l'essai ».

## Fait le 24/12 tard : v0.5.27 (109, 110)
- 109 jeu planté pendant un trajet relancé tout de suite, voisin frappé par erreur sur une pente laissé ; 110 grande carte : un seul responsable de la touche. Grande série 427/540 (v0.5.26 : 413), réaliste 178/180, aucun recul ; ancien simulateur 60/60, 40/40, dur sans ennemis 40/40 (34) : [E-010](etapes/E-010-cycle-complet.md).

## Fait le 25/12 matin : v0.5.28 (112 à 119)
- 112 étape ratée gardée, 113 pannes en chaîne, 114 contours pas vus et faim en attente, 115 détour autour du chariot caché, 116 relecture croisée, 117 simulateur comparé au jeu, 118 chariot loin pas plein ramené, 119 relance rapide de la coupe. Grande série 431/540 ; même simulateur, v0.5.27 contre v0.5.28 : 322 contre 326 sur 360 : [E-010](etapes/E-010-cycle-complet.md).

## Fait le 25/12 après-midi : v0.5.29 (121 à 125)
- 121 plantation relue avant chaque coup, 122 relecture croisée (plan B), 123 simulateur comme la fenêtre, 124 simulateur (premier coup bloquant, touche 0, vrai dépôt), 125 Steam étalé et repas de la fenêtre au simulateur. Grande série 437/540 ; même simulateur, v0.5.28 contre v0.5.29 : 438 contre 437 sur 540 : [E-010](etapes/E-010-cycle-complet.md).

## Fait le 26/12 : v0.5.30 (128, 130)
- 128 abri après une fuite : la panne du serveur passe avant l'attente (nuits ratées de la v0.5.29 dans [tests-corses](technique/tests-corses.md)). Grande série mêmes graines 437 → 444/540. 130 relecture croisée des demandes 123 à 129 : aucun défaut du bot, docs rangées.

## Fait le 26/12 au soir : v0.5.31 (essai de la v0.5.30 par Julien)
- Deux F3 (21:07:06 et 21:07:41) sans aucun geste : souris sur la mini-carte, bulle « Open Map » sur la flèche du nord, repère « mini-carte » à 88 % (90 exigés), jeu cru couvert par une fenêtre. Flèche retirée des repères, attente de l'écran annoncée. Carte de l'onglet Nuit noire : vue partie de N 0, E 0. Le cycle n'a toujours pas fait un tour.

## Fait le 26/12 tard : v0.5.32 (132 à 136, essai de la v0.5.31 par Julien)
- Chèvre et chariot sortis en jeu, puis fuite en rond devant un Alpha Jakyl au repos, 0 arbre. 132 souris écartée et attentes dites, 133 onglet Nuit fluide et « Lancer dans ces cases », 134 et 135 ennemis selon le relief, 136 fuite et petits trajets. La limite de 20 gestes par minute a figé la fuite 14 s : 40 pendant une fuite dans la version suivante (D-145).

## En cours (demandes ouvertes)
- 32 : ramasser les troncs laissés au sol par une fuite. Option éteinte : il manque des captures de Julien, puis le geste à l'écran.

## À faire ensuite, dans l'ordre
1. **Essai court d'un tour avec Julien (v0.5.32)**, case de l'onglet Nuit, puis une vraie nuit : [E-010](etapes/E-010-cycle-complet.md) ; preuves attendues au journal : [gestes à prouver](technique/gestes-a-prouver.md).
2. Corriger, puis 1 h surveillée, puis une nuit. Fusion sur `main` après l'essai réussi et le go de Julien.
3. Déconnexion par le menu (filet d'une fuite ratée) : repérer le bouton avec Julien. 4. Sur le PC : `tools/maj-bitcraftpublic.ps1` (code du jeu 1.1).

## Attend Julien
- Limite de pente, et règle pour la pierre et la cueillette : [Q-047](questions-ouvertes/Q-047-limite-de-pente.md).
- [Q-039](questions-ouvertes/Q-039-reprise-seule-gardien.md) reprise après le gardien ; [Q-044](questions-ouvertes/Q-044-reglage-remplir-vehicule.md) réglage « véhicule d'abord ». Branches fusionnées à supprimer.

## À ne pas toucher
- `memory/site-recettes/`, `website-recipes/` : site des recettes. `memory/archive/` : lecture seule. BitJita : hors plan du bot.

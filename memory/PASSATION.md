# PASSATION — fichier roulant (réécrit en fin de chaque session)

- **Dernière session** : 26/12 nuit, projet Claude « BOT BITCRAFT » (plusieurs fils, Julien absent jusqu'au 26/12 vers 18 h).
- **Version** : **v0.5.34** sur `claude/cycle-complet`, exe à faire sur le PC ; avant : v0.5.33 (essayée le 27/12 à 0h05). Le cycle n'a encore jamais fait un tour en jeu. `main` : inchangée.

## Fait avant : v0.5.26 à v0.5.29
- Détail : [CHANGELOG](../CHANGELOG.md), mesures : [E-010](etapes/E-010-cycle-complet.md).

## Fait le 26/12 : v0.5.30 (128, 130)
- 128 abri après une fuite : la panne du serveur passe avant l'attente (nuits ratées de la v0.5.29 dans [tests-corses](technique/tests-corses.md)). Grande série mêmes graines 437 → 444/540. 130 relecture croisée des demandes 123 à 129 : aucun défaut du bot, docs rangées.

## Fait le 26/12 au soir : v0.5.31 (essai de la v0.5.30 par Julien)
- Deux F3 (21:07:06 et 21:07:41) sans aucun geste : souris sur la mini-carte, bulle « Open Map » sur la flèche du nord, repère « mini-carte » à 88 % (90 exigés), jeu cru couvert par une fenêtre. Flèche retirée des repères, attente de l'écran annoncée. Carte de l'onglet Nuit noire : vue partie de N 0, E 0. Le cycle n'a toujours pas fait un tour.

## Fait le 26/12 tard : v0.5.32 (132 à 136, essai de la v0.5.31 par Julien)
- Chèvre et chariot sortis en jeu, puis fuite en rond devant un Alpha Jakyl au repos, 0 arbre. 132 souris écartée et attentes dites, 133 onglet Nuit fluide et « Lancer dans ces cases », 134 et 135 ennemis selon le relief, 136 fuite et petits trajets. La limite de 20 gestes par minute a figé la fuite 14 s : 40 pendant une fuite en v0.5.33 (D-145).

## Fait le 27/12 dans la nuit : v0.5.34 (essai de la v0.5.33 par Julien)
- Essai : chariot et chèvre sortis et rangés sans ordre, puis 20 clics de 1 à 4 cases devant une falaise (arbre à 37 cases, 141 pas), coupé à 170 s. Corrigé : véhicules (138), trajets (`GameWalk`), délai selon le chemin, carte Nuit relue (139).
- Nouveau, demandé par Julien : arbres choisis un par un (`PickedTrees`, `WoodCycleLoop.Picks.cs`, `MainWindow.Picks.cs`, `arbres-choisis.json`).

## En cours (demandes ouvertes)
- 32 : ramasser les troncs laissés au sol par une fuite. Option éteinte : il manque des captures de Julien, puis le geste à l'écran.

## À faire ensuite, dans l'ordre
1. **Trois arbres choisis un par un avec Julien (v0.5.34)**, onglet Nuit, puis une vraie nuit : [E-010](etapes/E-010-cycle-complet.md) ; preuves attendues au journal : [gestes à prouver](technique/gestes-a-prouver.md).
2. Corriger, puis 1 h surveillée, puis une nuit. Fusion sur `main` après l'essai réussi et le go de Julien.
3. Déconnexion par le menu (filet d'une fuite ratée) : repérer le bouton avec Julien. 4. Sur le PC : `tools/maj-bitcraftpublic.ps1` (code du jeu 1.1).

## Attend Julien
- Limite de pente, et règle pour la pierre et la cueillette : [Q-047](questions-ouvertes/Q-047-limite-de-pente.md).
- [Q-039](questions-ouvertes/Q-039-reprise-seule-gardien.md) reprise après le gardien ; [Q-044](questions-ouvertes/Q-044-reglage-remplir-vehicule.md) réglage « véhicule d'abord ». Branches fusionnées à supprimer.

## À ne pas toucher
- `memory/site-recettes/`, `website-recipes/` : site des recettes. `memory/archive/` : lecture seule. BitJita : hors plan du bot.

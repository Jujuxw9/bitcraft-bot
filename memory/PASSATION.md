# PASSATION — fichier roulant (réécrit en fin de chaque session)

- **Dernière session** : 24/12 après-midi, projet Claude « BOT BITCRAFT » (plusieurs fils).
- **Version** : **v0.5.25** sur `claude/cycle-complet`. **L'exe est à publier sur le PC** depuis cette branche (l'exe v0.5.24 n'a pas été essayé). Essai de la v0.5.23 le 24/12 vers 1 h : arrêt au premier trajet (grande carte zoomée pas reconnue), aucun arbre coupé ; corrigé en v0.5.24, pas revu en jeu. Le cycle n'a encore jamais fait un tour en jeu. `main` : inchangée.

## Fait le 22/12
- **v0.5.14 à v0.5.20** : relecture du cycle, nuits dures, pierre et cueillette (éteintes), terrain plat, faux arrêts, coins dangereux, touche Échap.
- **v0.5.21**, demandes fusionnées dans cet ordre : 48 visée et coupe, 44 objets posés et ennemis redemandés après un refus, 47 coins dangereux contournés au retour, 46 aller voir plus loin sans arbre plat ([règle](technique/terrain-plat.md)), 51 trajets et relief (arrondi hexagonal), 52 chariot et chèvre ([gestes](technique/gestes-vehicules.md)), 49 dépôt ([détail](technique/depot-stash.md)), 50 simulateur comme le jeu.
- **v0.5.22** : 53 retour à la base jamais fermé par un coin dangereux, 54 [chariot trop loin du stash](technique/depot-stash.md) : autre côté, puis nouvel essai.
- **GitHub** : tests Windows et nuits simulées à chaque demande de fusion ([mode d'emploi](technique/simulateur-nuit-github.md)).

## Fait le 23/12 : v0.5.23
- 55 et 63 simulateur, 56 chèvre toujours sortie ([D-139](decisions/D-139-chevre-toujours-sortie.md)), 57 se relever après une mort, 58 choix de l'arbre rapide, 59 objets apparus en frappant, 60 fuite, 61 cycle allumé d'office, 62 feuillage, 65 interface simplifiée, 66 et 67 ratés et dépôt réessayés.

## Fait dans la nuit du 24/12 : v0.5.24 (69 à 77)
- 70 lancement plus rapide ([D-141](decisions/D-141-lancement-rapide.md)) ; 71 reprise seule après une maintenance ([D-142](decisions/D-142-reprise-apres-maintenance.md)) : voile « Signed out » quitté, lecteur reconnecté avant le jeu, mort pendant l'attente, compteurs gardés. Jamais vu en jeu : lire « Voile de déconnexion » et « Lecteur du serveur reconnecté » au journal. Complété par la [D-143](decisions/D-143-reprise-plus-courte-et-fenetres.md) : « Logout » du menu si le jeu revient avant le bot, annonces du serveur, croix d'une fenêtre avant Échap.
- Départ : chèvre sortie même chariot chargé ([gestes](technique/gestes-vehicules.md)), raison de l'attente et de l'arrêt au panneau, départs variés au [simulateur](technique/simulateur-nuit-github.md).
- Retour et dépôt : chariot garé au stash jamais repris avant d'être vidé, fenêtres refermées, fausses pertes, chèvre coincée ([détail](technique/depot-stash.md)). Jamais vu en jeu.

## Fait le 24/12 : v0.5.25 (79 à 91)
- Onglet NUIT : 79 cases de coupe, 85 carte hexagonale (validée par Julien), 89 claim, chemins et bâtiments, F3 = cycle complet, réglages recommandés remis une fois.
- [Tests corsés](technique/tests-corses.md) : 80 cadre, 81 et 82 écran, 84 dangers, 86 dépôt, 87 trajets, 88 coupe, 83 serveur, 90 et 91 chemin du chariot et obstacles appris. Grande série mélangée lancée sur la demande 92.

## En cours (demandes ouvertes)
- 32 : ramasser les troncs laissés au sol par une fuite. Option éteinte : il manque des captures de Julien, puis le geste à l'écran.
- 64 (brouillon) : pierre et cueillette, fin de récolte et visée des cibles basses. Pas relue ; base très en retard. À reprendre après l'essai du bois.
- 45 : simulateur, vraie règle Échap. Repris par la 50 (déjà fusionnée) : peut être fermée.

## À faire ensuite, dans l'ordre
1. **Essai d'un tour complet avec Julien (v0.5.25)** : 10 étapes et points à vérifier dans [E-010](etapes/E-010-cycle-complet.md) ; preuves attendues au journal : [gestes à prouver](technique/gestes-a-prouver.md).
2. Corriger, puis 1 h surveillée, puis une nuit. Fusion sur `main` après l'essai réussi et le go de Julien.
3. Déconnexion par le menu (filet d'une fuite ratée) : repérer le bouton avec Julien.
4. Sur le PC : `tools/maj-bitcraftpublic.ps1` (copie du code du jeu 1.1).

## Attend Julien
- Limite de pente, et règle pour la pierre et la cueillette : [Q-047](questions-ouvertes/Q-047-limite-de-pente.md).
- [Q-039](questions-ouvertes/Q-039-reprise-seule-gardien.md) reprise après le gardien ; [Q-044](questions-ouvertes/Q-044-reglage-remplir-vehicule.md) réglage « véhicule d'abord ». Branches fusionnées à supprimer.

## À ne pas toucher
- `memory/site-recettes/`, `website-recipes/` : site des recettes. `memory/archive/` : lecture seule. BitJita : hors plan du bot.

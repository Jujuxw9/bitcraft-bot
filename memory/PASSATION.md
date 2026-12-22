# PASSATION — fichier roulant (réécrit en fin de chaque session)

- **Dernière session** : du 21 au 22/12, projet Claude « BOT BITCRAFT » (plusieurs fils en même temps, Julien absent).
- **Version** : **v0.5.18** sur `claude/cycle-complet` (cde06bd9), 1661 tests verts, cycle **jamais essayé en jeu**. `main` = v0.5.10 (ea80709).

## Fait le 22/12
- **v0.5.14, v0.5.15** : relecture du cycle, nuits dures, bilan du matin, froid ou ennemi, alerte neige ; pierre ([E-011](etapes/E-011-recolte-pierre.md)) et cueillette ([E-012](etapes/E-012-cueillette.md)), éteintes par défaut.
- **v0.5.16** (demandes 31, 33) : arbres sur terrain plutôt plat ([règle](technique/terrain-plat.md)), repas repris au stash, éteint par défaut ([détail](technique/depot-stash.md)).
- **v0.5.17** (34, 35) : plus d'arrêt définitif pour une ressource que le bot vient d'abattre, ni pour un vieux tas au sol.
- **v0.5.18** (36, 37, 39) : relief attendu au départ, arbre tombé pendant un arrêt, zones sans chemin écartées sans finir la nuit.
- **GitHub** : tests Windows et nuits simulées à chaque demande de fusion ([mode d'emploi](technique/simulateur-nuit-github.md)).

## En cours
- Demande 40 : contourner un coin dangereux au lieu d'écarter toutes les zones derrière. Fusionnée (4f3172fd), relue deux fois (GO), dans la v0.5.19 : trajet normal inchangé, sortie d'un coin par le plus court, retour au stash jamais bloqué par un coin (les coins ne sont passés qu'aux trajets vers une zone).
- Demande 32 : ramasser les troncs laissés au sol par une fuite. Ouverte, option éteinte : il manque des captures de Julien, puis le geste à l'écran.

## À faire ensuite, dans l'ordre
1. **Essai d'un tour complet avec Julien** : 10 étapes et points à vérifier dans [E-010](etapes/E-010-cycle-complet.md).
2. Corriger, puis 1 h surveillée, puis une nuit. Fusion sur `main` après l'essai réussi et le go de Julien.
3. Avant une nuit seule : coder la touche Échap (autorisée, D-137 ; pas codée).
4. Déconnexion par le menu (filet d'une fuite ratée) : repérer le bouton avec Julien.
5. Sur le PC : `tools/maj-bitcraftpublic.ps1` (copie du code du jeu 1.1).

## Attend Julien
- Touche Échap : redire oui avant de la coder dans le vrai bot. Limite de pente, et règle pour la pierre et la cueillette : [Q-047](questions-ouvertes/Q-047-limite-de-pente.md).
- [Q-039](questions-ouvertes/Q-039-reprise-seule-gardien.md) reprise après le gardien ; [Q-044](questions-ouvertes/Q-044-reglage-remplir-vehicule.md) réglage « véhicule d'abord ». Tickets #12 et #15 à fermer, branches fusionnées à supprimer.

## À ne pas toucher
- `memory/site-recettes/`, `website-recipes/` : site des recettes. `memory/archive/` : lecture seule. BitJita : hors plan du bot.

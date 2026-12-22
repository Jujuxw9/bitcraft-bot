# Dépôt au Settlement Stash (chantier 6, 21/12/2026)

Demande de Julien (21/12 soir) : à Riverwood, tout ce qui est dans le sac, le chariot et la chèvre va dans **son Settlement Stash** ; la **nourriture et les outils restent dans le sac** ; en cas de doute, tout dans le stash.

## Ce qui est vérifié (données du jeu, code serveur)
- `Settlement Stash` (building_desc 985246037) : catégorie **Bank**, **64 cases d'objets + 16 cases de cargo** de 60 000 000 de volume : **il accepte les troncs** (10 000 par case). Le Cargo Stockpile n'est donc pas nécessaire : premier jet = tout dans le stash.
- C'est un inventaire **personnel** (`inventory_create_personal`) : une seule ligne `inventory_state` (owner = bâtiment, player_owner = Julien), créée à la première ouverture. **Déjà lue par le bot** (abonnement player_owner) ; le bâtiment est dans `bank_state` (déjà lu).
- Distances serveur (`inventory_helper.rs`) : bâtiment à 2 cases de son empreinte ; véhicule à soi à 10 cases (15 depuis le jeu 1.1 ; le bot garde 10).

## Comment ça marche
1. Trouver le stash : banque où Julien a son inventaire personnel, la plus proche.
2. Lister : sac (inventaire 0 ; la ceinture n'est jamais touchée) + véhicules **sortis et à 10 cases au plus** ; nourriture et outils du sac gardés.
3. Aller au stash s'il est à plus de 6 cases du centre ; ouvrir ; ranger **pile par pile** ; preuve lue sur le serveur à chaque pile (la source baisse, le stash monte) ; fermer.
4. Bilan : pour chaque objet, total avant (sources + stash) = total après, et aucun nouveau sac au sol. Sinon arrêt (objets peut-être perdus).
- Ok seulement si tout est rangé et prouvé. Partiel = échec réessayable ; stash introuvable ou perte = échec définitif. Temps : 8 min au plus (la boucle coupe à 10).

## Repas au stash (22/12, ticket #16, éteint par défaut, jamais vu en jeu)
Interrupteur « Repas au stash » dans OPTIONS. Julien doit laisser des plats cuisinés dans le Settlement Stash.
- **Quand** : tout est rangé, le stash est encore ouvert, et la faim plus les repas du sac tiennent moins de 3 h (1 point par minute). Le bot reprend jusqu'à 6 h, 4 clics au plus, 60 s au plus.
- **Quoi** : seulement des plats qui donnent le bonus de nourriture ; jamais une potion ni un aliment cru. Le plat déjà dans le sac d'abord, puis le plus nourrissant.
- **Geste** : un clic **simple** sur la case du stash. Le jeu en met au plus une case dans le sac (client officiel, `AbilityTransfer.cs`). Pas de Maj + clic : il remplirait le sac. Le bot ne clique jamais une case du sac : la nourriture ne peut pas en sortir.
- **Avant le clic** : sac et stash seuls en jaune, 64 cases à l'écran = serveur, plat toujours dans la case, 6 cases libres dans le sac. Un écart = pas de clic.
- **Raté** : écrit au journal, le dépôt réussit quand même. Deux ratés de suite, ou un autre objet pris : plus d'essai avant le prochain démarrage du bot.
- **Mesuré** sur la capture de Julien du 21/12 (`StashGrid`) : 16 colonnes, première case à (+24, +24) du cadre ; les 35 cases pleines et les 29 vides sont bien reconnues.
- **À voir en jeu** : l'ordre des cases, le clic sur les titres qui met sac et stash en jaune, le plat qui arrive dans le sac.

## Code
`src/BitcraftBot.Engine/Deposit/` : `DepositProcedure` (le dépôt), `DepositPlanner` + `SettlementStash` (calculs), `ServerDepositWorld` (lecture serveur prête), `DepositTask` (essai seul, sans la boucle). Les gestes à l'écran (`IDepositSkills`) sont dans l'application depuis la v0.5.12 : `MainWindow.Stash.cs` (ouvrir, TRANSFER du chariot et de la chèvre, fermer) et `MainWindow.StashBag.cs` (sac, Maj + clic pile par pile). **Jamais essayés en jeu.** Tests : `tests/BitcraftBot.Tests/Engine/EngineDepositTests.cs`.

## À vérifier en jeu
- Position du stash : `bank_state.coordinates` converti (x + z/2) dans la même unité que la position du personnage ? Mesurer devant le stash.
- Taille de l'empreinte du stash (marge d'arrivée 6 cases).
- Maj + clic depuis la fenêtre du chariot ou de la chèvre, stash ouvert en même temps.
- Nourriture ou outils trouvés dans le chariot ou la chèvre : rangés au stash (Julien, D-137).

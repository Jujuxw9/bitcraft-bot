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

## Code
`src/BitcraftBot.Engine/Deposit/` : `DepositProcedure` (le dépôt), `DepositPlanner` + `SettlementStash` (calculs), `ServerDepositWorld` (lecture serveur prête), `DepositTask` (essai seul, sans la boucle). Les gestes à l'écran (`IDepositSkills`) sont dans l'application depuis la v0.5.12 : `MainWindow.Stash.cs` (ouvrir, TRANSFER du chariot et de la chèvre, fermer) et `MainWindow.StashBag.cs` (sac, Maj + clic pile par pile). **Jamais essayés en jeu.** Tests : `tests/BitcraftBot.Tests/Engine/EngineDepositTests.cs`.

## À vérifier en jeu
- Position du stash : `bank_state.coordinates` converti (x + z/2) dans la même unité que la position du personnage ? Mesurer devant le stash.
- Taille de l'empreinte du stash (marge d'arrivée 6 cases).
- Maj + clic depuis la fenêtre du chariot ou de la chèvre, stash ouvert en même temps.
- Nourriture ou outils trouvés dans le chariot ou la chèvre : rangés au stash (Julien, D-137).

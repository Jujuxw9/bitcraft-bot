# D-099 — Capacités à part, onglet Marché, vignettes, recherche du centre vers les bords (v0.4.45)

- **Statut** : Validée
- **Date** : 2026-12-02
- **Validée par** : Julien (message du 02/12 au soir, après l'essai de la v0.4.44)

## Contexte
Essai de la v0.4.44 (02/12, 19 h 39) :
- le premier coup a visé un contour à gauche (342, 605), et M a sélectionné « une entité qui n'est pas une ressource » ; le bot s'est arrêté ;
- ensuite, pendant les coupes de Julien, Hewing Strikes ne partait plus (« veut lancer Hewing Strikes, attend : actions bloquées ») ;
- la carte montrait encore du T4 et du T5 : dans les données du jeu, les filons de minerai T4+ n'ont pas de recette d'extraction.

Demandes de Julien :
- capacités dans un circuit à part ;
- recherche à l'écran : le centre d'abord, puis s'écarter ;
- onglet marché (R18) ;
- sac et banques en icônes, paliers en couleur ;
- bonus actifs en haut de l'onglet BOT ;
- @GPT coupé par défaut ;
- seulement trois capacités auto.

## Décision
1. **Capacités auto à part** :
   - `ActionController.PressIndependentAsync` et `WhyNotIndependent` gardent toutes les sécurités : jeu actif, Julien qui tape, chat, limite par minute ;
   - un blocage du bot (premier coup raté, F7, F8) ne les arrête pas ; seul leur interrupteur compte.
2. **Seulement trois capacités** : Let It Run, Hewing Strikes et Heavy Swings, avec leur nom exact.
   - Julien a dit « heavy strikes » ; dans sa barre, c'est **Hewing Strikes** (touche 7).
   - Leur case est retrouvée à chaque lecture de la barre d'action.
3. **Carte** : une ressource sans recette ou sans outil est cachée si son palier dépasse le meilleur outil de la ceinture.
4. **Recherche à l'écran** :
   - grille de l'écran, gardée seulement dans la direction d'un arbre accepté devant la caméra (à 18° près) et loin du chariot ;
   - triée **du centre vers les bords** ;
   - l'image de chaque contour choisi est gardée (`analyse_contour_…`) pour apprendre la forme des arbres.
5. **Onglet MARCHÉ** :
   - tables publiques `sell_order_state` et `buy_order_state` (lecture seule) ;
   - barre de recherche ;
   - deux listes : à vendre (le moins cher en haut) et demandé (le mieux payé en haut), avec objet, palier, quantité, prix et colonie ;
   - rafraîchi au plus toutes les 5 s, 400 lignes au plus par liste ;
   - si le serveur refuse, cette lecture est retirée en premier.
6. **Onglet PERSONNAGE** : sac, ceinture et banques en vignettes (quantité en haut à gauche, palier en bas à droite dans sa couleur, lieu dans l'info-bulle).
7. **Onglet BOT** : bonus actifs en 4e carré du haut, petites pastilles, effets dans l'info-bulle.
8. **@GPT** coupé au démarrage ; la case l'active pour la session.

## À vérifier
- Prix du marché : à l'unité ou pour le lot ? (`price_threshold`)
- `item_type` 1 = cargaison ?
- Taille de la table du marché de R18 (charge du PC).

## Conséquences
- Fichiers :
  - `Server/World/Market.cs` ;
  - `App/MainWindow.Market.cs` ;
  - `ActionController` (`IgnoreHalt`) ;
  - `OutlinePick.TreePoints` (centre d'abord) ;
  - style `ItemTiles` (`MainWindow.xaml`).
- Tests : `V0445Tests`, `V0318Tests.Capacite_part_meme_si_le_bot_est_bloque`.

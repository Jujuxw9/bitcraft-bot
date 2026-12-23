# Simulateur de nuit (chantier 5-0, D-134)

Fait tourner la **vraie** boucle `WoodCycleLoop` (et `HarvestWoodLoop` dedans), le vrai moteur (`TaskRunner`, gardes,
point de reprise) et la vraie limite de 8 h par jour (`OnlineTime`) sur un monde inventé, en temps accéléré : une nuit de
12 h en 1 à 2 s. Aucun écran, aucun réseau, aucun clavier. Projet : `src/BitcraftBot.Sim` (programme `simulateur-nuit`).

## Lancer
Depuis la racine du dépôt (Windows ou Linux) :

```
dotnet run --project src/BitcraftBot.Sim -- --scenario tous --nuits 3 --rapport artifacts/simulation/rapport.md
```

Options : `--scenario realiste|rapide|pannes|sans-chevre|tous`, `--nuits N`, `--graine G` (même graine = même nuit),
`--heures H` (durée), `--sans-aide` (la nuit s'arrête au premier arrêt de la boucle), `--journal` (journal complet du
moteur par nuit, à côté du rapport). Code de sortie 1 si une anomalie est vue. Sous Linux : `-p:EnableWindowsTargeting=true`
et `TZ=Europe/Paris` (la journée de jeu change à 6 h, heure de Julien).

## Ce qui est simulé
- Forêts d'arbres (T2 et autre palier, mûrs et jeunes, repousse), coupe par coups (≈ 1000 points/min), endurance
  (≈ 6 min de coupe, 35 s de repos, reprise automatique du jeu), faim, repas.
- Butin : troncs au chariot s'il est à 5 cases de l'arbre, objets à la chèvre puis au sac ; le reste tombe au sol dans un
  tas à ton nom (comme extract.rs).
- Savoir-faire du cycle (version simulée des modules) : sortir chariot et chèvre, long trajet par étapes de 30 cases qui
  contourne l'eau profonde, dépôt (troncs → Cargo Stockpile, reste → Settlement Stash, nourriture et outils gardés).
- Pannes tirées au hasard : blocage, marche figée, ennemi, lecture du serveur en retard, coupure, fenêtre inconnue,
  premier coup raté.

## Comment lire le rapport
- **Anomalies** : ce qui ne doit jamais arriver (troncs ou objets au sol, eau profonde, nourriture déposée, compteur faux,
  limite de 8 h dépassée, faux arrêt). Chacune est un bug à corriger ou un chiffre à vérifier.
- **Aides du simulateur** : quand la boucle s'arrête, le simulateur fait ce que la fenêtre ne sait pas encore faire
  (relancer, fuir, Échap, déplacer le chariot) et le compte. Chaque aide = un trou d'autonomie.
- **Arrêts** : toutes les fins de la boucle, regroupées, avec les dernières lignes du journal.

## Scénario « objectif » (Julien, 21/12) : 8 h, Pine T4, autour du stash
Chiffres du jeu, pas inventés : points de vie et butin par point de dégât (BitJita /api/resources/26 et /16, tirage par point
comme probabilistic_item_stack.rs) : un Mature Pine T4 (80 000 points) donne ≈ 621 troncs, 685 écorces, 249 sèves, 249 graines,
40 résines ; un Young (20 000) ≈ 155 troncs. Cases du sac de volume 6 000 (player_create.rs) : écorce 50, sève 100, graine 10,
résine 500 par case. Chariot Cart (I) : 2 cases de cargo × 250 + 4 cases d'objets. Stash : 64 cases d'objets, 16 de cargo.
Rythme 1 150 points/min (essai du 19/12). Options utiles : `--chevre-rangee` (option « Sortir la chèvre » du bot éteinte ; allumée par défaut), `--sans-ennemis`, `--mort-arrete` (bot d'avant le 23/12 : la première mort finit la nuit), `--stash N` (cases d'objets du stash).

## Limites (à vérifier en jeu)
Chiffres supposés : vitesse de marche, butin par coup, taille du sac et de la chèvre, distance de Riverwood (Q-041),
la chèvre n'a pas de case de cargaison (Q-043). Le simulateur ne voit ni l'écran, ni la caméra, ni les vrais clics :
« un test vert ne prouve rien en jeu ».

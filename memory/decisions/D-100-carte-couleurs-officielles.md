# D-100 — Carte du bot aux couleurs officielles des biomes

- **Statut** : Validée
- **Date** : 2026-12-06
- **Validée par** : Julien (message du 06/12, après l'analyse du jeu open source)
- **Liens** : D-070, D-073, Q-034 (proposition P16), [services-suite.md](../technique/jeu-open-source/services-suite.md)

## Contexte
L'onglet CARTE du bot colore les biomes avec des couleurs choisies par le bot (D-070). Le code de la carte officielle (`WorldMapClient`, dépôt du 04/12) donne les 19 couleurs du jeu et la règle de rendu.

## Décision
La carte du bot prend les couleurs officielles : 19 couleurs de biome, eau `#2F374D` (lac, rivière, océan, marais), relief comme la carte du jeu. Table dans `services-suite.md`, section 5.

## Alternatives écartées
Garder les couleurs du bot.

## Conséquences
À coder dans une prochaine version (`TerrainColors`). Le reste des propositions de l'analyse attend le choix de Julien (Q-034).

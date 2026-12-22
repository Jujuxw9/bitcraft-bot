# Q-047 — Terrain plat : quelle limite, et pour quelles récoltes ?

- **Statut** : Ouverte (22/12/2026)
- **Priorité** : Moyenne
- **Attend** : Julien, après le premier essai en jeu

## Contexte
Julien veut couper « sur des surfaces plutôt plates » (21/12). Le bot écarte un arbre si l'écart de hauteur autour de lui (5 × 5 cases) est de 5 ou plus. Détail : [terrain-plat.md](../technique/terrain-plat.md).

## Questions
1. **La limite de 5 convient-elle ?** C'est une valeur de départ, jamais vue en jeu. Le bilan « Terrain plat » du journal donnera les vrais écarts.
2. **La règle vaut-elle aussi pour la pierre et la cueillette ?** Aujourd'hui : bois seulement. Pour : le bot évite les pentes partout. Contre : les roches sont souvent dans les pentes, il pourrait en rester très peu.

## En attendant
Limite 5, bois seulement. Pierre et cueillette sont éteintes par défaut.

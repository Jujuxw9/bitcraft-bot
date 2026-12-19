# Q-038 — Arbre le plus rentable au lieu de « mûrs d'abord », et arrêt quand le sac déborde ?

- **Statut** : Ouverte
- **Priorité** : Haute (avant les nuits)
- **Créée le** : 2026-12-19
- **Liens** : D-096 (mûrs préférés), [etapes/E-005](../etapes/E-005-sac-plein-arbre-rentable.md), E-004

## Question
1. **Arbre le plus rentable** : D-096 fait couper les arbres mûrs d'abord. Les données du jeu (`resource_desc.json`, 19/12) montrent qu'un **Young Pine Tree (20 000 points) et un Mature Pine Tree (80 000 points) donnent chacun 1 seul « Fine Trunk »** (pareil en T2 : Young Birch 5 500 et Mature Birch 22 000 donnent 1 « Simple Wood Trunk »). Un jeune donne donc ~4 fois plus de troncs par heure. Faut-il choisir l'arbre qui tombe le plus vite (points restants, puis distance) au lieu des mûrs d'abord ? (L'expérience Forestry, elle, dépend des coups donnés, pas de l'arbre : même XP par minute.)
2. **Sac qui déborde** (écorce, sève qui tombent au sol, les troncs vont toujours au chariot) : arrêter la tâche, ou seulement une alerte comme aujourd'hui ?

## Pistes / options
- Les deux sont codés sur la branche `claude/project-thread-sso23u` (v0.5.9), chacun derrière un **interrupteur dans OPTIONS, éteint par défaut** : « Arbre le plus rentable » et « Arrêter si le sac déborde ».
- Recommandé : allumer « Arbre le plus rentable » (et mettre D-096 à jour) ; pour le sac, garder l'alerte la nuit tant que le dépôt à la banque n'existe pas.

## Ce qui bloque
Les réponses de Julien (dimanche).

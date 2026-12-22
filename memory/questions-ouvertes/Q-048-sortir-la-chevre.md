# Q-048 — Sortir la chèvre pendant la coupe ?

- **Statut** : Ouverte (22/12/2026)
- **Priorité** : Moyenne
- **Attend** : Julien

## Contexte
Julien veut la chèvre sortie pendant la coupe ([D-137](../decisions/D-137-cycle-complet-stash-8h-bot.md)). Essai du 22/12 : Maj + B a pris la chèvre, plus proche, au lieu du chariot. Une chèvre qui suit s'arrête à environ 2 petites cases du personnage, souvent plus près que le chariot. Vide, le bot peut la ranger ; chargée, non : ses troncs tomberaient au sol. Détail : [gestes-vehicules.md](../technique/gestes-vehicules.md).

## Question
Garder la chèvre rangée, ou permettre au bot de **cliquer sur le chariot** pour le prendre même quand la chèvre est plus proche ? Le clic reste à coder et à voir en jeu ; il n'est permis aujourd'hui qu'après une mort (D-120).

## En attendant
Option « Sortir la chèvre » éteinte : chariot seul, 500 troncs par voyage au lieu de 700.

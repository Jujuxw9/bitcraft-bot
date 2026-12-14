# D-132 — Chariot : Maj + B permis pour le prendre et le lâcher ; palier T2 ; après une fuite ; nage

- **Statut** : Validée
- **Date** : 2026-12-14
- **Validée par** : Julien (réponses dictées du 14/12)
- **Liens** : D-086 (point changé), D-095 (remplacée), D-093, D-118 (points 3, 8, 11 changés), D-120, D-128

## Décision
1. **D-095 est retirée.** Plus de fin de zone après 10 arbres ou 4 h : la boucle tourne jusqu'à l'arrêt.
2. **Palier** : la hache de Julien coupe T1, T2 et T3. Le bot travaille en **T2** par défaut (choix de Claude, délégué par Julien : une coupe plus longue est plus facile à fiabiliser). T3 possible. T1 seulement pour un essai court.
3. **Maj + B** : prend le chariot s'il est sorti et pas tenu, ou le lâche s'il est tenu. **Permis au bot**, pour ces deux gestes seulement : lâcher le chariot près des arbres, le reprendre pour partir (dépôt, fuite, après une mort). Avant et après l'appui, l'état « tenu / lâché » est lu sur le serveur. Change D-086 et D-102 sur ce point.
4. **Maj + V** : sort ou range le chariot. **Toujours interdit au bot** tant que Julien ne dit pas le contraire.
5. **Après une fuite** : la seule chose à récupérer est le chariot. S'il est déjà tenu (ou rangé), le bot choisit **un autre endroit proche** pour récolter. Il ne revient pas au même arbre. Change D-118, point 8.
6. **Eau** : traverser l'eau peu profonde est permis. **Jamais nager avec le chariot.** Nager sans chariot n'est possible que chariot vide et rangé : cas pas prévu pour le bot.

## À vérifier (en jeu, chantier 5)
- Comment le serveur montre « chariot tenu » et « chariot lâché ».
- La distance à laquelle Maj + B prend le chariot.
- « Un autre endroit proche » : distance minimale à l'ennemi. Proposition : 40 cases au moins, à régler à l'essai.

Rien n'est codé.

# D-132 — Chariot : Maj + B (prendre, lâcher) et Maj + V (sortir, ranger) permis ; palier T2 ; après une fuite ; nage

- **Statut** : Validée
- **Date** : 2026-12-14
- **Validée par** : Julien (réponses dictées du 14/12)
- **Liens** : D-086 (point changé), D-095 (remplacée), D-093, D-118 (points 3, 8, 11 changés), D-120, D-128

## Décision
1. **D-095 est retirée.** Plus de fin de zone après 10 arbres ou 4 h : la boucle tourne jusqu'à l'arrêt.
2. **Palier** : la hache de Julien coupe T1, T2 et T3. Le bot travaille en **T2** par défaut (choix de Claude, délégué par Julien : une coupe plus longue est plus facile à fiabiliser). T3 possible. T1 seulement pour un essai court.
3. **Maj + B** : prend le chariot s'il est sorti et pas tenu, ou le lâche s'il est tenu. **Permis au bot**, pour ces deux gestes seulement : lâcher le chariot près des arbres, le reprendre pour partir (dépôt, fuite, après une mort). Avant et après l'appui, l'état « tenu / lâché » est lu sur le serveur. Change D-086 et D-102 sur ce point.
4. **Maj + V** : sort ou range le chariot. **Permis au bot** (Julien, 14/12, deuxième réponse), dans trois cas seulement :
   - **ranger le chariot vide** pour marcher plus vite (aller vers la zone des arbres, repartir de la banque) ;
   - **sortir le chariot** une fois devant les arbres ;
   - **ranger le chariot vide** près de la banque, après le dépôt complet.
   Jamais ranger un chariot qui contient quelque chose : le contenu est lu sur le serveur avant l'appui. État « sorti / rangé » lu sur le serveur avant et après. Change D-086 sur ce point.
5. **Après une fuite** : la seule chose à récupérer est le chariot. S'il est déjà tenu (ou rangé), le bot choisit **un autre endroit proche** pour récolter. Il ne revient pas au même arbre. Change D-118, point 8.
6. **Eau** : traverser l'eau peu profonde est permis. **Jamais nager avec le chariot.** Nager sans chariot n'est possible que chariot vide et rangé : cas pas prévu pour le bot.
7. **Le cycle complet** (précise D-128) : aller à pied, chariot rangé → sortir le chariot devant les arbres → récolter, chariot lâché à côté → chariot plein : le prendre (Maj + B) et le conduire à la banque → déposer → ranger le chariot vide (Maj + V) → repartir à pied.
8. **Après une fuite** : « un autre endroit proche » = à 40 cases au moins de l'ennemi, à régler à l'essai (validé par Julien).

## À vérifier (en jeu, chantier 5)
- Comment le serveur montre « chariot tenu » et « chariot lâché ».
- La distance à laquelle Maj + B prend le chariot.
- Ce que devient le contenu si l'on range un chariot non vide (le bot ne le fait jamais).
- Où le chariot apparaît quand on le sort, et la place libre qu'il lui faut.

Rien n'est codé.

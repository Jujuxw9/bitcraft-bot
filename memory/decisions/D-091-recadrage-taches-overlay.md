# D-091 — Recadrage : bot par tâches, commandé depuis l'overlay (F1 à F8), touche de la carte

- **Statut** : Validée
- **Date** : 2026-11-28
- **Validée par** : Julien
- **Liens** : Q-030 (résolue), D-092 (touches F5 à F7 et choix de la v0.4.37), Q-029, D-086, D-089

## Contexte
Le 28/11, « Se déplacer ici » ne marche pas : la touche 0x34 n'ouvre pas la grande carte du jeu. Julien juge l'interface trop dispersée. Il veut revenir à l'essentiel : donner une tâche au bot, qui la fait seul et dit « terminé ».

## Décision
1. **Vocabulaire** : la « fenêtre bot » (l'exe, sur le 2e écran) et l'« overlay » (par-dessus le jeu) sont deux choses distinctes.
2. **Commande depuis l'overlay** : touches F1 à F8, libres dans le jeu jusqu'à preuve du contraire (F9 à F12 plus tard si besoin). F1 = ouvrir ou fermer le menu. Le jeu reste toujours la fenêtre active. La fenêtre bot ne sert qu'à regarder. But : faire simple, puis transférer dans l'overlay ce que Julien fait aujourd'hui dans la fenêtre bot.
3. **Plan, dans l'ordre** :
   1. le déplacement ;
   2. les touches F1 à F8 et le menu de l'overlay ;
   3. la tâche « Récolter du bois » de bout en bout ;
   4. la fenêtre bot simplifiée ;
   5. plusieurs tâches à la suite.
4. **Tâche « Récolter du bois »** : filtre par palier (T1 ou T2 ; Julien farme du T2), arbre le plus proche du palier choisi. Une ressource précise peut aussi être demandée. Un arbre fini = message de fin et arrêt, pas d'enchaînement.
5. **Onglet CHAT retiré** : l'archive continue (heure, canal, joueur, texte). PERSONNAGE et VOYAGEURS : inchangés. CARTE : gardée pour regarder.
6. **Touche de la grande carte** : « , » (Maj = « ? »), à droite du N en AZERTY, scancode 0x32 (v0.4.34).
7. **Réglages du jeu** changés depuis le 23/11 : voulus par Julien. Mini-carte 750, ouverture auto des coffres allumée, riposte allumée. On n'y touche pas.

## Alternatives écartées
- Continuer à commander depuis la fenêtre bot, avec Alt + Tab : peu fiable, le jeu perd la main.
- Plein écran exclusif : l'overlay ne s'affiche pas par-dessus. On reste en plein écran sans bordure.

## Conséquences
- `technique/reglages-du-jeu.md` à corriger (mini-carte 750, coffres 1).
- Le bot lit la direction de la caméra sur la mini-carte, réglée à 250 jusqu'ici : à revérifier à 750.
- Les questions de la nuit sur le déplacement (Q-029) se tranchent au fil des essais.

## Complément du 2026-11-28 (navigation de l'overlay, Julien)
Les touches F sont en ligne sur le clavier : la navigation de l'overlay est **horizontale**.
- **F1** : afficher ou cacher l'overlay.
- **F2** : élément précédent (gauche).
- **F3** : valider.
- **F4** : élément suivant (droite).
- **F5 à F7** : à répartir (retour, changer une valeur, pause), pour que tout tienne en 8 touches.
- **F8** : **arrêt propre de l'action en cours**, sans fermer le bot. La tâche s'arrête net mais proprement : touches relâchées, grande carte refermée si besoin, ligne claire au journal.

Premier menu validé : Tâches (Récolter du bois · palier ; Aller à l'arbre le plus proche sans récolter), Réglages, ligne d'état toujours visible.

## Mise en œuvre (v0.4.37, 28/11)
Menu F1 à F8 et tâches « Récolter du bois · palier », « Aller à l'arbre le plus proche » faits en v0.4.37 ; choix de détail dans D-092. Restent : onglet CHAT à retirer, fenêtre bot simplifiée, plusieurs tâches à la suite.

> Note (29/11) : onglet CHAT retiré dans le code (prochaine version, v0.4.40). L'archive du chat (`archive-chat\chat.db`) et l'historique du chatbot @gpt restent enregistrés, sans affichage.

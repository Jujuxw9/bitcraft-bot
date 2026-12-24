# D-141 — Lancement plus rapide et départ tout seul en option

- **Statut** : Validée
- **Date** : 2026-12-24
- **Validée par** : Julien (24/12, 1 h 07 : « je veux que ce soit un truc rapide et direct ») ; détails choisis par Claude (Julien absent, « prends tes recommandations »)
- **Liens** : change les rythmes du point 15 de [D-118](D-118-reponses-julien-18-questions.md)

## Décision
1. Du lancement du jeu par le bot jusqu'à la première image « en jeu », l'écran est lu toutes les 250 ms (plus le temps de lecture) au lieu d'une seconde. Deux images différentes sont toujours exigées avant un clic, et « ENTER BITCRAFT » est toujours relu juste avant.
2. Accueil : 6 clics au plus, 3 s entre deux (rien n'y est cliquable par erreur). Connexion : inchangée, 2 clics au plus, 8 s entre deux.
3. Le voile et les écrans inconnus gardent leur rythme d'une seconde : un fondu au noir du chargement n'arrête pas le bot.
4. Option « Démarrer tout seul » (onglet BOT), **éteinte par défaut** : une fois en jeu, compte à rebours de 5 s affiché, F8 annule, puis exactement F3, avec les mêmes contrôles. Une fois par lancement du bot, jamais après un arrêt (F7, F8, mort, voile), pas après une relance du gardien.
5. L'ordre ne change pas : bot connecté, puis jeu.

## Conséquences
- Mesure du 24/12, avant : environ 38 s du lancement du bot au HUD reconnu, dont 16 s de chargement du jeu, hors de portée du bot. Gain attendu : 4 à 6 s, **à vérifier** en jeu.
- « Remettre les réglages recommandés » ne touche pas à cette option.
- Code : `MainWindow.Screen.cs`, `MainWindow.AutoStart.cs`, `AutoStartRule.cs`, `StartupScreens.cs`.

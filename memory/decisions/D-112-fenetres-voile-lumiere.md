# D-112 — Fenêtres par largeur, voile plein écran = arrêt, lumière du jeu (P12, P13)

- **Statut** : Validée
- **Date** : 2026-12-07
- **Validée par** : Julien (propositions validées le 06/12, plan du 07/12), ligne 13
- **Liens** : D-052, D-108, Q-034, `technique/jeu-open-source/resume-technique.md` (§ 12, 13), `taches-planifiees/2026-12-07/T13-15h00-fenetres-voile-lumiere.md`

## Contexte
Le bot voyait les fenêtres du jeu seulement par leur corps crème (D-052). Le code du jeu dit : fenêtres de largeur fixe (314 à 1340 px en 1080p), à position libre, thème clair (`#E9DFC4`) ou sombre (`#2E2B3B`) ; voile plein écran `#1D1B22` à 80 % pour la mort et la connexion ailleurs. Sous ce voile, le bot classait l'écran « inconnu », ce qui ne bloquait pas ses actions. La lumière de la scène dépend de l'heure du jeu (jour 5 700 s, nuit 1 200 s) et du biome (forêts sombres).

## Décision
1. **Voile (P12)** : nouvel écran `GameScreen.Voile`. Reconnu quand les coordonnées ne se lisent plus et que 95 % des points de l'écran sont dans la plage du voile (0,8 × voile à 0,8 × voile + 51), carte du monde exclue. Le texte du voile est lu : « Knocked Out », « Go Home », « Get Up » = mort ; « Logged in elsewhere », « Logout » = connexion ailleurs.
2. Voile avec un mot reconnu : **arrêt immédiat** du bot (journal, bulle). Sans mot : arrêt s'il est vu 2 fois de suite (un fondu ne compte pas). Un seul arrêt par voile. Toutes les actions sont aussi bloquées tant que l'écran est « voile » (comme accueil, connexion, chargement).
3. **Fenêtres (P12)** : largeur comparée à la plage officielle (± 2 cases de 24 px). Une zone crème hors plage **bloque quand même** (D-052 gardée) ; le journal l'appelle « zone crème de taille inhabituelle ». Fenêtres du thème sombre (`#2E2B3B` ± 6, bleu > rouge de 8) vues aussi, **seulement** à la largeur d'une fenêtre (un ciel de nuit ne bloque pas le bot).
4. **Lumière (P13)** : heure du jeu = heure Unix mod 6 900 s (nuit à partir de 5 700 s) ; biome sous le personnage lu dans les morceaux de terrain ; forêts sombres = Bois de pins, Toundra, Jungle, Canopée tropicale, Crêtes volcaniques. Écrit dans le journal (détail, catégorie « Lumière ») à chaque changement, ajouté à l'échec « Pas de contour vert trouvé ». **Aucun seuil de lecture changé** (prudence du plan) : les seuils seront ajustés sur les journaux.

## Alternatives écartées
- Arrêt sur le seul voile vu une fois, sans mot : un fondu au noir pourrait arrêter le bot.
- Fenêtres reconnues seulement par une liste de titres : la liste complète n'est pas connue ; le titre reste lu pour le journal.
- Changer dès maintenant les seuils du contour selon la nuit : rien ne montre encore qu'ils échouent la nuit.

## Conséquences
- v0.4.56. `Perception/Screen/ScreenVeil.cs`, `VeilWatch.cs` (nouveaux), `GameScreenClassifier` (écran `Voile`), `GameWindows` (largeur, thème sombre), `Server/World/GameLight.cs` (nouveau), `App/MainWindow.Light.cs` (nouveau), `MainWindow.Screen.cs` (arrêt sur le voile). Tests : `V0456Tests` (27 cas).
- À vérifier en jeu : la nuit commence bien à 5 700 s dans le cycle ; le voile réel est bien reconnu (aucune capture d'un voile pour l'instant) ; les fenêtres du thème sombre ont bien le fond `#2E2B3B`.

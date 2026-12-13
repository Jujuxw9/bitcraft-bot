# D-123 — v0.5.4 : direction lue sur la goutte de la mini-carte après une marche

- **Statut** : Validée (correction d'un défaut vu par Julien)
- **Date** : 2026-12-13
- **Liens** : D-117, D-121

## Constat (essai de la v0.5.3 par Julien, à pied)
- Pendant une coupe : points bons.
- Après s'être approché d'un arbre, sans couper : points décalés.

## Mesure
Direction vraie, trouvée en alignant les troncs sur les images : 120° au lieu de 100° calculés, 95° au lieu de 114°, 68,5° au lieu de 63°. Le dernier pas ne suffit pas à connaître la direction du personnage.

## Décision
1. Après une marche : direction **lue sur la goutte bleue** de la mini-carte. Le jeu la tourne à chaque image où le personnage se déplace. Écart : 3° au plus sur 9 images (8 gardées en test).
2. Pendant et juste après une coupe : le calcul (la goutte ne bouge plus).
3. Goutte cachée ou déformée : le calcul, et le journal le dit.
4. Souris : durée réelle du trajet respectée (elle était environ doublée par l'horloge de Windows).
5. Entrée dans le jeu : plus d'attente de 8 s entre l'accueil et « ENTER BITCRAFT ».

## Testé
979 tests verts. **Pas encore essayé en jeu.** Essai avec le chariot : encore à faire, la v0.5.3 n'a été essayée qu'à pied.

## Limite
Mini-carte orientée nord obligatoire (« Lock minimap »), 1920 × 1080.

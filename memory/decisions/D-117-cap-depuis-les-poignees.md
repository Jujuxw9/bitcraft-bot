# D-117 — v0.5.1 : direction du personnage prise depuis les poignées du chariot

- **Statut** : Validée (correction d'un défaut vu par Julien)
- **Date** : 2026-12-12
- **Liens** : D-116, Q-036, [04-camera-et-projection.md](../technique/client-profond/04-camera-et-projection.md) (2.10)

## Constat (premier essai de la v0.5.0 par Julien)
- Après une marche puis W : points sur les troncs (images de 12:10:40, 12:11:46 et 12:12:06).
- Pendant une coupe, puis W : tous les points décalés ensemble (images de 12:11:37 et 12:11:52 : environ 25° et 20° d'erreur ; 12:14:09 et 16:32:03 : environ 5°).

## Cause
- Avec le chariot, la caméra suit le chariot, mais W prend la direction du **personnage**, qui est aux poignées, **5,42 unités** devant le point lu sur le serveur (`Cart.prefab`, `DeployableEntity.Board`).
- En coupe, le personnage se tourne vers l'arbre **depuis les poignées**. Arbre à 10 unités seulement : l'angle n'a rien à voir avec celui vu du chariot.
- Le chariot ne tourne que si l'arbre est à plus de 1,6 petite case du personnage (`ExtractAnimator`). Le jeu arrête de tourner à 5,73° de la cible. Coupe finie : le personnage revient dans l'axe du chariot.
- Défaut voisin corrigé : un pas court, commencé et fini entre deux lectures (0,5 s), était ignoré.

## Décision
1. `HeadingTracker` suit la direction du chariot et celle du personnage, avec ces règles.
2. Le dernier pas est pris dans chaque message du serveur (`PlayerSnapshot.LastMove`).
3. La direction est lue au moment de l'appui sur W, pas 0,5 s après.
4. **Pas de Release GitHub** pour la 0.5 (Julien, 12/12) ; le dépôt, lui, est tenu à jour.

## Contrôle
Nouveau calcul, pour les deux images les plus fausses : 319° et 252°. Mesuré sur les images : 324 à 327° et 247 à 251°. Direction du chariot estimée à l'œil sur ces images. **À confirmer en jeu.**

## Limites
- Monture (chèvre) : mêmes règles que le chariot, distance des poignées fausse. À vérifier.
- W pendant que le personnage tourne encore (0,5 s après le clic) : points un peu décalés.

## Essai du 12/12 au soir et du 13/12
Règle **incomplète** : image de 19:23:38, cap calculé 110°, réel estimé 85 à 90°. Après une marche, les points restent bons. Détail : [passation](../archive/echanges/2026-12-13-passation-nouveau-claude.md).

**Corrigé par D-121** (13/12) : la limite de 1,6 case se mesure en cases hexagonales.

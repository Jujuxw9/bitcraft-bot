# Session — 2026-12-01 — Chantier overlay (v0.4.42)

- **Agent** : Claude Code (tâches planifiées, une par heure de 9 h à 18 h)
- **Durée / poste** : une journée, PC de Julien, sans essai réel (Julien teste le soir)

## Objectif
Un overlay beaucoup plus grand, plus simple et plus moderne, avec une charte de couleurs et plus de menus (demande de Julien, 8 h 25).

## Réalisé
Plan : [plan-overlay-2026-12-01.md](../../technique/plan-overlay-2026-12-01.md). Architecture : section 44 de `architecture-suite.md`.
1. Charte (`OverlayTheme`, `OverlayStyle`) : couleurs, tailles S à XL, opacité.
2. Modèle du menu : 6 pages (Tâches, État, Inventaire, Réglages, Journal, Système), touches F1 à F8.
3. Vue : panneau vertical à gauche, barre des touches, placement gauche, centre ou droite.
4. Pastille d'état : voyants, ligne d'activité, barre de santé de l'arbre, arbres coupés.
5. Pages État et Inventaire remplies avec les données du serveur.
6. Réglages dans le menu et dans l'onglet OPTIONS.
7. Bulles de notification et page Journal.
8. Finition : fondu, ombre, bulles sans chevauchement.
9. Revue : couleurs d'état en double supprimées.
10. v0.4.42 : 873 tests, 0 avertissement, .exe dans `artifacts/release`. Pas de Release GitHub (D-076 : prochaine en 0.5.x).

## Décisions prises (liens D-NNN)
Aucune nouvelle D-NNN. Choix par défaut (taille L, panneau à gauche, couleurs) pris à la place de Julien, modifiables.

## Questions ouvertes créées (liens Q-NNN)
Aucune.

## Prochaines étapes
Essai du soir par Julien (voir [le bilan](../echanges/2026-12-01-bilan-overlay.md)) ; puis retour à l'essai du premier coup (v0.4.41).

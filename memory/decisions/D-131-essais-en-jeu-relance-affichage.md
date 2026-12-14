# D-131 — Essais en jeu par Claude, relance du jeu, affichage fixe

- **Statut** : Validée
- **Date** : 2026-12-14
- **Validée par** : Julien
- **Liens** : D-006, D-039, D-120

## Décision
1. **Essais en jeu lancés par Claude** : permis quand Julien ne joue pas, **toujours sous sa supervision**, jamais seul.
2. **Jeu déconnecté** pendant une session : le bot relance le jeu **une fois** et reprend. Deuxième coupure : arrêt propre.
3. **Affichage** : toujours 1920×1080, même échelle d'interface, sur ce PC. Sinon le bot refuse de démarrer.

## À vérifier
- La relance du jeu oblige à reconnecter le bot **avant** le jeu (D-039) : sinon le jeu est éjecté. Comment le bot le fait sans reconnexion automatique interdite : à étudier avant de coder.

## Inchangé
- Avant tout essai : ni l'autre bot ni le jeu ne tournent déjà (D-120).

# D-128 — Le cycle : chariot plein, banque de Snowrest, retour

- **Statut** : Validée
- **Date** : 2026-12-14
- **Validée par** : Julien
- **Liens** : D-002, D-016, D-118 (point 2 changé), D-120, D-124

## Décision
1. Le chariot est **toujours sorti**, près de l'arbre coupé.
2. Chariot plein : le bot **conduit le chariot** jusqu'au dépôt.
3. Dépôt = la **banque (stash) de la colonie de Julien à Snowrest**.
4. Le bot dépose, revient, et recommence.

## Conséquences
- Change D-118, point 2 (« chariot plein : arrêt »).
- Élargit D-120, point 1 : prendre le chariot (le « monter ») était permis **seulement** après une mort. Conduire le chariot à la banque demande ce même geste. Touches `-`, `=`, Maj + V, Maj + B : toujours interdites (D-086). Geste exact pour conduire : **À vérifier** au chantier 5.
- Nourriture et outils toujours gardés au dépôt (D-118, point 4, inchangé).
- Rien n'est codé : chantiers 5 (trajets, conduite du chariot) et 6 (dépôt) de `ETAT.md`.

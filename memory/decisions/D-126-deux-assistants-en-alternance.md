# D-126 — Deux assistants sur ce dépôt, en alternance

- **Statut** : Remplacée en partie par D-135
- **Date** : 2026-12-14
- **Validée par** : Julien
- **Liens** : D-125, [ETAT.md](../ETAT.md), [PASSATION.md](../PASSATION.md)

## Décision
1. Deux assistants travaillent sur ce dépôt, sur le même PC, **en alternance** (jamais en même temps sur les mêmes fichiers).
2. La session **Fable** est maître : orchestration, plan, arbitrages.
3. La session **Opus** suit ce plan.
4. En arrivant, chacun lit `memory/ETAT.md` puis `memory/PASSATION.md`.
5. En partant, chacun réécrit `memory/PASSATION.md`.
6. `git pull --rebase --autostash` avant de travailler et avant de pousser.

## Conséquences
- Le journal par session (`memory/journal/`) est arrêté et archivé : PASSATION.md le remplace.
- La session du site des recettes reste à part (séries DS et QS).

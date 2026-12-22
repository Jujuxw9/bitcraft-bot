# Fiches d'étape (méthode D-134)

Une fiche par étape du plan ([../PLAN.md](../PLAN.md)), écrite **avant le code** et validée par Julien (« go »). Nom : `E-NNN-sujet.md`, numéros séquentiels jamais réutilisés.

## Fiches

| Fiche | Étape | Version | État |
|---|---|---|---|
| [E-001](E-001-recolte-en-chaine-fiable.md) | Récolte en chaîne fiable autour du chariot (arbre collé, arbre hors de vue, liste noire, rapport d'essai) | v0.5.8 | Sur `main` ; essai du 19/12 sans replacement déclenché (replacement pas encore vu en jeu) |
| [E-002](E-002-anti-blocage.md) | Anti-blocage pendant une action | v0.5.9 | Codée, relue (GO) ; sur `main` depuis le 21/12 ; essai en jeu à faire |
| [E-003](E-003-point-de-reprise.md) | Point de reprise après une action | v0.5.9 | Codée, relue (GO) ; sur `main` depuis le 21/12 ; essai en jeu à faire |
| [E-004](E-004-faim-endurance-serveur.md) | Faim, famine, sac plein et coups lus sur le serveur | v0.5.9 | Codée, relue (GO) ; sur `main` depuis le 21/12 ; essai en jeu à faire |
| [E-005](E-005-sac-plein-arbre-rentable.md) | Ne pas couper à perte, céder l'arbre pris (Q-038) | v0.5.9 | Codée, relue (GO) ; sur `main` depuis le 21/12 ; essai en jeu à faire |
| [E-006](E-006-gardien.md) | Gardien Windows : relancer le bot s'il plante (Q-039) | v0.5.9 | Codée, relue (GO) ; sur `main` depuis le 21/12 ; rien d'installé |
| [E-007](E-007-depart-objectif-planb.md) | Contrôle avant départ, objectif de la nuit, plan B | v0.5.9 | Codée, relue (GO) ; sur `main` depuis le 21/12 ; essai en jeu à faire |
| [E-008](E-008-estimation-temps.md) | Estimation du temps de coupe des arbres repérés | v0.5.9 | Codée, relue (GO) ; sur `main` depuis le 21/12 ; essai en jeu à faire |
| [E-009](E-009-sac-plein-arret-session-6h.md) | Sac qui déborde : alerte et arrêt ; session de 6 h (D-136) | v0.5.10 | Sur `main` depuis le 21/12, tests verts ; **essai en jeu à faire** (session passée à 8 h, D-137) |
| [E-010](E-010-cycle-complet.md) | Cycle complet : chariot et chèvre, zones, longs trajets, dépôt au stash, danger, relance | v0.5.11 à v0.5.18 (`claude/cycle-complet`) | Codée, relue (GO sous réserve d'essai), 1661 tests verts, marche à suivre du premier essai en 10 étapes ; **jamais essayée en jeu** |
| [E-011](E-011-recolte-pierre.md) | Récolter la pierre avec le même cycle (interrupteur éteint par défaut) | après la v0.5.14 (`claude/recolte-pierre`) | Codée ; go de Julien et **essai en jeu à faire** |
| [E-012](E-012-cueillette.md) | Cueillir les plantes sauvages avec le même cycle (interrupteur éteint par défaut) | après la pierre (`claude/cueillette`) | Codée ; go de Julien et **essai en jeu à faire** |

## Gabarit

```markdown
# E-NNN — Titre de l'étape

- **Version visée** : v0.X.Y
- **État** : Conception | Validée par Julien (date) | Codée | Relue (go / no go) | Essayée en jeu (réussie / ratée)

## But
Une phrase : ce que Julien verra en jeu.

## Ce que fait le bot, geste par geste
1. ...

## Risques et garde-fous
| Risque | Garde-fou |
|---|---|

## Essai prévu (marche à suivre pour Julien)
1. ...
**Réussi si** : un chiffre lu sur le serveur (ex. 5 arbres sur 5, 0 mauvais objet).

## Lots de code
- Lot 1 : ... (compte rendu en 2-3 lignes, tests)

## Relecture indépendante
- Relu par : sous-agent (modèle), date. Verdict : go / no go, raisons.

## Résultat de l'essai
- Date, rapport lu, chiffre obtenu, ce qui reste.
```

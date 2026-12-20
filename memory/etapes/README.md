# Fiches d'étape (méthode D-134)

Une fiche par étape du plan ([../PLAN.md](../PLAN.md)), écrite **avant le code** et validée par Julien (« go »). Nom : `E-NNN-sujet.md`, numéros séquentiels jamais réutilisés.

## Fiches

| Fiche | Étape | Version | État |
|---|---|---|---|
| [E-001](E-001-recolte-en-chaine-fiable.md) | Récolte en chaîne fiable autour du chariot (arbre collé, arbre hors de vue, liste noire, rapport d'essai) | v0.5.8 | Sur `main` ; essai du 19/12 sans replacement déclenché (replacement pas encore vu en jeu) |
| [E-002](E-002-anti-blocage.md) | Anti-blocage pendant une action | v0.5.9 (branche) | Codée, relue (GO) ; go de Julien et essai à faire |
| [E-003](E-003-point-de-reprise.md) | Point de reprise après une action | v0.5.9 (branche) | Codée, relue (GO) ; go de Julien et essai à faire |
| [E-004](E-004-faim-endurance-serveur.md) | Faim, famine, sac plein et coups lus sur le serveur | v0.5.9 (branche) | Codée, relue (GO) ; go de Julien et essai à faire |
| [E-005](E-005-sac-plein-arbre-rentable.md) | Ne pas couper à perte, céder l'arbre pris (Q-038) | v0.5.9 (branche) | Codée, relue (GO) ; go de Julien et essai à faire |
| [E-006](E-006-gardien.md) | Gardien Windows : relancer le bot s'il plante (Q-039) | v0.5.9 (branche) | Codée, relue (GO) ; rien d'installé ; go de Julien à faire |
| [E-007](E-007-depart-objectif-planb.md) | Contrôle avant départ, objectif de la nuit, plan B | v0.5.9 (branche) | Codée, relue (GO) ; go de Julien et essai à faire |
| [E-008](E-008-estimation-temps.md) | Estimation du temps de coupe des arbres repérés | v0.5.9 (branche) | Codée, relue (GO) ; go de Julien et essai à faire |
| [E-009](E-009-sac-plein-arret-session-6h.md) | Sac qui déborde : alerte et arrêt ; session de 6 h (D-136) | v0.5.10 (branche) | Codée ; tests PC et essai à faire |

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

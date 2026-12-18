# Fiches d'étape (méthode D-134)

Une fiche par étape du plan ([../PLAN.md](../PLAN.md)), écrite **avant le code** et validée par Julien (« go »). Nom : `E-NNN-sujet.md`, numéros séquentiels jamais réutilisés.

## Fiches

| Fiche | Étape | Version | État |
|---|---|---|---|
| [E-001](E-001-recolte-en-chaine-fiable.md) | Récolte en chaîne fiable autour du chariot (arbre collé, arbre hors de vue, liste noire, rapport d'essai) | v0.5.8 | Codée, relue, essai en jeu à faire |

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

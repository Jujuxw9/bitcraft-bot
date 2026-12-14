# Q-031 — Chariot (Maj + V) pour stocker le bois : lever l'interdiction ?

- **Statut** : Résolue → D-128, D-132 (fermée le 2026-12-14, accord de Julien)
- **Priorité** : Haute (nécessaire pour une nuit de récolte)
- **Créée le** : 2026-11-28
- **Liens** : D-093, D-086 (touches du chariot et du bateau interdites)

## Question
Julien (28/11) : le bois et la pierre sont du cargo, il faut le chariot pour les stocker. Maj + V sort le chariot, et le range aussi.

Or une règle de sécurité en vigueur interdit au bot **Maj + V et Maj + B** (`GameKeys.Forbidden`, D-086).

## Pistes / options
- **Lever l'interdiction pour Maj + V seulement**, avec contrôles : chariot vu sur le serveur avant et après, jamais pendant un trajet. Le bateau (Maj + B) reste interdit.
- Garder l'interdiction : Julien sort le chariot lui-même avant de lancer la tâche.

## Ce qui bloque
L'accord de Julien, au moment de faire le chariot (après « Récolter la zone »).

Pour la première nuit, proposition à confirmer : inventaire plein = arrêt propre.

## Réponse de Julien (28/11, vers 19 h)
- D'accord pour que le bot gère le chariot avec Maj + V, **plus tard**. Le bateau (Maj + B) reste interdit.
- « Attention à comment le sortir, comment l'entrer » : c'est un vrai sujet, à étudier à part (essais avec Julien).
- Première nuit **sans chariot** : inventaire plein = arrêt propre.

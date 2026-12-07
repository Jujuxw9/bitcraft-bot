# D-103 — Contrôle après M : fenêtre de 1,5 s et effets de M

- **Statut** : Validée
- **Date** : 2026-12-07
- **Validée par** : Julien (plan du 07/12 validé le 06/12 : la ligne « Vérif » corrige ce qui est faux ou risqué), ligne 2
- **Liens** : D-102, D-097, `taches-planifiees/2026-12-07/T02-04h00-verif-ligne-1.md`

## Contexte
D-102 contrôlait la cible du serveur pendant 500 ms après M. Les journaux de Julien (« Reprise : Interact (M) » suivi de « Récolte … reprise (confirmé par le serveur) ») montrent un délai de **350 à 620 ms** entre l'appui et la réponse visible du serveur. Avec 500 ms, le bot aurait souvent conclu « M n'a rien visé » à tort. Le code du jeu confirme que M envoie `target_update` (seulement si la cible change).

## Décision
1. Fenêtre du contrôle après M : **1,5 s** (lectures toutes les 100 ms), au lieu de 500 ms.
2. « M n'a rien visé » n'est retenu que si le serveur ne montre **aucun effet** de M : ni récolte, ni marche, ni action lancée après l'appui. Une action autre qu'une récolte lancée par M mène à l'arrêt habituel (v0.4.41) au lieu d'un simple abandon.
3. Le reste de D-102 est inchangé.

## Alternatives écartées
- Garder 500 ms (texte du plan) : contredit par les mesures.
- Fenêtre plus longue (4 s) : la confirmation habituelle de la récolte dure déjà 4 s ; 1,5 s suffit pour la cible.

## Conséquences
- v0.4.47. `InteractCheck.Window`, `InteractCheck.InteractHadEffect`. Tests : `V0447Tests`.

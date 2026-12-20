# Q-038 — Arrêter la récolte quand le sac déborde ?

- **Statut** : Résolue le 2026-12-20 par Julien (D-136) : alerte puis arrêt propre pour l'instant ; plus tard, retour au dépôt. Codé en v0.5.10 (E-009).
- **Priorité** : Moyenne (avant les nuits)
- **Créée le** : 2026-12-19
- **Liens** : [etapes/E-005](../etapes/E-005-sac-plein-arbre-rentable.md), E-004, D-096

## Question
Pendant la coupe, quand le **sac** est plein, l'écorce et la sève tombent au sol (les troncs, eux, vont toujours au chariot). Arrêter la tâche, ou seulement une alerte comme aujourd'hui ?

## Pistes / options
- Codé sur la branche `claude/project-thread-sso23u` (v0.5.9) : interrupteur « Arrêter si le sac déborde » dans OPTIONS, **éteint par défaut**.
- Recommandé : laisser éteint tant que le dépôt à la banque n'existe pas (sinon une nuit s'arrête pour de l'écorce).
- Note : l'idée « arbre le plus rentable (jeunes d'abord) » a été écartée : vérifié dans le code du serveur, les troncs tombent pendant la coupe, pas à la chute ; un mûr rapporte autant par minute qu'un jeune. D-096 (mûrs d'abord) reste.

## Ce qui bloque
La réponse de Julien (dimanche).

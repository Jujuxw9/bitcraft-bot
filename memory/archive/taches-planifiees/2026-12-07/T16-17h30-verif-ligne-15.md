# T16 — 17h30 — Vérification de la ligne 15 (P8, D-114, v0.4.58)

Début 17 h 31, fin vers 17 h 45. Verrou posé puis supprimé.

## Fait (pour Julien)
- J'ai relu tout le travail de 17 h (lecture des données du jeu sur le serveur). Il fait ce qu'il annonce : il sait lire et comparer, mais il **n'est pas encore branché**. Ton bot se comporte comme en v0.4.57.
- Les noms de colonnes utilisés (`id`, `name`, `tier`, `max_health`, `scheduled_respawn_time` ; `item_id`, `tool_type`, `level`) sont bien ceux du code officiel du jeu (`static_data.rs`).
- Les requêtes restent en lecture seule (`SELECT * FROM …`). Aucune règle de sécurité n'est touchée (pas de touche, pas d'action envoyée au serveur).
- **Aucun changement de code** : pas de nouvelle version (on reste en v0.4.58).

## Testé
- Build Release : 0 avertissement, 0 erreur.
- Tests : **1007 / 1007**.
- `.exe` v0.4.58 bien présent dans `artifacts/release/` ; 10 anciennes versions dans `artifacts/old/`.
- Mémoire : D-114, index des décisions, section 60 d'`architecture-suite.md` : à jour.

## Pas fait, problèmes
- Point faible noté, non corrigé (code pas encore appelé, quota de la semaine à 87 %) : la comparaison (`CompareResources`, `CompareTools`) plante si la **source communautaire** contient deux fois le même numéro. Au branchement, dédoublonner les deux listes avant la comparaison, et l'entourer d'un `try` pour qu'une erreur de comparaison n'arrête jamais le bot.
- P15 toujours non fait (voir T15).

## À essayer en jeu par Julien
- Rien de nouveau.

## Questions pour Julien
1. (reprise de T15) Brancher la lecture des données du serveur lors d'un essai où tu es présent ?
2. (reprise de T15) P15 : accepter de recevoir des morceaux de carte entiers, comme le jeu ?

## Consignes pour les tâches suivantes
- Ligne 17 (bilan de 18 h) : dernière version **v0.4.58**, prochaine décision **D-115**.
- Au branchement de P8 : dédoublonner avant `ToDictionary` (voir plus haut).

## Quota
- 17 h 40 : 5 h à **30 %**, semaine à **87 %** (remise à zéro le 09/12 à 22 h).

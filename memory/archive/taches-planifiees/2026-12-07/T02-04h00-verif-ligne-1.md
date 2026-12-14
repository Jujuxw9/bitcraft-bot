# T02 — 04h00 — Vérification de la ligne 1 (P2)

Ligne 2 du plan. Version **v0.4.47**, décision **D-103**. Durée : environ 20 min.

## Fait (pour Julien)
- Relu tout le commit `d6e1e49` (v0.4.46). Vérifié dans le code du jeu : M envoie bien la cible au serveur (`target_update`, seulement si elle change) ; `target_state` et `mounting_state` sont publiques, colonnes justes.
- **Problème trouvé et corrigé** : la v0.4.46 attendait la réponse du serveur **0,5 s** après M. Tes journaux montrent que le serveur répond en **0,35 à 0,62 s**. Le bot aurait donc souvent dit « M n'a rien visé » alors que la récolte allait démarrer. La fenêtre passe à **1,5 s**.
- Petite correction : si M lance une autre action (pas une récolte), le bot s'arrête comme avant la v0.4.46, au lieu d'un simple abandon.
- Le reste est bon : jamais Maj + B, lecture seule filtrée sur ton personnage, table « monté » retirée en premier si refusée, arbre voisin du même palier accepté.

## Testé
- Build Release : 0 avertissement, 0 erreur.
- Tests : **894 / 894** (2 nouveaux dans `V0447Tests`).
- `.exe` : `artifacts/release/BitcraftBot-v0.4.47.exe` (aucun bot ne tournait). v0.4.36 supprimée (10 anciennes gardées).
- Mémoire : D-103, index des décisions, architecture §49, résumé global ; `verifier-memoire.ps1` à 0 erreur.

## Pas fait, problèmes
- Aucun premier coup réussi par le bot dans les journaux : le délai a été mesuré sur la **reprise** des récoltes (même touche M, même serveur). À confirmer en jeu.

## À essayer en jeu par Julien
1. Avec la v0.4.47 : un premier coup normal sur un arbre. Journal « Premier coup » : « Cible confirmée par le serveur », puis « Premier coup donné ».
2. Monter toi-même sur le chariot, puis lancer une tâche : le bot refuse et s'arrête.

## Questions pour Julien
1. (reprise de T01) Arbre voisin du même palier visé par M : on garde l'acceptation ?
2. (reprise de T01) M qui ne vise rien : bulle seulement, ou arrêt complet du bot ?

## Consignes pour les tâches suivantes
- Prochaine version : **v0.4.48**. Prochaine décision libre : **D-104**.
- Délai mesuré du serveur après M : 0,35 à 0,62 s. En tenir compte pour tout contrôle après un appui (lignes 3, 5, 7).
- **Quota de la semaine à 78 %** à 4 h : il peut manquer avant 18 h. Faire court.

## Quota
- 5 h : 10 % (remise à 8 h). Semaine (tous modèles) : **78 %** (remise le 09/12 à 22 h).

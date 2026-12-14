# T15 — 17h00 — P8 + P15 : données du jeu lues sur le serveur

Ligne 15 du plan (28 min au plus). Début 17 h 00, fin vers 17 h 15.

## Fait (pour Julien)
- Le bot sait maintenant **lire les données du jeu** (arbres, outils) telles que le serveur les envoie au jeu, et les **comparer** à la copie communautaire qu'il utilise aujourd'hui. Règle prévue : serveur d'abord, copie communautaire en secours.
- Ses requêtes sont écrites **mot pour mot comme celles du jeu** (`SELECT * FROM resource_desc`, `SELECT * FROM tool_desc`) : le jeu lit ces tables, elles sont donc lisibles.
- **Pas encore actif** : je n'ai pas branché cette lecture sur la connexion. Si le serveur refusait une de ces requêtes, toute la lecture du serveur pourrait tomber, et je ne peux pas l'essayer sans toi. Ton bot se comporte donc exactement comme en v0.4.57.
- Décision **D-114**, version **v0.4.58**.

## Testé
- Build Release : 0 avertissement, 0 erreur.
- Tests : **1007 / 1007** (6 nouveaux dans `V0458Tests` : lecture des lignes, choix de la source, comparaison sans écart, écarts listés et limités, outils, requêtes en lecture seule).
- `.exe` : `artifacts/release/BitcraftBot-v0.4.58.exe` (69,9 Mo). Aucun bot ne tournait. v0.4.47 supprimée de `artifacts/old` (règle des 10).
- Pas d'essai en jeu (interdit par le plan).

## Pas fait, problèmes
- **P15 non fait** (temps et quota) : les requêtes des ressources du bot ajoutent un carré x/z au numéro du morceau de carte ; le jeu demande le morceau entier (`GetRegionSubscriptionForChunk`). Les copier changerait les lignes reçues : à décider avec un essai.
- Branchement de P8 sur la connexion : à faire après un essai réel (abonnement à part, une fois par connexion, comparaison écrite une fois dans le journal).

## À essayer en jeu par Julien
- Rien de nouveau à voir : la v0.4.58 se comporte comme la v0.4.57.

## Questions pour Julien
1. Veux-tu qu'une prochaine version branche la lecture des données du serveur (avec comparaison dans le journal) lors d'un essai où tu es présent ?
2. P15 : accepter que le bot reçoive des morceaux de carte entiers, comme le jeu (un peu plus de données, requêtes partagées avec le jeu) ?

## Consignes pour les tâches suivantes
- Ligne 16 (vérif de la ligne 15) : relire `GameDataCheck.cs` et `V0458Tests.cs`. Prochaine version **v0.4.59**, prochaine décision **D-115**.
- Quota de la semaine à 86 % à 16 h 15 : rester court.

## Quota
- Non relevé (facultatif pour une ligne Code ; économie du quota).
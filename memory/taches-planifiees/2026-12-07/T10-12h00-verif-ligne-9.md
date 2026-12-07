# T10 — 12h00 — Vérification de la ligne 9 (P6 + P10 + P14)

Ligne 10 du plan. Commit vérifié : be48d8b (v0.4.54, D-110). **Aucun changement de code** : pas de nouvelle version (reste v0.4.54). Durée : environ 10 min.

## Fait (pour Julien)
- Relu tout le commit de la ligne 9 : rien de faux trouvé.
- **Niveau de métier (P6)** : le niveau est bien calculé depuis l'expérience lue sur le serveur ; un métier absent compte niveau 1 ; métiers pas encore lus = aucun filtre (comme avant). Le filtre sert à la carte, au bot et au menu des tâches.
- **Reprise après l'endurance (P10)** : seuil = le plus grand de « 95 % » et « 5 coups » (plafonné au maximum). Coût inconnu = 95 % comme avant. Arbre épuisé = pas de relance.
- **Repousse sur place (P14)** : un arbre abattu n'est gardé que s'il repousse sur place (donnée du jeu) ; il est seulement dessiné sur la carte, jamais proposé comme cible (vérifié : il n'entre pas dans la liste des cibles). Il s'efface quand un arbre du même type réapparaît à moins de 2 cases, ou 15 min après l'heure prévue. Heures en UTC, affichées en heure locale : correct.
- Mémoire : D-110, index des décisions, section 56 de l'architecture : à jour.

## Testé
- Build Release : 0 avertissement, 0 erreur.
- Tests : **950 / 950**. Les 11 tests de `V0454Tests` testent vraiment les cas (palier limité par le métier, métiers inconnus, métier absent, bonus exigé, seuils d'endurance, arbre épuisé, oubli au retour et après la marge, pas de cible).
- Pas d'essai en jeu (interdit par le plan).

## Pas fait, problèmes
- Rien à corriger. Petit point connu, laissé tel quel : si une lecture des ressources revient vide par erreur, des chênes de la zone peuvent être notés « repoussent » à tort ; seul effet : des points pâles sur la carte pendant 25 min au plus. Le bot ne les vise pas.

## À essayer en jeu par Julien
- Les mêmes que la ligne 9 : journal « Outils » (« Foresterie niv. N »), carte filtrée selon la Foresterie, chêne abattu « revient vers HH:MM ».

## Questions pour Julien
1. (reprise de la ligne 9) Reprise après l'endurance : relancer dès que 5 coups sont possibles, au lieu d'attendre 95 % ?

## Consignes pour les tâches suivantes
- Ligne 11 (P9 + P17 + P18 + touche de la carte + D-100) : prochaine version **v0.4.55**, prochaine décision **D-111**.
- Quota de la semaine à 83 % : rester court.

## Quota (relevé à 12 h 10)
- 5 heures : 23 % (remise à 13 h).
- Semaine, tous modèles : 83 % (remise le 09/12 à 22 h).

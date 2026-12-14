# D-095 — Fin de « Récolter la zone » : déconnexion du jeu ; arbre voisin du même palier accepté

- **Statut** : Remplacée par D-132
- **Date** : 2026-11-28
- **Validée par** : Julien (message du 28/11 vers 20 h 50)
- **Liens** : D-093 (premier coup, objectif de nuit), D-094 (caméra), Q-031 (chariot)

## Contexte
Pour la nuit en forêt, il fallait trancher :
- ce que fait le bot après 10 arbres coupés (« il arrête et il déco ») ;
- que faire si M frappe un arbre voisin au lieu de l'arbre visé.

## Décision
1. **Après 10 arbres coupés (ou 4 h, ou inventaire plein)** : le bot arrête tout, puis **déconnecte le personnage du jeu** par le menu du jeu (Échap, puis le bouton de déconnexion). Ce sont des touches et des clics dans le jeu, comme un joueur : pas d'action envoyée au serveur par le bot (D-039).
   - **À vérifier avec Julien** : le chemin exact dans le menu (Échap, puis quel bouton), à essayer ensemble avant la première nuit.
2. **Arbre voisin frappé par erreur** : le bot continue dessus **s'il est du même palier** et mûr. Sinon, arrêt comme avant.

## Alternatives écartées
- Bot seul déconnecté du serveur, jeu laissé ouvert : écarté par Julien.
- Arrêt sur tout arbre voisin : écarté.

## Conséquences
- Point 2 déjà codé pour la v0.4.40 (`MainWindow.FirstHit.cs`).
- Point 1 : avec « Récolter la zone » (après la v0.4.40).

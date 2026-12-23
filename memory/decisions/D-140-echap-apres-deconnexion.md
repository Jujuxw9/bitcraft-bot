# D-140 — Échap aussi après une déconnexion du jeu

- **Statut** : Validée
- **Date** : 2026-12-24
- **Validée par** : Julien, réponse « Oui, même règle » à la question « Autoriser aussi Échap après une déconnexion du jeu ? » (24/12, 0 h 10)
- **Liens** : change le point 1 de [D-138](D-138-echap-une-fois-relance.md) ; tout le reste de D-138 est gardé

## Décision
1. Échap n'est plus réservée à la cause « fenêtre inconnue » : elle est permise quelle que soit la cause de la relance (fenêtre inconnue, panne du serveur finie, déconnexion).
2. Mêmes conditions que D-138 : une seule touche par attente, écran bloqué depuis 5 min sans interruption, personnage revenu en jeu, serveur sain, Julien absent, aucun voile, ni F7 ni F8. L'accueil, la connexion et le chargement remettent le décompte à zéro.
3. Écran pas revenu en jeu 15 s après : arrêt définitif, comme avant.

## Conséquences
- Codé après la v0.5.23 (`CycleRestart.WhyNoEscape`). Jamais vu en jeu.
- Limite gardée exprès : si le personnage revient en jeu sans que le bot ait cliqué lui-même (accueil jamais reconnu), l'arrêt posé par la déconnexion reste en place et Échap n'est pas envoyée. C'est la protection contre un « Logged in elsewhere » pas reconnu.

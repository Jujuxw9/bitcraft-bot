# D-138 — Échap une seule fois pendant l'attente d'une relance pour fenêtre inconnue

- **Statut** : Validée ; point 1 élargi par D-140
- **Date** : 2026-12-22
- **Validée par** : Julien, accord écrit du 22/12 à 18 h 13 (« Ouais, ok pour faire le échappe »), en réponse à la question qui décrivait cette règle
- **Liens** : D-137 (point 7, précisé ici), D-133 (relance), D-116 (écran « en jeu » obligatoire)

## Décision
1. Pendant l'attente d'une relance du cycle pour la cause « fenêtre inconnue / écran pas en jeu », le bot envoie **une seule touche Échap** par attente.
2. Seulement si **l'écran est lu et bloqué depuis 5 min sans interruption** : lecture de 4 s au plus qui montre une fenêtre du jeu ouverte ou un écran inconnu. Le décompte repart de zéro si l'écran n'est pas lu (jeu caché, lecture trop vieille), s'il est en jeu, ou sur l'accueil, la connexion, le chargement ou le voile. Le chat ouvert, la carte ou une boîte oui / non ne comptent pas.
3. Autres conditions : Julien n'a touché ni clavier ni souris (clic ou molette) depuis le début de l'attente, aucun voile vu, pas de F7 ni F8, aucun autre arrêt, pas de limite atteinte, lecteur du serveur connecté et sain, personnage connecté.
4. Après Échap, l'écran est relu : **deux lectures « en jeu » de suite** = la relance continue. Sinon, au bout de 15 s : **arrêt définitif** (peut-être le menu du jeu ; dans le doute, on s'arrête), arrêt de sécurité, alerte, plus rien n'est envoyé.
5. Échap reste interdite partout ailleurs : un seul chemin dédié dans le contrôleur d'actions.

## Conséquences
- Codé en v0.5.20 (`CycleRestart.WhyNoEscape`, `ScreenFor`, `BlockedSince`, `AfterEscape` ; `ActionController.PressRestartEscapeAsync`).
- Limite connue : une souris seulement déplacée (sans clic ni molette) n'est pas vue comme Julien.
- À vérifier en jeu : à quoi ressemble le menu du jeu ouvert par Échap, et s'il est bien vu comme « pas en jeu » (captures demandées à Julien).

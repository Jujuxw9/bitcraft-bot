# D-142 — Reprise seule après une vraie maintenance

- **Statut** : Choix de Claude, à confirmer par Julien après un essai
- **Date** : 2026-12-24
- **Validée par** : demande de Julien du 24/12 (« gérer toutes les situations », « prends tes recommandations ») ; applique D-133
- **Liens** : D-133 (bot avant le jeu), D-138 et D-140 (Échap, inchangées), D-039

## Constat (code du jeu, copie du 04/12, antérieure à la 1.1 : à vérifier en jeu)
- Après chaque déconnexion, le jeu pose un voile plein écran « Signed out » ou « You were signed out », bouton « Logout » (`MainSceneController.cs`) ; ou « Failed to connect », bouton « Ok » (`GameInitializer.cs`). Le bot prenait « Logout » pour « Logged in elsewhere » : **aucune reprise après une déconnexion n'aurait marché en jeu**.
- Serveur : la connexion la plus récente éjecte l'autre (`packages/game/src/lib.rs`). À l'accueil et à l'écran de connexion, le jeu n'est relié à rien ; il se relie au clic « ENTER BITCRAFT ».

## Décision (pendant l'attente d'une relance du cycle seulement)
1. **Voile de déconnexion** : le bot clique son seul bouton, titre et bouton lus. 5 essais au plus, 30 s entre deux. Jamais si « elsewhere » ou « another location » est lu, ni après une déconnexion par un administrateur.
2. **Liaison du bot fermée** (ou muette 10 min) : il se reconnecte seulement si le jeu est fermé, ou à l'accueil / à l'écran de connexion depuis 5 s. Essais après 1, 2, 5, 10, puis 15 min ; 6 h d'attente au plus. Jamais dans les 2 min qui suivent « ENTER BITCRAFT » (le jeu se relie). F3, F7, F8, un geste de Julien ou le jeu qui quitte cet écran abandonnent l'essai aussitôt.
3. **Jeu revenu seul en jeu** : le bot attend. Le jeu déconnecte le personnage après 30 min sans action, puis le point 1 joue.
4. **Jeu fermé** : relancé par Steam, une fois par attente, bot déjà connecté.
5. **Mort pendant l'attente** : le cycle relancé fait « Get Up », jamais « Go Home » ; arrêt à la 5e mort.
6. **Compteurs et heure de fin** gardés à chaque relance automatique, même après une panne pendant un trajet, un dépôt ou une pause.

## Alternatives écartées
- Se reconnecter dès le retour du serveur : le jeu essaie toutes les 5 s au plus, le bot l'éjecterait.
- Fermer le jeu pour aller plus vite : Julien préfère la déconnexion (22/12).

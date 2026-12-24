# D-143 — Reprise plus courte, annonces du serveur, fenêtres fermées par leur croix

- **Statut** : Choix de Claude, à confirmer par Julien après un essai
- **Date** : 2026-12-24
- **Validée par** : demande de Julien du 24/12 (« gérer toutes les situations », « prends tes recommandations ») ; déconnexion par le menu plutôt que fermer le jeu : Julien, 22/12
- **Liens** : complète D-142 ; D-138 et D-140 (Échap) inchangées ; D-133, D-112

## Constat (code du jeu, copie du 04/12 ; rien vu en jeu)
- Le serveur n'éjecte personne lui-même : le jeu le plus ancien affiche « Logged in elsewhere » à sa prochaine action (`TransactionHandler.cs`). Un jeu laissé à l'accueil ne le dit donc jamais.
- Une **annonce du serveur** (`AdminBroadcast`) est un voile plein écran, bouton « Okay », ou « Quit » si tout le monde est déconnecté. Le bot la prenait pour une mort ou « connecté ailleurs » : **arrêt définitif de la nuit**. Même bouton « Quit » pour « Update required ».
- **Échap** (`HotkeysActions.ProcessExit`) ne ferme pas ces voiles, ne fait rien si un champ de texte ou un menu contextuel a la main, et ne ferme qu'une couche quand une fenêtre de bâtiment ou de joueur est ouverte par-dessus d'autres.

## Décision (pendant l'attente d'une relance du cycle seulement)
1. **Compte joué ailleurs** : jeu fermé ou à l'accueil, et personnage en jeu qui se déplace d'après le serveur = arrêt définitif. En jeu mais immobile : le bot attend, sans jamais entrer.
2. **Jeu revenu en jeu avant le bot** : après 1 min, le bot quitte la partie par le menu (bouton Options, « Logout », question), 2 essais au plus à 5 min d'écart, chaque texte relu avant son clic. « Exit to Desktop » jamais. Texte pas lu : aucun clic, déconnexion par le jeu après 30 min, comme avant. Environ 2 min au lieu de 30.
3. **Annonce du serveur** : son seul bouton est cliqué (« Okay » ou « Quit », rien d'autre à l'écran). Après « Quit », le jeu est relancé par Steam (D-142, point 4).
4. **Fenêtre inconnue** reconnue à son cadre : après 1 min, clic sur sa croix, seulement si elle est vue et sous aucune autre fenêtre ; 3 clics au plus, aucun après Échap. **Échap reste la dernière chance, une seule fois, à 5 min.**

## Alternatives écartées
- Échap plusieurs fois, ou plus tôt : contraire à D-138.
- Se reconnecter pendant que le jeu est en jeu, ou courir contre lui : il afficherait « Logged in elsewhere » et la nuit finirait.

## Limites
- Si Julien joue ailleurs pendant que la liaison du bot est morte, la reconnexion du bot peut l'éjecter **une fois** : le bot ne peut pas le savoir avant. Dès que Julien revient et se déplace, le bot abandonne.
- Place du bouton Options mesurée sur capture ; menu, question et annonces jamais vus.

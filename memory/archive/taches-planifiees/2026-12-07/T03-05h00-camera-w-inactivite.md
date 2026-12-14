# T03 — 05h00 — P4 + P7 : caméra par W seul ; alerte d'inactivité

Ligne 3 du plan. Version **v0.4.48**, décision **D-104**. Durée : environ 25 min.

## Fait (pour Julien)
- **Caméra (P4)** : avant le premier coup, le bot appuie seulement sur **W**, puis attend 0,5 s. Plus de petits pas S et Z : ton personnage ne bouge plus pour rien. La rotation (Q, D, flèches) n'est pas touchée.
- Le code du jeu dit que le cône de la mini-carte **ne bouge jamais après W**. Après W, la caméra regarde dans le sens de ton personnage. Le serveur ne donne pas ce sens : le bot le déduit de ta **dernière marche** (au moins 1 case).
  - Si tu as récolté (ou fait une autre action vers une cible) depuis cette marche, ton personnage s'est tourné : le sens est alors inconnu et le bot lit le cône comme avant.
  - Le journal « Premier coup » écrit les deux valeurs (sens du personnage et cône) pour comparer.
- **Inactivité (P7)** : le jeu te déconnecte après **30 min** sans action. Le bot regarde sur le serveur ta dernière action (marche, coup de récolte, action, nouvelle cible). À **25 min** sans rien : alerte au journal et bulle dans l'overlay « Inactif depuis 25 min : déconnexion dans 5 min ». Une seule alerte, jusqu'à ta prochaine action.
- « Récolter la zone » n'existe pas encore : son arrêt avant 30 min sera ajouté avec elle.

## Testé
- Build Release : 0 avertissement, 0 erreur.
- Tests : **899 / 899** (5 nouveaux dans `V0448Tests` : séquence W seul, sens après une marche, sens perdu après une récolte, alerte à 25 min une seule fois, actions qui remettent le compteur à zéro).
- `.exe` : `artifacts/release/BitcraftBot-v0.4.48.exe` (aucun bot ne tournait). v0.4.37 supprimée (10 anciennes gardées).
- Pas d'essai en jeu (interdit par le plan).

## Pas fait, problèmes
- Sens du personnage pas vérifié en jeu : il suppose que le personnage regarde dans le sens de sa dernière marche, et que rien d'autre ne le tourne. Filets : contour vert au survol, puis contrôle du serveur après M (D-102, D-103).
- Si la boucle du serveur lit peu souvent pendant une marche courbe, le sens est celui du dernier morceau d'au moins 1 case (pas exactement le dernier pas).

## À essayer en jeu par Julien
1. Marcher vers un arbre, puis lancer le premier coup : journal « Caméra prise dans la direction du personnage : X° (cône : Y°) ». X doit correspondre à la vue réelle après W.
2. Laisser le jeu sans rien faire 25 min (bot ouvert) : bulle d'alerte dans l'overlay.

## Questions pour Julien
1. À 25 min sans action, le bot doit-il seulement alerter (fait), ou aussi faire une petite action (pas sur place) pour éviter la déconnexion ? Prudent : alerte seule.
2. (reprises de T01/T02) Arbre voisin du même palier accepté ? M qui ne vise rien : bulle seule ou arrêt complet ?

## Consignes pour les tâches suivantes
- Ligne 4 (vérif) : relire le commit de cette ligne, surtout `FacingTracker.Update` (seuil 1 case, actions neutres) et `TrackFacingAndIdle` (appelée seulement quand le lecteur est connecté).
- Prochaine version : **v0.4.49**. Prochaine décision libre : **D-105**.

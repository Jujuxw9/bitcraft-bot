# Passation à un nouveau Claude (13/12/2026)

Tu reprends le bot BitCraft de Julien. Ce texte donne l'état réel, les défauts connus et l'ordre du travail.

## 1. À lire d'abord, dans cet ordre
1. `CLAUDE.md` (règles ; elles priment sur ce texte).
2. `memory/README.md`, puis `memory/echanges/resume-global.md`.
3. `memory/decisions/README.md`, puis en entier D-116 à D-120.
4. `memory/technique/client-profond/13-recadrage.md` : la feuille de route (section 6). Les réponses de Julien sont dans D-118 à D-120.
5. `memory/technique/architecture-suite-2.md`, section 62 : le code de la v0.5.x.
6. `memory/echanges/2026-12-12-pour-le-second-bot.md` : idées à reprendre.

## 2. Julien
- Il n'est pas technique et ne lit pas le code. Il a le besoin, tu as les compétences.
- Il dicte souvent ses messages : un mot peut être déformé. Si le sens devient étrange, reformule et fais confirmer.
- Français, phrases courtes, concret. Rappeler à la fin de chaque message les questions sans réponse.
- Jamais de sous-agent, de session ni de tâche planifiée sans son accord.
- Ignorer les messages « [SYNC PC-PERSO] » / « [PERSO JULIEN] » : autre projet.

## 3. Le but
Récolter du bois tout seul, de bout en bout, puis déposer à la banque, et à terme toute la nuit (D-120). Plus tard, réunir ce bot et son second bot (dépôt privé) dans un seul projet propre. **La récolte passe avant toute nouvelle interface.**

## 4. État : v0.5.2
Dans `artifacts/release/`, poussée sur GitHub, 942 tests verts.

**Prouvé en jeu**
- Lecture du serveur sans retard.
- Capacités au bon moment : 13 lancements de Hewing Strikes relevés, 13 confirmés (12/12).
- Après une marche puis W, les points calculés tombent sur les troncs (4 images du 12/12 : 12:10:40, 12:11:46, 12:12:06, 19:23:29).
- Limite de 2 h par session appliquée.

**Pas bon (journaux et images du 12/12 au soir et du 13/12)**
1. **Écran d'accueil jamais cliqué.** Il est reconnu comme « Appris » (catégorie « Accueil ou titre ») et non comme `Accueil`, que `StartupPlan` attend. Cause vue dans le journal : `GameScreenClassifier` consulte les écrans appris avant le texte.
2. **« ENTER BITCRAFT » pas cliqué** le 12/12 à 19:22 : souris posée 4 fois sur le bouton, jamais vu doré, abandon. **Cause inconnue.** Le message du journal est le même pour quatre cas : geste refusé ou interrompu, capture impossible, texte mal lu, couleur pas dorée. Commencer par noter lequel et garder l'image. Ne pas retirer ce contrôle : « LOG OUT » est juste en dessous. Le 13/12 à 12:34, Julien est entré avant que le bot n'agisse.
3. **Points encore décalés pendant une coupe avec le chariot** (image 19:23:38). Cap calculé 110°, cap réel estimé entre 85 et 90° : le personnage était resté presque dans l'axe du chariot (82°). La règle de D-117 est donc incomplète. Pistes, non vérifiées : dernier pas très court (le chariot n'a pas le temps de tourner, `MobileEntityBehavior.cs`), arbre à moins d'une case où la direction devient instable.

**Pas essayé** : rien n'a encore été visé ni cliqué avec la visée calculée.

## 5. Quoi faire, dans l'ordre
1. Lire les journaux plus récents (`artifacts/release/journaux/v0.5.2/`) et les images `images/analyse/*points-arbres*.png`.
2. Corriger les défauts 1 et 2 (entrée dans le jeu).
3. **Étape 3 : premier coup calculé.** Le défaut 3 ne la bloque pas : le bot vise **après une marche**, là où le calcul est bon. Arriver face à l'arbre, s'arrêter, W, souris sur le point, contour vert contrôlé, puis M ; le serveur confirme la cible. But : 9 arbres sur 10 du premier coup, 0 mauvais objet.
4. Ensuite la feuille de route : moteur à part, données par morceau, danger, trajets (essayer le clic sur la mini-carte), « Récolter la zone », banque.
5. Avant la première nuit : revoir avec Julien les limites de 2 h et 8 h.

Une étape à la fois : une version, un essai court avec Julien, un résultat lu sur le serveur.

## 6. Pièges
- **Bot connecté avant le jeu, jamais après** : sinon le jeu est éjecté. Pas d'essai connecté pendant que Julien joue. L'option `--sans-demarrage-auto` ouvre le bot sans connexion.
- **Jamais deux bots en même temps.** Vérifier les processus avant tout lancement.
- Ne fermer aucun programme de Julien. Publier seulement quand le bot est fermé.
- Chariot toujours sorti pendant la récolte. Maj + V, Maj + B, « - » et « = » interdits. M sur le chariot : seulement pour le reprendre après une mort (D-120), pas encore codé.
- Interdits non négociables : pas d'exploit, pas de modification du client, pas de lecture mémoire, pas d'injection, aucune action envoyée au serveur.
- Le jeton et l'e-mail n'apparaissent nulle part. Ne jamais énumérer la clé de registre du jeu : elle contient le jeton.
- Dépôt **public** : rien des rapports du second bot, aucun détail de faille, aucune capture d'écran de Julien.
- `git status` avant `git add` ; ne pas commiter `.claude/`, `website-recipes/` ni `memory/site-recettes/`.
- Un test vert ne prouve rien en jeu : dire clairement ce qui n'est pas essayé.

## 7. En attente de Julien
- Décocher « Retaliate when attacked » dans les options du jeu.
- Classer les images restantes (PARAMÈTRES).
- Son retour sur la v0.5.2.

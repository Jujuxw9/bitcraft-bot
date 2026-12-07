# T04 — 06h00 — Vérification de la ligne 3 (caméra par W, inactivité)

Ligne 4 du plan. Version **v0.4.49**, décision **D-105**. Durée : environ 20 min.

## Fait (pour Julien)
- Relu tout le commit de la ligne 3 (0790fd6). La caméra par W seul et l'alerte d'inactivité sont justes.
- **Corrigé** : le sens du personnage. Le bot lit le serveur toutes les 0,5 s. Si tu finis ta marche et que la récolte commence dans la même demi-seconde (cas courant : clic sur un arbre, le personnage marche puis récolte), le bot gardait le sens de la marche alors que le personnage s'était tourné vers l'arbre. Maintenant il le voit, et revient à la lecture du cône.
- **Corrigé** : le bot comparait l'heure du serveur et celle du PC. Un écart d'horloge pouvait tromper. Plus de comparaison d'heures : une action est « nouvelle » si elle n'était pas là avant le dernier pas.
- **Ajouté** : une téléportation (saut de plus de 20 cases en 0,5 s) rend le sens inconnu, jusqu'à la marche suivante.
- Rien d'autre changé. Dans le doute, le bot revient au cône, comme avant la ligne 3.

## Testé
- Build Release : 0 avertissement, 0 erreur.
- Tests : **903 / 903** (4 nouveaux dans `V0449Tests` : récolte dans la même lecture que la fin de la marche, ancienne action encore affichée, horloges décalées, téléportation). Un test de `V0448Tests` retiré (il supposait l'ancienne comparaison d'heures).
- `.exe` : `artifacts/release/BitcraftBot-v0.4.49.exe` (aucun bot ne tournait). v0.4.38 supprimée (10 anciennes gardées).
- Pas d'essai en jeu (interdit par le plan).

## Relu sans problème
- Remise de la caméra : W seul, 0,5 s d'attente, aucun S ni Z, aucune touche interdite.
- Convention de direction identique à celle du contour (0 = nord, 90 = est).
- Inactivité : alerte unique à 25 min, remise à zéro par marche, action, coup de récolte ou nouvelle cible ; la perte de cible ne compte pas ; remise à zéro hors du jeu et à chaque reconnexion.

## Pas fait, problèmes
- Sens du personnage toujours pas vérifié en jeu (voir ci-dessous).

## À essayer en jeu par Julien
1. Marcher vers un arbre, puis lancer le premier coup : journal « Caméra prise dans la direction du personnage : X° (cône : Y°) ». X doit correspondre à la vue après W.
2. Cliquer un arbre éloigné (le personnage marche puis récolte), puis lancer le premier coup sur un autre arbre : le journal doit dire « Direction du personnage inconnue (action … après le dernier déplacement) ».
3. 25 min sans action (bot ouvert) : bulle d'alerte dans l'overlay.

## Questions pour Julien
1. (reprise de T03) À 25 min sans action : alerte seule (fait), ou aussi un petit pas pour éviter la déconnexion ? Prudent : alerte seule.
2. (reprises de T01/T02) Arbre voisin du même palier accepté ? M qui ne vise rien : bulle seule ou arrêt complet ?

## Consignes pour les tâches suivantes
- Prochaine version : **v0.4.50**. Prochaine décision libre : **D-106**.
- `FacingTracker.Update` n'a plus de paramètre d'heure.

## Quota (06:20)
- 5 h : **19 %** (remise à 08:00, heure de Paris).
- Semaine (tous modèles) : **79 %** (remise le 09/12 à 22:00). Attention : il reste 13 tâches aujourd'hui ; la semaine pourrait être pleine avant 18 h.

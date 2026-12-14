# T06 — 08h00 — Vérification de la ligne 5 (premier coup, taches vertes)

Ligne 6 du plan. Version **v0.4.51**, décision **D-107**. Durée : environ 15 min.

## Fait (pour Julien)
- Relu tout le commit de la ligne 5 (ce3d15c) : séparation des taches vertes, couleurs refusées, fougère, bas du tronc, deux images.
- **Corrigé** : une miette verte (herbe ou feuille qui bouge) juste à côté de la souris pouvait passer avant le contour de l'arbre. Le bot ratait alors l'arbre (« tache trop petite »). Maintenant les miettes (moins de 30 pixels comptés) sont ignorées, et la tache qui entoure la souris passe en premier.
- Une fougère reste vue, puis refusée par sa taille, comme prévu.

## Relu sans problème
- Le chariot allumé loin de la souris est ignoré ; le vert déjà là avant le survol n'est pas compté.
- Rouge, orange, bleu : pas de M. Deux images d'accord après chaque survol (100 ms, puis 50 ms).
- Bas du tronc : jamais plus haut que le point survolé, jamais sur l'interface ; sinon retour au point survolé, toujours contrôlé avant M.
- Une seule tentative ; le contrôle par le serveur après M (D-102) reste. Aucune touche interdite.

## Testé
- Build Release : 0 avertissement, 0 erreur.
- Tests : **919 / 919** (3 nouveaux dans `V0451Tests` : miette à côté de la souris, miette seule, boîte qui contient la souris).
- `.exe` : `artifacts/release/BitcraftBot-v0.4.51.exe` (aucun bot ne tournait). v0.4.40 supprimée (10 anciennes gardées).
- Pas d'essai en jeu (interdit par le plan).

## Pas fait, problèmes
- Seuils toujours non mesurés en jeu (200, 500, 120 et maintenant 30 pixels comptés).
- Reste prudent mais possible : en forêt d'automne, des feuilles orange qui bougent pendant le survol peuvent faire refuser un point (pas de M). À surveiller dans les journaux.

## À essayer en jeu par Julien
- Les mêmes que T05 (chariot proche, contour rouge, fougères). En plus : en forêt avec du vent, regarder si le journal dit souvent « tache trop petite » sur de vrais arbres.

## Questions pour Julien
1. (reprise de T05) Arbre lointain à petite tache : refus prudent, ou accepté si aucune fougère connue dans cette direction ?
2. (reprises de T01 à T04) Arbre voisin du même palier accepté ? M qui ne vise rien : bulle seule ou arrêt complet ? À 25 min sans action : alerte seule ?

## Consignes pour les tâches suivantes
- Prochaine version : **v0.4.52**. Prochaine décision libre : **D-108**.
- Attention PowerShell 5.1 : `Set-Content -Encoding utf8` abîme les accents des fichiers sans BOM ; modifier les fichiers par l'outil d'édition ou `sed`.

## Quota (08:15)
- 5 h : **3 %** (remise à 13:00, heure de Paris).
- Semaine (tous modèles) : **80 %** (remise le 09/12 à 22:00). Il reste 11 tâches : la semaine risque d'être pleine avant 18 h.

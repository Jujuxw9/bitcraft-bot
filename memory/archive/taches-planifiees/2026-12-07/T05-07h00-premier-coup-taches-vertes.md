# T05 — 07h00 — P3 : premier coup, taches vertes séparées

Ligne 5 du plan. Version **v0.4.50**, décision **D-106**. Durée : environ 15 min.

## Fait (pour Julien)
- Quand la souris survole un arbre, le jeu allume **aussi** ton chariot en vert. Avant, le bot prenait tout le vert d'un bloc. Maintenant il sépare les taches vertes et ne garde que **celle sous la souris**. Le chariot allumé ailleurs est ignoré.
- Contour **rouge** (outil ou niveau manquant), **orange** ou **bleu** (personnage du jeu) : le bot n'appuie pas sur M à cet endroit.
- **Fougères** (vertes, car la machette est dans la ceinture) : une tache trop petite est refusée. Si le serveur connaît une fougère plus près que l'arbre dans cette direction, le bot exige une tache de la taille d'un arbre.
- M est visé sur le **bas du tronc** (seul endroit « cliquable » d'un arbre dans le code du jeu). Si le contour n'y est pas, le bot reprend le point qui l'avait allumé, et contrôle toujours avant M.
- Après chaque survol : 100 ms d'attente, puis le contour doit être vu sur **deux images** de suite.
- Le contrôle par le serveur après M (v0.4.46) reste en place. Une seule tentative, comme avant.

## Testé
- Build Release : 0 avertissement, 0 erreur.
- Tests : **916 / 916** (13 nouveaux dans `V0450Tests`, sur images construites : couleurs officielles plus ou moins vives, arbre + chariot, chariot seul, vert déjà là avant le survol, rouge, orange, bleu, petite tache, fougère plus près, fougère loin, petites ressources sans effet sur la direction, point du tronc).
- `.exe` : `artifacts/release/BitcraftBot-v0.4.50.exe` (aucun bot ne tournait). v0.4.39 supprimée (10 anciennes gardées).
- Pas d'essai en jeu (interdit par le plan).

## Pas fait, problèmes
- **Seuils non mesurés en jeu** : tache minimale 200 pixels comptés, 500 si une fougère est plus près, couleur refusée à 120. Le tronc mesuré le 22/11 faisait 1 246 pixels comptés ; une fougère ≈ 8 fois moins. Un arbre lointain pourrait être refusé (prudent : pas de M).
- Couleurs rouge, orange, bleu : jamais mesurées en jeu. Le vert mesuré est plus vif que la couleur officielle : tolérances de 0,9 à 1,25 fois. Risque : en forêt d'automne, des feuilles orange qui bougent pourraient faire refuser un point (prudent).
- « Une seule tache au chariot = ne pas appuyer » : fait par la position (tache loin de la souris = ignorée) et par la direction du chariot (règle de la v0.4.43, gardée).

## À essayer en jeu par Julien
1. Premier coup avec le chariot à moins de 15 cases : le journal « Premier coup » (niveau détail) doit dire « 2 taches vertes, celle sous la souris gardée », puis « Contour choisi … (bas du tronc) ».
2. Survoler un arbre trop haut pour ta hache (contour rouge) : journal « contour rouge … pas de M ici ».
3. Près de fougères : regarder si un arbre est refusé à tort (« tache trop petite »). Si oui, m'envoyer l'image du dossier `images\analyse`.

## Questions pour Julien
1. Un arbre loin (15 à 20 cases) peut donner une petite tache et être refusé. Tu préfères ce refus prudent, ou que le bot accepte les petites taches quand aucune fougère n'est connue dans cette direction ?
2. (reprises de T01 à T04) Arbre voisin du même palier accepté ? M qui ne vise rien : bulle seule ou arrêt complet ? À 25 min sans action : alerte seule ?

## Consignes pour les tâches suivantes
- Ligne 6 (vérif) : relire le commit de la ligne 5, surtout `OutlineScan.Analyze` (composantes), `LookUnderMouseAsync` (deux images) et la visée du tronc dans `FirstHitCoreAsync`.
- Prochaine version : **v0.4.51**. Prochaine décision libre : **D-107**.

## Quota
- Facultatif pour une ligne « Code » : non relevé.

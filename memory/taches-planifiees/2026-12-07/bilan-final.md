# Bilan final — journée de tâches du 07/12/2026 (ligne 17)

Tâche de 18 h. Sources : [plan.md](plan.md) et les 16 résumés `T01` à `T16` de ce dossier.

## Résumé pour Julien

- Les **16 tâches** de 3 h à 17 h 30 ont toutes tourné. Aucune bloquée, aucune reportée.
- Dernière version : **v0.4.58** (`artifacts\release\BitcraftBot-v0.4.58.exe`). Tests : **1007 / 1007** réussis.
- **Premier coup plus sûr** : après M, le bot demande au serveur ce qui est visé et si tu es monté. Autre chose que l'arbre, ou monté = arrêt. Le bot n'appuie jamais sur Maj + B.
- **Contour vert** : le bot sépare les taches vertes (l'arbre sous la souris, pas le chariot), refuse rouge, orange et bleu, écarte les petites taches (fougères) et vise le bas du tronc.
- **Caméra** : W seul, plus de petits pas S et Z.
- **Raisons des arrêts** : mort, déconnexion, téléportation lues sur le serveur = arrêt ; messages du jeu traduits. Le voile sombre du jeu (mort, « Logged in elsewhere ») arrête aussi le bot.
- **Alerte** à 25 min sans action (le jeu déconnecte à 30 min).
- **Carte** : coordonnées N/E exactes, couleurs officielles des biomes, niveau de Foresterie pris en compte, chênes et hêtres abattus gardés « revient vers HH:MM ».
- **Pas encore actif** : lecture des données du jeu sur le serveur (P8), prête mais non branchée. **P15 pas fait.**
- **Rien n'a été essayé en jeu** (interdit sans toi). Seuils et couleurs viennent du code du jeu, pas de mesures. Il faut un essai, dans l'ordre ci-dessous.
- Quota de la semaine : **87 %** à 18 h (remise le 09/12 à 22 h).

## Tableau ligne par ligne

| # | Travail | Version | Commit | Résultat de la vérification |
|---|---|---|---|---|
| 1 | P2 : contrôle par le serveur après M (cible, monté) | v0.4.46 (D-102) | d6e1e49 | Ligne 2 : fenêtre d'attente trop courte (0,5 s, le serveur répond en 0,35 à 0,62 s) → **1,5 s** ; autre action que la récolte = arrêt |
| 2 | Vérif de la ligne 1 | v0.4.47 (D-103) | f919023 | — |
| 3 | P4 + P7 : caméra par W seul, sens du personnage ; alerte d'inactivité 25 min | v0.4.48 (D-104) | 0790fd6 | Ligne 4 : sens du personnage plus prudent (récolte dans la même lecture, plus de comparaison d'horloges, téléportation) |
| 4 | Vérif de la ligne 3 | v0.4.49 (D-105) | 0e2436b | — |
| 5 | P3 : taches vertes séparées, couleurs refusées, fougères, bas du tronc | v0.4.50 (D-106) | ce3d15c | Ligne 6 : miettes vertes (< 30 pixels) ignorées sous la souris |
| 6 | Vérif de la ligne 5 | v0.4.51 (D-107) | 2a9a94b | — |
| 7 | P5 : événements du serveur (messages, déconnexion, mort, téléportation) | v0.4.52 (D-108) | dab8e3e | Ligne 8 : arrêt gardé si la liaison tombe juste après ; traductions mieux ordonnées |
| 8 | Vérif de la ligne 7 | v0.4.53 (D-109) | 1e92d66 | — |
| 9 | P6 + P10 + P14 : Foresterie ; reprise pour 5 coups ; repousse sur place | v0.4.54 (D-110) | be48d8b | Ligne 10 : rien à corriger |
| 10 | Vérif de la ligne 9 | v0.4.54 (sans changement) | 37f2459 | — |
| 11 | P9 + P17 + P18 + D-100 : coordonnées exactes, couleurs, barre de la carte, touche « , » | v0.4.55 (D-111) | 412a930 | Ligne 12 : formule conforme au jeu, rien à corriger |
| 12 | Vérif de la ligne 11 | v0.4.55 (sans changement) | f9ca272 | — |
| 13 | P12 + P13 : voile plein écran = arrêt ; fenêtres par largeur, thème sombre ; heure du jeu et biome (journal) | v0.4.56 (D-112) | 6644122 | Ligne 14 : une nuit sombre pouvait passer pour le voile → goutte bleue de la mini-carte testée d'abord |
| 14 | Vérif de la ligne 13 | v0.4.57 (D-113) | 028040f | — |
| 15 | P8 : données du jeu lues sur le serveur, préparées, **pas branchées** ; P15 non fait | v0.4.58 (D-114) | eca9ccc | Ligne 16 : correct ; au branchement, dédoublonner avant la comparaison |
| 16 | Vérif de la ligne 15 | v0.4.58 (sans changement) | f3564f4 | — |
| 17 | Bilan final (ce fichier) | v0.4.58 | voir le commit « 07/12 ligne 17 » | — |

## Essais en jeu, dans l'ordre conseillé

Lancer `artifacts\release\BitcraftBot-v0.4.58.exe`, **bot avant le jeu**, journal en mode détail.

1. **Connexion** : journal « Serveur » = « Abonnement accepté », sans « Nouvel essai sans les événements du personnage » ni refus de la table « monté » (lignes 1 et 7).
2. **Outils et métier** : journal « Outils » = « Ceinture : … ; Foresterie niv. N » avec ton vrai niveau (ligne 9).
3. **Coordonnées** : arrêté sur place, « Vous : N …, E … » du bot = coordonnées sous la mini-carte du jeu (±1 au pire) (ligne 11).
4. **Carte du bot** : couleurs proches de la carte du jeu ; arbres hors de ta Foresterie absents (lignes 9 et 11).
5. **Lumière** : ligne « Lumière : jour/nuit du jeu …, biome » ; la nuit doit correspondre à la nuit du jeu (ligne 13).
6. **Premier coup, cas normal** (marcher vers un arbre, chariot à moins de 15 cases) : journal « Caméra prise dans la direction du personnage : X° (cône : Y°) » ; « 2 taches vertes, celle sous la souris gardée » ; « Contour choisi … (bas du tronc) » ; « Cible confirmée par le serveur » ; « Premier coup donné » (lignes 1 à 6).
7. **Premier coup après une récolte** (clic sur un arbre éloigné, puis premier coup sur un autre) : « Direction du personnage inconnue (action … après le dernier déplacement) » (ligne 4).
8. **Contour rouge** : survoler un arbre trop haut pour ta hache → « contour rouge … pas de M ici » (ligne 5).
9. **Fougères et vent** : un vrai arbre refusé « tache trop petite » ? Si oui, envoyer l'image de `images\analyse` (lignes 5 et 6).
10. **Monté** : monter toi-même sur le chariot puis lancer une tâche → refus et arrêt (ligne 1).
11. **Chêne abattu** : reste pâle sur la carte, « revient vers HH:MM », disparaît à son retour (ligne 9).
12. **Messages du jeu** : quand un message s'affiche en haut de l'écran, est-il dans le journal « Événements du jeu » ? (ligne 7 ; les refus d'une action lancée par le jeu peuvent ne pas arriver au bot).
13. **Thème sombre** (si tu l'utilises) : inventaire ouvert → « fenêtre sombre », le bot n'agit plus (ligne 13).
14. **De nuit** : pas d'arrêt « voile du jeu » tant que le personnage est vivant (ligne 14).
15. **Inactivité** : 25 min sans action, bot ouvert → bulle d'alerte (ligne 3).
16. **À la prochaine mort ou « Logged in elsewhere »** : arrêt avec la bonne raison (lignes 7 et 13).

## Questions pour Julien

1. Arbre **voisin** du même palier visé par M : on garde l'acceptation (ton choix du 29/11) ? (T01)
2. M qui ne vise rien : bulle seule (fait), ou arrêt complet du bot ? (T01)
3. À 25 min sans action : alerte seule (fait), ou aussi un petit pas pour éviter la déconnexion ? (T03)
4. Arbre lointain à petite tache : refus prudent (fait), ou accepté si aucune fougère connue dans cette direction ? (T05)
5. Déplacé par le serveur hors mort (ruine, maison) : arrêt par prudence, d'accord ? (T07)
6. Téléporté par un objet alors que le bot ne tourne pas : l'alerte « bot arrêté » te gêne-t-elle ? (T08)
7. Reprise après l'endurance : relancer dès que 5 coups sont possibles, au lieu d'attendre 95 % ? (T09)
8. Carte du bot : garder l'ombrage du bot, ou prendre le relief de la carte officielle ? (T11)
9. Thème sombre : pour les fenêtres du jeu (inventaire, chariot), ou seulement pour le panneau de la cible ? (T13)
10. Brancher la lecture des données du serveur (P8) lors d'un essai où tu es présent ? (T15)
11. P15 : accepter que le bot reçoive des morceaux de carte entiers, comme le jeu ? (T15)

Toujours ouvertes avant la journée : Q-034 (choix des propositions, en grande partie appliqué aujourd'hui), Q-033 (réglages du jeu), Q-028, Q-029.

## Quotas relevés

| Heure | 5 h | Semaine (tous modèles) |
|---|---|---|
| 04 h | 10 % | 78 % |
| 06 h 20 | 19 % | 79 % |
| 08 h 15 | 3 % | 80 % |
| 10 h 15 | 14 % | 82 % |
| 12 h 10 | 23 % | 83 % |
| 14 h 10 | 13 % | 85 % |
| 16 h 15 | 24 % | 86 % |
| 17 h 40 | 30 % | 87 % |
| 18 h 05 | 2 % (remise à 23 h) | **87 %** (remise le 09/12 à 22 h) |

La journée a coûté environ **9 points** de la semaine. Il en reste 13 jusqu'au 09/12 au soir.

## Ce qui reste

- **P8** : brancher la lecture des données du serveur (abonnement à part, une fois par connexion, comparaison au journal ; dédoublonner avant la comparaison, dans un `try`). Avec Julien présent.
- **P15** : requêtes copiées sur celles du jeu (morceaux de carte entiers). Non fait ; à décider (question 11).
- **P7, fin** : arrêt de « Récolter la zone » avant 30 min, à ajouter quand cette fonction existera (D-095).
- **P11** (rotation de la caméra par les flèches) : **écartée** du plan, à essayer en jeu d'abord.
- **P13** : aucun seuil changé ; à ajuster sur des journaux de nuit et de forêts sombres. « Sous terre, toujours midi » non géré (journal seulement).
- **Mesures en jeu manquantes** : taille des taches (200, 500, 30 pixels), couleurs rouge/orange/bleu, voile réel, thème sombre, délai du serveur au premier coup.
- Ensuite (plan d'avant) : D-101 (visée calculée, moteur à part, jumeau du serveur), « Récolter la zone », nuit en forêt, la Banque = v0.5. **Prochaine Release GitHub en 0.5.x** (aucune faite aujourd'hui).

## Dernières vérifications (18 h)

- Build Release : 0 avertissement, 0 erreur. Tests : **1007 / 1007** réussis.
- `verifier-memoire.ps1` : 0 erreur avant le commit de la ligne 17.
- `.exe` : `artifacts/release/BitcraftBot-v0.4.58.exe` présent ; 10 anciennes versions dans `artifacts/old/`.
- Aucun jeu ni bot lancé, aucun programme fermé, serveur non touché.

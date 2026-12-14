# Bilan de la nuit du 11 au 12/12/2026

Pour Julien. À lire en premier, puis le [recadrage](../../../technique/client-profond/13-recadrage.md).

## En bref
- **13 lignes sur 13 faites** : 12 fiches de connaissance et le recadrage.
- Aucun changement dans le bot (toujours v0.4.59). Jeu et bot jamais lancés. Rien envoyé aux serveurs du jeu.
- Tout vient du code publié, de tes journaux et de tes captures. **Rien n'a été vérifié en jeu.**

## Fiches

| # | Sujet | État | Remarque |
|---|---|---|---|
| 1 | Boucle et tables | Fait | tâche de 19:30 coupée, rattrapée à 20:30 |
| 2 | Actions du joueur | Fait | |
| 3 | Interactions | Fait | |
| 4 | Caméra et projection | Fait | formule contrôlée sur 2 captures |
| 5 | Déplacement | Fait | |
| 6 | Récolte et formules | Fait | contrôlé sur les journaux, XP à 0,2 % près |
| 7 | Inventaires et banque | Fait | |
| 8 | Carte de l'écran | Fait | 234 captures mesurées |
| 9 | Danger et mort | Fait | durées calculées, pas observées |
| 10 | Monde | Fait | contrôlé sur 102 304 ressources gardées par le bot |
| 11 | Règles du serveur | Fait | |
| 12 | Contrôle croisé | Fait | une dizaine d'erreurs corrigées |
| 13 | Recadrage | Fait | proposition à valider |

Fiches : [index](../../../technique/client-profond/README.md).

## Les points forts
1. **Le studio surveille le temps en ligne pour repérer les robots.** Seuils inconnus. Une nuit entière sur ton compte principal est déconseillée.
2. **On sait calculer où est un arbre à l'écran.** Le bot visait mal : jusqu'à 600 pixels d'erreur.
3. **Capacités qui ne prennent pas** : 181 appuis partis environ 1 s trop tôt. Le bot compare l'heure du PC à celle du serveur.
4. **Écran inconnu : le bot peut quand même agir.** C'est le premier défaut à corriger.
5. **« En marche » était faux** : le bot lisait le réglage « marche lente ».
6. **Le serveur prévient avant le premier coup d'un ennemi.** Le bot ne lit pas ce signal et fuit trop tard.
7. **Chariot** : le bois n'y va que si l'arbre est à 5 cases au plus. Il tient 500 troncs.
8. **« Transfer » à la banque viderait aussi ta nourriture**, et peut partir dans le chariot.
9. **Un arbre T1 repousse ailleurs dans le morceau**, presque jamais à sa place.
10. **Mémoire** : le bot redemande toute la carte à chaque zone, jusqu'à 10 Mo d'un coup.

## Questions pour toi
Toutes dans [Q-036](../../../questions-ouvertes/Q-036-recadrage-apres-analyse.md), avec une recommandation pour chacune. Les six premières bloquent la suite :
- **A.** Pas de nuit entière sur le compte principal ? (recommandé : oui, on y renonce)
- **B.** Sessions de 1 h au plus ? (recommandé : oui) Et quel plafond par jour ?
- **C.** Tu places le chariot toi-même pour commencer ? (recommandé : oui)
- **D.** Écran non reconnu = aucune action ? (recommandé : oui)
- **E.** D'abord une version qui dessine les points sur les arbres, sans agir ? (recommandé : oui)
- **F.** Améliorer notre lecteur du serveur plutôt que prendre l'outil officiel ? (recommandé : oui)

Deux faits à me donner : as-tu changé de page de la barre d'action les 08 et 09/12 au soir ? Le chariot vient-il jusqu'à la banque ?

## Ce qui n'a pas été fait
- Environ 7 000 lignes d'affichage pur, les donjons, l'artisanat détaillé et les écrans du marché : non lus, sans effet attendu sur la récolte.
- Les longues listes des fiches 1 et 2, faites par script : pas relues ligne par ligne.
- Deux écarts non expliqués : coups critiques, et troncs T3 (0,67 calculé, 0,8 dans les journaux).

## Quota
- Semaine : 27 % à 20:30, **47 %** à 07:35. Environ 20 points pour la nuit. Remise à zéro le 16/12 à 22 h.
- Limite de 5 h : 11 % à 07:35. Plus haut de la nuit noté : 99 % à 22:40.

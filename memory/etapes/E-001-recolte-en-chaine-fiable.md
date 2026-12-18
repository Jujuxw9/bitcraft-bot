# E-001 — Récolte en chaîne fiable autour du chariot

- **Version visée** : v0.5.8
- **État** : Conception (attend le « go » de Julien)

## Point de départ : essai du 18/12 au soir (v0.5.7, arbres T1, Safe Meadows)
- Nouveau jeton accepté, bot connecté, entrée seule dans le jeu.
- **3 arbres abattus par le bot sur 2 lancements de F3**, chaque coup confirmé par le serveur, **0 mauvais objet**, fin propre avec la raison (« plus d'arbre à portée du chariot »). Le chariot n'a jamais été visé.
- Trois défauts, lus au journal et sur les images :
  1. **Arbre collé au personnage** (0,5 case, haut de l'arbre caché par le jeu) : le contour vert entoure seulement le bas du tronc. Le garde-fou contre les souches exige un contour qui monte au-dessus de la souris : 16 survols refusés, pas de M (image `20261218_analyse_premier-coup_204541.png`). Julien a coupé cet arbre à la main.
  2. **Arbre hors de vue** : un arbre à 2,5 cases tombait sous la barre d'action du jeu ; le bot a pris un voisin. Il ne vise que ce que la caméra montre devant le personnage (« il faut qu'ils soient alignés devant lui »).
  3. **Liste noire trop dure** : après ces échecs, les deux arbres restants ont été exclus 10 min, et la tâche s'est arrêtée au bout d'un seul arbre.

## But
Avec le chariot lâché au milieu des arbres, un seul F3 abat **tous les arbres du palier à 5 cases du chariot**, devant, derrière, collés ou pas, sans toucher à rien d'autre.

## Ce que fait le bot, geste par geste
1. Choisir l'arbre (inchangé : proches d'abord, mûrs avant jeunes, à 5 cases du chariot).
2. **Le mettre en vue** : si son point tombe hors de l'écran, sous l'interface ou derrière, le bot fait de petits pas au clavier vers l'arbre (direction lue sur le serveur), s'arrête, puis appuie sur W. Il revérifie sa position sur le serveur après chaque pas.
3. **Arbre collé (moins de 1,5 case)** : d'abord un pas en arrière pour voir le tronc en entier. Si le contour reste court, il est accepté **seulement** si le serveur confirme un arbre vivant du bon palier sur cette case précise, et aucun autre objet (chariot, souche, coffre) à moins d'une case.
4. Contour vert sous la souris, un seul M, confirmation du serveur en 1,5 s (inchangé).
5. **Liste noire plus juste** : un échec de visée fait réessayer une fois après un pas ; l'arbre n'est exclu qu'après deux échecs **depuis deux positions différentes**.
6. **Rapport d'essai automatique** (D-134) : un fichier par lancement de F3, avec chaque arbre, chaque geste, la preuve lue sur le serveur, le délai, réussi ou non, et la raison de l'arrêt.

## Risques et garde-fous
| Risque | Garde-fou |
|---|---|
| Un pas fait lâcher ou bousculer le chariot | État du chariot lu sur le serveur avant et après chaque pas ; changement inattendu = arrêt |
| Le bot marche trop loin | Pas courts, 10 cases au plus depuis le chariot ; position relue après chaque pas |
| Une vraie souche prise pour un arbre caché | Contour court accepté seulement si le serveur confirme un arbre vivant sur la case, sinon refus |
| Coup sur un coffre, un atelier ou le chariot | Inchangés : zone du chariot interdite, contour vert, confirmation du serveur, arrêt sinon |
| Julien reprend la main | Inchangé : pause dès qu'il tape, F8 arrête tout |

## Essai prévu (marche à suivre pour Julien)
1. Lancer la v0.5.8 jeu fermé ; le bot se connecte et entre seul.
2. Lâcher le chariot au milieu d'au moins 5 arbres du même palier, **dont un collé au personnage et un derrière lui**.
3. F1, F6 (palier), F3 ; lâcher souris et clavier. F8 en cas de doute.
4. À la fin, fermer le bot et dire « X arbres, puis arrêt ».

**Réussi si** : tous les arbres du palier à 5 cases du chariot sont abattus par le bot (au moins 5), 0 mauvais objet, 0 coup sur le chariot, arrêt propre avec la bonne raison, rapport d'essai écrit.

## Lots de code
- Lot 1 : rapport d'essai automatique.
- Lot 2 : liste noire plus juste.
- Lot 3 : arbre collé (pas en arrière, contour court confirmé par le serveur).
- Lot 4 : mise en vue par petits pas.
Chaque lot : tests rejouant les images et le journal du 18/12.

## Relecture indépendante
- À faire après chaque lot (sous-agent Opus : clavier, souris, chariot).

## Résultat de l'essai
- À venir.

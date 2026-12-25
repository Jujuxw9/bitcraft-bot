# Reprise de la coupe après l'endurance (24/12)

**Constat (essai v0.5.24, coupes à la main, journal du 24/12)** : la reprise attendait bien l'endurance, puis
abandonnait : « aucun clic retenu » (10h05, 10h56) ou « caméra tournée depuis le clic » (10h11), et demandait un clic.
- « Aucun clic retenu » : Julien clique sur un arbre à 3 cases, le personnage marche jusqu'à lui ; la coupe commence
  8,5 s après le clic et ailleurs. Le clic n'est pas retenu (règle : personnage arrêté, ≤ 8 s avant). Cas fréquent.
- « Caméra tournée » : un seul geste de caméra (W, Q/D, molette) entre le clic et la fin du repos suffit.

**Changement** : sans point valable, la reprise ne demande plus de clic. Le bot vise l'arbre lui-même avec la visée du
premier coup (position lue sur le serveur, W, contour vert, M, confirmation serveur). Il peut prendre un voisin sauvage du
même palier si l'arbre est caché (règles du premier coup). Le point de cette visée sert ensuite aux reprises suivantes
(simple M). Deux visées sans effet : alerte, « cliquez une fois sur l'arbre ». Valable pour la coupe à la main et pour
« Récolter » (remplace la recherche v0.4.39, réservée aux tâches du bot).

**Cycle complet (moteur)** : pas changé. Pendant une tâche du moteur, la reprise ne vise pas : le moteur relance seul la
coupe (CutStallWatch : endurance ≥ 98 % puis 45 s sans action, nouveau premier coup, 2 relances de suite au plus, remises à
zéro dès que la coupe progresse). Le défaut ne bloque donc pas le cycle, mais coûte environ 50 s à chaque repos où le
point n'est plus valable.

**À voir en jeu** : la visée lance W (caméra recentrée) : la vue de Julien change pendant une coupe à la main ; sans chariot
ni chèvre à portée de l'arbre, la visée refuse (comme le premier coup) et la reprise s'arrête après 2 essais.

## 25/12 : relance plus rapide d'une coupe arrêtée (cycle complet, moteur, PR 119)

Défaut vu par le simulateur corrigé (PR 117) : une reprise ratée de la fenêtre coûtait 3 à 6 min.

- `CutStallWatch` : après un repos d'endurance (endurance lue sous 15 %) pendant la coupe, la coupe est jugée arrêtée **20 s** après
  l'endurance pleine (avant 45 s ; la reprise de la fenêtre finit vers 12 s). Juste après une relance ratée : **5 s**. Sinon : 45 s, inchangé.
- Défaut trouvé : au début de chaque coupe suivant une relance ratée, la santé de l'arbre au moment de son choix passait pour un coup ; le compte
  des relances repartait à zéro (relances sans fin, 45 s chacune). Santé lue maintenant.
- `MaxRelaunches` 2 → 6 (le vrai plafond était « sans fin ») ; replacement face à l'arbre toutes les deux relances ratées, comme au premier coup.
  Une relance refusée parce que la fenêtre appuie sur M (« … en cours ») n'est pas comptée, 3 fois au plus.
- Inchangé : arbres plantés ou fertiles (HitAsync, StopForbiddenCutAsync), pas de gestes mêlés avec la fenêtre.
- Simulateur (`--sans-aide --echap`, mêmes graines avant/après) : dur 74006 2 232 → 3 003 troncs, 111 → 53 s par arrêt d'endurance ;
  réaliste 73004 3 008 → 3 057, 43 → 41 s. Réaliste 73001-73006 : 17 917 → 18 069 ; dur 74001-74012 : 29 306 → 29 809 (médiane
  2 492 → 2 661), 89 → 66 s par arrêt. Le reste vient du premier coup lui-même (12 à 35 s, contour raté 1 fois sur 2 à 2 sur 3).
- Test de maintenance : graine 77001 → 77002 (le cours de la nuit change, 77001 n'a plus de maintenance).
- Relecture agent neuf : GO ; 3 réserves corrigées (seuil du repos, refus pendant la reprise de la fenêtre, marge 20 s). Reste : aucun test
  d'une relance réussie après un replacement réussi.

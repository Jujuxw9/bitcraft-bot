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

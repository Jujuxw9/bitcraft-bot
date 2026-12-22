# Nuits simulées dures : arrêts corrigés (22/12/2026)

Branche `claude/nuits-dures`, sur `claude/moteur-sim-dur` (172d7b63). Jamais essayé en jeu.

## Ce qui change

- **Retour en jeu** : une panne du serveur ou une fenêtre finit souvent en déconnexion. L'arrêt posé par cette déconnexion est maintenant levé quelle que soit la cause de départ (`CycleRestart.MayLiftHalt`, raison exacte). Toujours refusé : F7, F8, souris, voile, « Logged in elsewhere », mort, arbre interdit.
- **Bord d'une eau profonde ou d'une marche** : si la marge d'une case refuse tout, pas court (3 cases au plus, clic au sol) qui ne s'approche pas du danger (`PathCheck.CheckLeg`, même règle dans le moteur et la fenêtre). Personnage déjà dans l'eau : il peut en sortir, jamais y entrer.
- **Clics au sol** (fuite, replacement, arrêt d'une coupe) : toute la ligne est contrôlée (`WalkRule.DryTargets`), pas seulement l'arrivée. Refus = angle suivant.
- **Arrêt d'une coupe** : cinq places essayées (à l'opposé de l'arbre, puis de côté) au lieu d'une.
- **Chariot pas ramené** : 3 séries d'essais avec 1 min de pause ; délai suffisant même tout près.
- **Get Up** : si le serveur montre le personnage debout en retard, il est relevé.
- **Repas pendant les attentes** (repousse, abri, pauses) quand la faim est à 20 ou moins. Avant, la faim tombait à 0 et le personnage finissait à terre.
- **Plus aucun arbre connu** : nouvelle recherche toutes les 10 min ; fin seulement après 2 h sans arbre et sans coin dangereux à attendre.
- **Arbre à l'identifiant 0** : ce n'était pas une donnée vide mais une étiquette du moteur, « chose absente de la liste ». Si c'est un arbre sauvage lu juste avant (tombé depuis) ou une cible 0, la coupe est arrêtée sans finir la nuit. Planté, fertile ou jamais lu : toujours l'arrêt définitif.
- **Cases bloquées apprises tout autour** : oubliées une fois quand plus aucun tronçon n'est possible.

## Mesures (simulateur, avec une Échap après 5 min d'écran bloqué)

| Série de 100 nuits | Au bout |
|---|---|
| dur, avant ces corrections (horloge corrigée) | 69 |
| dur, simulateur v10 | 99 |
| dur, 100 autres nuits (graines 1001 et suivantes, horloge corrigée) | 99 |
| réaliste, simulateur v10 | 100 |

Horloge : dans le simulateur, chaque attente avance le temps elle-même. Moteur et long trajet attendent en même temps, le temps court alors trop vite (faux « geste trop long »). Une horloge unique est faite sur la branche `claude/horloge-simulateur`.

Résultat final (code 1aa10ce, 22/12) : suite Windows 1416 réussis, 1 ignoré ; scénario dur avec l'horloge unique : 100 nuits sur 100 au bout, sans nage. Troisième relecture : GO.

Ajout du 22/12 (8 h 50) : arrêt définitif « chose inconnue » alors que le jeu montrait encore la récolte sur la ressource que le bot venait d'abattre (4 nuits de cueillette sur 50). Son identifiant exact est accepté 60 s après la chute, s'il était reconnu sauvage quand il était lu ; la coupe est quand même arrêtée. Planté, fertile, jamais lu : toujours un arrêt définitif. Graines 1004, 1032, 1044, 1050 : au bout ; 51 nuits sur 52 (graines 1001 à 1052).

Limites connues :
- Clic au sol pendant un pas : le serveur donne sans doute le début du pas, la place réelle du clic peut être fausse d'un pas au plus. À vérifier en jeu ; piste : contrôler aussi depuis la destination.
- La remise à zéro du compteur de 2 h « plus aucun arbre » n'a pas de test à elle.
- Une fuite en pleine coupe laisse des troncs au sol ; une attente de repousse de plus de 30 min peut déconnecter le jeu.

## À vérifier en jeu

- Précision d'un clic au sol au bord de l'eau (marge d'une demi-case).
- Repas pendant une attente ; clic de côté qui arrête bien la coupe.
- Restent en simulation : troncs au sol quand le personnage fuit pendant une coupe ; plus de 30 min sans action en attendant une repousse (déconnexion, reprise par la relance).

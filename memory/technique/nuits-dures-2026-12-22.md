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

## Mesures

Horloge du simulateur corrigée d'abord (deux attentes en même temps la faisaient courir : les « gestes trop longs » étaient surtout faux). Mêmes 100 nuits, scénario dur, avec Échap après 5 min : 69 au bout avant, 98 après, aucune entrée dans l'eau.

## À vérifier en jeu

- Précision d'un clic au sol au bord de l'eau (marge d'une demi-case).
- Repas pendant une attente ; clic de côté qui arrête bien la coupe.
- Restent en simulation : troncs au sol quand le personnage fuit pendant une coupe, « plus aucun arbre connu ».

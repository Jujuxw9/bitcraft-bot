# PLAN D'ACTION TOTAL (à jour au 2026-12-18)

But : le bot récolte seul, conduit le chariot plein à la banque de Snowrest, dépose, revient, et recommence toute la nuit (D-127, D-128, D-132).

Règle : **une étape = une version = une fiche de conception validée (D-134) = un essai court avec Julien = un chiffre lu sur le serveur.** On ne passe à la suite que si l'essai est bon. Technique, simple, robuste ; l'apparence ne compte pas (D-133).

## Fait

| # | Chantier | Version | Preuve |
|---|---|---|---|
| 1 | Dépôt remis à plat : mémoire refaite, 4 400 lignes retirées | v0.5.6 | 899 tests verts, contrôle de la mémoire à 0 erreur |
| 2 | Socle qui ne meurt pas : lecteur du serveur surveillé, filet d'erreurs, touches relâchées, veille bloquée | v0.5.6 | tests ; essai en jeu du 14/12 sans fausse alerte |
| — | Premier coup de hache calculé | v0.5.5 | **en jeu le 14/12 : 5 sur 5**, cible confirmée par le serveur, 0 mauvais objet |

## En cours

### 3. Moteur de tâches et overlay simple — v0.5.7
- Un moteur hors de la fenêtre : étapes, preuve lue sur le serveur, gardes de sécurité, fin toujours propre. Spécification : [technique/moteur.md](technique/moteur.md).
- Première tâche : enchaîner les arbres autour du chariot, mûrs d'abord, jusqu'à « chariot plein » ou « plus d'arbre ».
- Overlay : un seul panneau de 6 lignes, F3 démarrer, F7 pause, F8 stop.
- **Essai** (15 min) : chariot lâché au milieu d'arbres T2 ou T3, un seul F3. **Réussi si** : 5 arbres enchaînés sans toucher à rien, arrêt propre avec la bonne raison.

## À venir

### 4. Récolte en chaîne fiable — v0.5.8
- Vrai « chariot plein » : 250 troncs par case, une case ne prend que ce qu'elle contient déjà (Julien, 14/12) ; à confirmer en jeu.
- Marche courte vers un arbre mûr à 4 à 10 cases au lieu de prendre un jeune voisin.
- Repas et capacités pilotés par le moteur (plus par le minuteur de la fenêtre).
- **Contrôle de tous les réglages du jeu** avant chaque tâche (étude : [technique/controle-reglages-2026-12-14.md](technique/controle-reglages-2026-12-14.md)) : réglages bloquants, option « Fill deployables first » lue sur le serveur, registre lu sans énumération.
- **Rapport d'essai automatique** (D-134) : à chaque essai, chaque geste, le signal attendu du serveur, le délai, réussi ou non, la raison de chaque arrêt.
- **Essai** (30 min) : remplir un chariot entier. **Réussi si** : chariot plein détecté au bon moment, rien au sol, 9 premiers coups sur 10.

### 5. Trajets et chariot — après v0.5.9 (numéros de version à recaler : la v0.5.9 a servi aux fiches E-002 à E-008)
- 5-0. **Simulateur de nuit** (D-134) : le moteur rejoué des milliers de fois sans le jeu, sur le terrain gardé en mémoire ; grandit avec chaque chantier.
- 5a. Recherche de chemin sur la grille hexagonale (relief, eau, bâtiments), testée sur le terrain gardé en mémoire.
- 5b. Marche par clic sur la mini-carte (ne dépend pas de la caméra), trajets longs par étapes.
- 5c. Chariot : Maj + B (prendre, lâcher), Maj + V (sortir, ranger vide), état lu sur le serveur avant et après.
- **Essais** : 5 trajets de 10 à 30 cases à pied ; puis forêt → banque avec le chariot plein ; puis banque → forêt à pied. **Réussi si** : 5 sur 5, jamais dans l'eau profonde, jamais bloqué plus d'une minute.

### 6. Dépôt à la banque — v0.5.12
- Lecture des fenêtres de la banque et du chariot (cases, contenu comparé au serveur).
- Dépôt objet par objet ; nourriture et outils gardés. Exception de sécurité encadrée : le bot n'agit dans une fenêtre que s'il l'a ouverte lui-même.
- **Essai** : 3 objets, puis un chariot complet. **Réussi si** : total avant = total après, objet par objet, lu sur le serveur.

### 7. Danger — v0.5.13
- Ennemis lus sur le serveur et affichés ; alerte avant le premier coup reçu.
- Fuite pilotée par le moteur ; « Get Up » après une mort (jamais « Go Home ») ; chariot récupéré ; récolte reprise à 40 cases au moins.
- **Essai** : s'approcher d'un ennemi avec le bot en marche. **Réussi si** : alerte avant le premier coup, fuite dans la bonne direction, reprise ailleurs.

### 8. Nuit — v0.6.0 (Release GitHub)
- Limites de 2 h et 8 h retirées.
- Reprise automatique après un arrêt qui n'est pas dangereux.
- Relance après chaque coupure : bot reconnecté avant le jeu, attente qui s'allonge (D-133).
- Bilan du matin : heures, arbres, objets déposés, arrêts et leurs raisons.
- **Essais** : 1 h seul, puis 3 h, puis une nuit. **Réussi si** : boucle complète sans aide, bilan juste.

### 9. Ensuite
- Pierre, puis cueillette (D-129) : mêmes tâches, autres ressources.
- Commande de production : une quantité voulue par objet.
- Réunir ce bot et le second bot de Julien (D-120).

## Fonctionnement 24 h / 24 : priorités de Julien (18/12)
Réponses à la liste d'améliorations proposée le 18/12. Rien n'est codé ; chaque point aura sa fiche (`etapes/`).
| Amélioration | Réponse de Julien | Quand |
|---|---|---|
| **Anti-blocage pendant une action** (geste ou attente qui ne finit pas : délai, puis sortie propre et nouvel essai) | Oui, important | Prochaines étapes (chantier 4) |
| **Point de reprise après chaque action** (état gardé sur le disque : la tâche reprend où elle en était après un arrêt ou une relance) | Oui, très important | Prochaines étapes (chantiers 4 et 8) |
| **Faim et endurance lues sur le serveur** (attendre ou manger d'après les vraies valeurs) | Oui | Chantier 4 |
| Reconnaissance des écrans imprévus (fenêtre, message, écran inconnu) | Oui, pas prioritaire | Après les trajets |
| Gardien séparé (petit programme à part qui relance le bot s'il plante ou gèle) | Utile, mais à expliquer avant | Chantier 8, après explication |
| Alertes sur téléphone et pause à distance | Bonne idée, « faut déjà que ça fonctionne » | Bien plus tard |

## Ce qui peut faire échouer le plan
- **Le trajet avec le chariot** (5c) est la partie la plus incertaine : jamais essayée, et le jeu en 3D se pilote à la souris.
- **La banque** (6) demande de lire une fenêtre du jeu : seule étape où le serveur ne suffit pas.
- **Une mise à jour du jeu** peut casser la lecture du serveur ou les repères de l'écran du jour au lendemain.
- **Le bannissement** : le studio surveille le temps en ligne. Risque accepté par Julien (D-127).
- Chaque essai en jeu demande Julien : c'est lui qui donne le rythme.

## Idées d'autonomie du week-end : choix de Julien (19/12)
- **Retirée** : « éviter les terrains des autres joueurs » (ticket #14 fermé).
- **Gardées** : réserve de repas tenue (#16, avec la banque, chantier 6) ; coins dangereux mémorisés (#20, avec la gestion des ennemis, chantier 7) ; **circuit de zones de coupe, automatique** (#11, important : l'idée la plus forte pour tenir une nuit, avec les trajets et le chariot, chantier 5).
- Déjà codées en v0.5.9 (branche, à essayer) : ne jamais couper à perte, céder l'arbre pris, objectif de nuit, contrôle avant départ, plan B, **estimation du temps de coupe** (E-008).
- Écartées : arbre « le plus rentable » (faux : même bois par minute pour un jeune et un mûr), hache de secours (la récolte n'use pas l'outil).

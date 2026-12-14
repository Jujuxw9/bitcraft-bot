# Session du 29/11 soir : essais de la v0.4.40, v0.4.41 (premier coup simplifié, chariot et chèvre)

- **Date** : 2026-11-29 (de 15 h à 23 h environ)
- **Agent** : Claude Code (Opus 5.5)

## Objectif
Répondre à Julien sur le palier, lire les essais d'arbres de la v0.4.40, revoir la méthode, fabriquer la v0.4.41.

## Réalisé
- Le choix du palier existait déjà : F6 sur la ligne « Récolter du bois » (T1 à T5, gardé). Julien l'a utilisé pour le T3.
- **Journal v0.4.40 du 29/11 (21 h 33 à 22 h 21)** : 3 tâches d'arbre T3, aucune arrivée jusqu'à la recherche à l'écran.
  - 21 h 41 (2 fois) : 1 case à faire, carte du monde ouverte, zoom trop fort (« échelles différentes »), abandon.
  - 21 h 42 : Julien coupait déjà un jeune arbre, puis limite de 20 actions par minute atteinte (mesures de la carte) : arrêt avant la recherche.
  - 22 h 10 : trajet bloqué à 1,9 case, deux fois, puis F7.
  - Au total, en comptant le 28/11 : **0 recherche de l'arbre à l'écran**.
  - Les arbres devant Julien étaient jeunes (Young Spruce T3, Young Pine T4) ; le bot ne visait que les mûrs.
  - « Aucun objet gagné » partout : les récoltes vont dans le chariot (réglage de Julien).
- Réponses de Julien :
  - un clic sur un arbre, même lointain, fait marcher le personnage jusqu'à lui ;
  - jeunes et mûrs se visent, les mûrs sont mieux ;
  - la chèvre a 2 stockages de cargaison de 100 ;
  - case prospection : il suit ma recommandation (ne rien afficher).
- **v0.4.41** (D-096) :
  - jeunes et mûrs visés, mûrs préférés ;
  - arbre à 10 cases ou moins sans trajet ;
  - recherche sur tout l'écran si la caméra est illisible ;
  - attente de la limite d'actions ;
  - arrêt si M lance autre chose ;
  - arbre en cours de coupe suivi ;
  - chariot et monture dans le bilan.
- Tests : 796 sur 796. Pas d'essai de démarrage : Julien était en jeu.

## Décisions prises (liens D-NNN)
- D-096.

## Questions ouvertes créées (liens Q-NNN)
- Aucune.

## Prochaines étapes
- Essai de la v0.4.41 : 3 lancements devant des arbres T3, sans rien toucher. À lire au journal : « Premier coup », « Inventaire » (chariot lu ?), « Serveur » (requête refusée ?).
- À vérifier : M sur un arbre éloigné fait-il marcher le personnage comme le clic ?
- Ensuite : « Récolter la zone » (D-095).

## Essais de la v0.4.41 (30/11, lus le 1er décembre)
- 3 premiers coups lancés par F3, arbres T3 à environ 2 cases, sans trajet.
  - **00 h 02** : contour vert trouvé tout de suite, à l'endroit prévu (décalage 0 px). Mais M n'a rien lancé, deux fois. Julien a cliqué : arbre voisin accepté. Cause à chercher.
  - **18 h 54** : arbre hors de vue ; les petits pas D plus W ont à peine tourné la caméra (97°, puis 75°, puis 79°). Recherche sur tout l'écran : contour trouvé après 31 s, M sur un jeune arbre voisin, accepté. **Réussi.**
  - **19 h 48** : même chose, contour trouvé en 3 s. **Réussi**, arbre coupé jusqu'au bout (19 h 54).
- Détection : le bot compte les pixels vert vif du contour du jeu au survol (pas l'icône de hache de la souris).
- Bilan des objets avec le chariot : marche (ex. « +53 Sturdy Tree Bark, +45 Tree Sap, +41 Sturdy Wood Trunk »).
- À faire plus tard :
  - retirer les petits pas qui tournent la caméra (inutiles) et passer directement à la recherche sur tout l'écran ;
  - comprendre l'échec de M à 00 h 02 ;
  - faire 5 essais de plus.

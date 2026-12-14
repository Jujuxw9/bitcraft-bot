# Analyse profonde du client BitCraft (nuit du 11 au 12/12)

Fiches de connaissance exactes (formules, constantes, conditions, fichier:ligne) écrites par les tâches planifiées de la nuit. Plan : [taches-planifiees/2026-12-11/plan.md](../../archive/taches-planifiees/2026-12-11/plan.md). Analyse précédente (survol du 06/12) : [jeu-open-source/](../jeu-open-source/README.md).

## Fiches
(chaque tâche ajoute ici la ligne de sa fiche)

- [01-boucle-et-tables.md](01-boucle-et-tables.md) — démarrage, reconnexion, abonnements, ordre des changements, événements, coup de récolte et position vus des tables, pose des objets ; coût mesuré ; [suite](01-boucle-et-tables-suite.md) : carte complète « table → qui la lit »
- [02-actions-du-joueur.md](02-actions-du-joueur.md) — file d'actions, clic, annulation, vérifications client et serveur d'un coup, capacités (pourquoi elles ne prennent pas), robots de test du studio ; [suite](02-actions-du-joueur-suite.md) : les 256 reducers appelés par le client
- [03-interactions.md](03-interactions.md) — survol, contour, curseur, choix de l'action, tableau « objet × geste » (arbre, souche, fougère, chariot, banque) ; [suite](03-interactions-suite.md) : les 91 classes de capacités
- [04-camera-et-projection.md](04-camera-et-projection.md) — formule position serveur → pixel (contrôlée sur captures), réglages de la caméra, hauteur du sol, capsules des arbres, cap du personnage, erreurs de visée du bot
- [05-deplacement.md](05-deplacement.md) — recherche de chemin du jeu, segments, marches de hauteur, eau, vitesses, escalade, position vraie lue sur le serveur, contrôles, chariot ; erreurs du bot (`is_walking`, destination)
- [06-recolte-et-formules.md](06-recolte-et-formules.md) — durée, dégâts, endurance et remontée, faim, XP, butin, sac et chariot, repousse ; tableau des arbres pour Foresterie 57, contrôlé sur les journaux ; erreurs du bot (compte des coups, repousse, sac plein)
- [07-inventaires-banque-batiments.md](07-inventaires-banque-batiments.md) — tables d'inventaire, banques régionales, distances, fenêtres actives et cible de « Transfer », clics (Maj, Ctrl), **séquence du dépôt** et pixels mesurés, artisanat, marché, colonies ; erreurs du bot (bourse, `regional_bank_state`)
- [08-carte-de-l-ecran.md](08-carte-de-l-ecran.md) — HUD au pixel près, couleurs exactes du thème sombre, cadre et croix des fenêtres, états de l'écran, voile ; erreurs du bot (écran inconnu qui ne bloque pas, voile mal calculé, chariot non vu)
- [09-danger-et-mort.md](09-danger-et-mort.md) — IA des ennemis (portées, vitesses, abandon), biomes sûrs et dangereux, calcul des dégâts, **signaux du serveur avant le premier coup**, lumière, mort, Go Home / Get Up, séquelles ; erreurs du bot (fuite tardive, mauvaise direction)
- [10-monde.md](10-monde.md) — tailles de cases et conversion exacte, terrain, biomes, **où poussent les arbres**, repousse (minuteur par morceau, agent de région), arbres plantés, jour et nuit, régions, `.gwm` ; contrôlé sur les données du bot ; erreurs du bot (case du HUD prise pour la grande case, repousse « sur place »)
- [11-regles-du-serveur.md](11-regles-du-serveur.md) — **temps en ligne surveillé par le studio pour repérer les robots**, compteur de fautes (10 sur 60 s), cadence, inactivité, signalements, sanctions, ce qui est public ; règles de prudence, sans garantie ; corrige l'étude du 06/12
- [12-controle.md](12-controle.md) — **contrôle croisé** : corrections, unités (15 cases du chariot = 5 cases du HUD), trous comblés, recommandations mises d'accord, défauts du bot classés, 20 questions et « À vérifier » regroupés
- [13-recadrage.md](13-recadrage.md) — **recadrage du projet, à lire avec Julien** : vision, principes, architecture, choix A à M, feuille de route en 10 étapes ; [suite](13-recadrage-suite.md) : fichiers gardés, réécrits, jetés, contrats des modules, décisions D-001 à D-115 une par une

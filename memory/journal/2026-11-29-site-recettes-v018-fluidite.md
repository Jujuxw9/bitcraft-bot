# Session « site des recettes » — 2026-11-29 — v0.1.8 (fluidité) et check de bugs

- **Agent** : Claude Code (Opus 5.5), session du site (D-064)
- **Durée / poste** : 29/11, PC de Julien

## Objectif
Demande de Julien : 5 idées d'amélioration (il n'en a plus pour l'instant), puis une passe d'optimisation (site plus fluide, moins de ressources, **sans enlever ni réduire de fonction**), puis un check de bugs.

## Réalisé
- v0.1.7 déployée la veille au soir (« déploi » de Julien), vérifiée sur le serveur.
- **Mesures** : données 3,3 Mo (0,5 Mo compressées) retéléchargées à chaque visite ; sur le plus gros objet (Flawless Settlement Research, 1 861 cases), l'ordre par machine prenait 2 à 3,5 s à chaque coche, et écrire les nombres ≈ 200 ms.
- **v0.1.8** : ordre par machine 75 fois plus rapide (identique sur 4 306 cas), recherche 6 fois plus rapide (identique sur 137 requêtes), format des nombres préparé une fois, dessin des seules cases visibles, réponse « 304 » du serveur (étiquette + date de modification ; Chrome n'envoie que la date), `calc.js` chargé en parallèle.
- **Check de bugs** : toutes les pages, recherche au clavier, tri, projet (ajout, coche, liste, retrait), bascule de l'ordre, adresses abîmées, téléphone : aucune erreur. Un bug corrigé (« Craft order » sans stockage du navigateur).
- Images : 173 images de plus de 100 Ko affichées en 32 à 72 px ; les réduire demande un outil d'images absent du PC et du conteneur : laissé (elles sont gardées une semaine par le navigateur).
- Tests : 39 JS, 36 Python. 5 idées notées dans `site-recettes/ameliorations.md`.
- Réponse de Julien : idées 1 et 2 refusées, idée 3 acceptée (4 et 5 sans réponse). **v0.1.8 déployée** et vérifiée par Internet.
- **v0.1.9** : « Still needed » rangé par métier et outil (bascule « By profession / All », texte copié rangé). Tests : 41 JS, 36 Python ; essai navigateur PC et téléphone, sans erreur.
- Julien : v0.1.9 déployée (vérifiée) ; idée 4 acceptée « pour tester » ; idée 5 refusée et **le téléphone ne compte plus** (personne ne regarde le site sur téléphone).
- **v0.1.10** : « Compare recipes » (unités, sortes, cases, fabrications par recette ; « Cheapest », « Use »). Tests : 43 JS ; essai navigateur sur PC, sans erreur.

## Décisions prises (liens D-NNN)
- Aucune.

## Questions ouvertes créées (liens Q-NNN)
- Aucune.

## Prochaines étapes
- v0.1.10 déployée et vérifiée. Suite : demandes des amis (Feedback) et idées de Julien.
- À chaque message de Julien : `demandes.py`.

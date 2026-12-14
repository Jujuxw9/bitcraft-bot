# PASSATION — fichier roulant (réécrit en fin de chaque session)

- **Dernière session** : 2026-12-14, session Fable (maître) : audit complet, puis chantiers 1 et 2.
- **Version** : v0.5.6, fabriquée, 899 tests verts, 0 avertissement. Essai réel : démarrage sans connexion, 15 s, aucune erreur, fermeture propre. **Essai en jeu du 14/12 (Julien, 8 min, arbres T3)** : premier coup calculé 5 sur 5, confirmé par le serveur ; aucune fausse alerte « serveur muet » ; F7 et F8 bons.

## Fait
- Audit du code par 4 sous-agents (fenêtre, serveur, écran et gestes, dépôt et journaux). Constat : le bot n'a jamais récolté seul.
- Mémoire remise à plat (`ETAT.md`, ce fichier, règles en vigueur, archive).
- Décisions D-125 à D-133 : toutes les réponses de Julien du 14/12 (cycle, chariot, Maj + B, Maj + V, T2, nuits, relance, overlay simple).
- Ménage : 4 400 lignes retirées (chat, barre de fabrication, vieux lecteurs, caméra apprise, modes d'essai).
- Socle : lecteur du serveur surveillé (`ServerReader.Trouble`), filet global d'erreurs, arrêts « blocage » et « sécurité » séparés, touches toujours relâchées, veille bloquée. Détail : `technique/architecture-suite-2.md`, section 63.

## À faire ensuite, dans l'ordre
1. **Chantier 3** : moteur de tâches hors de la fenêtre (étapes, preuve lue sur le serveur, reprise après échec, tests), avec un projet de tests pour l'application. Overlay refait au plus simple (D-133). Conception par la session Fable avant tout code.
2. Défauts vus à l'essai, à régler par le moteur : la tâche reste « en cours » après la fin de l'arbre ; 2 fois sur 5 le bot a pris un arbre voisin (jeune) parce que l'arbre demandé (mûr) était « trop loin ou caché ».
3. Chantiers 4 à 8 de `ETAT.md`.

## À vérifier en jeu (prouvé seulement par les tests)
- Le seuil « serveur muet » de 45 s ne doit jamais se déclencher à tort.
- F7 lève maintenant aussi un arrêt de sécurité quand aucune tâche ne tourne ; F8 coupe aussi les capacités.
- La veille de Windows réellement empêchée pendant une session.

## À ne pas toucher
- `memory/site-recettes/`, `website-recipes/` : session du site.
- `memory/archive/` : lecture seule.
- Les limites de 2 h / 8 h sont encore dans le code : elles partent au chantier 8, pas avant.

# Session du 28/11 soir et 29/11 : relais, ménage du disque, v0.4.40

- **Date** : 2026-11-28 (20 h 50) au 2026-11-29 (13 h 30)
- **Agent** : Claude Code (Opus 5.5)

## Objectif
Répondre sur les sites bitcraftsync, faire le ménage du dossier, lire le journal de la v0.4.39, fabriquer la v0.4.40.

## Réalisé
- Relais `relay.bitcraftsync.app` évalué (lecture seule, sans jeton, toutes les tables) : Q-032, étude après la v0.4.40. Julien accepte d'envoyer son nom de joueur au relais pendant l'étude.
- D-095 : fin de « Récolter la zone » = déconnexion du jeu ; arbre voisin du même palier accepté.
- Ménage : `artifacts/old` limité à 10 versions (`publier-version.ps1`), fichiers de fabrication vidés ; dossier passé de 6,9 à 2,5 Go.
- Onglet CHAT retiré (archive gardée).
- **Journal v0.4.39 du 29/11 (10 h 25 à 13 h 02)** : aucun essai d'arbre.
  - Téléportations rapides (carte du monde ouverte juste avant) : 11 h 45, 12 h 26, 12 h 32, 12 h 40, 12 h 45. Claim Riverwood vers N 8950, E 6730 ; l'autre point vers N 9380, E 6800 (environ 440 cases).
  - Entrées dans un bâtiment (position « N 0, E 3 ») : 12 h 07, 12 h 09, 12 h 38, 12 h 52. Le bot réabonnait les ressources autour de N 0, E 3 : corrigé en v0.4.40 (dimension lue sur le serveur).
  - Barre d'action : le changement de la case 9 (flèches vers prospection) a bien été vu par le serveur à 12 h 48 ; la prospection n'est pas une capacité de récolte, donc absente de la liste des capacités.
  - « Hewing Strikes » : 4 alertes « ni recharge ni bonus après 6 s », chaque fois suivies d'un lancement confirmé.
  - Cibles « wood », « rock », « Simple Kiln »… absentes des données : textes de l'écran de construction lus comme des cibles (sans effet).
- **v0.4.40** fabriquée (tests 788 sur 788). Pas d'essai de démarrage : le jeu était ouvert.

## Décisions prises (liens D-NNN)
- D-095.

## Questions ouvertes créées (liens Q-NNN)
- Q-032 (relais bitcraftsync).

## Prochaines étapes
- Essai des arbres avec la v0.4.40 (premier coup par le bot).
- « Récolter la zone », puis bois, pierre et minerai.

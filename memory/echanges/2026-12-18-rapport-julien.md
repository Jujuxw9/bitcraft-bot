# Rapport pour Julien (18/12/2026, session Opus)

## Constat principal
**Depuis le 15/12 au soir, le serveur refuse le jeton du bot** (« 401 », accès refusé), dès la première connexion. Juste après le correctif de sécurité du studio (15/12). Les trois lancements de la v0.5.7 (15/12 à 22 h 15, 16/12 à 22 h 43 et 22 h 44) se sont arrêtés là : **la v0.5.7 n'a jamais été essayée en jeu**. Le jeton dates du 27/07, sans date de fin.
- Service des codes e-mail du studio : il répond (vérifié le 18/12, sans envoyer d'e-mail).
- Remède probable : oublier le jeton, refaire le code e-mail (PARAMÈTRES, Compte). **À vérifier** : si le nouveau jeton est aussi refusé, la méthode de connexion a changé avec le correctif ; il faudra l'étudier.
- Même problème attendu pour le second bot (même méthode de jeton).

## Second bot (dépôt privé), avis
- Très bonne méthode : conception écrite avant le code, relecture de sûreté par un autre agent, essais courts avec rapport automatique, simulateur de nuit, commande de production. Plus de 1 300 tests hors ligne.
- Mais peu de jeu réel : lecture du serveur, quelques touches, l'affichage. Aucun déplacement, aucune visée, aucune récolte en jeu. Arrêté le 15/12 (changement de PC).
- Ce bot-ci a l'inverse : moins de méthode, mais des gestes prouvés en jeu (premier coup 5 sur 5, entrée seule dans le jeu, visée calculée).
- Fusion conseillée, plus tard : **partir de ce bot-ci** (ce qui marche en jeu) et y apporter la méthode et les briques du second (marquage des entrées, surveillance du crochet, rapport d'essai, commande de production, simulateur). Idées détaillées : `2026-12-16-patch-111-et-second-bot.md`.

## Jalons (vue simple)
1. Couper un arbre seul — **fait** (5 sur 5 le 14/12).
2. Enchaîner les arbres jusqu'au chariot plein — codé (v0.5.7), **bloqué par le jeton**, essai ce soir.
3. Récolte fiable sur un chariot entier, réglages du jeu contrôlés — v0.5.8.
4. Se déplacer et conduire le chariot — v0.5.9 à v0.5.11 (partie la plus incertaine).
5. Déposer à la banque de Snowrest — v0.5.12.
6. Danger : ennemis, fuite, relève — v0.5.13.
7. La nuit entière — v0.6.0.
8. Pierre, cueillette, commande de production, fusion des deux bots.

## Essai de ce soir
1. Jeu fermé. Lancer la v0.5.7. Elle échoue à se connecter : normal.
2. PARAMÈTRES → Compte → Afficher → « Oublier le jeton » → Oui. Taper l'e-mail → « Recevoir le code » → code reçu par e-mail → « Valider ».
3. Fermer le bot, le relancer : il doit se connecter, puis lancer le jeu et y entrer seul.
4. Chariot tiré au milieu d'arbres (T3 si la hache est T3), F6 pour le palier, F3. Ne plus toucher à rien.
5. Réussi si : 5 arbres enchaînés, arrêt propre avec une raison. F8 pour arrêter.

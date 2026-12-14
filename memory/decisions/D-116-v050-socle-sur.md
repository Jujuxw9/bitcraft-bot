# D-116 — v0.5.0 : réponses au recadrage, socle sûr, points calculés sur les arbres

- **Statut** : Validée ; point A annulé par D-120, point 6 (2 h / 8 h) changé par D-127
- **Date** : 2026-12-12
- **Validée par** : Julien (réponses A à F de Q-036, « go pour la 0.5, faire ça très proprement »)
- **Liens** : Q-036, [13-recadrage.md](../technique/client-profond/13-recadrage.md), D-072, D-093, D-095, D-101, D-115

## Réponses de Julien
- **A** : pas de nuit entière sur le compte principal (change l'objectif de D-093).
- **B** : sessions surveillées de **2 h au plus**, **8 h par jour au plus** (change D-072 et D-095).
- **C** : Julien place le chariot lui-même au début. Le chariot peut aller jusqu'à la banque (« stash »).
- **D** : écran non reconnu = aucune action, **et le bot doit apprendre** : il garde les images qu'il ne reconnaît pas, Julien les classe.
- **E** : version qui dessine les points sur les arbres, sans agir : oui.
- **F** : améliorer notre lecteur du serveur, pas le SDK officiel (change D-101, point 2.3).
- **Barre d'action** : la relire tout le temps. Elle change en cours de session (nouvelle capacité, besoin du moment).

## Décision
1. **Numéro** : le chantier du recadrage est la série v0.5.x (et non v0.4.60 et suivantes). Release GitHub : à demander à Julien quand la récolte marchera en jeu.
2. **Écran** : « en jeu » se prouve par les repères fixes du HUD. Sans cette preuve récente (4 s), aucune action. Un écran appris donne un nom, jamais le droit d'agir.
3. **Barre d'action** : contenu lu sur le serveur à chaque passage (événement du serveur, relu toutes les 0,5 s), page affichée lue à l'écran chaque seconde. Une touche de la barre n'est jamais envoyée si sa case contient un véhicule ou une monture, quelle que soit la case.
4. **Heure** : recharges et bonus comparés à l'heure du serveur, avec 1,5 s de marge.
5. **Retard** : si la lecture du serveur a plus de 3 s de retard, aucune action.
6. **Temps** : 2 h par session (même « Durée max » coupée) ; 8 h par journée de jeu, Julien et bot confondus, journée changée à 6 h. « ARRÊTER » arrête maintenant toutes les actions du bot, capacités et repas compris.
7. **Points sur les arbres** : dessinés 6 s après W, sans souris ni clavier.

## Défaut corrigé, introduit en v0.4.59 (D-115, P15)
Le bot recalculait tout son entourage à chaque message du serveur, avec 26 000 à 60 000 positions : 30 messages par seconde au plus, et jusqu'à **8 minutes de retard** (journaux du 08 et du 09/12). Les « touches sans effet » du 09/12 (capacités, repas) étaient en partie de **fausses alertes** : le repas de 20 h 35 avait bien été pris. Les positions demandées sont de nouveau celles des ressources seulement.

## Conséquences
- À coder ensuite : premier coup calculé (étape 3), si les points tombent sur les troncs.
- Choix G à M de Q-036 : avant « Récolter la zone » et la banque.

# T11, 01:52 : règles du serveur (ligne 11)

## Fait
- Fiche [11-regles-du-serveur.md](../../../technique/client-profond/11-regles-du-serveur.md) : temps en ligne, compteur de fautes, cadence, inactivité, signalements, sanctions, données publiques, règles de prudence.
- Deux phrases fausses du 06/12 corrigées dans `jeu-open-source/` (README et résumé technique).
- Aucun sous-agent. Aucun changement dans `src/`. Rien observé en jeu.

## À retenir
1. **Le studio a des seuils de temps en ligne pour repérer les robots** (quatre mesures, valeurs secrètes). Les sessions sont gardées 30 jours.
2. L'objectif « une nuit entière » est donc le plus exposé. Aucun réglage ne rend le bot sûr.
3. Compteur de fautes : 10 sur 60 s dans le dépôt. Il refuse l'action, il ne bannit pas.
4. Le serveur ne reçoit ni souris ni clavier : imiter la main d'un humain n'y change rien.
5. Après un arrêt du bot, le jeu reste en ligne jusqu'à 30 min : le quitter par le menu.

## Pas fait
- Le portail du support et le programme qui applique les points de modération ne sont pas dans le dépôt.
- Aucun moyen de passer sous les seuils n'est proposé : ce serait contourner un contrôle du studio.

## Pour la suite
- Ligne 12 : `entrees-et-camera.md` (06/12) dit aussi « seulement la catégorie de signalement » ; c'est juste pour le client, pas pour le studio.
- Ligne 13 : mettre le risque du temps en ligne **en tête** des choix de Julien, avant toute feuille de route vers la nuit entière. Revoir D-072 (sessions de 4 h), D-093 et D-095. Étudier le serveur local pour les essais longs.

## Questions pour Julien
1. Garder l'objectif « une nuit en forêt » sur le compte principal (recommandé : non) ?
2. Quel plafond de temps en ligne par jour, toi et le bot ensemble ?
3. Ramener les sessions de 4 h à 1 h au plus (recommandé : oui) ?
4. Couper le chat automatique pendant la récolte (recommandé : oui) ?
5. Étudier un serveur local pour les essais longs (recommandé : oui) ?

## Quota
Vers 01:57 : 79 % de la limite de 5 h (remise à zéro à 03:30 UTC), 44 % de la semaine.

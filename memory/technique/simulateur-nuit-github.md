# Simulateur de nuit sur GitHub

`.github/workflows/simulateur.yml` fait tourner le simulateur de nuit sans le PC, sous Linux : scénario « objectif » (8 h, Pine T4), relance comme le vrai bot, une touche Échap après 5 min d'écran bloqué.

| Série | Quand | Nuits | Rouge si |
|---|---|---|---|
| Petite | demande de fusion ou envoi sur `claude/cycle-complet` qui touche le moteur | 2 machines × 4 | une nuit s'arrête avant la fin, ou manque |
| Grande | à la main | 10 machines × 20 | des nuits manquent (panne du simulateur) |

- **Lancer la grande série** : poser l'étiquette « grande simulation » sur une demande de fusion qui touche le moteur (la retirer puis la remettre pour recommencer). Le bouton « Run workflow » de GitHub n'apparaîtra que lorsque ce fichier sera aussi sur `main`.
- **Lire le résultat** : page de l'essai, « Résumé des nuits » (nuits au bout, troncs, anomalies, arrêts avec leurs graines). Les rapports complets sont joints, gardés 14 jours. Une graine donnée rejoue la même nuit.
- **Les anomalies ne mettent pas en rouge** : certaines sont déjà connues (eau profonde, troncs au sol). Elles sont comptées dans le résumé ; à comparer d'un essai à l'autre.
- Tant que le simulateur n'est pas fusionné, il est pris sur la branche `claude/simulateur-nuit` à chaque essai ; une fois `src/BitcraftBot.Sim` présent dans le code, c'est lui qui sert, sans rien changer.
- Une nuit simulée réussie ne prouve rien en jeu.

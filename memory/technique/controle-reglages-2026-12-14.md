# Contrôle des réglages du jeu — étude du 2026-12-14

Demande de Julien : contrôler **tous** ses réglages à chaque début de partie. Étude en lecture seule (sous-agent Opus), à coder au chantier 4. Rien n'est codé.

## Où sont les réglages
- **Registre** (préférences du jeu, préfixe `EarlyAccess:`) : 125 réglages et 58 touches. Le bot les lit déjà par liste blanche (`GameSettingsCatalog`, `GameKeybindCatalog`), au lancement puis chaque minute.
- **Serveur** (lisible sans le registre) : `player_settings_state` (`fill_player_inventory`, `fill_deployable_inventory_first`), `player_prefs_state`, `action_bar_state`. Les deux premières ne sont pas lues aujourd'hui.

## Couverture actuelle
| | Existants | Lus | Contrôlés |
|---|---|---|---|
| Réglages | 125 | 125 | 1 (Retaliate) + 10 conseillés (journal seul) |
| Touches | 58 | 58 | 14 |
| Tables du serveur | 3 | 1 | 0 |

**Rien n'empêche une tâche de démarrer avec un mauvais réglage.**

## Défauts trouvés
1. **Les noms des valeurs du registre sont énumérés** (`GetValueNames`), alors que le projet interdit d'énumérer cette clé : un nom contient l'e-mail. Il reste en mémoire, il est filtré, jamais écrit. Les valeurs ne sont lues que pour la liste blanche. À corriger : lire par nom exact.
2. Une action de touche introuvable passe pour bonne.
3. Des touches illisibles sont prises pour les touches par défaut, donc pour bonnes.
4. Aucun contrôle de collision (deux actions sur la même touche).
5. Deux listes d'attendus en double, aucune bloquante.
6. L'option du chariot (serveur) n'est pas lue.

## Réglages à rendre bloquants
| Réglage | Attendu | Ce qui casse sinon |
|---|---|---|
| Langue | anglais | lecture des textes |
| Échelle de l'interface, résolution, mode d'affichage | 1 ; 1920×1080 ; sans bordure | repères du HUD en pixels, visée calculée |
| Thème, opacité de l'interface | sombre ; 1 | détection des fenêtres et du panneau de la cible |
| Mini-carte verrouillée | oui | direction lue sur la mini-carte |
| Adoucissement de la caméra | non | attente après W |
| Collision de la caméra | non (décidé par Julien le 14/12 : il la coupe ; elle valait 1 pendant l'essai réussi 5 sur 5) | recul de la caméra supposé fixe |
| Touches | Interact, Reset Camera, Map, Quick Eat, barre d'action 1 à 0, Quick Deploy (Maj + V), Quick Board (Maj + B) ; aucune autre action sur ces touches | le bot envoie ces touches |
| Retaliate when attacked | non | le personnage se bat au lieu de fuir |
| Auto pick-up ; Fill deployables first | oui ; oui | règle du chariot plein, butin au sol |

## Décisions de Julien (14/12)
- Collision de la caméra : coupée.
- Densité de l'herbe : 0 (niveau avertissement, pas bloquant).
- Une case de cargaison du chariot tient 250 troncs ; une case ne se complète qu'avec ce qu'elle contient déjà.
- « Fill deployables first » est cochée chez lui.

## Option du chariot
« Fill deployables first », panneau « Inventory Settings » de l'inventaire. Stockée sur le serveur (`player_settings_state.fill_deployable_inventory_first`). Cochée : le butin va au chariot à portée d'abord, au sac en dernier, le surplus tombe au sol. Si « Auto pick-up » est décoché, le sac ne reçoit rien.

## État chez Julien (journaux du 14/12)
Conforme : langue, échelle 1, 1920×1080, sans bordure, thème sombre, opacité 1, mini-carte verrouillée, adoucissement coupé, Retaliate coupé, touches bonnes. Écarts avec la note du 23/11 : collision de la caméra = 1, densité de l'herbe = 30, rayon de la mini-carte = 1250. Option du chariot : non lue.

## Plan (chantier 4)
1. Une seule règle pure : clé, attendu, niveau (bloquant, avertissement, information), raison. Corrige les défauts 2 à 5.
2. Registre lu par nom exact, sans énumération (défaut 1).
3. Lecture de `player_settings_state` sur le serveur.
4. Moteur : refus de démarrer une tâche si un réglage bloquant est faux ; arrêt propre s'il change en cours de tâche.
5. Overlay : une ligne « Réglages OK » ou « Réglage à corriger : … ». **Le bot ne modifie jamais un réglage** : il dit quoi corriger à la main.

## Non vérifié
- Le calcul du suffixe des noms dans le registre (nécessaire pour lire sans énumérer).
- Les réglages ajoutés par la mise à jour du jeu du 10/12 (absents du code publié le 04/12).
- `player_settings_state` lisible sur le serveur en ligne.

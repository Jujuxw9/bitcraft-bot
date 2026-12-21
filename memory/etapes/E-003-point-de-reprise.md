# E-003 — Point de reprise après une action

- **Version visée** : v0.5.9 (avec E-002), branche `claude/project-thread-sso23u`, pas sur `main`
- **État** : codée, relue (GO), 991 tests verts, sur la branche ; **essai en jeu et go de Julien à faire avant la fusion**. Demandée par Julien le 18/12 (« le point de reprise après qu'il fait une action, oui ») ; plan du week-end du 19/12 (tâche 5). Fiche validée par relecture interne ; **go de Julien nécessaire avant la fusion**.

## Le problème
Aujourd'hui, après un arrêt (F8, garde, erreur, plantage du bot, relance du PC), F3 repart de zéro : compteurs à 0, liste noire vide, cargaison apprise oubliée, et l'arbre entamé (un T4 de 75 min !) peut être abandonné pour un autre plus proche.

## Ce que fait le bot
1. **Sauvegarde après chaque action terminée** : début d'une coupe (arbre visé), arbre abattu et compté (compteur et arbre vidé dans la même écriture), arbre mis en liste noire ; **et toutes les 5 min pendant une longue coupe** (un T4 de 75 min garde un point frais pour la limite des 2 h). Le point contient : tâche et palier, heure, compteurs, liste noire (avec ses fins), cargaisons apprises du chariot, chariot (identité, position), arbre en cours (identité, nom, position) ou aucun.
2. **Fichier** `point-de-reprise.json` à côté du bot (comme les réglages). Écriture sûre (fichier temporaire puis remplacement) : un plantage pendant l'écriture laisse l'ancien point intact. Aucune donnée privée (ni jeton, ni e-mail).
3. **Reprise au F3** (jamais seule : la relance automatique du jeu et du bot reste le chantier 8) : le point est repris seulement si **tout est revérifié sur le serveur** :
   - point de moins de 2 h ;
   - même palier ;
   - chariot sorti, le même (les identités du serveur ne sont jamais réutilisées, vérifié dans `references/BitCraftPublic`), à 3 cases au plus de sa place sauvegardée (le chariot rangé puis ressorti garde son identité : la place est indispensable) ;
   - personnage connu, à 15 cases au plus du chariot (pas après une mort ou une téléportation).
   Sinon : départ normal, raison au journal (« chariot déplacé de 12 cases »…). Le point écarté **n'est pas effacé** : un F3 sur le mauvais palier ne le perd pas ; la nouvelle tâche le remplace à sa première sauvegarde. Fichier illisible : effacé.
4. **Ce qui est repris** : compteurs (l'overlay et le rapport d'essai continuent « 7 coupés » ; un compteur « reprises du point » s'ajoute), liste noire non expirée, cargaisons apprises, puis **l'arbre en cours d'abord** :
   - coupe toujours en cours sur lui (le joueur ou la reprise l'a relancée) → suivie, pas de nouveau coup ;
   - arbre vivant (points > 0) → c'est lui qui est frappé en premier (pas un voisin plus proche) ; **si l'endurance n'est pas pleine** (point repris en plein repos), le bot attend 3 min au plus que la reprise relance la coupe seule ou que l'endurance soit pleine, sans coup ni liste noire ;
   - arbre disparu alors que le personnage est près de lui → abattu pendant l'arrêt : **pas compté** (on ne sait pas où est allé le bois), noté au journal ;
   - arbre hors de la zone lue → ignoré, choix normal.
5. **Fin normale** (chariot plein, plus d'arbre) → point effacé. Arrêt (F8), échec, arrêt de sécurité, erreur, plantage → point gardé pour la reprise.
6. Au démarrage du bot, une ligne au journal dit si un point existe (« point de reprise de 14:32, T4, 3 arbres : F3 le reprend »).

## Ce qui ne change pas
- Repas, reprise après l'endurance, dépôt : pas d'état de tâche à sauver aujourd'hui (le repas est géré par la fenêtre, le dépôt n'existe pas encore). Le format du point prévoit d'autres tâches (champ « tâche »).
- Rien n'est envoyé au serveur ; aucune action sans F3.

## Risques et garde-fous
| Risque | Garde-fou |
|---|---|
| Reprendre une situation qui a changé | Tout revérifié sur le serveur, sinon départ normal |
| Arbre compté deux fois | Compteur sauvé seulement après le comptage ; arbre disparu pendant l'arrêt pas compté. Plantage entre la chute et la sauvegarde : un arbre oublié (accepté) |
| Fichier abîmé ou d'une autre version | Lu en sécurité : illisible = ignoré, effacé, départ normal |
| Erreur d'écriture | Jamais fatale : notée au journal, la tâche continue |

## Lots
- Lot 1 : `TaskCheckpoint` (format) + `CheckpointRule` (revérification, règle pure) + `ICheckpointStore`.
- Lot 2 : `HarvestWoodLoop` : sauvegardes et reprise ; `TaskRunner` : effacement à la fin normale.
- Lot 3 : fichier JSON côté fenêtre, ligne au démarrage.
- Tests : arrêt au milieu d'une chaîne puis reprise (compteurs, liste noire, même arbre), chariot déplacé, point trop vieux, autre palier, arbre abattu pendant l'arrêt, fichier abîmé, fin normale qui efface.

## Essai en jeu à faire (Julien, ~10 min)
1. F3 sur des Young T4 ; après le premier arbre abattu, F8 au milieu du second.
2. F3 : attendu au journal « Reprise du point de … : 1 arbre coupé », le compteur reste à 1, le bot reprend **le même arbre**.
3. Bouger le chariot de 5 cases, F8, F3 : attendu « point de reprise écarté : chariot déplacé », départ normal.

## Relecture de la fiche
- Relecture critique (sous-agent Opus, 19/12) : GO sous réserve, 3 moyens et 4 faibles, tous pris en compte : point rafraîchi pendant une longue coupe, attente du repos d'endurance avant de frapper l'arbre repris, compteurs repris dans l'overlay et le rapport, personnage loin du chariot refusé, point écarté pas effacé, heures avec leur fuseau, format versionné. Écarté : refuser un chariot tiré (la récolte se fait aussi chariot tiré).

## Relecture croisée (19/12)
- Les échecs de suite sont maintenant sauvés et repris : « 3 échecs de suite → arrêt » tient malgré un arrêt et un F3 (indispensable pour la relance automatique de nuit). Sauvegarde aussi après un voisin mis en liste noire.

## Relecture du code
- Relecture indépendante (sous-agent Opus, 19/12) : GO sous réserve, 2 moyens et 5 faibles, corrigés : attente du repos portée à 3 min (jamais de coup pendant un repos), point effacé à la fin normale seulement par la tâche qui l'a repris ou sauvé (un F3 sur un autre palier ne le perd plus), listes vides du fichier tolérées, endurance inconnue = pas d'attente, fichier temporaire nettoyé ; tests ajoutés (sauvegarde toutes les 5 min, erreur d'écriture jamais fatale, autre palier puis reprise).
- 991 tests verts, 0 avertissement. **Pas encore essayé en jeu.**

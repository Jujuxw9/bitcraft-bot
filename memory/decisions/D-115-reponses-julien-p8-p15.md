# D-115 — Réponses de Julien au bilan du 07/12, P8 branché, P15 fait (v0.4.59)

- **Statut** : Validée
- **Date** : 2026-12-07
- **Validée par** : Julien (message du 07/12 au soir, après le bilan des tâches planifiées)

## Réponses de Julien aux 11 questions du bilan
1. Arbre voisin du même palier visé par M : accepté, **mais noté « pas l'arbre prévu »** (journal + bulle). Fait.
2. M ne vise rien : bulle seule. Déjà ainsi.
3. 25 min sans action : alerte seule, **pas de pas automatique** (trop proche de l'anti-inactivité). Déjà ainsi.
4. Arbre lointain à petite tache : refusé. Déjà ainsi.
5. Déplacé par le serveur hors mort : arrêt par prudence. Déjà ainsi.
6. Téléportation quand le bot ne fait rien : **plus d'alerte ni d'arrêt** (journal seulement). Fait.
7. Reprise après l'endurance : **attendre 95 %**. Toujours raisonner **en pourcentage** : l'armure change l'endurance et la vie maximales. Déjà ainsi : le maximum est relu sur le serveur (`character_stats_state`) à chaque fois.
8. Carte du bot : relief souhaité, mais **propre et très lisible**. À faire (chantier à part).
9. Julien **utilise le thème sombre** du jeu.
10. P8 : brancher. Fait.
11. P15 : morceaux de carte entiers. Fait.

## Décision
- **P8 branché** : `resource_desc` et `tool_desc` demandés une fois par connexion (ajoutés aux requêtes de suivi jusqu'à leur réception, puis retirés). Retirés **en premier** si le serveur refuse un abonnement. Comparaison avec BitCraft_GameData écrite une fois dans le journal (catégorie « Données du jeu »). **Le bot décide toujours avec les données communautaires** : on passera au serveur quand le journal d'un essai aura montré les écarts.
- **P15 fait** : ressources, positions et santé demandées par morceau de carte entier, texte identique au jeu (`SubscriptionQueries.GetRegionSubscriptionForChunk`). Le bot reçoit un peu plus de ressources (morceaux entiers), triées par distance.
- Arbre voisin : ligne « Pas l'arbre prévu : … au lieu de … » et bulle.
- Téléportation : `BotWorking` (trajet, premier coup ou récolte suivie) ; sinon simple ligne de journal.

## À vérifier à l'essai
- « Abonnement accepté » sans « Nouvel essai sans les données du jeu ».
- Lignes « Données du jeu » : nombre d'écarts.
- Taille des abonnements (Ko) un peu plus grande qu'avant (morceaux entiers).

## Demandes notées pour la suite (Julien, 07/12)
- **Chariot et radeau** : toujours savoir s'ils sont sortis ou rangés.
- **Mode observation** : une option qui, quand Julien joue, enregistre souris, clics, touches et ce qui se passe à l'écran, pour **comprendre** sa façon de jouer (pas pour la rejouer).
- **Carte avec relief**, propre et lisible.
- Couleurs des paliers : Julien ne sait pas, à proposer.

## Conséquences
- Fichiers : `ServerReader` (`ServerDesc`, `TakeServerDesc`, refus), `Queries.Resources`, `App/MainWindow.ServerDesc.cs`, `MainWindow.Events.cs`, `MainWindow.FirstHit.cs`.
- Tests : `V0459Tests` ; `H1ServerTests`, `H2MapTests` mis à jour. 1010/1010.

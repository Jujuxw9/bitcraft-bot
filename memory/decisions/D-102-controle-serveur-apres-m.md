# D-102 — Premier coup : contrôle par le serveur après M (P2)

- **Statut** : Validée (fenêtre de 500 ms remplacée par 1,5 s : D-103)
- **Date** : 2026-12-07
- **Validée par** : Julien (propositions de l'analyse du jeu validées le 06/12, plan du 07/12, ligne 1)
- **Liens** : Q-034, D-097, D-039, [impact-sur-le-bot.md](../technique/jeu-open-source/impact-sur-le-bot.md) (P2), [ciblage-et-recolte-suite.md](../technique/jeu-open-source/ciblage-et-recolte-suite.md) §8, `taches-planifiees/2026-12-07/plan.md`

## Contexte
M (Interact) agit sur l'objet survolé. Sur le chariot du joueur, l'action par défaut est « Monter ». Le jeu envoie `target_update` à chaque Interact sur une entité : `target_state` du personnage dit donc ce que M a visé. `mounting_state` dit si le personnage est monté. Les deux tables sont publiques (code du serveur).

## Décision
1. Le bot lit `mounting_state` du personnage (lecture seule, filtrée sur son entité). Nouvelle table : retirée **en premier** si le serveur refuse l'abonnement.
2. Avant le premier coup : personnage déjà monté = aucun geste, alerte, arrêt du bot.
3. Après M, pendant **500 ms** (lectures toutes les 100 ms), le bot compare la cible du serveur à celle d'avant M :
   - cible = l'arbre visé : on continue (la récolte confirme ensuite, comme avant) ;
   - nouvelle cible = arbre voisin du même palier : accepté comme avant (v0.4.40) ;
   - nouvelle cible = autre chose (fougère, chariot…) : journal, bulle, **arrêt du bot** ;
   - cible inchangée ou aucune après 500 ms, sans récolte ni marche lancée : abandon propre (bulle « clique toi-même »), **pas de second essai** (D-097).
4. Personnage monté à tout moment de l'attente : alerte, bulle, arrêt du bot. **Le bot n'appuie jamais sur Maj + B** : Julien descend lui-même.
5. Table refusée : la cible n'est plus contrôlée (comportement d'avant, ligne au journal) ; l'état « monté » refusé est simplement ignoré.

## Alternatives écartées
- Descendre seul du chariot (Maj + B) : refusé par le plan (Julien descend lui-même).
- Abandonner aussi pour un arbre voisin du même palier : le choix de Julien du 29/11 (accepté) est gardé ; question posée dans le résumé T01.

## Conséquences
- v0.4.46. Code : `Server/World/InteractCheck.cs` (règle pure), `MainWindow.FirstHit.cs`, `Queries.FollowPlayer(withMounting)`, `PlayerSnapshot.MountedOn`, `ServerReader.TargetReadable / MountingReadable`. Tests : `V0446Tests`.
- À essayer en jeu : un premier coup normal (aucune différence attendue), puis M près du chariot.

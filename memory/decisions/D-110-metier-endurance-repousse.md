# D-110 — Niveau de métier, reprise après l'endurance, repousse sur place (P6, P10, P14)

- **Statut** : Validée
- **Date** : 2026-12-07
- **Validée par** : Julien (propositions validées le 06/12, plan du 07/12), ligne 9
- **Liens** : D-082, D-098, Q-034, `technique/jeu-open-source/impact-sur-le-bot.md`, `taches-planifiees/2026-12-07/T09-11h00-metier-endurance-repousse.md`

## Contexte
Règle du serveur (`extract.rs`) : pour récolter, il faut l'outil du bon niveau **et** le niveau du métier (Foresterie 20 pour T2, 30 pour T3, 40 pour T4, 50 pour T5), et, depuis le 04/12, les bonus exigés par la recette (`required_buffs`). La reprise après manque d'endurance (D-082) relançait à 95 % sans regarder le coût d'un coup. Les chênes et hêtres T1 repoussent au même endroit après 600 s (`scheduled_respawn_time`) : le bot les oubliait.

## Décision
1. **P6** : le filtre de la ceinture (carte, tâches, visée) exige aussi le niveau du métier lu sur le serveur (`experience_state`) et les bonus exigés actifs. Métiers ou bonus pas encore lus : pas de filtre (comme avant). Métier absent de la liste du serveur = niveau 1.
2. **P10** : la reprise attend 95 % de l'endurance **et** de quoi faire 5 coups (coût lu dans la recette), plafonné au maximum. Santé de l'arbre relue juste avant la relance (épuisé = pas de relance).
3. **P14** : un arbre abattu qui repousse sur place reste dessiné sur la carte (pâle), survol « abattue, revient vers HH:MM ». Oublié dès qu'un arbre du même type réapparaît à moins de 2 cases, ou 15 min après l'heure prévue. Jamais proposé comme cible. Pas gardé sur le disque.

## Alternatives écartées
- Relancer plus tôt que 95 % dès que 5 coups sont possibles : plus de relances courtes, écarté par prudence.

## Conséquences
- v0.4.54. `HarvestReach` (`WithPlayer`, `PlayerAllows`, `MaxTier` avec le métier), `GameDataStore` (`RespawnSeconds`, `RequiredBuffs`), `HarvestResume.ResumeStamina`, `ResourceMemory.Regrowing`. Tests : `V0454Tests` (11).
- `required_buffs` est absent des données communautaires actuelles : sans effet tant qu'elles ne l'ont pas (P8, ligne 15, lira les données du serveur).
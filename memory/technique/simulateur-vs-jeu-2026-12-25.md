# Simulateur comparé au vrai jeu (25/12)

Règles qui pèsent sur une nuit de bois, comparées aux preuves déjà réunies (code et données du jeu 1.1 lus dans les fiches
`client-profond/` et `jeu-open-source/`, journaux du bot, captures de Julien, BitJita). « Supposée » = aucune preuve : rien n'a été deviné.
La hache qui casse et les loups ont été traités par d'autres fils.

| Règle | Simulateur avant | Jeu | Preuve | Écart |
|---|---|---|---|---|
| Fin de l'endurance pendant la coupe | repos, puis la coupe **reprend toute seule** | la chaîne s'arrête (« Not enough stamina! »), rien ne reprend seul ; la « Reprise des récoltes » de la fenêtre (allumée d'office) refrappe à 95 % | `extract.rs`, jeu-open-source/ciblage-et-recolte.md point 7 ; `HarvestResume.ResumeStamina` | **CORRIGÉ** : arrêt, puis reprise de la fenêtre jouée (1 s après 95 %), ratée parfois (chance inventée : 5 % réaliste, 15 % dur) |
| Endurance par coup (T4) | 0,444 % de la barre (225 coups) | 1,16 sur 275 (barre de Julien) = 0,422 % (237 coups) | client-profond/06 §2.4 (journaux 07/12) | **CORRIGÉ** (pierre/cueillette T2 : 0,89 / 275) |
| Remontée de l'endurance | pleine en 35 s, tout de suite | 3 s sans dépense, puis 7,25/s avec le bonus du repas : ≈ 41 s | `player_regen_agent.rs`, client-profond/06 §2.4 | **CORRIGÉ** (3 s + 38 s) |
| Vitesse à pied | 2 cases du HUD/s | 18 unités/s, case = 17,32 unités (E-O) : 1,04 case/s | `Parameters_Params.asset`, client-profond/05 §2.4 | **CORRIGÉ** (presque 2 fois trop vite) |
| Vitesse avec le chariot | 1,67 case/s | 15 unités/s : 0,87 case/s | `DeployableEntity.cs`, client-profond/05 §2.4 | **CORRIGÉ** |
| Sprint | × 1,5 sans limite | + 40 % pendant 15 s, 50 d'endurance, recharge 120 s | `AbilityCustom_Sprint` | **CORRIGÉ** le facteur (1,4) ; durée et coût pas joués |
| Famine (faim à 0) | 0,05 vie/s | 1 vie/s (vie 100 sans armure) | `starving_agent.rs`, `starvingDamage` 1 | **CORRIGÉ** (20 fois trop lent) |
| Repousse : lieu | toujours sur place | ailleurs dans le morceau 32 × 32 cases (20 cases au hasard, puis l'ancienne place), nouvelle entité | `respawn_resource_in_chunk.rs`, client-profond/10 §2.5 | **CORRIGÉ** ; règles de la case : sol sec et pas sur un autre arbre prouvés ; colonie (12 cases), biome (forêts du monde simulé), empreinte d'une case : **supposés** |
| Repousse : délai | mûr 3 h, jeune 30 min | 10 800 s et 1 800 s | `resource_desc`, client-profond/10 §2.5, BitJita | aucun |
| Troncs par arbre | 0,00777 par point de dégât (≈ 621 pour un mûr) | idem | `probabilistic_item_stack.rs`, BitJita /api/resources | aucun |
| Rythme de coupe | 31 points toutes les 1,6 s (1 160/min) | mesuré 1 150/min (T4, 19/12) ; formule : hache + Foresterie | essai du 19/12, client-profond/06 §2.2-2.3 | aucun (mesuré) |
| Faim | − 1/min | − 1/min | `SatiationRegenRate`, journaux 100 → 40 en 60 min | aucun |
| Repas | + 30 de faim, seulement faim ≤ 70 | + 25 à + 75 selon le plat ; la fenêtre remange à la fin du bonus « Food Regen » (15 à 60 min) | food_desc, nourriture-nuit (PR 94) | **pas corrigé** : le simulateur mange environ 2 fois moins ; sans effet tant que le sac tient 8 h (refus au F3) |
| Chariot | 2 × 250 troncs, 4 cases d'objets | idem | captures de Julien | aucun |
| Chèvre | 2 × 100, 0 case d'objets | Goat (I) 2 × 100, (II à IV) 2 × 250 | données du jeu (gestes-vehicules.md) | **supposé** : laquelle a Julien ? |
| Stash | 64 cases d'objets, 16 de cargo | idem | BitJita /api/buildings | aucun |
| Mort | à terre 15 s, « Get Up » : 10 de vie, endurance 1, ventre plein, 30 s de protection ; descend du véhicule | idem ; en plus « Concussed » (−2,5 % de vie, endurance et marche 30 min, pire ensuite) | `player_death.rs`, `player_respawn.rs`, client-profond/09 §2.10-2.11 | Concussed **pas joué** (faible) |
| Remontée de la vie | 0,25/s hors combat | 0,25/s, 3 s après le dernier coup | `player_regen_agent.rs` | les 3 s pas jouées (faible) |
| Routes, détours du chemin | non | + 35 % sur route ; trajets mesurés 30 % plus longs que la ligne droite | client-profond/05 | **pas joués** (routes autour de Riverwood : supposées) |
| « Chariot laissé loin » (panne inventée) | bloquée seulement pendant une coupe | — | graine 74016 « toutes » dur : saut de 22 cases 1 s avant le premier coup | **CORRIGÉ** : bloquée aussi à 3 cases ou moins d'un arbre |

## Effet (12 nuits, mêmes graines, `--sans-aide --echap`)

- Réaliste 73001-73012 : médiane 3 125 → 2 967 troncs, 12/12 au bout, 0 anomalie.
- Dur 74001-74012 : médiane 3 036 → 2 491, 12/12 au bout, 1 mort (ennemi, profil dur).
- Presque toute la baisse vient de la fin de l'endurance. Sans la reprise de la fenêtre (le jeu seul), réaliste tombait à 2 494.
- Le rapport donne maintenant, par nuit, les arrêts d'endurance, les reprises ratées, le temps moyen jusqu'au coup suivant et les repousses ailleurs ou perdues.

## Défaut du bot révélé

Une reprise ratée coûte en moyenne **3 à 6 min** : le moteur attend 45 s endurance pleine (CutStallWatch), puis refait un premier coup
complet, qui peut rater lui aussi. Exemples : dur 74006 (4 reprises ratées, 94 s en moyenne par arrêt au lieu de ≈ 42 s), réaliste 73004
(3 ratées, 52 s). Piste : relancer dès que la fenêtre dit que sa reprise a raté, sans attendre 45 s.

## Relecture (agent neuf, 25/12)
Valeurs justes. Corrigé après relecture : test de la repousse en retard (repousse sur place gardée pour lui) ; limite du tour d'essai
passée à 1 h 30 (marche plus lente) ; coup refusé sans l'endurance d'un coup entier ; un repas annule la reprise de la fenêtre.
Restent : vitesse égale dans tous les sens (du nord au sud le jeu va 15 % plus vite) ; la panne « chariot laissé loin » devient rare
(bloquée à 3 cases d'un arbre) ; `ResumeAfterRest` ajoute 3 s au repos d'avant.

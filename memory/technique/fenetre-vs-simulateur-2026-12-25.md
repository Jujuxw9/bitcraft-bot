# Fenêtre du bot contre simulateur (25/12)

Question : pendant une nuit, qu'est-ce que la fenêtre (projet App) fait, refuse, retarde ou câble autrement que le simulateur ?
Chaque écart = une nuit simulée réussie ne prouve rien sur ce point. Comparaison faite dans le code (cycle-complet 7667a015).

## Corrigés dans le simulateur (branche claude/fenetre-vs-simulateur)

| Écart | Avant | Maintenant | Preuve |
|---|---|---|---|
| Cases de coupe de l'onglet Nuit | la fenêtre passe `ZoneSettings.Cells` au cycle ; AUCUNE nuit simulée ne les avait (toujours le choix automatique) | `--cases` (et `SimConfig.CutCells`) : cases proposées comme l'onglet (`CutArea.CartReachable` + `CutArea.Propose`), gardées pour les relances | 20 nuits (réaliste 73001-73010, dur 74001-74010) : toutes au bout, 0 objet perdu, 0 anomalie, comme sans cases ; 73010 : 856 troncs (4 cases proposées, monde en pente) contre 1 615 sans |
| Point de reprise | la fenêtre l'écrit en JSON (`CheckpointFile`) ; le simulateur relisait l'objet lui-même | les deux passent par `CheckpointJson` (Engine) | test `LePointDeReprisePasseParLeMemeJsonQueLaFenetre` |

## Restent (décrits, pas corrigés)

| Risque premier essai | Écart |
|---|---|
| Moyen | Arrêts « bloquants » de la fenêtre (`_actions.Halt` sans HaltKind) : M sans récolte (cible illisible ou marche sans récolte), M a lancé autre chose, replacement qui lance autre chose, position qui saute après Get Up. `CycleRestart.Classify` les rend DÉFINITIFS (BlockHalt) ; le simulateur ne les produit jamais. |
| Moyen | Touche 0 (chèvre) refusée par la fenêtre si la page de la barre n'est pas lue ou si la case 0 n'est pas la chèvre (`GoatSlotRefusal`) ; dans le simulateur, la touche 0 marche toujours. |
| Moyen | La grande série (réaliste, dur) joue le dépôt RÉSUMÉ (`DepositCoreAsync`) ; la vraie `DepositProcedure` seulement dans la famille « depot » (`DepositWindows`). |
| Faible | Repas : la fenêtre refuse si repas auto éteint, potion avant la nourriture, 2 échecs (pause), sac pas lu ; simulateur : toujours permis. Avertissement seulement au F3. |
| Faible | Réglages lus au F3 (objectif d'arbres, heure de fin) : le cycle les applique, le simulateur jamais ; remis par les réglages recommandés. |
| Faible | Contrôle avant départ (nourriture 8 h, chariot, hache) : pas joué par le simulateur ; Julien est là au F3. Une relance ne bloque pas (Relaunch). |
| Aucun | Fuite pendant la récolte : la fenêtre ne fuit pas pendant le cycle (`WalkRule.WindowFlees`), comme le simulateur. Déconnexion par le menu : pas codée des deux côtés. Relance après panne : mêmes règles (`CycleRestart`, `ReaderReconnect`). |

## Suite (25/12, après la PR 123) : les trois écarts moyens joués par le simulateur

Fréquences : journal du 23/12 (`visee-journal-21-03-04.txt`) = 2 M, 2 récoltes confirmées, aucun arrêt bloquant ; une seule ligne
« page de la barre d'action pas lue » (au démarrage). Rien d'assez sûr : les deux pannes sont ÉTEINTES d'office.

| Écart | Dans le simulateur | Mesure (réaliste 73001-010, sans aide) |
|---|---|---|
| Premier coup « bloquant » | `FirstHitBlockChance` / `--premier-coup-bloquant P` (par M envoyé) ; arrêt définitif comme la fenêtre (BlockHalt) | 1 % par M : 2 nuits sur 10 arrêtées ; 5 % : 5 sur 10 |
| Touche 0 refusée | `GoatKeyRefusedChance` / `--touche-0-refusee P` (refus durable) | 10 % et 50 % : 10/10 au bout, la coupe continue sans la chèvre |
| Vrai dépôt dans la grande série | `DepositWindows = true` dans réaliste, dur et la nuit de base des tests corsés (sans panne de fenêtre inventée) ; `--depot-resume` pour l'ancien | réaliste 10/10 et dur 10/10 au bout, 0 perdu, comme avant ; médianes proches |

Recommandation (à trancher par Julien) : pendant le cycle, faire de « M sans récolte » un simple échec (arbre écarté, comme le M
inoffensif du 23/12) et garder l'arrêt seulement quand M a lancé autre chose ou fait prendre / lâcher le chariot.

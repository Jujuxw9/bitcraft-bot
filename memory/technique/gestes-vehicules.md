# Gestes du chariot et de la chèvre : règles exactes du jeu

Relevé le 22/12/2026 dans `references/BitCraftPublic` (client et serveur officiels) et dans les données en ligne (BitJita, `parameters` et `deployables`). « Case » = petite case du serveur ; 3 petites cases = 1 case de l'écran. **Rien n'a été revu en jeu depuis la correction.**

## Ce qui a cassé l'essai du 22/12 (v0.5.20)
Maj + B prend le véhicule à soi **le plus proche**, pas le chariot. La chèvre était sous le personnage : le premier appui l'a montée, le deuxième en est descendu.

## Véhicules
| | Places | Cargaison | Suit |
|---|---|---|---|
| Cart (I), modèle 1 | 1 | 4 cases d'objets + 2 × 250 troncs | jamais |
| Goat (I), modèle 1125730891 | 1 (se monte) | **0 case d'objets**, 2 × 100 troncs | si « Auto-Follow » est allumé |
| Goat (II à IV) | 1 | 2 × 250 troncs | idem |

## Règles
- **Maj + B** (`Player.cs`, QuickBoardDeployable). Monté : descend toujours. Sinon : le véhicule à soi le plus proche avec une place, à 5 cases au plus en distance hexagonale, `max(|dz|, |dx| + |dz| / 2)` ; le personnage y marche seul. Rien si la grande carte est ouverte.
- **Monter, côté serveur** (`deployable_mount.rs`). Refus : à terre, déjà monté, plus de 3 cases, véhicule en eau profonde. Une action en cours, un sac plein ou un combat ne font pas refuser. Preuve : `mounting_state`.
- **Lâcher** (`deployable_dismount.rs`). Refus : sortie à plus de 5 cases, encombrée, ou dénivelé de plus de 5.
- **Maj + V** (QuickDeployDeployable) : seulement le véhicule **par défaut** du coffre (`player_prefs_state`). Déjà sorti et à 10 cases au plus : elle le **range**.
- **Sortir** (`deployable_deploy.rs`). Refus : monté, déjà sorti, un autre du même type sorti, eau, case encombrée, intérieur interdit.
- **Touche 0** : sort ou range le véhicule de la case. À plus de 100 cases : fenêtre « Recover ».
- **Ranger** (`deployable_store.rs`) : propriétaire, à 2 cases au plus (le client y marche). **Chargé : le jeu demande confirmation et tout tombe au sol.**
- **Suivre** : éteint à la création du véhicule (`vault_state.rs`). La chèvre repart à plus de 3 cases du personnage et s'arrête à 2 (valeurs par défaut du client, à vérifier en jeu).
- **Butin** : va dans les véhicules à 15 cases au plus de la ressource (`extract.rs`), véhicules d'abord si le réglage est allumé.

## Ce que fait le bot
1. Il n'appuie sur Maj + B que si le chariot est à 4,5 cases au plus et le plus proche de ses véhicules (marge 0,5). Un véhicule sorti sans position lue : pas de touche.
   Tout est revérifié **juste avant la touche** : le geste a pu attendre une minute, et Maj + B ou 0 font l'inverse selon l'état.
2. Monté sur la chèvre : il descend d'abord. Descente pas prouvée : arrêt.
3. **La chèvre reste rangée par défaut** (option « Sortir la chèvre » éteinte, [Q-048](../questions-ouvertes/Q-048-sortir-la-chevre.md)). Sortie, prouvée vide (toutes ses cases lues) et à 10 petites cases au plus : il la range. Plus loin : il l'attend 20 s si elle suit, sinon il la laisse et prévient. Sortie sans position lue : pas de Maj + B. Sortie et chargée : il prévient et n'y touche pas ; si en plus « Auto-Follow » est éteint, il refuse de partir, pour ne pas abandonner ses troncs.
4. Option allumée : si « Auto-Follow » est éteint, la chèvre ne sort pas (vide et déjà sortie, elle est rangée) et le journal dit où l'allumer. Sinon, chèvre vide, il prend et lâche le chariot une fois ; si elle gêne, elle est rangée pour la session. Une chèvre **chargée** qui gêne reste sans solution au clavier.
5. Maj + V n'est pas envoyée si le véhicule par défaut lu n'est pas le chariot.
6. Journal, ligne « Déployables » : « suit » ou « « suivre » éteint ».

## Pour Julien
- Chariot par défaut : dans le coffre (Vault), choisir le chariot comme véhicule par défaut.
- Faire suivre la chèvre : chèvre sortie, menu de la chèvre, « Enable Auto-Follow ».

## Simulateur
Essayé le 22/12 avec la demande 50 (Maj + B et butin comme le jeu), plus une chèvre qui suit à 2 ou 3 **petites** cases (la demande 50 attend 3 cases de l'écran : trop loin). Scénario « essai », graines 4001 à 4020, avec Échap :

| Départ | Nuits finies | Médiane (troncs) |
|---|---|---|
| Option éteinte, chèvre sortie et vide, elle suit | 20 / 20 | 3165 |
| Option éteinte, chèvre sortie et vide, « suivre » éteint | 20 / 20 | 3165 |
| Option allumée, elle suit | 20 / 20 | 3164 |
| Option allumée, « suivre » éteint | 20 / 20 | 3165 |

La chèvre n'apporte presque rien sur une nuit : le temps passe à couper, pas à marcher. `--chevre` allume l'option du bot.

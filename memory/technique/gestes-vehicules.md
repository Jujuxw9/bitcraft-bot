# Gestes du chariot et de la chèvre : règles exactes du jeu

Relevé le 22/12/2026 dans `references/BitCraftPublic` (client et serveur officiels) et dans les données en ligne (BitJita, `parameters` et `deployables`). « Case » = petite case du serveur ; 3 petites cases = 1 case de l'écran. **Rien n'a été revu en jeu depuis la correction.**

## Ce qui a cassé l'essai du 22/12 (v0.5.20)
Maj + B prend le véhicule à soi **le plus proche**, pas le chariot. La chèvre était sous le personnage : le premier appui l'a montée, le deuxième en est descendu.

## Ce qui a cassé l'essai du 27/12 à 0h05 (v0.5.33)
Départ en 43 s, sans la chèvre. Les deux véhicules sortent sur la case du personnage. Le pas pour s'écarter de la chèvre n'a pas bougé le personnage (0,00 case) et son échec n'était pas regardé : chariot sorti sur la chèvre, rangé, **même pas** raté, ressorti au même endroit, puis chèvre rangée. Les états lus étaient justes. Pourquoi le clic n'a rien fait : pas prouvé.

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
3. **La chèvre est toujours sortie et suit** ([D-139](../decisions/D-139-chevre-toujours-sortie.md), option « Sortir la chèvre » allumée). Alors **le chariot reste tiré pendant toute la coupe** : le jeu permet de récolter ainsi (`allowDriverExtract` du Cart (I), `extract.rs`). Il n'est lâché qu'au stash, donc aucun Maj + B chèvre chargée à côté.
   - **Départ, ordre fixe (27/12)** : 0 sort la chèvre ; le personnage s'écarte d'elle (4 directions, prouvé par les positions du serveur) ; Maj + V sort le chariot à ses pieds ; Maj + B le prend. Aucun pas possible : la chèvre vide est rangée AVANT de sortir le chariot, et ressort une demi-heure après.
   - Après un dépôt (tout est vide), chèvre plus proche que le chariot : le bot marche d'abord à côté du chariot (aucune touche). Pas suffi : il s'écarte de la chèvre, puis Maj + V le range, Maj + V le ressort à ses pieds, Maj + B le prend. La chèvre s'arrête à 2 cases : le chariot est le plus proche.
   - La chèvre sort avant de prendre le chariot (le serveur refuse quand on est monté) chariot vide **ou déjà chargé** (24/12). Chargé, jamais de Maj + V : le bot prend le chariot, le lâche, sort la chèvre, s'écarte de 7,5 petites cases et revient à la place même où il est descendu (1,1 petite case du chariot à l'essai du 24/12) ; la chèvre s'arrête à 2, il reprend le chariot. Raté : chèvre vide rangée, départ sans elle ; 2 essais par demi-heure au plus. Chariot plein : elle sort après le dépôt. Jamais vu en jeu.
   - Fuite : chariot lâché s'il pourra être repris (lui ou la chèvre vide), sinon gardé, plus lent. Après une mort (le jeu fait descendre), il est repris aux pieds du personnage avant de bouger.
   - Chèvre vide qui gêne, chariot chargé : elle est rangée et ressort après le dépôt.
   - « Plein » = chariot **et** chèvre pleins (`CartRule.Together`), tant qu'elle suit à portée du butin. Le jeu remplit d'abord le véhicule le plus proche de l'arbre.
   - Maj + V envoyée sans preuve du serveur en 12 s : plus aucune touche dans cet essai (le suivant relit tout). Déjà sorti : Maj + V n'est pas envoyée.
   - **Reste sans solution sûre** : chariot et chèvre chargés, chariot lâché **loin** du personnage (lâché à la main, ou prise du chariot ratée au départ de la coupe). Le bot s'éloigne et revient, 4 fois ; sinon il le dit et réessaie plus tard. Avant de lancer le bot : ne pas laisser les deux chargés, chariot lâché.
   - **Limite** : dans la fenêtre, une mort pose un arrêt de sécurité (`MainWindow.Events.cs`), donc « Get Up » et la reprise du chariot ne partiraient pas. Vu dans le code, pas essayé ; le simulateur ne le montre pas.
4. « Auto-Follow » éteint : la chèvre ne sort pas, le journal dit où l'allumer, et le bot fait comme option éteinte : chariot lâché près des arbres, chèvre vide rangée. Chargée et sans suivre : il refuse de partir, pour ne pas abandonner ses troncs. Sortie sans position lue : pas de Maj + B.
5. Maj + V n'est pas envoyée si le véhicule par défaut lu n'est pas le chariot.
6. Journal, ligne « Déployables » : « suit » ou « « suivre » éteint ».

## Pour Julien
- Chariot par défaut : dans le coffre (Vault), choisir le chariot comme véhicule par défaut.
- Faire suivre la chèvre : chèvre sortie, menu de la chèvre, « Enable Auto-Follow ». Une seule fois : le réglage reste, même rangée (`deployable_collectible_state`).

## À vérifier en jeu
- Couper en tirant le chariot : portée, passage entre les arbres.
- Maj + V deux fois : le chariot ressort bien sous le personnage, y compris près du stash.
- La chèvre s'arrête bien vers 2 cases (le jeu la fait freiner à partir de 2), et suit partout où passe le chariot.

## Simulateur
23/12, chèvre qui suit à 2 ou 3 petites cases, Maj + B, Maj + V et mort comme le jeu, avec Échap. « Rangée » = `--chevre-rangee`.

| Scénario, graines | Sortie : finies, médiane | Rangée : finies, médiane |
|---|---|---|
| Essai, 4001 à 4020 | 20 / 20, 3273 | 20 / 20 (« suivre » éteint), 3298 |
| Réaliste, 3001 à 3020 | 20 / 20, 3193 | 20 / 20, 3089 |
| Dur, 60 nuits | 60 / 60, environ 3340 ; 18 morts ; 4 fois des troncs au sol | 60 / 60, environ 3290 ; 15 morts ; 40 fois |

Au départ vers le stash, la chèvre n'a des troncs qu'environ 1 fois sur 10 : c'est presque toujours le **sac** (écorce, sève) qui se remplit le premier, et elle ne porte pas d'objets. Elle ajoute donc peu au total d'une nuit ; le chariot gardé en main laisse, lui, bien moins de troncs au sol.

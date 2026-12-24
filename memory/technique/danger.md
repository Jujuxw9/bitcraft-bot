# Module danger (chantier 7) — dans `claude/cycle-complet` depuis la v0.5.12

Règles de Julien appliquées : toujours fuir (D-072) ; à terre « Get Up », jamais « Go Home » (D-118, D-119) ; arrêt après 5 morts ; fuite ratée = déconnexion par le menu du jeu. Chiffres : [fiche 9](client-profond/09-danger-et-mort.md).

## Ce que fait le bot
1. **Lit les ennemis** sur le serveur (lecture seule, requêtes du jeu) : `threat_state` qui me vise, `enemy_state` + position des morceaux de carte autour, `target_state`, `enemy_desc`. Retirés en premier si le serveur refuse l'abonnement. Gibier jamais pris pour un danger.
2. **Niveaux** (`DangerWatch`) : Vigilance (agressif ≤ 15 cases ou il m'a remarqué), Fuite (il me poursuit, ou à portée d'attaque + 2 cases, ou vie qui baisse sans faim avec un ennemi agressif à ≤ 15 cases ; ennemis lus et personne autour = climat, pas de fuite), À terre.
3. **Gardes** : Fuite ou À terre arrête l'étape en cours (`StopKind.Attaque`) **avant le premier coup reçu**, à toutes les étapes.
4. **Fuite** (`DangerHandler`) : point à l'opposé des ennemis, 8 à 30 cases, jamais vers un ennemi, 7 directions essayées ; ennemi pas localisé = demi-tour par le dernier pas ; sprint si endurance ≥ 50 ; un nouvel ordre si le personnage s'arrête.
5. **Fin réussie** : plus de menace, aucun agressif à ≤ 14 cases, 5 s de calme. L'endroit devient un **coin dangereux** (idée #20) évité 2 h, reprise à 40 cases au moins.
6. **Fuite ratée** (poursuivi > 20 s, vie < 50 %, 90 s en tout, serveur illisible, aucun point cliquable) : **déconnexion par le menu**, arrêt. Déconnexion impossible (cas actuel de l'application) : la fuite **continue**, 5 min au plus en tout (23/12).
7. **À terre** : mort comptée (5e = arrêt, personnage laissé à terre), 15 s d'attente, « Get Up », preuve sur le serveur (vie > 0) en 10 s, puis fuite si besoin. 60 s sans preuve : arrêt avec message.
   - Corrigé le 23/12 (jamais essayé en jeu) : dans la fenêtre, la première mort finissait la nuit. Trois blocages : la mort dite par le serveur posait un arrêt de sécurité ; le voile « Knocked Out » aussi ; et tout clic était refusé sous ce voile, « Get Up » compris. Maintenant, pendant le cycle (`DeathRule`), une mort n'arrête plus le bot et seul le clic « Get Up » part sous le voile (`ClickGetUpAsync`) : les deux textes « Get Up » et « Go Home » lus, serveur à terre relu juste avant, souris sur « Get Up ».
   - Arrêtent toujours : « Go Home » (déplacement par le serveur), « Logged in elsewhere », déconnexion, 5e mort, mort hors du cycle ou pendant l'attente d'une relance.
   - Simulateur, 60 nuits dures : 8 nuits perdues avant, 1 après, chèvre sortie (`--mort-arrete` rejoue l'ancien bot). La nuit encore perdue : mort pendant l'attente d'une relance.
8. Après une fuite, si un ennemi reste près du chariot ou si la vie est sous 50 % : attente à l'abri, 15 min au plus. Plus de 10 fuites en une heure : arrêt (coin trop dangereux).

**Manque** : la déconnexion par le menu (points 6 et 7) n'est pas faite dans l'application (bouton pas repéré).

## Relecture du 23/12 (contre le code du jeu, rien vu en jeu)
Défauts trouvés dans la fenêtre du bot, corrigés :
1. **Arrêt entre deux pas.** Chaque clic de fuite faisait 6 cases, puis le bot attendait l'arrêt complet et visait 2 à 3 s sur place. Calcul : 12,5 unités/s en moyenne au lieu de 18, le Jakyl (20) rattrape avant d'abandonner (289 unités). Maintenant le clic suivant se prépare à 3 cases du but, en marchant (`WalkRule.FleeStepSpent`).
2. **Pas enchaînés refusés** : plus de 7 cases depuis le départ du geste = échec, donc changement de direction. Limite retirée pour la fuite.
   Pas de 10 cases (6 si l'écran ou le terrain l'empêche) et Sprint seulement s'il est prêt : la limite de 20 actions par minute (D-045) reste, 16 environ servent. À surveiller : une longue fuite par petits pas peut encore l'atteindre et s'arrêter.
3. **Déconnexion impossible = arrêt à côté de l'ennemi.** La fuite continue (point 6).
4. **Riposte du jeu = arrêt.** « Retaliate when attacked » lance une attaque tout seul ; le bot se bloquait. En fuite : nouveau pas tout de suite. À décocher quand même.
5. **Deux fuites en même temps pendant un trajet du cycle** : la fenêtre ouvrait la grande carte pendant les clics du moteur. Seul le moteur fuit.
6. **Danger pendant un dépôt** : le clic au sol pouvait tomber sur une fenêtre du stash. Elles sont fermées d'abord ; sinon aucun clic.

7. **Direction bouchée** (mur, bâtiment : absents du relief) : si le personnage n'a pas avancé, l'ordre suivant prend un autre angle.

8. **Le point 1 ne marchait pas** (relecture du 24/12, prouvé par un test). La visée refusait tout personnage en marche : le clic suivant attendait donc l'arrêt, chaque essai coûtait un W, et une fuite commencée pendant un trajet attendait la fin du trajet. Maintenant une fuite vise en marchant (`WalkRule.MayAim`), depuis la place vraie dans le pas en cours (`PlayerSnapshot.PositionAt` : le serveur n'en donne que le début), et sans survol (`SkipHover`) : toute l'image bouge, les contours n'y prouvent plus rien. Le chariot et la chèvre restent interdits par leur position ; l'eau et les falaises sont recontrôlées juste avant le clic. Le premier pas d'un trajet ordinaire attend toujours l'arrêt.

Contrôlé et juste : requêtes des ennemis, portées, `threat_state` / `target_state`, gibier, abandon à 16,7 cases.
Chariot : tiré pendant la coupe (PR 56), il est lâché avant de fuir seulement si le chariot ou la chèvre est vide (sinon Maj+B ne le reprendrait pas à coup sûr) ; sinon il est tiré pendant la fuite, plus lentement et sans Sprint.
Simulateur : la déconnexion par le menu y échoue maintenant comme en vrai ; `--ennemis N` = N ennemis par heure.

## Branchement (fait, v0.5.12)
- Boucle : `catch (TaskStoppedException ex) when (DangerRecovery.Handles(ex.End))` → `await DangerRecovery.RecoverAsync(ctx, ex.End, hint)` : null = reprendre, sinon fin de tâche.
- Application : l'adaptateur `ISkills` implémente aussi `IDangerSkills` (clic au sol vers un point, Get Up existant, menu Échap → déconnexion).
- Choix d'arbre : `DangerRecovery.TreeAllowed(snapshot, arbre, now)`.

## À vérifier en jeu
- Le serveur accepte les requêtes des ennemis (sinon retirées, ligne au journal).
- Format réel de `enemy_type` et noms de `enemy_desc`.
- Avance réelle de `threat_state` avant le premier coup ; un Jakyl abandonne vers 17 cases.
- Chemin exact du menu pour la déconnexion (D-095 : « à vérifier avec Julien »).
- « Get Up » : « Get Up » et « Go Home » lus séparément (sur une seule ligne, rien n'est cliqué) ; textes bien lus sous le voile, clic au bon endroit, voile parti après.
- « Retaliate when attacked » à décocher par Julien (sinon le jeu riposte).

## Retour au stash et reprise du chariot (22/12, jamais essayé en jeu)
- Ces marches contournent les coins dangereux **si possible**. Une case d'un coin compte 4 pas de plus : le bot fait un détour raisonnable, sinon il passe.
- Jamais un refus : chariot ou stash dans le coin, ou seul passage dans le coin = chemin le plus court dedans, comme avant.
- Le trajet vers une zone à couper garde sa règle plus stricte : il n'entre jamais dans un coin.
- Simulateur (réaliste, 78 nuits, mêmes graines) : 3 026 troncs en moyenne au lieu de 2 946. Une nuit (3003) finit plus tôt : chariot posé par le simulateur sur un plateau fermé, sans aucun chemin, avec ou sans détour.

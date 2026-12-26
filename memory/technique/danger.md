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
   Pas de 10 cases (6 si l'écran ou le terrain l'empêche) et Sprint seulement s'il est prêt : la limite est de 40 actions par minute pendant une fuite (D-145), 20 sinon. À surveiller : une longue fuite par petits pas peut encore l'atteindre et s'arrêter.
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

## Morts en série en profil dur (fil « Comprendre les morts en série du bot », 24/12 soir)
- Cause principale : le SIMULATEUR, pas le bot. Ennemis comparés à la fiche client-profond 09 (2.3 à 2.6) : morsure à 6 cases (jeu : 5 pc entre les bords, ≈ 1,7 case, 0,7 s après le départ de la morsure), poursuite dès 25 cases (jeu : agression 6,7 la nuit, détection 13,3, abandon à 16,7 du repos), coups de 6 (Jakyl : 8-16). Corrigé dans `SimWorld.EnemyStep` avec la source ; vitesses en rapport du joueur à pied (Jakyl 20/18, Alpha 24/18) : PLUS rapides qu'avant. Seule invention restante : l'ennemi « en éveil » s'approche au quart de sa vitesse.
- Défaut du bot 1 : fin de fuite bloquée par un ennemi AU REPOS hors de sa portée de détection (13,9 cases) avec un autre de l'autre côté ; aucun point praticable, puis « 90 s de fuite » = arrêt de la nuit (dangers dur 74004, 74008). Un tel ennemi ne compte plus pour « encore proche » (`DangerHandler`, branche calme).
- Défaut du bot 2 : poche de relief, toutes les lignes droites de `FleePlanner.Plan` par une pente ou l'eau profonde : aucun clic, 4 morts sur place (dangers dur 74088). Repli `FleePlanner.PathEscape` : chemin à pied (mêmes pas que les trajets), jamais à moins de 3 cases d'un ennemi, but = case la plus loin des ennemis, clic sur le point le plus loin du chemin atteint tout droit (10 cases au plus) ; gardé 8 s pour ne pas alterner. Journal : « Fuite par le chemin à pied ».
- Relecture indépendante (GO avec réserves), 6 points corrigés : ligne droite du clic gardée à 3 cases des ennemis ; chemin à pied loin de TOUS les ennemis agressifs lus ; chemin essayé aussi quand Plan ne rend rien ; simulateur : portée du coup 2 cases entre centres, délai de morsure à l'échelle de la marche simulée, ennemi « par heure » apparu entre 8,3 et 14 cases, menace posée par toute morsure et effacée à l'abandon.
- Mesures APRÈS relecture (mêmes graines, simulateur relu, bot avant → après) : dangers dur 60 nuits 32 → 34 réussies, morts par ennemi 4 → 0, arrêts « danger » 4 → 0 ; toutes dur 30 : 0 → 2 réussies, morts 32 → 32 ; toutes réaliste 20 : 14 → 16.
- Mesures d'avant la relecture (mêmes graines, nouveau simulateur, bot avant → après, tête c. d6fbbba6) : dangers dur 60 nuits, morts par ennemi 9 → 2, arrêt « danger » 1 → 0, réussies 35 → 34 (bruit) ; toutes dur 30 : 3 → 2 réussies, morts 28 → 27 ; toutes réaliste 20 : 14 → 15. Ancien simulateur + ancien bot, toutes dur 30 : 0 réussie, 65 morts par ennemi.
- Morts qui restent en « toutes » dur (10 graines lues) : lecteur du serveur muet (le bot est aveugle, règle « aucune action »), écran qui refuse les gestes (carte), bot arrêté en attendant une relance. Ce sont des combinaisons de pannes, pas un défaut de la fuite.
- Échecs « famine » (1/3 des nuits dures de la famille dangers) : panne INVENTÉE (repas qui disparaissent du sac) ; l'arrêt expliqué est la règle de Julien (pas de repas au stash).
- À voir en jeu : « Fuite par le chemin à pied » ; un ennemi au repos à 13-14 cases ne retient plus le bot.

## Un ennemi peut-il venir jusqu'à moi ? (26/12, demande de Julien, `EnemyReach`)
- Règles du jeu (code officiel `MobMonitorClient`) : l'ennemi ignore une cible sans chemin à pied (`AIState.cs`, contrôle chaque seconde). Marche de 6 au plus d'une grande case à l'autre, vers le haut comme vers le bas (volants 20, Terratoad 1 compté 6) ; eau d'arrivée de 2 de profondeur au plus. Chemin cherché seulement dans un couloir d'une demi-distance de chaque côté de la ligne droite (`WorldPathFinder.cs`, `IsTileInRange`) : pas de long détour.
- **Fuite, fin de fuite, attente à l'abri** (`MayReachNow`) : un ennemi sans chemin dans ce couloir ne fait plus fuir. Dès qu'il m'a remarqué ou me poursuit, ou si la vie baisse avec lui à 15 cases ou moins : fuite, comme avant, et le relief n'est plus cru jusqu'à la fin de cette fuite. Ennemi en marche : départ et arrivée de son pas comptent.
- **Cases proposées** (`MayReach`, à brancher dans l'onglet Nuit, fil de la carte) : sans couloir, à 52 cases de lui, car il peut errer de proche en proche pendant la nuit. Un arbre n'est gardé que s'il ne peut vraiment pas y venir.
- Doute = il peut venir : relief pas lu, espèce inconnue, ennemi au bord de deux cases, cible au pied de la falaise. Bâtiments, arbres et lumière ignorés.
- Cas réel (v0.5.31, 21:42 et 21:48) : Alpha Jakyl à 8-9 cases, sur une butte 16 à 24 plus haut, détour de 35 à 42 pas : jamais remarqué, jamais poursuivi. Rejoué en test avec le relief du serveur ; place du Jakyl estimée. Le journal donne maintenant la position de l'ennemi.
- Supposé : limites de marche lues dans BitCraft_GameData (pas en direct sur le serveur) ; code des ennemis lu dans la version du 4/12, pas la 1.1. **Rien vu en jeu.**
- Simulateur : un ennemi sans chemin ne remarque plus et n'attaque plus ; une poursuite lancée reste en ligne droite (plus dur que le jeu).

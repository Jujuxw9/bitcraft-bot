# Moteur de tâches — spécification (chantier 3, v0.5.7)

Écrit par la session maître le 2026-12-14. Les agents codent d'après ce texte. Tout écart se signale, il ne se décide pas seul.

## 1. Pourquoi
Aujourd'hui une tâche est lancée par F3, donne un premier coup, puis plus rien ne la pilote : drapeaux dans la fenêtre, minuteur de 500 ms, fin lue dans un texte. Essai du 14/12 : après la fin de l'arbre, la tâche reste « en cours ».

Le moteur est **le seul endroit qui décide**. La fenêtre affiche et transmet les touches. Les gestes existants (premier coup, trajet) deviennent des **savoir-faire** que le moteur appelle.

## 2. Projet
Nouveau projet `src/BitcraftBot.Engine` (bibliothèque, pas de WPF, pas d'écran, pas de souris). Il dépend de `BitcraftBot.Server` (types du monde) et de `BitcraftBot.Core` (journal). `BitcraftBot.App` et les tests le référencent. Tout y est testable avec des faux.

## 3. Les pièces

### 3.1 Ce que le moteur voit : `IWorldView`
- `PlayerSnapshot? Snapshot` : dernier instantané du serveur.
- `string? Trouble` : santé du lecteur (vide = sain).
- `DateTimeOffset Now` : horloge injectée (jamais `DateTime.Now` dans le moteur).
- `CartInfo? Cart` : chariot du joueur : position, tenu ou lâché, cases de cargaison occupées et totales. Vide = pas de chariot sorti.
- `bool InventoryFullSeen(DateTimeOffset since)` : le jeu a dit « inventory is full » depuis cette heure.

### 3.2 Ce que le moteur sait faire faire : `ISkills`
Chaque savoir-faire rend un `SkillResult` : `Ok`, `Failed(raison, peut-on réessayer)`, ou `Halted(raison)` (arrêt de sécurité vu pendant le geste). Il reçoit un jeton d'annulation et s'arrête vite quand il est annulé.
- `WalkNearAsync(ressource)` : amène le personnage à portée de premier coup (adaptateur : trajet existant).
- `FirstHitAsync(ressource)` : premier coup calculé existant. Rend aussi l'identité de la ressource réellement frappée (un voisin est possible).
- `WaitAsync(durée)` : attente injectée (immédiate dans les tests).
Les savoir-faire du chariot, du dépôt et de la fuite viendront aux chantiers 5 à 7 : l'interface doit pouvoir grandir sans casser l'existant.

### 3.3 Les gardes : `Guards`
Regardées **avant chaque étape et pendant chaque attente** (toutes les 250 ms au plus) :
1. arrêt de sécurité actif (`IActionGate.SafetyHalt` : raison ou vide) → la tâche s'arrête, raison gardée ;
2. `Trouble` non vide → la tâche se met **en attente** (pas d'arrêt) ; revenu sain en moins de 2 min : elle continue ; sinon arrêt ;
3. vie qui baisse (hors faim : satiété > 0) → arrêt « attaqué » (la fuite existante reste déclenchée par la fenêtre, inchangée, jusqu'au chantier 7) ; **sauf si le serveur dit que le froid ou la chaleur explique toute la baisse** (`ClimateCredit`, jeu 1.1, table `environment_damage_event`) : pas de fuite, même avec un ennemi à ≤ 15 cases qui ne poursuit pas. Dans le doute, le bot fuit : table refusée, baisse plus grande que les dégâts du climat (+0,5), dégâts vieux de plus de 1,5 s (ils ne s'accumulent pas), lectures espacées de plus de 3 s, vie sous 50 %. Même règle pour le trajet (`TravelGuard`) et la récolte seule. À voir en jeu ;
4. pause demandée (F7) → attente ; arrêt demandé (F8) → arrêt.
Le danger passe avant la tâche : une garde gagne toujours sur une étape.

### 3.4 Une tâche : `BotTask`
Une tâche est une boucle d'**étapes**. Une étape = un nom en français, un geste (ou une attente), une **preuve lue sur le serveur**, un délai, une raison d'échec. Jamais deux gestes en même temps. Jamais d'insistance à l'aveugle : chaque nouvel essai est compté et plafonné.

### 3.5 Celui qui exécute : `TaskRunner`
- Une seule tâche à la fois. `Start(tâche)` est refusé si une tâche tourne, avec la raison.
- `Pause()`, `Resume()`, `Stop(raison)`.
- **Finit toujours proprement** : quelle que soit la sortie (fin, échec, arrêt, exception), l'état repasse à « libre » et `Status` dit pourquoi. Une exception dans une tâche est journalisée et donne « arrêtée par une erreur ».
- Publie `EngineStatus` (enregistrement immuable) à chaque changement, par un événement.
- Journalise chaque étape : début, fin, durée, preuve ou raison (catégorie « Moteur »).

### 3.6 `EngineStatus` (ce que l'overlay affiche)
`State` (Libre, EnMarche, EnPause, EnAttente, Arrêté) · `TaskName` · `StepName` · `Since` (début de la tâche) · `StepSince` · `Counters` (dictionnaire nom → nombre : arbres coupés, coups ratés…) · `LastStop` (raison du dernier arrêt, gardée après la fin) · `Cart` (occupées / totales, ou vide).

## 4. Première tâche : `HarvestWoodLoop(palier)`

Boucle, jusqu'à une condition d'arrêt :
1. **Contrôles** : position connue ; chariot sorti à 5 cases au plus du personnage ou des arbres visés ; chariot pas plein.
2. **Choisir** (`TreeChooser`, fonction pure) : arbres du palier, mûrs d'abord puis jeunes ; à 5 cases au plus **du chariot** (le butin n'y va que là) ; pas dans la liste noire ; le plus proche du personnage à score égal. Aucun arbre → arrêt « plus d'arbre à portée du chariot ».
3. **Approcher** : si l'arbre est à plus de 4 cases du personnage → `WalkNearAsync`. Preuve : distance ≤ 4 cases, personnage arrêté.
4. **Frapper** : `FirstHitAsync`. Preuve : le serveur montre une action de récolte sur une ressource du palier. Si le voisin frappé est jeune alors qu'un mûr était visé, c'est accepté et compté (« voisin pris »).
5. **Couper** : attendre la fin. Preuve : la ressource frappée a disparu de l'instantané ou sa santé est à 0. La relance après l'endurance reste faite par la reprise existante (inchangée). Sans aucun coup pendant 3 min → échec « coupe bloquée ».
6. **Compter**, puis retour en 1.

Échecs :
- étape 3 ou 4 ratée → l'arbre va en liste noire 10 min, on passe au suivant ;
- 3 échecs de suite, tous arbres confondus → arrêt « 3 échecs de suite » avec les trois raisons ;
- `Halted` rendu par un savoir-faire → arrêt de la tâche avec cette raison.

Arrêts normaux : chariot plein (cases de cargaison toutes occupées, ou « inventory is full » vu depuis le dernier coup) ; plus d'arbre ; F8. Chaque arrêt a une phrase claire en français.

**Chariot plein** : `CartRule.IsFull(CartInfo, inventoryFullSeen)`, fonction pure. La règle exacte des cases de cargaison est **à vérifier** dans `references/BitCraftPublic` (une pile de troncs par case ? taille des piles ?) puis en jeu. Tant que ce n'est pas prouvé, le message « inventory is full » du jeu fait foi.

## 5. Branchement dans l'application
- `MainWindow.Engine.cs` : crée le moteur, les adaptateurs (`AppWorldView`, `AppSkills` qui enveloppent `TravelToAsync` / `WhyNoResourceTrip` et `FirstHitAsync` sans changer leur intérieur), relaie `EngineStatus` à l'overlay.
- F3 lance `HarvestWoodLoop` par le moteur. L'ancien lancement (`StartTreeTask`, `RunTreeTaskAsync`, `_taskStatus`, la fin lue dans `TravelStatusText`) est retiré. `HarvestWatch` et la reprise restent, le moteur les lit.
- F7 = pause / reprise du moteur ; F8 = arrêt du moteur **et** arrêt de sécurité des gestes (comme aujourd'hui).
- Le clic droit sur la carte (« Se déplacer ici », « Aller à cette ressource ») reste tel quel, mais est refusé pendant qu'une tâche du moteur tourne.

## 6. Overlay au plus simple (D-133)
Un seul panneau, toujours le même, pas de pages, pas de menu :
```
BOT   EN MARCHE                00:12:40
Tâche  Récolter du bois T2
Étape  Couper « Mature Spruce Tree » (0:31)
Arbres 7 coupés · 1 raté        Chariot 12/30
Serveur OK                      Dernier arrêt : —
F3 Démarrer   F6 Palier T2   F7 Pause   F8 Stop   F1 Masquer
```
- Texte simple, une police, fond sombre uni. État en couleur : vert en marche, orange en pause ou en attente, rouge arrêté.
- F1 afficher / masquer · F3 démarrer · F6 palier (limité par la hache, comme aujourd'hui) · F7 pause / reprise · F8 stop. F2, F4, F5 ne font plus rien.
- Les bulles d'alerte existantes sont gardées pour les arrêts seulement.
- Les pages Journal, Système et le reste du menu sont retirés ; ces informations restent dans la fenêtre du bot.

## 7. Tests exigés (tous sans écran ni réseau, horloge et attentes injectées)
- `TaskRunner` : une tâche à la fois ; fin propre après succès, échec, arrêt, exception ; pause puis reprise ; `Status` juste à chaque étape.
- `Guards` : arrêt de sécurité, `Trouble` court puis long, attaque, faim (pas d'arrêt « attaqué »).
- `TreeChooser` : mûr avant jeune, rayon du chariot, liste noire, palier, aucun arbre.
- `CartRule` : plein par les cases, plein par le message, pas plein.
- `HarvestWoodLoop` avec un faux monde et de faux savoir-faire : 3 arbres enchaînés puis chariot plein ; arbre raté → suivant ; 3 échecs → arrêt ; arrêt de sécurité pendant la coupe ; F8 pendant la marche ; plus d'arbre.
- Un projet de tests peut référencer `BitcraftBot.Engine` ; aucun test ne référence `BitcraftBot.App`.

## 8. Hors de ce chantier
Conduite du chariot, dépôt, fuite pilotée par le moteur, recherche de chemin, limite de 8 h par jour (la session passe à 6 h en v0.5.10, D-136), relance du jeu : chantiers 5 à 8. Le moteur doit les accueillir sans refonte : de nouveaux savoir-faire et de nouvelles tâches, rien d'autre.

## 9. Anti-blocage (v0.5.9, fiche etapes/E-002)
- `TaskContext.GestureAsync(geste, délai)` : trajet 4 min, premier coup 150 s, replacement 90 s ; dépassé → geste annulé, 5 s, échec réessayable ; geste encore en cours (`ISkills.BusyGesture`) → arrêt « geste figé ».
- `CutStallWatch` : coupe arrêtée = endurance ≥ 98 %, aucune action serveur, arbre lu, aucun coup depuis 45 s. Repos et repas exclus. `HarvestWoodLoop` relance alors la coupe (étape « Relancer la coupe de … »), 2 fois de suite au plus sans coup lu, puis liste noire.
- Pendant une tâche du moteur, la reprise de la fenêtre ne relance plus la recherche de l'arbre ; le premier coup du moteur refuse pendant une reprise en cours.

## 10. Point de reprise (v0.5.9, fiche etapes/E-003)
- `TaskCheckpoint` (format versionné) dans `point-de-reprise.json` à côté du bot (`CheckpointFile`, écriture sûre). Sauvé au début de chaque coupe, toutes les 5 min pendant une coupe, après chaque arbre abattu et chaque liste noire.
- Au F3, `CheckpointRule.WhyNot` revérifie sur le serveur (moins de 2 h, même palier, même chariot à 3 cases au plus de sa place, personnage à 15 cases au plus) ; repris : compteurs, liste noire non expirée, cargaisons apprises, arbre entamé frappé en premier (après le repos d'endurance, 3 min au plus).
- Effacé à la fin normale par la tâche qui l'a repris ou sauvé ; gardé après F8, échec, arrêt de sécurité, erreur.

## 11. Faim, famine, tas au sol, coups datés (v0.5.9, fiche etapes/E-004)
- `HungerRule` + `HungerMeter` : avant chaque arbre, la faim doit tenir la coupe prévue (points ÷ rythme mesuré) + 10 min, besoin plafonné à 90 % ; sinon étape « Manger » via `ISkills.EatAsync` (fenêtre : demande au repas automatique, vrai aliment, attend la fin de la série). `SkillResult.Lasting` = nourriture absente pour de bon → arrêt avant la famine. Faim à 0 (avant un arbre ou pendant la coupe) → repas, sinon arrêt.
- `OverflowWatch` : nouveau tas à ton nom (minuterie de propriété démarrée après le lancement) avec des troncs → fin « chariot plein ou trop loin » ; sans troncs → alerte « sac plein », la coupe continue.
- `ExtractInfo.AtMicros` (last_timestamp) : deux coups identiques comptent pour deux (preuve de progrès de l'anti-blocage).

## 12. Arbre cédé, sac plein (v0.5.9, fiche etapes/E-005)
- `ContestWatch` : seulement quand le bot ne récolte pas (repos, repas), après 5 s de calme : l'arbre perd plus de 3 coups en 20 s → cédé (liste noire 10 min, compteur « arbres cédés », pas un échec), attente de l'endurance, arbre suivant ; la reprise de la fenêtre oublie l'arbre.
- `HarvestOptions.StopOnBagFull` (interrupteur « Arrêter si le sac déborde », OPTIONS ; v0.5.10 : allumé à chaque démarrage, bulle d'alerte et son, D-136) : un tas d'objets au sol arrête la tâche ; la reprise est alors retenue jusqu'au F3.
- « Arbre le plus rentable » écarté : les troncs tombent pendant la coupe (tirage par point de dégât), même rendement par minute pour un jeune et un mûr ; D-096 reste.

## 13. Gardien (v0.5.9, fiche etapes/E-006)
- Bot : `MainWindow.Guard.cs` écrit `signal-de-vie.json` (Core/Night `Heartbeat`) toutes les 30 s hors de la fenêtre ; interrupteur « Garde de nuit » (12 h au plus) ; `--reprise-gardien` → récolte seule depuis un point de reprise valable (`HarvestOptions.RequireCheckpoint`) ; un seul bot à la fois (verrou).
- `Gardien-BitcraftBot.exe` (projet `BitcraftBot.Guardian`) : lancé par le Planificateur toutes les 5 min, décide par `GuardianRule` (pure), arrête le bot figé seul, ferme proprement le jeu lancé par le bot, relance ; `journaux/gardien.log`. Installation : `technique/gardien-installation.md`.

## 14. Contrôle avant départ, objectif, plan B (v0.5.9, fiche etapes/E-007)
- `Preflight` (règle pure, appelée au F3) : bloquant = aucun chariot ; avertissements = réserve de repas < 2 h, potion devant, repas ou reprise coupés, faim basse.
- `HarvestOptions.TargetTrees` / `StopAt` (`StopTime.Next`) : fin propre entre deux arbres ; heure gardée dans le point de reprise pour le gardien.
- `HarvestOptions.PlanB` (éteint) : au lieu de « plus d'arbre » ou « 3 échecs », attendre 10 min et réessayer ; 3 au plus, jamais sans coup depuis le précédent ni au-delà de 20 min sans coup.

## 15. Estimation du temps de coupe (v0.5.9, fiche etapes/E-008)
- `TreePlan.Next` (ordre du vrai choix, 6 arbres) + `CutTimeEstimator` (règle pure) : coupe, repos d'endurance (bonus de repas lu au F3), repas, marches ; rythme mesuré en cumul après le premier arbre. Écrit au départ et après chaque arbre (journal, rapport d'essai), bulle au F3.

## Bilan du matin (22/12, jamais vu en jeu)
Pour Julien, en complément du rapport d'essai (une tâche, étape par étape, pour Claude). Règles et texte : `Engine/NightReport.cs` ; carte en haut de l'onglet BOT : `MainWindow.Night.cs`.
- **Une nuit** = le F3 de Julien et toutes les relances (automatiques, gardien). Un F3 à la main moins de 2 h après une panne ou une coupure continue le même bilan et le dit ; après un arrêt voulu, une fin normale ou « VU », il en commence un nouveau.
- **Contenu** : raison de l'arrêt en mots simples, quoi faire, troncs déposés, arbres, dépôts, temps de travail (sans pause, panne, attente de repousse, fuite ni veille), relances et causes, fuites et morts, troncs vus au sol. Une raison inconnue est montrée telle quelle. Le conseil dit « F3 », « F7 puis F3 » ou « Démarrer » selon ce qui bloque le bot à l'arrêt.
- **Troncs déposés** : comptés pile par pile quand le serveur prouve l'arrivée au stash. **Troncs perdus** : tas de troncs à Julien apparus au sol depuis le départ ; un tas ramassé ensuite reste compté (même règle que `OverflowWatch`). Une pile dont le serveur confirme l'arrivée après la coupure d'un dépôt n'est pas comptée.
- **Fichiers** : `bilan-nuit.json` à côté du bot (écrit toutes les 30 s et à chaque fait, copie `.bak`), et `bilan_….md` dans le dossier des journaux du départ de la nuit.
- **Coupure** : un bilan sans fin au démarrage suivant = « coupé d'un coup », avec l'heure du dernier signe de vie.

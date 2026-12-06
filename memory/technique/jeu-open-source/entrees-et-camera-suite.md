# Entrées et caméra : suite (questions 3 à 8, « Pour le bot »)

Début du livrable : [entrees-et-camera.md](entrees-et-camera.md). `AP/` = `Assets/_Project/`. Date : 2026-12-06.

## Question 3. La caméra

Fichiers lus en entier : `AP/Scripts/GameSystems/Camera/Primary/CameraController.cs`, `WorldCameraState.cs`, `CameraState.cs`, `DesktopGestures.cs`, `CameraGestures.cs`, `Camera/CameraManager.cs`. Valeurs : prefab `AP/StaticAssets/Prefabs/Systems/Main Camera.prefab` (les valeurs du prefab l'emportent sur celles écrites dans le code).

**Type.** Caméra maison, pas Cinemachine. Cinemachine ne sert que pour les modes secondaires (vol libre, mode capture d'écran, `Camera/Secondary/`), réservés aux outils.
Trois états : monde (`WorldCameraState`), grande carte (`MapCameraState`), modes spéciaux. Passage monde/carte : 1 s, courbe Quart (`TransitionDuration`).

**Suivi du joueur.** La caméra est placée sur une sphère autour d'un point d'ancrage = position du joueur + 6 en hauteur (+ 1,5 monté sur un véhicule). L'ancre est lissée : `1 - exp(-5 x dt)` (`cameraFollowSharpness` = 5, soit environ 0,2 s de retard). Elle regarde toujours l'ancre. Position = ancre + rotation(lacet H, tangage V) x distance.
Lacet H = 0 : caméra du côté +Z du joueur. Direction de regard de la caméra = H + 180.

**Valeurs du prefab (monde).**

| Réglage | Valeur |
|---|---|
| Distance mini / maxi | 6 / 100 (monté : mini 13) |
| Distance = lerp(mini, maxi, 1 - zoom) | zoom 1 = tout près, zoom 0 = tout loin |
| Zoom initial | 0,5 (distance 53) |
| Tangage initial | 32 degrés |
| Lacet initial (décalage) | 0 |
| Champ de vision | 60 degrés (vertical) ; plans 0,3 à 12000 |
| Tangage mini / maxi | 0 / 89 (dans un intérieur : `MinAngle`/`MaxAngle` de la table serveur `InteriorInstanceDesc`) |
| Zoom mini / maxi | 0 / 1 (intérieur : `MinZoom`/`MaxZoom` de la même table, valeurs À vérifier) |
| `zoomMultiplier` / `zoomPower` / `zoomMaxVelocity` | 0,2 / 0,2 / 1 |
| `panPower` | 0,1 |
| `panMultiplier` (selon la sensibilité) | courbe : 0,01 en 0 ; 0,09 en 0,5 (défaut) ; 0,25 en 1 |
| `autoZoomOutTime` | 1 s |

Grande carte : taille mini 100, maxi 20000, zoom initial 0,6, pan clavier x1,5 (`MapCameraState.cs`, lu en partie).

**Rotation.**
- Clavier : `Camera Rotate` (flèches ; A/D/W/S pos US selon schéma). Lu chaque image par `DesktopGestures.HandleInput`. A/Q-AZERTY = gauche, D = droite : lacet. W/S pos US (Z/S AZERTY) : tangage. Désactivé si un champ texte a le focus (`RishInput.HasKeyboardFocus`).
- Souris : `Camera Pan` (molette cliquée, ou clic droit en schéma WASD). Vitesse = pixels par seconde / DPI, x2.
- Vitesse clavier sans lissage : entrée x0,3 x25 x80 (gain `DesktopGestures`) x `sqrt(dt x 60)` x courbe(0,09) x `panPower`(0,1) = environ **5,4 degrés par image à 60 i/s (324 deg/s)**. Dépend du taux d'images (`sqrt(dt x 60)`).
- Avec lissage (défaut sauf schéma WASD) : l'entrée est lissée (`Lerp` à `dt x 5`) puis passe par une inertie du paquet `Motion` (code fermé, non fourni). Vitesse réelle et durée de la glissade : **À vérifier (mesure en jeu)**.
- Pas de crans : rotation continue. Le lacet n'est jamais ramené modulo 360 sauf au recentrage.
- Inversion : réglages `Inverted X Axis`, `Inverted Y Axis`.
- Tangage : borné de 0 à 89 (aussi par l'inertie).

**Zoom.** Molette (ancien `Input.mouseScrollDelta`), ignorée si le curseur est sur l'interface. Un cran vaut 1 x 0,01 x 100 x 0,2 = 0,2 de « vitesse » (réduite près des bornes par une courbe en sinus), cumulée à la vitesse d'inertie en cours, plafonnée à 1. Effet : glissade continue avec inertie, pas de crans. Distance parcourue par cran : **À vérifier** (inertie fermée). Molette vers le haut = zoom avant. Le réglage `Mouse wheel sensitivity` ne joue pas sur la caméra du monde.

**Recentrage** (`Reset Camera`, Z pos US = W AZERTY ; `WorldCameraState.LerpToReset`).
- Condition : pas en mode carte, option d'intro `ResetCamera` débloquée (`PlayerState.CanResetCamera`), état monde.
- Ce qui est remis : **zoom** vers 0,5 ; **tangage** vers 32 ; **lacet** vers `orientation du personnage + 180 + 0` (caméra derrière le personnage : elle regarde dans la direction où il fait face). Le personnage est celui du moment (orientation Y de `Player.Local`).
- Durée : **0,3 s, courbe linéaire**, trois animations en parallèle. Pendant ce temps la caméra est verrouillée (`LockCamera`, la rotation et le zoom manuels sont ignorés).
- Le code choisit le chemin le plus court sauf si l'écart calculé est entre -360 et -180 (`%` de C# garde le signe) : tour long possible. À vérifier.
- Écart avec Julien : il dit « environ 1 s ». Le code dit 0,3 s. À mesurer sur capture (la glissade du suivi d'ancre, 0,2 s de constante de temps, peut allonger l'impression).
- Le clic simple sur la molette comme recentrage est **commenté** dans `MiddleClickPanRecognizer.cs` : il ne marche pas.
- Le réglage `isTopDownMode` (vue de dessus à angle fixe) est faux par défaut.

**Collisions et décor.**
- Chaque image, `DoCollisionChecks` : si la caméra passe sous le terrain, ou dans un objet (couches `BuildingColliders` et `CameraCollider`, réglage `Camera collision detection`, vrai par défaut), le zoom est avancé pour la remettre devant l'obstacle (lancers de rayons depuis l'ancre, marge 0,1). Puis elle se rezoome doucement (`autoZoomOutTime` 1 s) jusqu'au zoom d'avant la collision. Pendant ce temps le zoom manuel remet l'état à zéro.
- Une capsule d'occlusion suit la caméra (hauteur proportionnelle à la distance, max 75) pour faire disparaître les objets masquants. La touche X cache aussi les cimes d'arbres.
- Secousse de caméra pendant l'effondrement d'un intérieur (`CollapseTimestamp`), coupée par `Reduce motion`.

**Intérieur.** Limites d'angle et de zoom propres à l'instance (table serveur `InteriorInstanceDesc`), ciel et éclairage venant de `InteriorEnvironmentDesc` (`UpdateSkyboxAndPostProcessing`). La carte est cachée (`Dimensions.ShouldHideMap`).

## Question 4. Tourner la caméra sans bouger le personnage

- **Oui.** Dans les schémas par défaut (clic gauche), **Q et D (AZERTY) tournent la caméra** (lacet), Z et S l'inclinent (tangage). Le personnage ne bouge pas : l'action « Move » n'a aucune touche. Les flèches font pareil dans **tous** les schémas.
- Souris : bouton du milieu tenu + déplacement (schémas par défaut), bouton droit tenu (schéma WASD). Le curseur est caché pendant le glisser, puis remis à sa position de départ au relâchement (`CameraPan_OnStarted/OnCanceled`, `WarpCursorPosition`). L'aperçu du survol (`MouseHover`) est coupé pendant le glisser.
- Schéma WASD : ZQSD (AZERTY) **déplace** le personnage, **relatif à la caméra** : direction = (axe clavier) tourné de l'angle Y de la caméra (`HoldToMoveController.GetMoveDirection`). Dans ce schéma A/D/W/S ne tournent plus la caméra.
- Marche au clavier : requêtes de déplacement envoyées au plus toutes les 0,2 s (`MoveRequestInterval`).
- Le recentrage ne déplace jamais le personnage.

## Question 5. Marcher, clic, sprint, saut, nage

- Clic gauche au sol (défaut) : `ActionType.Move`. Le rayon ne regarde que les personnages (`CharacterCollider`) puis le sol. Donc un clic gauche ne frappe ni arbre ni bâtiment : il marche au point cliqué (chemin calculé par `WorldPathFinder`). Maintien > 0,3 s = « hold to move » (suit le curseur, requêtes toutes les 0,2 s) ; relâcher plus de 0,8 s après = arrêt sur place. Clic bref = marche jusqu'au point.
- Clic droit (défaut) : `ActionOrMove` = action par défaut de l'élément visé, sinon marche.
- Grande carte : en mode carte, les actions du monde sont coupées et `Move On Map` (clic gauche) est activé = **« Set destination »** (`MoveRecognizer.UpdateKeybindState`). Les clics « Action » et « Target » sont ignorés sur la carte. Pan carte : touches de déplacement/flèches ; zoom molette ; Échap ferme.
- Sprint : **pas de touche de course**. `Toggle RP Walk` (`\` pos US) bascule une marche lente (`RpWalkSpeed`). La vitesse normale est `DefaultSpeed`.
- Saut : **aucune action de saut** dans le code. Falaises : `Climb` (F ou clic côté falaise).
- Nage : automatique en eau (`Player.UpdateSwim`, vitesse `SwimSpeed`). Pas de touche. Impossible d'extraire à la nage (message d'erreur).
- Blocages : les entrées de marche sont ignorées si le décalage entre la position affichée et celle du serveur dépasse 25 cases (bannière « position out of sync »).

## Question 6. Clic gauche, clic droit, Interact

Source : `PlayerActionController.cs`, `PlayerActionController_Internals.cs`, `MouseHover.cs`, `AbilityBase.cs`, classes `Ability*.cs`.

- **Interact** (aucune touche par défaut ; M chez Julien) : action Unity `Press(behavior=1)` = déclenchée au **relâchement**. À ce moment (`Interact_OnPerformed`) :
  1. ignoré si le curseur est sur l'interface (`RishInput.HasPointerOver`) ou si un glisser de caméra vient de finir ;
  2. lance un tir de rayon à la position réelle de la souris contre `BuildingColliders`, `ResourceColliders`, `CharacterCollider`, `EnemyColliders`, limité à la distance du sol ;
  3. type `ActionType.Action` : jamais de marche. Un sol nu = rien, sauf bord de falaise (grimper).
- **Règle du choix** (`GetActions`) : l'élément visé est `MouseHover.HoveredEntityId` (mis à jour toutes les 0,1 s ou dès que la souris bouge). Ordre de recherche d'entité sur une case : ennemi, objets au sol, déployable, placeable, PNJ, joueur, coffre, ressource, feu follet, bâtiment. Ensuite : les capacités qui visent l'élément passent en premier, puis tri par `|priorité|` décroissante. L'action par défaut = **la première capacité de priorité >= 0** (les négatives ne sont que dans le menu). Priorités vues : activer un buff de bâtiment 3000, **utiliser un bâtiment 2000**, ouvrir objet au sol 1010, extraire une ressource, attaquer (stage), parler à PNJ, ouvrir coffre, ouvrir chantier, escalader, monter 1000 chacun, Move 0, poser cargaison -600.
- Ctrl tenu = « mode combat » : le clic cherche d'abord l'ennemi le plus agressif à moins de 3 cases (curseur épée).
- L'action choisie **marche vers la cible puis agit** : hors de portée, le jeu calcule un chemin, puis exécute à l'arrivée (`AbilityBase.Pathfind`).
- Sur un élément : `TargetManager.ServerTargetChange` envoie la cible au serveur. Un ennemi sans arme adaptée : message « Requires a ... weapon ».
- Clic droit (schéma défaut) = même règle que Interact **mais** avec marche si aucune action par défaut. Clic gauche (défaut) = marche seulement. Maj + clic droit = sélection + menu du monde (délai `Context menu`, 0 s par défaut).
- Sur ressource : action par défaut = extraire (le menu contient en plus compendium, etc.). Sur bâtiment : utiliser. Sur PNJ : parler. Sur sol : rien (Interact) ou marcher (clic).
- Le curseur dessiné par le jeu dit ce que ferait l'action : `CursorType` = Normal, HoldMove, Hand, Building, Speech, Scythe, Axe, Sword, Pickaxe, Shovel, Knife, Fishing, Climb, Enter, InspectEntity. Image posée avec `Cursor.SetCursor` (curseur matériel, point chaud en haut à gauche). Utile pour une capture d'écran.

## Question 7. Le cône de la mini-carte

Fichiers : `AP/Scripts/UI/WorldSpace/Views/Trackers/Players/LocalPlayerMiniContent.cs`, `AP/Scripts/GameSystems/Map/MinimapRotation.cs`.
- Le cône (`local-player-mini-fov`) est tourné de `cameraRotation - 180`, où `cameraRotation` = **angle de la caméra** (`WorldCameraAngle` = lacet H), pas celui du personnage. Le petit marqueur du joueur tourne, lui, avec l'orientation du personnage.
- Il n'est dessiné **que si la mini-carte est verrouillée au nord** (`Lock minimap` activé ; sinon `MinimapRotation` fait tourner toute la carte avec la caméra et le cône est supprimé).
- Mise à jour : seulement sur l'évènement `CameraController.OnRotated`. Cet évènement n'est lancé que par `OnPan` (rotation manuelle clavier/souris). **Le recentrage (W) ne le lance pas** (il lance `OnReset`, auquel le cône ne s'abonne pas). Idem pour l'inertie qui continue après le dernier appel de `OnPan`, et pour le décalage dû aux collisions.
- Donc : le cône ne suit pas W seul, et peut être en retard de la fin de la glissade après une rotation lissée. Au premier affichage il prend l'angle courant. Comportement confirmé par le code.

## Question 8. Filtres d'entrée, détection de macros

Ce qui existe (sans proposer de contournement) :
- Aucun code de détection d'entrée injectée, de macro ou d'anti-triche côté client (recherches `macro`, `anti-cheat`, `SendInput`, `synthetic`, `bot` : rien dans `Scripts/`). Il n'y a pas de module anti-triche dans `Packages/manifest.json`. Seule trace : la raison de signalement joueur « Macroing/Use of Bots » (`PlayerReport.cs`).
- Le jeu lit le clavier et la souris via Unity Input System (et `Input.GetKey` pour l'ancien). Rien ne distingue une source.
- Limites de cadence : emotes 1 s ; requêtes de marche tenue 0,2 s ; survol 0,1 s ; maintien 0,3 s ; grâce de clic 0,8 s ; blocage si position désynchronisée de plus de 25 cases.
- Les entrées sont ignorées quand : un champ texte a le focus, un glisser d'interface est en cours (`GameInputManager.Update`), le curseur est sur l'interface (clics monde), en mode construction (clic), ou pendant un recentrage (rotation/zoom).
- Les contrôles côté serveur ne sont pas dans mon périmètre (agent serveur).

## Pour le bot

**Confirme.**
- Recentrage = touche Z pos US = **W AZERTY** ; Q/D AZERTY tournent la caméra (schéma par défaut) ; Z/S l'inclinent. Le bot a donc bien raison de passer par S/Z/W.
- M AZERTY = `;` pos US = **Interact remappé** ; la touche de la carte `,` AZERTY (M pos US) est bien le défaut. Maj+E, 1 à 9, Tab (cible suivante) : défauts confirmés.
- Interdits : `0x0C` et `0x0D` = slots 11 et 12 de la barre (contenu au choix du joueur : chariot/bateau chez Julien). `V` (0x2F) ouvre le coffre des collectibles ; `Maj+V` sort/range le déployable par défaut (range si à moins de 10 cases) ; `B` (0x30) = mode construction ; `Maj+B` monte/descend du véhicule le plus proche. Interdits justifiés.
- Le curseur dessiné par le jeu est un vrai curseur (`Cursor.SetCursor`) : son image change selon l'action possible.

**Contredit / nuance.**
- Durée du recentrage : le code dit 0,3 s linéaire, pas 1 s. Attendre ~1 s reste prudent (le suivi d'ancre rattrape sur ~0,2 s).
- Interact ne s'exécute qu'au **relâchement** de la touche, et sans marche. Appuyer sans relâcher ne fait rien.
- Marche relative à la caméra : uniquement dans le schéma WASD (la « Move » n'a pas de touche sinon).

**Explique.**
- Cône figé : voir Q7. Il suit seulement la rotation manuelle, et seulement si `Lock minimap` est actif.
- Angle exact de la caméra : non lisible en jeu hors cône. Après un recentrage, il est connu par construction : la caméra regarde dans la direction où le personnage fait face (lacet H = orientation + 180).

**Propositions (à valider par Julien, aucune n'est faite).**
1. Rotation sûre sans déplacer le personnage : **flèches** (valables dans tous les schémas). Envoyer avec le drapeau « touche étendue » (À vérifier : codes de balayage 0x48/0x4B/0x4D/0x50 + `E0`). Alternative : Q/D AZERTY seulement si le schéma n'est pas WASD.
2. Calibrage : mesurer en jeu l'angle tourné par une pression de durée connue (vitesse dépendant du taux d'images, du lissage et de la sensibilité), en lisant le cône. Une micro-rotation après W rafraîchit le cône.
3. Lire à la place la table serveur `InteriorInstanceDesc` (colonnes `min_angle`, `max_angle`, `min_zoom`, `max_zoom`) pour connaître les bornes d'une salle.
4. Avant d'envoyer Interact : déplacer la souris, attendre au moins 100 ms (le survol se met à jour à ce rythme), vérifier par capture que le curseur a bien l'image attendue (Hand, Axe, Pickaxe, Speech...), puis presser et relâcher.
5. Garde-fous à tester : aucune touche Maj/Ctrl/Alt ne doit rester enfoncée (modificateurs exacts) ; chat ou champ texte ouvert = aucune touche ne marche ; grande carte ouverte = presque tous les raccourcis sont coupés.
6. Vérifier avec Julien son schéma de contrôle actuel (clic pour bouger, clic pour interagir, ou WASD) : toutes les touches de caméra en dépendent. Clé à lire dans le registre : `EarlyAccess:BindingOverrides_<GUID de Move>` (non vide = schéma WASD, selon `WasdController.IsControlScheme`).

**Questions encore sans réponse (pour Julien).**
- Quel schéma de contrôle utilises-tu (clic gauche pour bouger / pour interagir / WASD) ?
- La mini-carte est-elle verrouillée au nord (cône visible) ?
- Que contiennent les slots 11 et 12 (touches 0x0C et 0x0D) de ta barre ?

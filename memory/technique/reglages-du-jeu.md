# Réglages du jeu BitCraft (lus le 2026-11-22, relus le 2026-11-23)

Où : registre de Windows, `HKCU\Software\ClockworkLabs\BitCraft` (réglages Unity, un nom par réglage suivi de `_hNNNN`). Le jeu écrit aussi `Player.log` dans `%USERPROFILE%\AppData\LocalLow\ClockworkLabs\BitCraft\`.

**Attention** : le même endroit contient le **jeton de connexion** du jeu et l'**adresse e-mail** de Julien (dans le nom d'un réglage). Le bot ne lit qu'une **liste blanche** de réglages (`src/BitcraftBot.Perception/Screen/GameSettings.cs`) et n'écrit jamais rien. Ne jamais recopier ces valeurs ailleurs.

**Depuis la v0.5.3 (D-121)** : relevé complet dans chaque journal (« Réglages du jeu ») et dans `artifacts/release/reglages-jeu.json`. Il fait foi sur les valeurs ci-dessous.

## Panne : décor tout noir, interface visible (13/12/2026)
- **Solution qui a marché** : réglages du jeu, Graphics, « Reset to defaults », APPLY. Essayés sans effet : redémarrage du PC, vérification des fichiers par Steam, particules, Shadow softness, Quality.
- Cause : bug du jeu quand le **brouillard atmosphérique** est coupé (notes de la mise à jour 1.1.1 du 16/12, « likely fixed »). La piste « nuages » du 13/12 venait d'une discussion Steam (studio au courant) ; elle était fausse dans le détail.
- 16/12, après la mise à jour 1.1.1 : Julien a de nouveau coupé le brouillard, toutes les particules et la météo d'hiver. Le décor s'affiche bien (capture de 20 h 45) : la correction du jeu tient.
- Le relevé du bot ne voyait pas les réglages ajoutés par la mise à jour 1.1 du 10/12. Depuis le 22/12, il lit les 3 réglages de neige ; les autres nouveaux réglages restent hors de sa liste.
- Après un reset, remettre pour le bot : 1920 × 1080, herbe à 0, thème Dark. Le mode plein écran de Windows est passé de 1 à 0 (exclusif ?) : à contrôler, le bot a besoin du plein écran fenêtré (D-006).

## Réglages utiles au bot

| Réglage | Valeur | Commentaire |
|---|---|---|
| Langue (`Language`) | en | Bon (D-015) |
| Échelle de l'interface (`UIScale`) | 1 | Bon (D-006) |
| Résolution | 1920 × 1080, plein écran fenêtré (`Fullscreen mode` 1), position (0, 0) | Bon (D-006) |
| Mini-carte verrouillée (`LockMinimap`) | 1 | Bon : toujours orientée nord (confirmé par Julien) |
| Zoom de la mini-carte (`MinimapRadius`) | **750 depuis le 28/11** (voulu par Julien, D-091) ; 250 le 23/11 | Boutons + et − de la mini-carte (pas dans le menu). Le cône se lit bien à 250 |
| Collision de la caméra (`CameraObjectCollision`) | 0 (depuis le 23/11 au soir) | Bon. Menu : Général → « Camera collision detection » |
| Caméra adoucie (`CameraPanSmoothing`) | 1 (23/11 au soir) | Julien la passe à 0 (D-056). Menu : Commandes (icône manette) → « Camera pan smoothing » |
| Ouvrir les coffres proches (`AutoOpenStoragesInRange`) | **1 le 28/11** (voulu par Julien, D-091) | Ouvre des coffres seul : le bot s’arrête si une fenêtre du jeu est ouverte |
| Herbe (`GrassDensity`) | 0 (le 23/11 ; 100 le 22/11) | Bon : baissée par Julien (Q-026) |
| Neige (`SeasonalWeatherEffects`, `FallingSnow`, `SnowOnResources`) | attendu : Disabled pour le premier | Allumée par défaut dans le jeu ; le premier sur Disabled coupe toute la neige. Relue à chaque F3 : le bot prévient (journal et bulle) et part quand même |
| Étiquettes au survol (`ShowLabelsOnHover`) | 1 | À garder |
| Riposter si attaqué (`RetaliateWhenAttacked`) | 1 | À revoir avec R7 (ennemis) |
| Images/s max (`MaxFPS`) / hors focus (`UnfocusedFPS`) | 165 / 60 | Sans effet sur le bot |
| Notifications de butin (`ShowLootNotifications`) | 1 | Peuvent cacher le HUD (Q-018) : à surveiller |
| Positions des fenêtres du jeu (`WindowOffset` X / Y) | ex. Banque (1054, 672) | Utile pour la détection des fenêtres ouvertes (D-052) |
| Raccourcis (`BindingOverrides_…`) | vides | Raccourcis **par défaut** du jeu : rien de modifié |

## Menu du jeu vu le 2026-11-23 (17 captures Num 0, 22:34 à 22:35)
- Pas de réglage de hauteur ni de distance de la caméra. Commandes : sensibilité caméra 0,5, molette 0,5, axes non inversés.
- Raccourcis (clavier AZERTY) : W = Reset Camera ; Z Q S D et flèches = tourner la caméra ; bouton du milieu = Camera Pan ; X = cacher les arbres proches ; A = Target ; Tab = cible suivante ; **Interact : M** (donnée par Julien le 23/11 à 23:00, case vide avant) ; pas de déplacement au clavier ; Entrée = chat (Maj + Entrée = chat agrandi) ; Maj + E = manger ; I = inventaire ; **« , » = carte** (dit par Julien le 06/12 ; la note du 23/11 disait « . » ; le code du bot utilise déjà « , », code 0x32 ; « . » du pavé numérique en secours pour l'essai) ; F = escalade rapide.
- Le registre dit « raccourcis par défaut » : ce sont donc les touches par défaut du jeu en AZERTY.
- 2026-11-23, 23:00 : Julien a **changé sa barre d'action** (nouvelles actions) et donné **M à Interact**. Le registre (`BindingOverrides_…`) n'est donc plus vide : à relire (liste blanche, jamais le jeton). Nouvelles actions de la barre : à lire dans le prochain journal (« Exemple brut de action_bar_state / ability_state ») ou sur une capture Num 0.
- Lue le 23/11 (journal v0.4.5, session 21) : 1 attaque auto, 2 Shortsword Strike, 3 On Guard, 4 Sprint, 5 Reel In, 6 Let It Run, 7 Hewing Strikes, 8 Heavy Swings, 9 Equip Bone Tipped Arrows, 0 Break the Roots, - et = véhicule ou objet à déployer (cases 11 et 12 : radeau et chariot, **touches interdites au bot**). Sprint toujours reconnu (touche 4).

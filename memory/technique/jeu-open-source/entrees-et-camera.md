# Entrées (touches) et caméra : analyse du dépôt open source

Agent 2 sur 6. Date : 2026-12-06. Source : `references/BitCraftPublic-complet/` (lecture seule).
Suite (questions 3 à 8 et « Pour le bot ») : [entrees-et-camera-suite.md](entrees-et-camera-suite.md).
Chemins courts : `Assets/_Project/` = `AP/`.

## Résumé en 10 lignes

1. Les touches viennent d'un seul fichier : `AP/StaticAssets/InputActions/BitCraft.inputactions` (Input System de Unity). 4 cartes utilisées : Hotkeys, BasicControls, Construction, TextInput. La carte « WASD » existe mais personne ne s'en sert.
2. Les noms de touches Unity sont des **positions physiques US** (cohérent avec les codes de balayage du bot). Exemple : « Z » Unity = touche W de l'AZERTY.
3. Il y a **3 schémas de contrôle** (clic gauche pour bouger, clic gauche pour interagir, WASD). Par défaut : le personnage ne marche PAS au clavier. Les touches A/D/W/S (positions US) tournent et inclinent la caméra.
4. **Interact n'a aucune touche par défaut.** M chez Julien est un remappage. Interact se déclenche au **relâchement** de la touche, au point où se trouve la souris.
5. Remappages : `PlayerPrefs` = registre Windows `HKCU\Software\ClockworkLabs\BitCraft`, clé `EarlyAccess:BindingOverrides_<GUID de l'action>` (JSON). Le jeton est dans la même ruche : ne jamais énumérer ni lire.
6. Caméra : script maison (`CameraController` + `WorldCameraState`), pas Cinemachine. Tangage 0 à 89 degrés, distance 6 à 100, zoom initial 0,5, tangage initial 32 degrés.
7. Recentrage (« Reset Camera », touche Z US = **W AZERTY**) : remet tangage (32), zoom (0,5) et lacet **derrière le personnage** (selon son orientation), en **0,3 s linéaire** (pas 1 s dans le code).
8. Cône de la mini-carte : il ne se met à jour que sur l'évènement `OnRotated`, lancé uniquement par la rotation manuelle. Le recentrage ne le lance pas : c'est la cause du cône figé.
9. Aucune détection de macro ni d'entrée synthétique côté client (seulement la catégorie de signalement joueur « Macroing/Use of Bots »). Côté studio, le temps en ligne est surveillé ([fiche 11](../client-profond/11-regles-du-serveur.md)). Quelques limites de cadence existent (0,2 s, 1 s).
10. Faille possible : non.

## Question 1. Actions d'entrée et touches par défaut

Lecture du tableau : la colonne « AZERTY » est la touche à presser sur le clavier de Julien. « (pos US) » = nom Unity.
Les modificateurs sont **exacts** : un hotkey « sans modificateur » ne marche pas si Maj, Ctrl ou Alt est enfoncé (`TwoOptionalModifiersComposite.cs` compte les modificateurs pressés et exige le nombre exact). Une touche Maj bloquée casse tous les raccourcis.

Équivalences AZERTY utiles : A(US)=Q, Q(US)=A, W(US)=Z, Z(US)=W, M(US)=`,`, `;`(US)=M. Autres lettres identiques. Minus(US)=`)`, Equals(US)=`=`. Haut du clavier 1 à 0 = même position (le bot envoie les codes de balayage).

### Carte BasicControls (monde)

| Action | Défaut (Unity) | AZERTY | Modif. | Effet |
|---|---|---|---|---|
| Move To Cursor | Souris gauche | clic gauche | aucun | Marcher vers le point cliqué (ou maintenir = suivre le curseur) |
| Move On Map | Souris gauche | clic gauche | aucun | Destination cliquée sur la grande carte |
| Target + Move + Interact | Souris droite | clic droit | aucun | Action par défaut sur l'élément visé ; sinon marcher |
| Target + Context Menu | Souris droite | Maj + clic droit | Maj | Cible + menu contextuel du monde |
| Target | Q (pos US) | A | aucun | Sélectionne la cible sous le curseur (sans agir) |
| Interact | **aucune** | (M chez Julien) | aucun | Action par défaut sous le curseur, au relâchement |
| Move | **aucune** | (vide) | aucun | Marche au clavier, relative à la caméra. Remplie seulement par le schéma WASD |
| Cancel Move | aucune | vide | aucun | Arrête le déplacement |
| Camera Rotate | flèches ; A, D, W, S (pos US) | flèches ; Q, D, Z, S | aucun | Lacet (gauche/droite) et tangage (haut/bas). Voir Q3 |
| Camera Pan | Souris milieu | molette cliquée | aucun | Maintenir + bouger = tourner la vue |
| Reset Camera | Z (pos US) | **W** | aucun | Recentrage (Q3) |
| Quick Climb | F | F | aucun | Escalade rapide de la falaise la plus proche (max 2,5) |
| Toggle RP Walk | `\` (pos US) | `*`/`µ` selon clavier (À vérifier) | aucun | Marche lente « RP » (bascule) |
| Region Teleport | T | T | Maj | Voyage inter-régions |
| Auto run | Verr Num | idem | aucun | Désactivé dans le code (gestionnaire commenté) |

### Carte Hotkeys (fenêtres, barre d'action, rapides)

| Action | Défaut (Unity) | AZERTY | Modif. | Effet |
|---|---|---|---|---|
| Action Bar 1 à 9, 0 | 1 à 9, 0 | rangée du haut | aucun | Lance la capacité de la barre (slots 1 à 10) |
| Action Bar Minus / Equal | minus / equals | `)` / `=` (codes 0x0C / 0x0D) | aucun | Slots 11 et 12 de la barre (contenu = choix du joueur) |
| Action Bar Up / Down | PageUp / PageDown | idem | aucun | Change de tiroir de barre |
| Action Bar Drawer 1 à 4 | 1 à 4 | rangée du haut | Ctrl | Choisit le tiroir 1 à 4 |
| Quick Eat (First Food) | E | E | Maj | Mange le 1er aliment trouvé dans les poches |
| Quick Deploy/Store | V (0x2F) | V | Maj | Sort ou range le déployable par défaut (dans 10 cases) |
| Quick Board | B (0x30) | B | Maj | Monte dans / descend du véhicule le plus proche |
| Target Cycling | Tab | Tab | aucun | Cible suivante (max 20 cases) |
| Map | M (pos US) | `,` | aucun | Ouvre/ferme la grande carte |
| Hide Nearby Trees | X | X | aucun | Cache les cimes d'arbres proches |
| Build | B | B | aucun | Mode construction (désactive la carte Hotkeys) |
| Vault | V | V | aucun | Fenêtre des collectibles |
| Inventory / Compendium / Character | I / C / H | idem | aucun | Fenêtres |
| Achievements / Claim / Empire | Y / L / P | idem | aucun | Fenêtres |
| Social / Abilities / QuestLog | O / N / G | idem | aucun | Fenêtres |
| Market Search / Hexite Exchange | J / K | idem | aucun | Fenêtres |
| Traveler Tasks | T | T | aucun | Fenêtre |
| Chat | Entrée | Entrée | aucun | Active le chat |
| Chat (Expanded) | Entrée | Entrée | Maj | Chat étendu |
| Exit / Toggle Settings | Échap | Échap | aucun | Ferme dans l'ordre : carte, fenêtres, capacité, cible... sinon options |
| Inspect Entity Modifier | Alt | Alt | tenue | Mode inspection (curseur « InspectEntity ») |
| Worldspace Tooltips | U (bascule) ; Alt (tenue) | U ; Alt | - | Infobulles en monde |
| Toggle Control / Toggle Shift | Ctrl / Maj | idem | - | Suivent l'état tenu (`IsHoldingControl/Shift`) |
| Toggle Action Bar, Enable Background Mode | aucune | vide | - | Non liées |
| Toggle Cheat, Teleport To Mouse, Toggle Threat | Maj+C, Ctrl+T, F9 | idem | - | Version non production + maître de jeu seulement |
| Toggle User Moderations | M (pos US) | Maj + `,` | Maj | Fenêtre de modération (garde non vue : À vérifier) |

Emotes : Maj + touche d'émote (touches dans les données `EmoteDesc`, À vérifier). Délai 1 s entre deux emotes (`EmoteController.cs`).
Pendant la construction (carte Construction) : Échap ou B = sortir, Maj = chaînage, Alt = inspection. Les hotkeys sont coupés. Placement : Q/E tournent le plan, F ou Échap quittent (`PlaceProjectSiteController.cs`).
Les outils « Blueprint » (F7, F8, etc.) n'existent pas en production (`#if !BITCRAFT_PRODUCTION`).
Gamepad, tactile, XR : ignorés.

### Schémas de contrôle (réglage Touches > « Set Control Scheme »)

Code : `UI/Main/Views/Settings/Settings/Keybindings/KeybindingsScreen.cs`, fonction `SetControlScheme`.

| Schéma | Marche | Interagir | Menu contextuel | Caméra |
|---|---|---|---|---|
| Left click to Move (défaut) | clic gauche | clic droit | Maj + clic droit | Molette cliquée ; A/D/W/S (pos US) et flèches |
| Left click to Interact | Maj + clic gauche | clic gauche | clic droit | Idem |
| WASD | W/A/S/D (pos US), relatif caméra | clic droit (Interact) ; clic gauche = Target | Maj + clic droit | **Clic droit** tenu ; flèches seulement (A/D/W/S retirées) |

Dans le schéma WASD, le lissage de la caméra est coupé (`CameraPanSmoothing` = faux). Dans les deux autres, il est activé.

## Question 2. Touches remappées : où et comment

- Stockage : `PlayerPrefs` Unity. Sous Windows = registre `HKEY_CURRENT_USER\Software\ClockworkLabs\BitCraft` (société `ClockworkLabs`, produit `BitCraft`, dans `ProjectSettings/ProjectSettings.asset`). Les noms de valeurs reçoivent un suffixe `_h<nombre>` ajouté par Unity.
- Clé de touches : `EarlyAccess:BindingOverrides_<GUID de l'action>` (`UserPrefs.cs`, `SaveInputActionOverrides`). `EarlyAccess:` est le préfixe de version (le changer remet tout par défaut).
- Valeur : texte JSON de `InputAction.SaveBindingOverridesAsJson()` (liste de remplacements : action, id de liaison, chemin Unity tel que `<Keyboard>/m`). Champs exacts : À vérifier sur un vrai registre.
- Un seul remplacement enregistré par action. Une action jamais remappée n'a pas de valeur.
- Chargement : au démarrage, `HotkeysActions.LoadKeyOverrides()` relit toutes les actions.
- Autres réglages (même ruche, préfixe `EarlyAccess:`) : `Camera pan sensitivity` (0,5), `Camera pan smoothing` (vrai), `Inverted X Axis`, `Inverted Y Axis`, `Mouse wheel sensitivity`, `Camera collision detection` (vrai), `Lock minimap` (faux), `Reduce motion`, `Animate Map Transition`. Bool = entier 0/1, float = nombre, texte = octets.
- GUID des actions utiles (pour le nom de clé) :
  - Interact `9da4e7b9-c870-4e82-b5b1-6adb020f69f6`
  - Move `fdc0f98f-18eb-448e-bbf8-f703512fb991`
  - Reset Camera `078d15d9-850e-4742-af4f-cb10dfa89ea0`
  - Camera Rotate `63d85b44-2894-4dc3-88b9-eab227bc377c`
  - Camera Pan `8dd43152-734d-4cc0-a148-2bd43648de86`
  - Move To Cursor `0b2ab682-dd03-438a-bf20-772f1a6dadc3`
  - Target `3a092c4b-dec6-4c03-8e89-db10c2b6274d`
  - Target + Move + Interact `a9095d2d-13e8-48c9-9f33-d725f417387a`
  - Target + Context Menu `ff4a0a18-b930-454b-96e2-f45296ce7fa1`
  - Map (Hotkeys) `f2c57dd4-b5dc-4138-866b-9f646dc00861`
  - Quick Deploy/Store `a32c4379-acbc-4c64-a8c7-e61cd920ce05` ; Quick Board `32c08aa0-ce8a-4c23-a631-5413373b68dd`
  - Quick Eat `e63bd7d9-ab68-4701-9ea2-d6c617fbd98f` ; Target Cycling `4c53c997-58da-4550-99dd-ce525c80a8ff`
- **Danger registre** : la clé du jeton s'appelle `EarlyAccess:<url du serveur API>:<e-mail>:AuthToken` : son **nom contient l'e-mail de Julien**. Il y a aussi `EarlyAccess:Email` et `EarlyAccess:DiscordToken`. Ne jamais énumérer la ruche entière. Lire seulement les clés dont le nom commence par `EarlyAccess:BindingOverrides_`.

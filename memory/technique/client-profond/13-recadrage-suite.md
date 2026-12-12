# Fiche 13, suite : fichiers et décisions, en détail

Complète le [recadrage](13-recadrage.md). Écrite pour l'agent qui codera. Comptage du 12/12 sur la v0.4.59 : 26 230 lignes de C# dans `src/`, dont 7 923 dans `MainWindow*.cs`, et 10 402 lignes de tests. Rien n'est appliqué : attendre les réponses de [Q-036](../../questions-ouvertes/Q-036-recadrage-apres-analyse.md).

## 1. Que devient chaque fichier

### 1.1 À jeter

| Fichiers | Lignes | Quand | Raison |
|---|---|---|---|
| `Input/Human/MovementTester.cs`, `HumanCamera.cs` | 286 | étape 1 | banc d'essai fini (D-035) ; personne d'autre ne s'en sert |
| `Perception/Hud/ProfessionGaugeReader.cs`, `ProfessionIconTemplates.cs`, `GlyphReader.cs`, `GlyphTemplates.cs`, `PositionFilter.cs` | 656 | étape 1 | plus appelés par le bot, seulement entre eux (recherche du 12/12) ; retirer aussi leurs tests et `tools/ModelesChiffres` |
| `Server/Aim/CameraLearner.cs`, `CameraModel.cs`, carte « Caméra » de la fenêtre | 602 + partie de `MainWindow.Camera.cs` | étape 3 | la formule exacte est connue (fiche 4) |
| `Perception/Screen/OutlineScan.cs`, partie recherche de `OutlinePick.cs`, `PredictedFraction` et `Bearing` de `HoverOutline.cs` | ≈ 400 | étape 3, **après** un essai réussi | balayage et angle faux |
| `Server/World/GptChat.cs`, `ChatGuard.cs`, `ChatPhrases.cs`, `ChatStyle.cs`, `ChatTypos.cs`, `Phrases/`, `MainWindow.Chat.cs` | 1 687 | si choix L = oui | réponses automatiques |

Pièges :
- `MainWindow.Camera.cs` contient aussi l'écoute de la souris et de W : **à garder**, dans un fichier à part.
- `Perception/Screen/ChatInput.cs` voit le chat ouvert : c'est une sécurité, **à garder** même sans « @GPT ».
- `GptChat.cs` est aussi utilisé par `ChatArchive.cs`, `Queries.cs` et `ServerReader.cs` : en sortir d'abord le type des messages.
- `MinimapCone.cs` sert aussi de preuve « en jeu » (goutte bleue) : garder cette partie, jeter la lecture du cône après W.
- La recherche de fichiers inutilisés se fait par nom de type. Confirmer par une compilation.

### 1.2 À réécrire ou déplacer

| Aujourd'hui | Lignes | Devient |
|---|---|---|
| `MainWindow.FirstHit.cs` | 575 | Moteur, étape « frapper » ; visée dans Calcul |
| `MainWindow.Travel.cs`, `Server/World/Travel.cs` | 824 + 422 | Moteur « aller » ; Calcul « trajet » ; fuite à part |
| `MainWindow.Resume.cs`, `HarvestResume.cs` | 194 + 278 | Moteur « couper » ; la règle d'endurance est gardée |
| `MainWindow.Harvest.cs`, `MainWindow.Abilities.cs`, `MainWindow.Meals.cs` | 232 + 286 + 266 | Moteur ; `AbilityPlanner`, `MealPlanner` gardés |
| `MainWindow.Reach.cs`, `HarvestReach.cs`, `ResourceApproach.cs` | 82 + 128 + 172 | Calcul « choix de l'arbre » |
| `FacingTracker.cs` | 82 | Calcul « cap », avec les vraies longueurs (5,7735 et 5,0) |
| `ServerReader.cs`, `Queries.cs`, `TableCache.cs`, `ServerMessages.cs` | 804 + 209 + 68 + 151 | Monde : un abonnement par morceau, ajouté puis retiré |
| `PlayerSnapshot.cs`, `PlayerActivity.cs` | 242 + 252 | Monde : heure du serveur, position interpolée, résultat de l'action |
| `TerrainMap.cs`, `HudCoordinates.cs`, `GameLight.cs` | 336 + 45 + 57 | Monde : **une seule** conversion vers la grande case (fiche 10, 2.2) |
| `ResourceMemory.cs` | 282 | Monde : repousse « dans le morceau », plus « sur place » |
| `Inventories.cs` | 178 | Monde : rang des cases, volume, bourse et objets perdus à part |
| `GameWindows.cs`, `ScreenVeil.cs`, `GameScreenClassifier.cs`, `ScreenSituation.cs` | 211 + 53 + 171 + 99 | Confirmation : cadres de 4 px, HUD fixe, états nommés |
| `TaskJournal.cs` | 257 | coups comptés sur `was_consumed`, couche `Base` |
| `ActionController.cs` | 852 | gardé ; ajouter Maj, Ctrl, Alt relâchées, clic de moins de 0,3 s, cases de la barre contenant un véhicule ou une monture |

### 1.3 À garder tels quels
- `Auth/`, `SpacetimeConnection.cs`, `Schema.cs`, `Row.cs`, `RegionFinder.cs`, `ServerEndpoints.cs`.
- `Core/` en entier (journal, surveillance, sécurité, overlay) : il accueille le Moteur et le Calcul.
- `GameData/` ; `HumanMouse.cs`, `InputSender.cs`, écoutes du clavier et de la souris ; capture de l'écran.
- `InteractCheck.cs`, `PlayerEvents.cs`, `IdleWatch.cs`, `ActionBar.cs`, `PlayerBuffs.cs`, `GroundBags.cs`.
- Carte, inventaire, voyageurs, marché : **gelés**. On les répare, on n'ajoute rien avant la v0.5.

## 2. Les modules, avec leurs contrats

### 2.1 Monde
- **Heure** : écart PC − serveur mesuré en continu ; toutes les comparaisons passent par lui. Méthode à trouver : le jeu fait 20 demandes et garde la médiane (fiche 1) ; le bot peut partir des heures écrites par le serveur. À vérifier.
- **Position** : `location + (destination − location) × avancement` (fiche 5, 2.6). Arrêt = position égale à destination.
- **Morceaux** : 3 × 3 autour du joueur. S'abonner aux nouveaux, attendre, puis quitter les anciens. Requêtes identiques à celles du jeu.
- **Lecture seule par construction** : aucun code d'appel de reducer. Un test le vérifie sur les messages sortants.
- À ajouter : `enemy_state`, `target_state` du morceau, `threat_state`, `enemy_desc`, `light_source_state`, `character_stats_state`, `player_settings_state`, `regional_bank_state`, `lost_items_state`, `resource_growth_timer`, `footprint_tile_state`, `building_state`.

### 2.2 Calcul (fonctions pures)

| Fonction | Entrée → sortie | Fiche |
|---|---|---|
| Visée | personnage, sol, cap, arbre → pixel, largeur, arbre caché ou non | 4 |
| Récolte | vie, puissance, vitesse, endurance, repas → coups, pauses, heure de fin, XP, butin | 6 |
| Place | sac, chariot, butin attendu → coups avant perte | 6, 7 |
| Trajet | relief, eau, obstacles → chemin ou non, durée | 5 |
| Danger | ennemis, lumière, heure → vigilance, fuite, direction | 9 |
| Temps en ligne | `time_signed_in`, `sign_in_timestamp` → total du jour | 11 |

### 2.3 Moteur
Une étape = `condition de départ`, `geste`, `preuve`, `délai`, `raison d'échec`.

| Étape | Geste | Preuve sur le serveur | Échec |
|---|---|---|---|
| aller | clic au sol, ou carte | position = destination, à portée | « arrêté au plus près », « infranchissable », « remis en arrière » |
| frapper | W, souris, contrôle de l'écran, M | `target_state` = arbre **et** action « Extract » | autre objet = arrêt ; rien = un autre point de visée, une fois |
| couper | aucun | `was_consumed` passe à vrai | aucun coup après 2 durées ; `last_action_result` ≠ « Success » |
| attendre | aucun | endurance ≥ seuil | pas de bonus de nourriture : le dire (18 min au lieu de 41 s) |
| capacité | touche de la case | `ability_state` et bonus | pause 5 min, décision recalculée |
| fuir | clic au sol loin de l'ennemi | `threat_state` vide, aucun ennemi à 14 cases | 20 s, ou vie < 50 % : quitter (choix I) |
| déposer | bandeau BANK, Maj + clic | sac − n, banque + n | rien en 2 s = arrêt |
| quitter | menu du jeu | plus de `signed_in_player_state` | prévenir Julien |

Priorités : sécurité (touches de Julien, écran, voile) > danger > survie (faim) > tâche.

### 2.4 Confirmation
1. **Puis-je agir ?** HUD fixe présent, aucun cadre de fenêtre, pas de chat, carte, construction, dialogue ni voile. Inconnu = non.
2. **Bon objet ?** Contour vert au point calculé et, si l'essai le confirme, curseur « hache » lu par Windows.

### 2.5 Rejeu
- Enregistrer messages du serveur, décisions et captures utiles d'une vraie session, en local seulement.
- **Jamais** le jeton, l'e-mail ni le chat dans l'enregistrement. Rien dans Git (dépôt public) ; pour un test versionné, un extrait nettoyé à la main.
- Le moteur reçoit l'heure de l'enregistrement (`IClock` existe déjà).

## 3. Lecteur du serveur : pourquoi changer D-101

| Critère | Notre lecteur, amélioré | SDK officiel |
|---|---|---|
| Cause des pointes de mémoire (tout redemandé) | corrigée par les abonnements par morceau | corrigée aussi, si on écrit les mêmes abonnements |
| Taille des messages | texte JSON, plus gros | binaire, plus petit (gain non mesuré) |
| Types | lus par nom de colonne | vérifiés à la compilation |
| Mise à jour du jeu | schéma relu en ligne à chaque connexion | classes du dépôt public, qui peut être en retard : lecture cassée possible |
| Appels d'action | aucun code pour cela | `autogen/Reducers` à exclure et à bloquer |
| Travail | moyen | grand, plus une période à deux lecteurs |

Première chose à faire à l'étape 5 : un essai court, jeu fermé. L'hébergeur accepte-t-il l'ajout et le retrait d'abonnements séparés au format actuel ? **Non** → essayer le SDK. Le comportement du SDK face à un schéma différent est un raisonnement, pas un essai : À vérifier dans ce cas.

## 4. Contenu exact de l'étape 1

Dans l'ordre du tableau des défauts ([fiche 12](12-controle.md), section 5) :
1. écran inconnu bloquant, fenêtres cherchées dans tous les cas, cadres de 4 px (n° 1, et les fenêtres du n° 12) ;
2. heure du serveur et 1,5 s de marge sur les recharges (n° 2) ;
3. `Walking` = position ≠ destination ; ne plus remplacer le but par la fin du segment (n° 3) ;
4. pause des capacités respectée (n° 7) ;
5. vie en baisse : faim ou climat distingués par les bonus et la satiété (n° 8) ; la menace viendra à l'étape 6, donc **dans le doute, on garde l'arrêt** ;
6. cases interdites d'après `action_bar_state` (n° 13) ;
7. temps en ligne du jour affiché (n° 15) ;
8. coups comptés juste, bourse à part, repousse « dans le morceau » (n° 10 et 14) ;
9. code mort retiré.

Les n° 4 (visée) et 9 (grande case) vont avec l'étape 2, le n° 11 avec l'étape 5, le n° 5 avec l'étape 6, le n° 6 avec l'étape 8.

## 5. Les décisions, une par une

Proposition seulement. « Gardée » = rien à faire. Aucun fichier de décision n'a été modifié.

### Gardées
| Décisions | Note |
|---|---|
| D-001, D-002, D-003 | D-001 dit déjà « supervision constante, sessions courtes » |
| D-004, D-022 | l'arrêt sur « écran inconnu » devient réel (choix D) ; 15 min par défaut |
| D-005, D-006, D-009, D-011, D-013, D-014, D-015 | |
| D-017, D-019, D-021, D-023, D-026, D-031 | |
| D-025, D-028 | nuit : prévenir des ennemis en plus ; endurance précisée par D-110 |
| D-029 | critère gardé ; les ennemis sont lus sur le serveur, plus sur les triangles rouges |
| D-037 | suffisant : ne plus y passer de temps |
| **D-039, D-044, D-045** | le cœur du projet |
| D-040, D-076 | Release suivante : étape 9 |
| D-042, D-046, D-047 | |
| D-052 | fenêtres bloquantes : renforcé ; la visée par le cône est remplacée |
| D-062, D-063, D-065, D-066, D-070, D-073 | interface et carte |
| D-078, D-079, D-083, D-084, D-085, D-087, D-088 | |
| D-091, D-092, D-096, D-097, D-098, D-099 | D-099 : recharge à l'heure du serveur ; D-096 : recherche à l'écran remplacée |
| D-100, D-102, D-103, D-104, D-108, D-109 | |
| D-111 | vraie pour l'affichage N / E ; **pas** pour le terrain (fiche 10) |
| D-114, D-115 | données du serveur : en faire la source principale |

### À revoir avec Julien
| Décision | Ce qui changerait | Choix |
|---|---|---|
| D-007, D-048 | l'écran : « puis-je agir ? » et « bon objet ? », contour et curseur | D |
| D-016 | n'importe quelle banque de la région, si les banques deviennent régionales | — |
| D-024 | ajouter clic au sol, Maj + clic, `Ctrl + 1`, Échap | fiche 12 |
| D-027 | troncs gardés dans le chariot | G |
| D-030 | Maj + clic au lieu de « Transfer » | K |
| D-033 | source = serveur, communautaire en secours | — |
| D-034 | un jeune arbre vaut presque un mûr en XP par minute : choisir au rendement | — |
| D-043 | onglets réels : Bot, Personnage, Marché, Voyageurs, Carte, Paramètres | — |
| D-054 à D-061 | réponses automatiques retirées ; garder de D-056 la caméra sans adoucissement, de D-057 le rôle de W | L |
| D-068 | archive du chat : sans lien avec la récolte, gelée | L |
| D-071 | abonnements séparés par morceau | F |
| D-072 | 1 h au plus au lieu de 30 min à 4 h au hasard ; la fuite est gardée | B |
| D-074 | clic au sol si visible, « Set destination » pour le loin | — |
| D-086 | marches jusqu'à 6 ; « Go Home » si ennemi proche ; fuite par clic | J |
| D-089 | vie en baisse ≠ toujours une attaque | — |
| D-093 | premier coup gardé ; objectif de nuit changé | A |
| D-095 | déconnexion à la fin gardée ; 4 h → durée du choix B | B |
| D-101 | étape 1 ajoutée, SDK remplacé par notre lecteur | F |
| D-110 | métier et endurance gardés ; « repousse sur place » faux | — |
| D-112, D-113 | voile recalculé (fiche 8, 2.6) | D |

### Remplacées quand l'étape 3 sera réussie
D-036 (viser le plus grand, lire, annuler), D-049 (caméra apprise par les clics), D-080 et D-082 (reprise au point de la souris), D-105 (cap corrigé), D-106 et D-107 (taches vertes : il reste un seul contrôle au point calculé).

### Déjà remplacées, terminées ou hors du bot
- Remplacées : D-008 (de fait, par D-033), D-010 (en partie), D-012, D-018, D-020, D-032, D-041, D-050 (en partie), D-051, D-053 (de fait, par D-104), D-069 (par D-099), D-075 (zone, par D-098), D-094 (par D-104).
- Terminées : D-035, D-064, D-067, D-081, D-090 et D-077 (site des recettes, autre session).
- En pause : D-038 (exploration), jusqu'après la v0.5.

## 6. Correspondance des questions

| Recadrage | Fiche 12, section 6 |
|---|---|
| A, B, C, D, E, M | 1, 2, 3, 4, 5, 6 |
| H, I, J, K, L | 13, 8, 9, 18, 11 |
| « Retaliate » | 7 |
| Petits réglages | 10, 12, 14, 15, 16, 17 |
| Deux faits | 19, 20 |

F et G sont nouvelles.

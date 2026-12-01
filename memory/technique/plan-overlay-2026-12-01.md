# Chantier « overlay » du 2026-12-01 (de 9 h à 18 h, tâches planifiées)

Demande de Julien (1er décembre, 8 h 25, avant de partir au travail) : un overlay **beaucoup plus grand, plus simple à utiliser, plus moderne**, avec une belle charte de couleurs et plus de menus. Le travail est découpé en tâches lancées chaque heure, de 9 h à 18 h, qui travaillent seules. Julien teste le soir.

Julien a donné toutes les autorisations pour lancer ces tâches. C'est une exception, **pour ce chantier seulement**, à la règle « pas de session automatique ».

Pour les questions, Julien a dit : « la réponse recommandée est la meilleure ». Les choix ci-dessous sont donc pris sans lui demander, et seront présentés le soir.

## Contraintes qui ne changent pas
- Touches : seulement **F1 à F8**, prises quand le jeu est la fenêtre active (`GameHotkeys`).
  - F1 : afficher ou masquer le menu.
  - F2 : précédent ; F4 : suivant.
  - F3 : valider ; F5 : retour.
  - F6 : changer la valeur.
  - F7 : pause ou reprise ; F8 : arrêt.
- La fenêtre laisse passer les clics, ne prend jamais le clavier et reste **exclue des captures**. Le bot ne la voit pas ; Julien la voit.
- Le serveur reste en lecture seule (D-039). Pas d'injection, pas de modification du jeu.
- Français partout sauf le code (D-019).
- **Ne jamais lancer le bot ni le jeu, ne jamais fermer un programme de Julien.** Pas d'essai réel aujourd'hui : Julien teste le soir.

## Choix faits (réponse recommandée)
1. **Place** :
   - le menu devient un **panneau vertical à gauche de l'écran**, centré en hauteur, qui ne couvre ni la barre d'action ni la mini-carte ;
   - la pastille d'état reste en bas, mais plus grande ;
   - un réglage permet de mettre le panneau au centre ou à droite.
2. **Taille** : réglage « Taille » (S, M, L, XL), **L par défaut** (environ 1,5 fois l'actuel). Changé par F6 dans Réglages et dans l'onglet OPTIONS.
3. **Charte** :
   - fond bleu nuit translucide (#0B1828, environ 88 % d'opacité) ;
   - or BitCraft pour les titres et la sélection (#D2B65D) ;
   - texte crème (#E9DFC4) ;
   - états : vert (#81C995) = actif, ambre (#FDD663) = en attente, rouge doux (#F28B82) = alerte, gris (#9AA0A6) = coupé ;
   - coins arrondis (12 px), ombre douce ;
   - icônes « Segoe Fluent Icons », ou « Segoe MDL2 Assets » si absente ;
   - police Segoe UI ou Segoe UI Variable.
4. **Navigation** :
   - liste verticale ; F2 et F4 montent et descendent ;
   - la ligne choisie est surlignée en or ;
   - un fil d'Ariane en haut (« Menu › Tâches ») ;
   - une **barre des touches** toujours visible en bas du panneau (pastilles « F2 ▲ », « F4 ▼ », « F3 OK »…).
5. **Pages du menu** :
   - **Tâches** : récolter du bois, aller à l'arbre le plus proche (palier changé par F6).
   - **État** : vie, endurance, faim (barres), tâche en cours, arbre et sa santé, temps.
   - **Inventaire** : remplissage du sac, du chariot et de la chèvre (barres), derniers objets gagnés.
   - **Réglages** :
     - repas auto, reprise des récoltes, déplacements, capacités auto ;
     - taille, position et opacité de l'overlay.
   - **Journal** : les 6 derniers événements importants (début ou fin de tâche, premier coup, alertes).
   - **Système** : CPU et RAM du bot et du jeu, état du serveur et de l'écran.
6. **Pastille d'état** (toujours visible, en bas) :
   - voyants serveur, écran et repas en pastilles de couleur ;
   - une ligne « ce que fait le bot » ;
   - une barre de progression de la tâche (santé de l'arbre) ;
   - le compte des arbres coupés pendant la session.
7. **Notifications** (bulles qui s'effacent seules après 4 s, 3 au plus) :
   - fin de tâche, premier coup réussi, alerte, pause ou arrêt.
8. **Finition** : fondu court à l'ouverture et à la fermeture du menu ; aucun dessin inutile toutes les 500 ms (la vue n'est refaite que si le contenu change) ; affichage correct en 1920 × 1080 et en 2560 × 1440 (DPI).

## Découpage et avancement

Chaque tâche fait **la première étape « À faire »** du tableau, puis la passe à « Fait » (avec le commit). Si elle a le temps, elle fait la suivante.

| Étape | Prévue à | Contenu | État |
|---|---|---|---|
| 1 | 9 h | Charte : `OverlayTheme` (couleurs, polices, tailles selon S, M, L, XL, icônes) ; réglages `OverlayScale`, `OverlayPosition`, `OverlayOpacity` dans `LocalSettings` ; `OverlayWindow` passe par le thème (rien d'autre ne change). Tests. | Fait (commit 3a6812d) |
| 2 | 10 h | Modèle du menu (`Core/Overlay/OverlayMenu.cs`) : entrées typées (action, interrupteur, choix à valeurs avec F6), pages Tâches, État, Inventaire, Réglages, Journal, Système ; navigation verticale ; fil d'Ariane ; texte de la barre des touches. Comportement des touches gardé. Tests. | Fait (commit f4881c9) |
| 3 | 11 h | Vue du menu : panneau vertical (titre, fil d'Ariane, lignes avec icône, valeur à droite, sélection en or, barre des touches en pastilles) ; placement gauche, centre ou droite ; mise à l'échelle. | Fait (commit f8fff4e) |
| 4 | 12 h | Pastille d'état repensée : voyants en pastilles, ligne d'activité, barre de progression (santé de l'arbre), arbres coupés dans la session. | Fait (commit 3ca92ad) |
| 5 | 13 h | Pages État et Inventaire remplies avec les données du serveur (vie, endurance, faim ; sac, chariot, chèvre ; derniers objets). | Fait (commit 9f05449) |
| 6 | 14 h | Réglages complets dans le menu (F6) et dans l'onglet OPTIONS de la fenêtre du bot : taille, position, opacité, capacités auto ; gardés dans `config.local.json`. | Fait (commit aa4a2cc) |
| 7 | 15 h | Notifications (bulles) et page Journal (6 derniers événements). | Fait (commit 6c44f58) |
| 8 | 16 h | Finition : fondu, ombre, DPI, la vue n'est refaite que si le contenu change, pas de chevauchement avec l'interface du jeu. | Fait (commit d201c1a) |
| 9 | 17 h | Revue complète du chantier : relecture du code, tests, correction des défauts, `architecture-suite.md` (section 44). | Fait (commit 97d30f9) |
| 10 | 18 h | Version **0.4.42** : `Directory.Build.props`, message de version, `tools/publier-version.ps1` (seulement si le bot est fermé), journal de la session, résumé global, **message de bilan pour Julien** avec l'essai à faire le soir. | Fait (v0.4.42) |

## Règles pour chaque tâche
- Commencer par `git pull --rebase --autostash`.
- Verrou : `artifacts/chantier-overlay.lock`, ignoré par Git.
  - S'il existe et date de **moins de 55 minutes**, une autre tâche travaille : s'arrêter tout de suite, sans rien toucher.
  - Sinon, l'écrire avec l'heure et le numéro de l'étape ; le supprimer à la fin, même en cas d'échec.
- Travailler 45 minutes au plus.
- Compiler sans avertissement. Tous les tests doivent passer : `dotnet test tests/BitcraftBot.Tests`.
- Si les tests échouent et ne peuvent pas être réparés, annuler les changements de l'étape (`git checkout -- <fichiers>`), noter la raison dans le tableau (« Bloqué : … ») et s'arrêter.
- Ne commiter que ses propres fichiers (`git status` avant `git add`) : jamais `.claude/`, `website-recipes/` ni `memory/site-recettes/`.
- Message de commit en français, préfixé « overlay étape N : ». Puis `git pull --rebase --autostash` et `git push`.
- Ne pas fabriquer de .exe avant l'étape 10.
- Ne rien envoyer au serveur ; ne pas lancer le bot ni le jeu.

## Notes des tâches
- Étape 1 (9 h) : `Core/Overlay/OverlayTheme.cs` (couleurs, échelles S à XL, opacité, réglages lus), `App/OverlayStyle.cs` (pinceaux WPF), 3 réglages dans `LocalSettings`, `OverlayWindow` passe par la charte. Tailles et placement inchangés ; l’échelle sera appliquée à l’étape 3. À vérifier : présence des polices « Segoe UI Variable » et « Segoe Fluent Icons » sur le PC de Julien (repli prévu).
- Étape 2 (10 h) : `OverlayMenu` à 6 pages (Tâches, État, Inventaire, Réglages, Journal, Système), entrées typées (Action, Toggle, Choice, Info), fil d'Ariane « Menu › Page », `KeyHints` (barre des touches), icônes par page ; F6 sur Taille, Position, Opacité cycle et enregistre (`OverlayTheme.Next*`). Les pages d'information attendent leurs lignes (étapes 5 et 7 : `StateLines`, `InventoryLines`, `JournalLines`, `SystemLines`) ; la vue actuelle (étape 3) reste horizontale et n'applique pas encore taille/position/opacité.
- Étape 3 (11 h) : le menu a sa propre fenêtre `OverlayMenuWindow` (panneau vertical : titre, fil d'Ariane, lignes avec icône et valeur à droite, sélection en or, pastilles de touches), placée par `Core/Overlay/OverlayLayout.cs` (gauche, centre ou droite ; centré dans la bande libre de 10 % à 86 % de la hauteur, donc ni mini-carte ni barre d'action). `OverlayNative` regroupe le style commun (clics traversants, hors capture). Taille, position et opacité sont appliquées ; la vue n'est refaite que si son contenu change. `OverlayWindow` ne garde que la pastille. Reste : pastille agrandie (étape 4). À vérifier en jeu : la bande libre ne gêne pas l'interface réelle, polices présentes.
- Étape 4 (12 h) : pastille repensée (`App/OverlayWindow.cs`) : trois voyants en pastilles de couleur (serveur, écran, repas), ligne d'activité (rouge doux si alerte), barre de progression = santé restante de l'arbre surveillé (vert, ambre sous 35 %, rouge sous 15 %), pied « N arbres coupés · CPU/RAM ». Taille et opacité appliquées. Logique testable dans `Core/Overlay/OverlayPill.cs` (`TreeRemaining`, `TreesText`, niveaux des voyants, `TreeCounter`). Reste : étape 5. À vérifier en jeu : la santé lue sur le serveur baisse bien à chaque coup (sinon la barre reste pleine) ; la pastille agrandie ne gêne pas l'interface.
- Étape 5 (13 h) : `Core/Overlay/OverlayInfo.cs` (barres de texte, pages État et Inventaire, `RecentGains`) branché dans `MainWindow.Tasks.cs` et `MainWindow.OverlayMenu.cs`. Reste : étape 6. À vérifier en jeu : le serveur ne distingue pas chariot et chèvre (une seule ligne « Chariot et monture ») ; le sac et la ceinture comptent les cases pleines sur le total de cases.
- Étape 6 (14 h) : page Réglages complétée par « Capacités auto » (`OverlayCommand.ToggleAbilities`, comme la case de l'onglet OPTIONS) ; l'onglet OPTIONS a un bloc « Overlay du jeu » (listes Taille, Position, Opacité, `OverlayOption_Changed`) synchronisé avec F6 dans le menu ; tout est gardé dans `config.local.json`. Opacité limitée aux 5 valeurs du menu (`NearestOpacity`). Reste : étape 7. À vérifier en jeu : l'onglet et le menu restent bien d'accord après un changement des deux côtés.
- Étape 7 (15 h) : `Core/Overlay/OverlayEvents.cs` (`OverlayJournal` : 6 derniers événements, plus récent en haut, répétition immédiate ignorée ; `OverlayToasts` : 3 bulles au plus, 4 s), `App/OverlayToastWindow.cs` (bulles en haut au centre du jeu, clics traversants, hors capture), `NotifyOverlay` dans `MainWindow.Overlay.cs`. Événements branchés : tâche lancée (journal seul), fin de tâche ou de récolte, premier coup, refus, pause et arrêt. La page Journal et les pages d'information se rafraîchissent maintenant à chaque tick quand le menu est ouvert. Reste : étapes 8 à 9. À vérifier en jeu : position des bulles (6 % du haut) sans gêner l'interface du jeu.
- Étape 8 (16 h) : fondu de 140 ms à l'ouverture et à la fermeture du menu et des bulles (`OverlayNative.FadeIn/FadeOut`), ombre douce autour du panneau du menu (marge transparente de 14 DIP déduite du placement), bulles placées par `OverlayLayout.ToastOrigin` (au centre ; à droite si le menu est au centre, donc plus de chevauchement ; toujours dans la zone du jeu). DPI déjà correct (manifeste PerMonitorV2 + conversion en DIP) ; vues déjà refaites seulement si le contenu change. Reste : étape 9 (revue). À vérifier en jeu : le fondu n'est pas saccadé, l'ombre est bien visible sur fond transparent, bulles sans gêne en 2560 × 1440.
- Étape 9 (17 h) : revue du code de l'overlay (Core, App, tests) ; seul défaut : trois couleurs d'état en double dans `MainWindow.Overlay.cs`, désormais prises dans `OverlayStyle`. Section 44 d'`architecture-suite.md` complétée. 871 tests passent, 0 avertissement. Reste : étape 10 (18 h). À vérifier en jeu : teinte du voyant repas identique aux autres voyants.
- Étape 10 (18 h) : v0.4.42 fabriquée (873 tests, 0 avertissement, .exe dans artifacts/release, pas de Release GitHub). Bilan : memory/echanges/2026-12-01-bilan-overlay.md. Journal : memory/journal/2026-12-01-chantier-overlay.md. Chantier terminé ; reste l'essai de Julien le soir.

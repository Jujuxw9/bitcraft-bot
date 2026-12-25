# D-144 — Jeu planté en pleine nuit : relancé par Steam jusqu'à 6 fois (3 avant le 25/12)

- **Statut** : Choix de Claude, à confirmer par Julien après un essai (Julien absent du 24 au 26/12, aucune question : choix simple et réversible)
- **Date** : 2026-12-24
- **Validée par** : plan validé par Julien le 24/12 à 15h48 (« jeu qui plante » dans la nuit du 24 au 25)
- **Liens** : complète D-142 (point 4 : jeu relancé par Steam) et D-133 (« le bot se relance toujours »)

## Constat (code du serveur BitCraftPublic, `lib.rs` identity_disconnected → `player/sign_out.rs` ; rien vu en jeu)
- Un jeu planté sort le personnage **sans raison** : aucune ligne « signed out », aucun voile. Le lecteur du bot reste sain. Le bot ne voit donc ni déconnexion ni panne du serveur : seulement des gestes refusés (« jeu introuvable »).
- La coupe en cours est annulée ; le personnage reste sur sa monture, puis les véhicules sont cachés après un délai propre à chacun (passagers descendus) et réapparaissent à la même place à la reconnexion.
- Simulateur (famille « plantage », profil dur, 12 nuits) : 4 réussies sur 12. Le jeu n'était relancé qu'**une fois par attente** : replanté pendant son chargement, ou Steam qui n'ouvre rien = 2 h d'attente et nuit perdue.

## Décision
1. Processus du jeu absent au moment de l’arrêt du cycle, sur un geste raté (« jeu introuvable »), = cause « jeu fermé ou planté », relançable (avant : jugé définitif si l'écran avait été lu moins de 4 s avant). Un arrêt plus fort (F8, Julien, objet perdu, arbre interdit, arrêt de sécurité) garde la main. Comme une panne du serveur, le plafond de 6 relances par heure fait attendre, il n'arrête pas la nuit.
2. Pendant l'attente : jeu relancé par Steam **3 fois au plus, 5 min au moins entre deux**, toujours seulement si aucun jeu ne tourne (jamais deux jeux), bot connecté avant (D-133).
3. Gardien : à chaque lancement par le bot, l’ancien numéro de processus du jeu est oublié ; seul un jeu ouvert dans les 10 min qui suivent le lancement est adopté (jamais celui de Julien le matin). Avant, le jeu relancé n'était jamais retenu et le gardien le prenait pour celui de Julien : plus aucune relance du bot de la nuit.

## Alternatives écartées
- Relancer sans limite : risque de boucle si Steam ou le jeu sont cassés (mise à jour, compte). 3 essais en 10 min suffisent dans le simulateur.
- Fermer et relancer le jeu soi-même : jamais (règle : ne fermer aucun programme de Julien).

## Conséquences
- Simulateur, mêmes graines : dur 4/12 → 11/12, réaliste 12/12 → 12/12 ; autres familles identiques. La nuit ratée restante : 2 replantages au chargement puis Steam muet dans la même attente (malchance du profil dur).
- **À voir en jeu** : délai réel du lancement par Steam, écran à l'ouverture (accueil ou autre), véhicules après la reconnexion. Fréquences du simulateur INVENTÉES.

## Mise à jour du 25/12 (grande série v0.5.28, fil « Corriger les nuits dures ratées en v0.5.28 »)
- Constat : 5 nuits « plantage » et « toutes » en dur perdues de la même façon : les 3 essais partaient dans les 10 premières minutes (jeu replanté au chargement, Steam muet), puis 2 h d'attente sans rien tenter.
- Point 2 changé : **6 essais au plus par attente, étalés sur l'heure** (0, 5, 10, 20, 35 et 60 min), toujours seulement si aucun jeu ne tourne. Choix de Claude, à confirmer par Julien.
- Mêmes graines, plantage dur 74001-74020 : 15 → 19 réussies (74001, 74008, 74010, 74017 gagnées). Reste 74004 (règle « 12 lancements par nuit au plus » du simulateur dépassée : 13).

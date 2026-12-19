# E-006 — Gardien Windows : relancer le bot s'il plante

- **Version visée** : v0.5.9 (avec E-002 à E-005), branche `claude/project-thread-sso23u`, pas sur `main`
- **État** : priorité de Julien du 18/12 (« le gardien séparé, ok, mais à voir… je sais pas comment techniquement l'implémenter ») ; plan du week-end (approche n° 2 de `weekend/08a-approches.md`). **Rien n'est installé sur le PC** : Julien l'installera lui-même (marche à suivre : [technique/gardien-installation.md](../technique/gardien-installation.md)). **Go de Julien nécessaire avant la fusion.**

## Le principe, en clair
Le bot écrit toutes les 30 s un petit fichier « signal de vie » (`signal-de-vie.json`, à côté du bot) : « je suis vivant, il est telle heure, je fais telle tâche ». Un **petit programme à part**, le gardien (`Gardien-BitcraftBot.exe`), est lancé par le **Planificateur de tâches de Windows** toutes les 5 minutes. Il lit ce fichier, regarde les programmes ouverts, et décide : rien à faire, ou relancer.

## Ce que fait le gardien (une décision, puis il se ferme)
1. **Ne fait rien si** : pas de signal de vie ; **pas de récolte en cours au dernier signal** (bot sans tâche ou en pause F7) ; **« Garde de nuit » éteinte** (OPTIONS, éteinte par défaut ; **s'éteint seule après 12 h**) ; bot fermé proprement ; bot **bloqué** pour une raison qu'une relance ne réglerait pas (connexion au serveur impossible, jeu déjà lancé au démarrage) ; **session Windows verrouillée** ; **souris ou clavier touchés depuis moins de 10 min** ; **un autre bot tourne, au moindre doute** (notre bot en double, dossier `experimental-bitcraft-bot`, ou tout programme dont le nom contient « bitcraft » hors du jeu et du gardien) ; **un jeu que le bot n'a pas lancé est ouvert** (celui de Julien) ; bot qui démarre (5 min de grâce) ; bot vivant (signal de moins de 3 min **et** fenêtre qui répond).
2. **Relance si** le bot a disparu (plantage) ou s'il est figé (signal de plus de 3 min, ou fenêtre qui ne répond plus) : il arrête le bot figé et attend qu'il soit bien fermé, **ferme proprement le jeu lancé par le bot** (jamais de fermeture forcée ; pas fermé en 30 s = pas de relance), attend 10 s, puis lance le bot avec `--reprise-gardien`. Le bot se connecte, lance le jeu, y entre seul, puis **reprend la récolte seulement depuis un point de reprise valable** (E-003, revérifié sur le serveur) ; sans point valable : pas de récolte, il attend Julien.
3. **Attente qui s'allonge** entre deux relances (D-133) : 5, 10, puis 15 min ; jamais d'abandon.
4. **Un seul bot à la fois** : le bot refuse de s'ouvrir s'il tourne déjà ; un seul gardien à la fois.
5. Chaque décision est écrite dans `journaux/gardien.log` (bilan du matin).

## Ce qui ne change pas / limites
- Le gardien ne clique jamais dans le jeu et n'envoie rien au serveur. Il ne touche qu'au bot et au jeu lancé par le bot, et seulement garde allumée.
- Pas de « geste anti-déconnexion » : le serveur déconnecte après 30 min sans action ; pendant une coupe le bot agit sans cesse (à vérifier : une coupe longue compte-t-elle comme action ?). Pause F7 ou bot qui attend Julien : la déconnexion est possible et voulue (rien à faire sans Julien).
- Jeu figé alors que le bot vit : pas traité ici (chantier 8).
- « Autre bot » : nom réel du second bot **à vérifier** ; en cas de doute, aucune relance.
- Limites de durée 2 h / 8 h du bot : inchangées (chantier 8).
- La reprise seule au F3 automatique est une exception à E-003 (« reprise au F3, jamais seule ») : **question [Q-039](../questions-ouvertes/Q-039-reprise-seule-gardien.md)** pour Julien.

## Lots
- Lot 1 (Core) : `Heartbeat` + fichier (écriture sûre), `GuardianRule` (règle pure), historique des relances.
- Lot 2 : projet `BitcraftBot.Guardian` (`Gardien-BitcraftBot.exe`, sans fenêtre), publié à côté du bot par `tools/publier-version.ps1`.
- Lot 3 (fenêtre) : interrupteur « Garde de nuit », signal toutes les 30 s (minuterie hors de la fenêtre), « fermé proprement » à la fermeture, « bloqué », jeu lancé par le bot noté, `--reprise-gardien` → récolte depuis le point de reprise une fois en jeu, verrou « un seul bot ».
- Tests : chaque cas de la règle ; attente qui s'allonge ; fichiers ; reprise seule sans point valable = pas de récolte.
- Marche à suivre d'installation : [technique/gardien-installation.md](../technique/gardien-installation.md).

## Relecture de la fiche
- Relecture critique (sous-agent Opus, 19/12) : NO GO, 3 graves, 4 moyens, 3 faibles, tous pris en compte ci-dessus (garde 12 h, Julien au PC, PC verrouillé, jeu de Julien jamais fermé, fermeture propre seulement, un seul bot, doute = pas de relance, « bloqué », fenêtre figée, période de grâce, attente qui s'allonge au lieu d'un abandon (D-133), question Q-039, marche à suivre écrite).

## Relecture du code
- Relecture indépendante (sous-agent Opus, 19/12) : NO GO, 2 graves corrigés : le bot figé est arrêté **seul** (plus ses programmes enfants : Steam et le jeu restaient emportés) ; **relance seulement si le dernier signal montre une récolte en cours** (ou un bot déjà relancé par le gardien) : bot sans tâche ou en pause F7 = Julien joue peut-être, rien. Corrigé aussi : second exemplaire du bot fermé sans fenêtre (signal jamais écrasé), heure du jeu lue sans faire sauter le signal, relance comptée tout de suite (attente qui s'allonge même si la suite échoue), case « Garde de nuit » décochée d'office après 12 h, réglages de verrouillage de Windows dans la marche à suivre.
- À vérifier en essai : le Planificateur termine bien la tâche quand le gardien se ferme (le bot relancé n'est pas son enfant suivi) ; « session verrouillée » repérée par le programme LogonUI (côté sûr si faux) ; nom réel du second bot.
- 1031 tests verts, 0 avertissement. **Rien d'installé, rien d'essayé.**

## Relecture globale (19/12)
- Corrigé : une relance du gardien **ne remet plus à zéro la limite de 2 h par session** (le bot relancé reprend le temps déjà fait, lu dans le signal de vie) ; « bot vivant » regardé avant « Julien au PC » (les gestes du bot comptent comme souris ou clavier) ; un bot relancé dont la reprise a fini ou a été refusée n'est plus « relancé par le gardien » ; la reprise attend que le chariot soit lu (30 s au plus) ; Planificateur réglé sur « Exécuter une nouvelle instance en parallèle » (le gardien a son propre verrou).
- **Limite** : avec la limite de 2 h par session (D-116, inchangée), une nuit entière n'est pas possible avant le chantier 8 : la garde de 12 h et l'heure de fin ne la promettent pas.
- À vérifier en essai : le jeu se ferme-t-il en 30 s sur une simple demande de fermeture ?

# Règles de la mémoire (ce que l'agent mémoire contrôle)

Structure depuis le 2026-12-14 (D-126, D-130) : `memory/ETAT.md` (démarrage), `memory/PASSATION.md` (fichier roulant), `decisions/`, `questions-ouvertes/`, `00-contexte/`, `technique/`, `echanges/` (encore utiles), `archive/` (ancien, lecture seule). `memory/site-recettes/` appartient à une autre session : on ne le corrige pas.

## A. Contrôles mécaniques (faits par `verifier-memoire.ps1`)

| N° | Règle | Gravité |
|---|---|---|
| A1 | Tout lien Markdown d'un fichier vivant mène à un fichier qui existe (archive et site des recettes : attention seulement) | Erreur |
| A2 | Chaque décision `D-NNN-sujet.md` et question `Q-NNN-sujet.md` : nom au bon format, numéro unique, listée dans l'index du dossier | Erreur |
| A3 | Le statut écrit dans le fichier correspond à celui de l'index | Attention |
| A4 | Un statut « Résolue → D-NNN » ou « Remplacée par D-NNN » renvoie vers une décision qui existe | Erreur |
| A5 | Pas de trou dans la suite des numéros | Attention |
| A6 | `decisions/README.md` a une section « Règles en vigueur » et un historique en **un seul tableau continu** | Erreur |
| A7 | Chaque fichier vivant de `memory/` est cité dans le `README.md` de son dossier, dans `memory/README.md` ou dans `memory/ETAT.md` | Erreur |
| A8 | Longueurs : `ETAT.md` ≤ 80 lignes, `PASSATION.md` ≤ 40, `CLAUDE.md` ≤ 70 | Erreur |
| A9 | Fichier vivant de plus de ~300 lignes : à découper | Attention |
| A10 | La version de `Directory.Build.props` est citée dans `ETAT.md` et son .exe existe dans `artifacts/release` | Attention |
| A11 | Aucun jeton ni adresse e-mail personnelle, archive comprise (D-039) | Erreur |

## B. Contrôles de sens (faits par l'agent, à la lecture)

| N° | Règle |
|---|---|
| B1 | Deux décisions « Validée » ne se contredisent pas. Sinon, la plus ancienne dit « Remplacée par D-NNN » ou « point N changé par D-NNN ». |
| B2 | Une question « Ouverte » n'a pas déjà sa réponse ailleurs (décision, `PASSATION.md`). |
| B3 | `ETAT.md` dit la vérité : version, tableau de la boucle, chantiers, questions pour Julien. Rien n'y est dit « fait » sans essai en jeu. |
| B4 | Ce qui n'est pas vérifié est marqué « À vérifier » (`CLAUDE.md`). |
| B5 | Le même sujet n'est pas décrit à deux endroits avec des contenus différents (en particulier `ETAT.md`, `CLAUDE.md`, « Règles en vigueur »). |
| B6 | Français partout, sauf le code (D-019). |
| B7 | Les décisions remplacées ne sont jamais supprimées ; l'ancien va dans `archive/`, jamais à la corbeille. |
| B8 | `PASSATION.md` a été réécrit à la dernière session (date, fait, en cours, à faire, à ne pas toucher). |
| B9 | Toute règle de `CLAUDE.md` issue d'une demande de Julien a sa décision D-NNN. Sinon : signaler. |
| B10 | Une décision « Validée » dont le texte dit « remplace » ou « change » une autre : l'autre a un statut qui le dit. |
| B11 | Chaque règle de « Règles en vigueur » renvoie à des décisions qui sont bien « Validée ». |
| B12 | Les questions « Ouvertes » sans mise à jour depuis plus de 30 jours sont listées dans le rapport, pour clôture ou reprise. |

Format du rapport : chaque point porte « mécanique » (corrigeable par l'agent) ou « sens » (à trancher par Julien).

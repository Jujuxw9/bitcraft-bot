# D-135 — Un seul projet Claude, GitHub géré par Claude ; règle de la hache

- **Statut** : Validée
- **Date** : 2026-12-18
- **Validée par** : Julien (messages du 18/12)
- **Liens** : D-126 (remplacée en partie), D-125, D-098, D-110

## Contexte
Jusqu'au 18/12, Julien travaillait avec plusieurs sessions Claude Code sur ce dossier, en alternance (D-126 : session Fable maître, session Opus qui suit). Le 18/12, il a converti le travail en **projet Claude** : un coordinateur et des fils de travail, avec sous-agents. Il a aussi précisé la règle de sa hache.

## Décision
1. **Un seul interlocuteur pour le bot** : le projet Claude « BOT BITCRAFT ». « Maintenant, je vais toujours parler avec toi pour le bot. » Les anciennes sessions du dossier ne servent plus. Remplace l'alternance Fable / Opus de D-126 ; `ETAT.md` et `PASSATION.md` restent le point d'entrée.
2. **Claude gère GitHub** : `git pull --rebase --autostash` avant de travailler, commit et push à chaque étape, synchronisation. Julien n'a rien à faire sur GitHub. Toujours `git status` avant `git add` ; ne jamais commiter `.claude/`.
3. **Règle de la hache** : un outil de tier X a le **niveau d'outil X + 1** et récolte jusqu'au palier X + 1. La hache de Julien (Emarium) est tier 3, niveau 4 : elle coupe les arbres T4. Le bot lit le niveau sur le serveur (D-098), pas le tier de l'objet : F6 proposera T4. Rien à coder.

## Conséquences
- `CLAUDE.md` : section « Projet Claude » à la place de « Deux assistants en alternance ».
- Sous-agents : inchangé (D-125 : Sonnet pour le simple, Opus pour le délicat, jamais Fable).

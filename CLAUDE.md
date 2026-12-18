# Instructions pour tout agent IA

## En arrivant (5 minutes)

1. Lire [memory/ETAT.md](memory/ETAT.md) : but, état réel, chantiers, questions, pièges. Le plan complet est dans [memory/PLAN.md](memory/PLAN.md).
2. Lire [memory/PASSATION.md](memory/PASSATION.md) : ce que la dernière session a laissé.
3. Lire la section « Règles en vigueur » de [memory/decisions/README.md](memory/decisions/README.md).
4. `git pull --rebase --autostash` avant de travailler (D-135).

## Projet Claude et méthode (D-134, D-135)

- Depuis le 18/12/2026, un seul **projet Claude** (« BOT BITCRAFT ») pour le bot ; les anciennes sessions ne servent plus (remplace D-126). **Claude gère GitHub** : `git pull --rebase --autostash` avant de travailler, de prendre un numéro D / Q et de pousser ; commit et push à chaque étape.
- Une étape = une version : **fiche de conception** dans `memory/etapes/` validée par un « go » de Julien **avant le code** ; petits lots testés ; **relecture indépendante** go / no go par un sous-agent qui n'a pas écrit le code ; tests qui rejouent les vrais essais, puis simulateur de nuit ; essai court guidé ; **rapport d'essai automatique** lu par Claude ; questions juste après l'action. Étape finie seulement si **l'essai en jeu est réussi** : du fonctionnel, pas du papier.

## Règles

- Respecter les décisions en vigueur. Toute proposition contraire passe par une question ouverte (`memory/questions-ouvertes/Q-NNN-*.md`).
- Ne pas inventer : ce qui n'est pas vérifié est marqué « À vérifier ».
- **Langue (D-019)** : seules les lignes de code sont en anglais. Tout le reste en français : commentaires, commits, docs, `memory/`, messages des scripts, textes de l'interface.
- **Code (D-023)** : Claude code tout, en autonomie. Julien ne lit pas le code. Expliquer l'architecture et le comportement, jamais les lignes. Tenir `memory/technique/architecture.md` à jour.
- Julien n'est pas technique : il a le besoin, Claude a les compétences. Tester chaque livrable (tests automatiques + essai réel). **Un test vert ne prouve rien en jeu.**
- Poser une question au moindre doute. Rappeler à la fin de chaque message les questions encore sans réponse.
- **Sous-agents (D-125)** : permis sans demander. Sonnet pour le simple, Opus pour le délicat, **jamais Fable**. Donner à chacun le contexte, un plan, des contrôles, « OK départ », « OK fini », go / no go ; contrôler son résultat.
- **Jamais de nouvelle session ni de tâche planifiée sans l'accord de Julien** (D-125) : proposer d'abord.
- Liens envoyés par Julien : les évaluer et les ranger dans `memory/technique/sources.md` ; tout lien utilisé va aussi dans `memory/technique/liens-utilises.md`.

## Essais en jeu (D-120, D-131)

- Essais lancés par Claude : seulement quand Julien ne joue pas, **toujours sous sa supervision**, jamais seul.
- Julien a un second bot (dépôt privé) sur le **même compte**. **Jamais deux bots en même temps.** Avant tout essai qui lance un bot : vérifier dans les processus que ni l'autre bot ni le jeu ne tournent. Au moindre doute, ne pas lancer et demander.
- Ne fermer aucun programme de Julien.
- Affichage imposé : 1920×1080, même échelle d'interface, sur ce PC.

## Voie hybride (D-039)

- Le bot lit le serveur officiel en lecture seule, avec le jeton de Julien. Le jeton ne doit jamais apparaître dans un journal, dans Git ni dans une réponse.
- Le bot se connecte **avant** le jeu, jamais après : sinon le jeu est éjecté (« Logged in elsewhere »). Reconnexion automatique seulement dans cet ordre : bot, puis jeu (D-133).
- L'e-mail de Julien reste privé : Julien le tape lui-même dans le bot.

## Versions et fichiers (D-040)

- Nouvelle version : changer `<Version>` dans `Directory.Build.props` et le message de version (`MainWindow.xaml.cs`), puis lancer `tools/publier-version.ps1` (bot fermé). Dernière version dans `artifacts/release/`, anciennes dans `artifacts/old/vX.Y.Z/` : **10 au plus**.
- Chaque version : .exe local, puis commit, push et sync. **Release GitHub seulement aux grandes étapes** ; pas pour la 0.5 (D-076, D-117). En cas de doute, demander.
- Julien lance `artifacts\release\BitcraftBot-vX.Y.Z.exe`. Journaux : `artifacts/release/journaux/vX.Y.Z/AAAA-MM-JJ/`.
- `references/BitCraftPublic/` : copie du code serveur officiel. Vérifier de temps en temps s'il a changé (`references/README.md`).

## Site des recettes (session à part)

- La session du **site des recettes** (`website-recipes/`, `memory/site-recettes/`) travaille dans le même dossier, avec ses séries `DS-NNN` et `QS-NNN`. Ne pas toucher ses fichiers.
- Chaque session ne commite que ses propres fichiers (`git status` avant `git add`). Ne jamais commiter `.claude/`.
- Dépôt public : ne rien recopier des rapports du dépôt privé du second bot.

## En fin de session

- Réécrire [memory/PASSATION.md](memory/PASSATION.md) (40 lignes max : fait, en cours, à faire ensuite, à ne pas toucher).
- Mettre à jour [memory/ETAT.md](memory/ETAT.md) si l'état change (version, boucle, chantiers, questions).
- Une décision = un fichier `memory/decisions/D-NNN-*.md` + une ligne dans l'historique de `decisions/README.md` (+ « Règles en vigueur » si la règle change).
- Lancer `tools/agent-memoire/verifier-memoire.ps1` (via PowerShell) : 0 erreur avant le commit.

## Interdits non négociables

- Pas d'exploit.
- Pas de modification du client.
- Pas de lecture mémoire du processus.
- Pas d'injection.
- Pas d'action envoyée au serveur officiel par un client tiers (lecture seule permise, D-039).

Détail : [memory/00-contexte/regles-et-risques.md](memory/00-contexte/regles-et-risques.md).

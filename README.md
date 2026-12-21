# bitcraft-bot

Agent autonome pour BitCraft Online : lecture de l'état du jeu, prise de décision et automatisation du farm de ressources, sous supervision humaine. Projet d'apprentissage.

> ⚠️ Les Community Guidelines de BitCraft interdisent toute automatisation. Projet expérimental, risque de sanction accepté par le porteur. Détail : [memory/00-contexte/regles-et-risques.md](memory/00-contexte/regles-et-risques.md).

## État (19/12/2026)

- Version **v0.5.8** (18/12) : 963 tests automatiques verts. Le bot lit le serveur officiel en lecture seule (D-039) et agit uniquement au clavier et à la souris.
- **Ce qu'il sait faire** : entrer seul dans le jeu qu'il a lancé ; sur F3, enchaîner les arbres autour du chariot tiré (proches d'abord, mûrs avant jeunes) jusqu'au chariot plein ; premier coup de hache calculé (prouvé en jeu le 14/12, 5 sur 5) ; si le premier coup rate, se replacer face à l'arbre puis réessayer (v0.5.8) ; finir chaque tâche proprement avec une raison ; écrire un rapport d'essai automatique.
- **Essais en jeu** : v0.5.7 le 18/12 (3 arbres abattus, 0 mauvais objet) ; v0.5.8 un seul essai le 19/12, encourageant, en cours d'analyse.
- **Pas encore fait** : conduire le chariot plein à la banque, déposer, revenir ; lire les ennemis ; tourner toute une nuit (limites 2 h / 8 h encore codées).
- En préparation (branches, pas encore dans `main`) : anti-blocage pendant une action (fiche E-002, v0.5.9), point de reprise, faim et endurance lues sur le serveur.
- État détaillé : [memory/ETAT.md](memory/ETAT.md). Plan : [memory/PLAN.md](memory/PLAN.md). Historique des versions : [CHANGELOG.md](CHANGELOG.md). Améliorations prévues : [tickets GitHub](https://github.com/Jujuxw9/bitcraft-bot/issues).

Règle : connecter le bot **avant** de lancer le jeu. Si le jeu est déjà lancé, le bot refuse de se connecter, sinon le jeu serait éjecté.

## Principe

Un `.exe` Windows lancé à côté du jeu, avec sa fenêtre sur le 2ᵉ écran :
- le bot **lit** l'état du jeu sur le serveur, et l'écran en contrôle ;
- il **agit** uniquement au clavier et à la souris, sur le vrai jeu.

L'humain supervise et peut tout arrêter (bouton « Arrêter », mouvement de souris, anomalie).

Stack : C# / .NET 10, WPF.

## Installation et lancement

1. Windows, écran 1920 × 1080, jeu en fenêtré sans bordure.
2. Prendre le dernier `.exe` : `artifacts\release\BitcraftBot-vX.Y.Z.exe` sur le PC, ou dans les [Releases GitHub](https://github.com/Jujuxw9/bitcraft-bot/releases) pour les versions marquées d'un tag.
3. Lancer le bot **avant** le jeu (`tools/lancer-bot.ps1` ou le raccourci bureau). Il se connecte au serveur en lecture seule, lance le jeu et y entre seul. `--sans-demarrage-auto` ouvre le bot sans connexion.
4. Le jeton du compte est gardé chiffré par Windows, hors du dépôt, et n’apparaît dans aucun journal.

Dernière version : `artifacts\release\BitcraftBot-vX.Y.Z.exe` (le nom porte la version). Raccourci bureau « BitCraft Bot » (créé par `tools/creer-raccourci-bureau.ps1`) : lance toujours la dernière version. Les anciennes versions sont dans `artifacts\old\vX.Y.Z\` (D-040, sur le PC seulement).

## Touches (overlay, D-133)

| Touche | Effet |
|---|---|
| F1 | Afficher ou masquer le panneau de l'overlay |
| F2 | Rien (ancien menu retiré) |
| F3 | Démarrer la récolte du bois autour du chariot |
| F4, F5 | Rien (ancien menu retiré) |
| F6 | Changer le palier du bois (T1, T2…, jusqu'au palier de la hache) ; vaut pour la prochaine tâche |
| F7 | Pause après le geste en cours ; un second appui reprend (et lève aussi un arrêt de sécurité) |
| F8 | Arrêter la tâche, toujours proprement |

Le bot se met aussi en pause 3 s quand Julien tape au clavier.

## Pour les développeurs

Prérequis : Windows, [SDK .NET 10](https://dotnet.microsoft.com/download).

```powershell
dotnet build
```

```powershell
dotnet test
```

Fabriquer une version (lit `Directory.Build.props`, range l'ancienne dans `old`) :

```powershell
powershell -ExecutionPolicy Bypass -File tools/publier-version.ps1
```

Les versions marquées d'un tag `vX.Y.Z` sont aussi construites par `.github/workflows/release.yml` (GitHub Releases).

## Organisation

| Dossier | Contenu |
|---|---|
| [memory/](memory/ETAT.md) | Mémoire du projet : commencer par `memory/ETAT.md` |
| `src/` | Code C# : App, Core, Engine (moteur de tâches), Perception, Input, GameData, Server |
| [tests/](tests/README.md) | Tests xUnit |
| [images/](images/README.md) | Captures d'écran (référence UI, entraînement, analyse) |
| [models/](models/README.md) | Modèles de vision `.onnx` (voie B, en pause) |
| [tools/](tools/README.md) | Scripts utilitaires |
| [references/](references/README.md) | Copie du code serveur officiel BitCraftPublic (Apache 2.0) |
| `artifacts/` | Versions fabriquées : `release/` et `old/` (sur le PC, ignoré par Git) |

## Notes

- `config.local.json` (réglages du PC), les journaux et les captures restent sur le PC (ignorés par Git).
- Le jeton du compte est chiffré par Windows, hors du dépôt, et n'apparaît jamais dans les journaux.
- Agents IA : lire [CLAUDE.md](CLAUDE.md) avant toute action.

## Licence

MIT — voir [LICENSE](LICENSE). Le dossier `references/BitCraftPublic/` garde sa propre licence (Apache 2.0).

# bitcraft-bot

Agent autonome pour BitCraft Online : lecture de l'état du jeu, prise de décision et automatisation du farm de ressources, sous supervision humaine. Projet d'apprentissage.

> ⚠️ Les Community Guidelines de BitCraft interdisent toute automatisation. Projet expérimental, risque de sanction accepté par le porteur. Détail : [memory/00-contexte/regles-et-risques.md](memory/00-contexte/regles-et-risques.md).

## État (14/12/2026)

- Version **v0.5.7** : 943 tests automatiques verts. Le bot lit le serveur officiel en lecture seule (D-039) et agit au clavier et à la souris.
- Prouvé en jeu : lecture du serveur sans retard, capacités au bon moment, points calculés sur les troncs, entrée seule dans le jeu.
- **Pas encore fait** : la récolte autonome. Le premier coup de hache calculé (codé en v0.5.5) n'a **jamais été essayé en jeu**.
- But : récolter seul, conduire le chariot plein à la banque, déposer, revenir, la nuit. Cette boucle complète n'existe pas encore.
- État détaillé, chantiers et questions : [memory/ETAT.md](memory/ETAT.md).

Règle : connecter le bot **avant** de lancer le jeu. Si le jeu est déjà lancé, le bot refuse de se connecter, sinon le jeu serait éjecté.

## Principe

Un `.exe` Windows lancé à côté du jeu, avec sa fenêtre sur le 2ᵉ écran :
- le bot **lit** l'état du jeu sur le serveur, et l'écran en contrôle ;
- il **agit** uniquement au clavier et à la souris, sur le vrai jeu.

L'humain supervise et peut tout arrêter (bouton « Arrêter », mouvement de souris, anomalie).

Stack : C# / .NET 10, WPF.

## Lancer le bot

Dernière version : `artifacts\release\BitcraftBot-vX.Y.Z.exe` (le nom porte la version). Raccourci bureau « BitCraft Bot » (créé par `tools/creer-raccourci-bureau.ps1`) : lance toujours la dernière version. Les anciennes versions sont dans `artifacts\old\vX.Y.Z\` (D-040, sur le PC seulement).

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
| `src/` | Code C# : App, Core, Perception, Input, GameData, Server |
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

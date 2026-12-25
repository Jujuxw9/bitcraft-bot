# bitcraft-bot

Agent autonome pour BitCraft Online : lecture de l'état du jeu, prise de décision et automatisation du farm de ressources, sous supervision humaine. Projet d'apprentissage.

> ⚠️ Les Community Guidelines de BitCraft interdisent toute automatisation. Projet expérimental, risque de sanction accepté par le porteur. Détail : [memory/00-contexte/regles-et-risques.md](memory/00-contexte/regles-et-risques.md).

## État (24/12/2026)

- Version **v0.5.28** (branche `claude/cycle-complet`, pas encore sur `main`) : onglet NUIT pour choisir les cases de coupe, essai court d'un tour ; tests automatiques verts sous Windows ; tests corsés par familles de pannes dans le simulateur. `main` porte la v0.5.10. Le bot lit le serveur officiel en lecture seule (D-039) et agit uniquement au clavier et à la souris.
- **Prouvé en jeu, avec d'anciennes versions (v0.5.8 au plus)** : entrer seul dans le jeu qu'il a lancé, premier coup de hache calculé (5 sur 5 le 14/12), enchaîner des arbres (18/12), une longue coupe avec repos et repas (19/12).
- **Codé, jamais essayé en jeu jusqu'au bout** : le cycle complet : sortir le chariot et la chèvre, couper les arbres sauvages autour de la base, long trajet, dépôt, zone suivante ; fuite devant les ennemis ; relance seule après une panne ou une maintenance du serveur ; une touche Échap quand une fenêtre bloque ; bilan du matin. Pierre et cueillette aussi, éteintes par défaut. Deux essais du cycle (22/12 et 24/12) se sont arrêtés au départ ; les deux causes sont corrigées, pas encore revues en jeu.
- **Pas encore fait** : se déconnecter par le menu quand une fuite rate ; ramasser les troncs laissés au sol après une fuite (demande 32, éteinte).
- État détaillé : [memory/ETAT.md](memory/ETAT.md). Passation : [memory/PASSATION.md](memory/PASSATION.md). Plan : [memory/PLAN.md](memory/PLAN.md). Historique des versions : [CHANGELOG.md](CHANGELOG.md). Améliorations prévues : [tickets GitHub](https://github.com/Jujuxw9/bitcraft-bot/issues).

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
| F3 | Démarrer la récolte du bois autour du chariot, ou le cycle complet si son interrupteur est allumé |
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

Les versions marquées d'un tag `vX.Y.Z` sont aussi construites par `.github/workflows/release.yml` (GitHub Releases). Les tests tournent sous Windows à chaque demande de fusion (`.github/workflows/tests.yml`), avec quelques nuits simulées quand le moteur change (`simulateur.yml`).

## Organisation

| Dossier | Contenu |
|---|---|
| [memory/](memory/ETAT.md) | Mémoire du projet : commencer par `memory/ETAT.md` |
| `src/` | Code C# : App, Core, Engine (moteur de tâches), Perception, Input, GameData, Server, Guardian (relance du bot planté), Sim (simulateur de nuit) |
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

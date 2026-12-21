# Références externes

Copies de code public, gardées pour les relire sans connexion.

| Dossier | Source | Version copiée | Licence |
|---|---|---|---|
| `BitCraftPublic/` | https://github.com/clockworklabs/BitCraftPublic | commit `2b54b02` « release full-open-source (part 7/7) » du 2026-12-04 | Apache 2.0 pour le code (`BitCraftPublic/LICENSE`, `NOTICE`) |
| `BitCraftPublic-complet/` | même dépôt, clone Git complet | même commit | code : Apache 2.0 ; assets : BitCraft Community License |

- **Depuis le 2026-12-04, le dépôt contient tout le jeu** : client Unity (`Assets/`), serveur (`BitCraftServer/`), services (`ApiServer/`, `RelayServer/`, `WorldMapClient/`, `MobMonitorClient/`, `BotClient/`). Avant : serveur seul (commit `85c972d` du 2026-11-13, copie gardée dans l'historique Git du bot jusqu'au commit `ffb2af6`).
- `BitCraftPublic/` : **le code seul** (≈ 7 700 fichiers, 48 Mo : `.cs`, `.rs`, shaders, fichiers de projet, licences). Versionné dans le dépôt du bot.
- `BitCraftPublic-complet/` : clone complet (≈ 11 Go avec les assets : prefabs, scènes, textes de l'interface, données statiques). **Jamais dans Git** (`.gitignore`) : les assets ne sont pas libres et ne doivent pas être redistribués.
- **Contrôle du 22/12** : une version plus récente est en ligne (`5ffe215`, « release 1.1 », 20/12). Copie pas encore refaite ; ce qui change pour le bot : [changements-1.1.md](../memory/technique/jeu-open-source/changements-1.1.md).
- Lecture seulement : rien n'est compilé ni lancé. Le README du dépôt interdit d'utiliser un client modifié, un mod ou un logiciel tiers avec le jeu ou les serveurs officiels, et de divulguer un exploit (à signaler seulement à Clockwork Labs, voir `SECURITY.md`).
- Mise à jour : `tools/maj-bitcraftpublic.ps1` (`-Verifier` pour seulement comparer au dernier commit en ligne). Il refait la copie du code ; ensuite, mettre ce tableau à jour.
- Analyses : [memory/technique/analyse-bitcraftpublic.md](../memory/technique/analyse-bitcraftpublic.md) (serveur, 15/11) et [memory/technique/hybride/constats.md](../memory/technique/hybride/constats.md). Analyse complète du jeu (06/12) : [memory/technique/jeu-open-source/](../memory/technique/jeu-open-source/README.md).

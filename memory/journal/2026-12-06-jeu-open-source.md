# 2026-12-06 — Le jeu complet est open source : copie et prompt d'analyse

- Agent : Claude Code (Opus 5.5)

## Fait
- Julien signale que le client du jeu est publié. Vérifié : le dépôt BitCraftPublic contient tout le jeu depuis le 04/12 (commit `2b54b02`) : client Unity, serveur, services (`ApiServer`, `RelayServer`, `WorldMapClient`, `MobMonitorClient`, `BotClient`).
- Taille : 172 835 fichiers, 10,8 Go (assets compris).
- Copies :
  - `references/BitCraftPublic/` : code seul (7 719 fichiers, 48 Mo), versionné ; remplace la copie du serveur du 13/11 (81 fichiers du serveur ont changé) ;
  - `references/BitCraftPublic-complet/` : clone complet, hors Git (assets non libres).
- `tools/maj-bitcraftpublic.ps1` : vérifie le dernier commit en ligne et refait la copie du code.
- Prompt d'analyse complète : `memory/echanges/2026-12-06-prompt-analyse-client.md`, pour une autre session lancée par Julien.

## À signaler
- Le README du dépôt interdit d'utiliser un client modifié, un mod ou un logiciel tiers avec le jeu ou les serveurs officiels, et de divulguer un exploit. Rappelé à Julien.

## Pour la suite
- Lancer l'analyse (autre session).
- Attendre le message de Julien pour « recadrer » le projet.

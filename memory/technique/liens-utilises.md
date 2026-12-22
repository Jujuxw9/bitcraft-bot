# Tous les liens utilisés (2026-11-15 → 2026-11-18)

Liens consultés par Claude pour récupérer des données, comprendre le jeu ou le serveur, ou donner du contexte. Évaluation détaillée des sites communautaires : [sources.md](sources.md).

## Règles et politique du jeu
| Lien | Pourquoi |
|---|---|
| https://bitcraftonline.com/community-guidelines | Règles : bots et macros interdits, outils en lecture seule permis |
| https://bitcraftonline.com/eula | Conditions d'utilisation |
| https://clockworklabs.helpshift.com/hc/en/4-bitcraft/faq/132-monthly-update-tomorrow---housing-group-crafting-developer-program | FAQ officielle des outils tiers : lecture avec son propre jeton permise, limitée à sa région ; bots interdits ; programme développeurs |
| https://bitcraftonline.com/news/bitcraft-online-verified-developer-program | Programme « Verified developer » (page en 404 le 2026-11-17) |

## Code du serveur et SpacetimeDB
| Lien | Pourquoi |
|---|---|
| https://github.com/clockworklabs/BitCraftPublic | **Depuis le 2026-12-04 : tout le jeu (client Unity, serveur, services).** Code seul dans `references/BitCraftPublic/`, clone complet hors Git dans `references/BitCraftPublic-complet/` (commit 2b54b02) ; mise à jour : `tools/maj-bitcraftpublic.ps1`. Avant : copie du serveur (commit 85c972d, 2026-11-13). Code serveur 1.0 : tables, connexion (« la connexion la plus récente gagne »), authentification (24 h région, 1 h global), coordonnées. Analyse complète du jeu le 06/12 (clone local, aucun accès en ligne) : `technique/jeu-open-source/` |
| https://github.com/clockworklabs/BitCraftPublic/commit/5ffe215042896e3bc21aa86b3c9437181d2c39d4 | « release 1.1 » du 20/12, comparée à notre copie le 22/12 (`jeu-open-source/changements-1.1.md`) |
| https://github.com/BitCraftToolBox/BitCraft_GameData (branche cereal/cs) | Données du jeu 1.1 lues le 22/12 : roches, recettes de récolte, cargaisons (E-011), plantes, aliments, objets posables (E-012) |
| https://github.com/clockworklabs (liste des dépôts) | Vérifier que le client du jeu n'est **pas** public |
| https://github.com/clockworklabs/Roots/tree/1.0.3/Runtime/Elements/Windows | Composant de fenêtres du jeu (ordre, fenêtre active), absent du dépôt du jeu : fiche `client-profond/07-inventaires-banque-batiments.md` (12/12) |
| https://spacetimedb.com/docs/ | Fonctionnement de SpacetimeDB (abonnements, reducers) |
| https://spacetimedb.com/docs/core-concepts/authentication/ | Jetons et identités SpacetimeDB |
| https://github.com/clockworklabs/SpacetimeDB/tree/master/crates/client-api-messages/src/websocket | Format exact des messages WebSocket (v1 JSON) |
| https://github.com/clockworklabs/SpacetimeDB/blob/master/docs/docs/00300-resources/00400-sql-reference.md | Syntaxe SQL des abonnements (jointures, identité en 0x…) |
| https://bitcraftonline.com/news/spacetimedb-and-bitcraft | Article technique sur le serveur |

## Serveur officiel (adresses lues directement)
| Lien | Pourquoi |
|---|---|
| https://api.bitcraftonline.com/authentication/request-access-code | Demande du code par e-mail |
| https://api.bitcraftonline.com/authentication/authenticate | Échange du code contre le jeton |
| https://bitcraft-early-access.spacetimedb.com/v1/database/idc-18/schema?version=9 | Schéma de la région 18 du monde 1.0 |
| https://bitcraft-early-access.spacetimedb.com/v1/database/idc-global/schema?version=9 | Schéma du module global du monde 1.0 |
| wss://bitcraft-early-access.spacetimedb.com/v1/database/idc-18/subscribe | Liaison de lecture de la région 18 |
| …/bitcraft-live-18, …/bitcraft-live-global | **Ancien monde** (erreur des v0.3.5 et v0.3.6) |

## Outils communautaires
| Lien | Pourquoi |
|---|---|
| https://github.com/raffiandev/bitcraft-stdb | Lecteur communautaire (dérivé de Bitjita) : méthode du code e-mail, protocole JSON |
| https://relay.bitjita.com/ | Relais Bitjita en lecture seule, sans jeton : a révélé les vrais noms de modules (`idc-N`, `idc-global`) |
| https://bitjita.com/ (envoyé par Julien le 2026-11-18) | Site communautaire : joueurs, régions, marché, état des serveurs |
| https://bitjita.com/docs/api (envoyé par Julien le 2026-11-18) | API publique : recherche de joueur, équipement, inventaire, régions (≈ 82 adresses). Pas de position en direct documentée |
| https://github.com/BitCraftToolBox/BitCraft_GameData | Données du jeu (ressources, objets, recettes), source de D-033 |
| https://gist.github.com/Kattoor/3a259b3881d3cc9f15c757cc767b140b | Ancien exemple de connexion (2025), périmé |

## Mises à jour du jeu
| Lien | Pourquoi |
|---|---|
| https://store.steampowered.com/news/app/3454650/view/655997268258717736 (envoyé par Julien les 16 et 18/11) | Patch note 1.0 « A Fresh World » |
| https://bitcraftonline.com/news/bitcraft-online-1-0-patch-notes | Notes de version 1.0 |
| https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/?appid=3454650 | Texte complet des patch notes |
| https://api.steamcmd.net/v1/info/3454650 | Numéro et date du dernier build |
| https://steamcommunity.com/app/3454650/discussions/0/685240979008140619/ | Discussion Steam sur le code d'accès |
| https://github.com/BitCraftToolBox/cereal | Code de cereal.brico.app : adresse du CDN des images (`src/lib/constants.ts`) |
| https://cdn.brico.app/sprites/ | Images des objets (webp), utilisées par l'onglet Recettes (v0.3.15) |
| https://raw.githubusercontent.com/BitCraftToolBox/BitCraft_GameData/cereal/cs/static/buff_desc.json | Bonus du jeu (« Food Regen » pour le repas automatique) |
| https://bitjita.com/map | Analyse de la carte (requêtes, données) pour la v0.4.18 |
| https://mapdata.bitjita.com/v1/manifest.json | Description des tuiles de la carte de bitjita |
| https://bitcraft.wiki.gg/images/thumb/ | Portraits des voyageurs (v0.4.15) |
| https://brico.app/database/traveler-task | Vérifié : pas de portraits de voyageurs sur brico.app |
| https://github.com/Jujuxw9/DOGGO-ESPORT | Dépôt privé : modèle d'hébergement et de protection du site des recettes |
| https://bccodex.pages.dev/recipe | Étude du calculateur de recettes existant (site des recettes) |
| https://bitjita.com/items/1091320674 | Fiche d'objet et adresses des images de bitjita (site des recettes) |
| https://brico.app | Brico's Toolbox, base de données communautaire (site des recettes) |
| https://raw.githubusercontent.com/BitCraftToolBox/BitCraft_GameData/30316dd6731214624987803e5cf848a6203bcd9a/static/building_repairs_desc.json | Table des supplies du claim |
| https://bitjita.com/GeneratedIcons/ | Images manquantes sur brico.app (site des recettes, 2026-11-26) |
| https://raw.githubusercontent.com/BitCraftToolBox/BitCraft_GameData/30316dd6731214624987803e5cf848a6203bcd9a/static/item_list_desc.json | Objets « Output » du jeu (site des recettes) |
| https://relay.bitcraftsync.app/ (et /llms.txt, /openapi.json, /tutorial/, /health) | Relais en lecture seule sans jeton : schéma de idc-14 lu (542 tables), état « live » le 28/11 |
| https://bitcraftsync.app/ | Planificateur de crafts d'équipe, basé sur le relais |
- https://steamcommunity.com/app/3454650/discussions/7/565927582465514558/ — « Cloud blackscreen bug », décor noir, reconnu par le studio (13/12)
- https://store.steampowered.com/news/app/3454650/view/703288005436113244?l=french — notes de la mise à jour 1.1.1 (16/12)
- https://github.com/JulienBEBL/experimental-bitcraft-bot — second bot de Julien, dépôt privé (16/12)

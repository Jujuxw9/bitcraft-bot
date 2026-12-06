# Q-004 — Source des valeurs de données de jeu
- **Statut** : Résolue → D-033 (BitCraft_GameData, 2026-11-16)
- **Priorité** : Haute
- **Créée le** : 2026-11-15
## Question
BitCraftPublic ne contient que les schémas. D'où viennent les valeurs (items, recettes, ressources) ?
## Pistes / options
- Exports communautaires fiables (à chercher).
- Saisie manuelle depuis le jeu.
- **Pistes du 2026-11-16** (liens fournis par Julien) : exports JSON du dépôt Snipey/Hexel (juil. 2025, avant la 1.0) et API communautaire **Bitjita** (bitjita.com). Voir [sources.md](../technique/sources.md).
- **2026-11-16** : source trouvée, **BitCraft_GameData** (mise à jour chaque jour, après la 1.0). Proposition : D-033.
## Ce qui bloque
Aucune source identifiée. La 1.0 a changé les données : les exports antérieurs sont peut-être obsolètes.

## 2026-12-06 : réponse officielle
Depuis le 04/12, les valeurs sont dans le dépôt officiel (`Assets/_Project/StaticData/ScriptableObjects/`, ≈ 50 300 fichiers `.asset`) et le serveur les publie dans les tables `*_desc`. Détail : [donnees-statiques.md](../technique/jeu-open-source/donnees-statiques.md). Remplacer `BitCraft_GameData` : proposition P8 de [impact-sur-le-bot.md](../technique/jeu-open-source/impact-sur-le-bot.md) (choix de Julien, Q-034).

# T09, 01:05 : danger et mort (ligne 9)

Tâche prévue à 01:30, lancée à la main à 01:05.

## Fait
- Fiche [09-danger-et-mort.md](../../../technique/client-profond/09-danger-et-mort.md) : IA des ennemis, portées, apparition par biome, attaque, poursuite, signaux du serveur, lumière, mort, séquelles.
- Aucun sous-agent. Aucun changement dans `src/`. Rien observé en jeu : les durées sont calculées.

## À retenir
1. Le serveur prévient avant le premier coup : `target_state`, puis `threat_state`. Le bot ne les lit pas.
2. La fuite du bot est trop lente (grande carte) et part à l'opposé de l'arbre, pas de l'ennemi.
3. Vie en baisse sans `threat_state` = faim ou climat, pas une attaque.
4. Safe Meadows : aucun ennemi agressif dans les données.
5. Le jeu riposte seul par défaut (« Retaliate when attacked »).

## Pas fait
- Combat du joueur et donjons : survolés seulement, le bot ne se bat jamais (D-072).
- Biome du bouleau sauvage : pas trouvé.

## Pour la suite
- Ligne 10 : chercher dans quels biomes poussent les arbres sauvages T2 à croiser avec la table 2.4.
- Ligne 11 : `herd_state` et `enemy_mob_monitor_state` ne sont pas demandées par le client ; dire si les lire se remarque.
- Ligne 13 : module « Danger » avec les quatre niveaux de la fiche.

## Questions pour Julien
1. Décocher « Retaliate when attacked » (recommandé : oui) ?
2. Déconnexion par le menu si la fuite échoue (recommandé : oui) ?
3. À terre, ennemi proche : « Go Home » au lieu de « Get Up » (recommandé : oui) ?
4. Premières nuits complètes à Safe Meadows avant la forêt T2 (recommandé : oui) ?

## Quota
Vers 01:11 : 58 % de la limite de 5 h, 41 % de la semaine.

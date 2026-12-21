# E-005 — Ne pas couper à perte, céder l'arbre pris (« arbre le plus rentable » abandonné)

- **Version visée** : v0.5.9 (avec E-002 à E-004), branche `claude/project-thread-sso23u`, pas sur `main`
- **État** : idées n° 1 à 3 du tableau d'autonomie du 19/12 (`weekend/idees-final.md`). Codée ; 1012 tests verts. Le choix de l'arrêt « sac qui déborde » revient à Julien : **[Q-038](../questions-ouvertes/Q-038-arbre-rentable-et-sac-plein.md)**, interrupteur éteint par défaut. **Go de Julien nécessaire avant la fusion.**

## Arbre le plus rentable : abandonné (vérifié dans le code officiel)
- La première version de cette fiche disait « un jeune donne autant de troncs qu'un mûr (1 à la chute), donc 4 fois plus par heure ». **Faux** : le serveur saute les cargaisons à la chute (`extract.rs:646-649`) ; les troncs tombent **pendant la coupe**, un tirage par point de dégât. La mémoire le disait déjà (`technique/client-profond/06-recolte-et-formules.md` : ~64 troncs pour un jeune, ~233 pour un mûr).
- Donc troncs, objets et XP par minute de coupe sont les mêmes pour tous les arbres d'un palier ; un jeune coûte seulement plus de marches et de premiers coups. **D-096 (mûrs d'abord) reste le bon choix.** Code retiré.

## Ce que fait le bot
1. **Ne pas couper à perte** : un tas de troncs à ton nom = fin « chariot plein ou trop loin » (E-004). **Nouveau** : interrupteur « Arrêter si le sac déborde » (OPTIONS, éteint par défaut, Q-038). Allumé, un tas d'objets (écorce, sève) arrête aussi la tâche ; éteint, alerte seule.
2. **Céder l'arbre pris** : le bot ne lit que son dernier coup (une ligne écrasée à chaque coup) ; des coups à lui passent inaperçus (d'où le « ×1,21 » du 19/12). Pour ne jamais céder à tort, il ne juge **que quand il ne récolte pas** (repos d'endurance, repas) : après 5 s de calme (points du dernier coup en retard), si l'arbre perd plus de 3 coups en 20 s sans aucun coup du bot → un autre joueur le coupe : arbre laissé (liste noire 10 min, compteur « arbres cédés », **pas un échec**), arbre suivant.

## Limites
- Un autre joueur n'est repéré que pendant nos repos ; pendant notre coupe on continue (sans risque).
- Si l'autre joueur abat l'arbre, nos troncs sont déjà dans le chariot ; l'arbre compte comme abattu par le bot (compteur un peu flatteur).
- Déconnexion après 30 min sans action : sans objet (chaque coup est une action ; aucune attente de ce chantier ne dépasse 3 min).

## Relecture de la fiche
- Relecture critique (sous-agent Opus, 19/12) : **NO GO** sur « arbre le plus rentable » (hypothèse fausse, voir plus haut) : retiré. Règle « céder » rendue prudente (seulement sans récolte, santé lue au début de la coupe, 5 s de calme), limites écrites.

## Relecture du code
- Relecture indépendante (sous-agent Opus, 19/12) : NO GO, deux défauts corrigés : après un arrêt « sac plein », la reprise automatique est retenue (sinon elle relançait la coupe) ; après un arbre cédé en plein repos, le bot attend l'endurance (3 min au plus) avant l'arbre suivant. Corrigé aussi : la reprise automatique oublie l'arbre cédé, une lecture manquante de l'arbre remet la fenêtre à zéro. Tests : cession avec endurance basse, cession sauvée dans le point de reprise.
- À vérifier en jeu : que l'action serveur quitte bien « Extract » pendant le repos (sinon la règle ne se déclenche jamais, sans danger).
- 1012 tests verts, 0 avertissement. **Pas encore essayé en jeu.**

## Essai en jeu à faire (Julien, ~5 min, si un ami est là)
- Pendant un repos d'endurance du bot, l'ami coupe le même arbre : attendu « laissé à un autre joueur », puis arbre suivant.

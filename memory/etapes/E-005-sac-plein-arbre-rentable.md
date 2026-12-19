# E-005 — Ne pas couper à perte, arbre le plus rentable, céder l'arbre pris

- **Version visée** : v0.5.9 (avec E-002 à E-004), branche `claude/project-thread-sso23u`, pas sur `main`
- **État** : idées n° 1 à 3 du tableau d'autonomie du 19/12 (`weekend/idees-final.md`). Deux points touchent une décision validée (D-096) ou une décision de Julien : **question [Q-038](../questions-ouvertes/Q-038-arbre-rentable-et-sac-plein.md)**, et interrupteurs éteints par défaut.

## Ce que disent les données du jeu (19/12)
- `resource_desc.json` : Young Pine Tree 20 000 points, Mature Pine Tree 80 000 points, **chacun 1 « Fine Trunk » à la chute** (T2 : Young Birch 5 500, Mature Birch 22 000, 1 « Simple Wood Trunk » chacun). Un jeune donne ~4 fois plus de troncs par heure. L'expérience suit les coups : même XP par minute.
- Essai du 19/12 : ~1 050 points par minute sur du T4 → Young ~19 min, Mature ~75 min.

## Ce que fait le bot
1. **Ne pas couper à perte** (déjà en E-004 pour les troncs) : un tas à ton nom avec des troncs = fin « chariot plein ou trop loin ». **Nouveau** : interrupteur « Arrêter si le sac déborde » (OPTIONS, éteint par défaut, Q-038) : allumé, un tas d'objets (écorce, sève) arrête aussi la tâche ; éteint, alerte seule (comme aujourd'hui).
2. **Arbre le plus rentable** : interrupteur « Arbre le plus rentable » (OPTIONS, éteint par défaut tant que Q-038 n'est pas tranchée). Allumé, parmi les arbres du palier à 5 cases du chariot (hors liste noire), le bot prend celui qui **tombe le plus vite** : temps de coupe (points restants ÷ rythme mesuré) + temps de marche (distance ; une marche par la carte coûte plus). Un arbre déjà entamé passe donc avant un arbre neuf. Éteint : comme aujourd'hui (proches, mûrs avant jeunes, D-096).
3. **Céder l'arbre pris** : pendant la coupe, le moteur compare la baisse des points de l'arbre à ses propres coups (dégâts lus, coups datés). Sur la dernière minute, si l'arbre perd **plus de deux fois** ce que le bot frappe, plus 3 coups de marge (ou s'il baisse pendant que le bot ne coupe pas, au repos) → un autre joueur coupe le même arbre : le bot le laisse (liste noire 10 min, compteur « arbres cédés », **pas un échec**) et passe au suivant. Arbre abattu par l'autre : déjà géré (disparu = abattu ; le bois n'est pas dans le chariot → la règle « bois pas entré » s'applique).

## Ce qui ne change pas
- Rien n'est envoyé au serveur ; aucun nouvel abonnement (les coups des autres, `extract_event`, ne sont pas lus : à voir plus tard).
- Déconnexion après **30 min sans action** (code officiel) : aucune attente de ce chantier ne dépasse 3 min ; une coupe est une action.

## Risques et garde-fous
| Risque | Garde-fou |
|---|---|
| Écart connu entre dégâts lus et points perdus (×1,21 vu le 19/12) | Seuil en rapport (deux fois nos coups) et non en différence |
| Un coup du bot manqué par la lecture | Fenêtre glissante d'une minute + marge de 3 coups |
| Jeune choisi loin alors qu'un mûr est collé | La marche compte dans le temps ; une marche par la carte est pénalisée |
| Changer une règle validée sans Julien | Interrupteurs éteints par défaut ; Q-038 |

## Lots
- Lot 1 : `TreeChooser.ChooseFastest` (règle pure) + interrupteur.
- Lot 2 : `ContestWatch` (règle pure) dans la coupe, arbre cédé.
- Lot 3 : interrupteur « Arrêter si le sac déborde ».
- Tests : jeune avant mûr (rentable), entamé avant neuf, mûr collé contre jeune lointain, interrupteur éteint = ancien ordre ; arbre disputé cédé (pendant la coupe et au repos), pas de faux « disputé » avec l'écart ×1,21 sur 75 min ; sac qui déborde arrête seulement si l'interrupteur est allumé.

## Essai en jeu à faire (Julien, ~10 min)
1. Allumer « Arbre le plus rentable », chariot entre un Young et un Mature T4 : attendu, le Young d'abord.
2. (Si un ami est là) le faire couper le même arbre : attendu « arbre cédé » puis arbre suivant.

## Relecture de la fiche
- À venir.

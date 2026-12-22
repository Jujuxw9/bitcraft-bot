# Jeu 1.1 : ce qui a changé dans le code officiel (comparé le 22/12)

Notre copie `references/BitCraftPublic/` : commit `2b54b02` du 04/12. En ligne : `5ffe215`, « release 1.1 », publié le 20/12. 5 724 fichiers changés, surtout images et données d'hiver ; 75 fichiers du serveur. Lecture ciblée (récolte, véhicules, inventaires, abonnements, réglages, mini-carte, données), pas ligne à ligne. La copie n'est pas refaite : lancer `tools/maj-bitcraftpublic.ps1` sur le PC.

## Ce qui touche le bot
| Changement | Effet pour le bot |
|---|---|
| **Neige** : `winterStage` = 1 en production, niveaux 2 et 3 prévus par le code. Réglages nouveaux « Seasonal weather effects », « Falling snow », « Snow on resources » (allumés par défaut) | Couleurs des arbres et du sol plus claires, plus encore si le studio monte le niveau. Risque pour le contour vert et les points sur les troncs. **À vérifier en jeu** ; le plus sûr : tout couper |
| Mini-carte : image rendue sans effets d'écran, taille plafonnée | Couleurs de fond peut-être un peu différentes. La goutte et le cône sont **à vérifier** |
| Déplacer des objets d'un véhicule à soi : 15 cases au lieu de 10 | Plus de marge. Le bot garde 10 : rien à corriger |
| Sac au sol : ramassage à 5 cases au lieu de 3 | Rien : le bot ne ramasse pas |
| Table `environment_damage_event` : dégâts du froid ou de la chaleur, publiés à part | Permet de distinguer **climat** et **ennemi** quand la vie baisse (aujourd'hui déduit) |
| Messages du serveur au format « texte {0}\|~valeur » | Traductions du bot faites par mots-clés : elles marchent encore. Un message inconnu s'affiche avec ces signes (cosmétique) |
| Nouvel aliment « Snowball » (rend 0 faim) | Pas un repas pour le bot ; s'il est dans le sac, il y reste au dépôt (cosmétique) |
| Gibier « Distracted » : troupeaux plus petits, plus de vie | Rien |

## Ce qui n'a pas changé
Règles de la récolte (portée, coups, butin), arbres (points de vie, noms, repousse), distance d'un bâtiment (2 cases), sortie et rangement des véhicules, requêtes d'abonnement utilisées par le bot, noms des réglages du jeu déjà lus.

## 5 améliorations proposées, dans l'ordre
La pierre et la cueillette sont déjà prévues (chantier 9). L'état est noté sur chaque ligne.

1. **Codé le 22/12, à voir en jeu.** **Contrôle « neige » avant départ** : lire les 3 réglages d'hiver et prévenir s'ils sont allumés. Petit, et protège la visée, dont tout dépend.
2. **Fait le 22/12** ([simulateur-nuit-github.md](../simulateur-nuit-github.md)). **Simulateur de nuit lancé par GitHub** : quelques nuits simulées à chaque changement ; une régression se voit le matin même. Moyen.
3. **Vie qui baisse : climat ou ennemi, lu sur le serveur** (`environment_damage_event`, retiré si refusé) : moins de fuites pour rien, et une vraie attaque reconnue plus tôt. Petit. **Codé le 22/12** (`ClimateDamage`, règle dans `moteur.md` § 3.3), à voir en jeu.
4. **Codé le 22/12, à voir en jeu** ([moteur.md](../moteur.md)). **Bilan du matin** : heures, arbres, objets déposés, chaque arrêt et sa raison, sur un écran et dans un fichier. Moyen ; sans lui, une nuit ratée est longue à comprendre.
5. **Codé le 22/12, éteint par défaut, à voir en jeu** ([depot-stash.md](../depot-stash.md)). **Nourriture reprise au stash** pendant le dépôt quand la réserve passe sous 2 h (ticket #16) : une nuit ne s'arrête plus faute de repas. Moyen, après le premier dépôt réussi en jeu.

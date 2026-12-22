# Relecture du cycle complet, entre les morceaux (22/12, sur la v0.5.13)

Lecture du code et du code officiel du jeu, jamais essayé en jeu. Rappel d'unités : 1 case affichée à l'écran = 3 petites cases du serveur ; plusieurs défauts viennent de ce mélange.

## Corrigé
| Défaut | Effet avant | Maintenant |
|---|---|---|
| Chariot posé entre 0,7 et 3 cases du personnage | Le bot voulait marcher jusqu'à lui par la grande carte, qui refuse un but si proche : départ impossible, fin de nuit | Maj+B directement jusqu'à 1,7 case ; clic au sol pour une marche de 3 cases ou moins ; Maj+B tentée même si la marche finit court |
| Arrivée au stash | Le trajet s'arrêtait à 3 cases, le dépôt en exigeait 2 : dépôt raté à chaque essai | Le dépôt accepte 4 cases, M finit la marche |
| Après un danger | Arbres déjà coupés comptés deux fois (objectif atteint trop tôt) | Comptés une fois |
| Changement de zone avec le chariot resté loin | Départ sans chariot, puis coupe impossible | Chariot ramené avant de partir |
| Chariot à plus de 30 cases, ou relief en travers | Impossible d'aller le chercher ; 2 min au plus | Long trajet avec détours, délai selon la distance |
| Plus d'arbre à portée du chariot | Tout le carré de 16 cases mis de côté (jusqu'à 2 h) malgré les arbres restants | Le chariot se rapproche des arbres restants |
| Coup reçu pendant une coupe du cycle | Deux fuites en même temps (fenêtre et moteur) | Une seule, celle du moteur |
| Trois premiers coups ratés de suite | Fin de la nuit | L'arbre raté est écarté 20 min, le bot passe au suivant ou à une autre zone ; arrêt après 6 échecs de suite sans un arbre abattu (3 si un arbre sauvage pas permis, d'un autre palier ou hors zone, a été frappé par erreur). Un arbre planté, fertile ou inconnu touché : arrêt définitif dès le premier coup (avant, la récolte continuait si la coupe avait pu être arrêtée) |

Relecture indépendante des corrections : NO GO, puis deux points corrigés : une attaque pendant un clic au sol laisse finir le geste (5 s au plus) avant de fuir ; un chariot plein un peu trop loin du stash est ramené puis vidé, jamais oublié.

Les règles de la fuite, du tour de geste et du clic au sol sont dans le moteur, avec leurs tests ; les gestes à l'écran eux-mêmes ne se prouvent qu'en jeu.

Seconde relecture : NO GO, puis corrigé : « Plan B » est ignoré dans le cycle (il effaçait les échecs et les arbres interdits, donc pas d'arrêt) ; une reprise du point ne passe plus pour un arbre raté ; plus d'arbre debout mais une repousse connue = attente, pas fin de nuit.

## Laissé, à savoir
- Attente de repousse de plus de 30 min sans action : le jeu déconnecte ; c'est la relance après déconnexion qui reprend.

## À vérifier seulement en jeu
Repris étape par étape dans la marche à suivre de [E-010](../etapes/E-010-cycle-complet.md).
1. Maj+B prend le chariot à 1 ou 2 cases, sans marche avant (portée 5 petites cases dans les notes du client).
2. Clic au sol près du chariot : ne prend ni ne lâche rien, y compris chariot tiré.
3. Au stash, à 3 ou 4 cases : l'étiquette est lue, M fait marcher puis ouvre la fenêtre.
4. Le chariot lâché à l'arrivée apparaît dans la fenêtre du stash (10 petites cases au plus du personnage).
5. Maj + clic vide bien la pile vers le stash (cadre jaune, bouton Transfer).
6. Chèvre : touche 0, puis elle suit pendant tout le trajet.

# D-124 — v0.5.5 : premier coup de hache calculé, chariot toujours là

- **Statut** : Validée
- **Date** : 2026-12-13
- **Validée par** : Julien (« oui, lance le premier coup de hache »)
- **Liens** : D-097, D-102, D-106, D-121, D-123

## Règle de Julien
Le bois et la pierre donnent des objets de taille **cargo** : sans chariot, rien pour les ranger. **Le chariot est toujours avec lui, c'est le cas normal.** La chèvre sert plutôt à la chasse. À pied sans rien : presque jamais. Le chariot ne doit créer ni biais ni erreur.

## Défaut trouvé
Depuis la v0.4.46, l'ancien premier coup **s'arrêtait dès que Julien tirait son chariot** (« personnage monté »), et prenait la marche avec le chariot pour une erreur.

## Décision
1. Ni chariot ni chèvre à 5 cases au plus : pas de récolte, le bot le dit.
2. Personnage arrêté depuis 1 s, puis W.
3. Direction : D-123. Avec le chariot, si la goutte et le calcul sont d'accord à 4° près, le calcul est pris (plus juste).
4. Arbre à **4 cases au plus**, du bon palier, tronc visible. L'arbre demandé d'abord, sinon le plus proche.
5. Souris sur le tronc calculé. 8 points au plus, tous près du centre du tronc. **Place du chariot et du personnage à l'écran calculée et interdite.**
6. Contour vert, sous la souris, qui monte au-dessus d'elle comme un arbre ; sinon point suivant.
7. **Un seul M**, puis confirmation du serveur. Chariot pris ou lâché, autre cible, autre action : arrêt du bot.
8. L'ancien balayage de l'écran est retiré.

## Testé
989 tests verts. Visée rejouée sur 8 images avec le chariot : points sur les arbres, chariot entièrement couvert par la zone interdite. **Pas encore essayé en jeu.**

## Objectif
9 arbres sur 10 du premier coup, 0 mauvais objet. Ensuite : marcher seul jusqu'à l'arbre.

## Limites
- Direction inconnue après une fabrication : faire deux pas.
- Un rocher devant le tronc n'est pas connu du calcul : le contour vert le détecte, le bot renonce.
- Zone interdite réglée sur le chariot ; la chèvre utilise la même taille. À vérifier.

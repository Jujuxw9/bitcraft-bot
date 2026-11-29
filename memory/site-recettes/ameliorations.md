# Améliorations du site des recettes (phase « user-friendly »)

Suivi des demandes de Julien (et plus tard de ses amis). Décisions : D-077, D-090.

## Faites
| Version | Date | Amélioration | Demandée par |
|---|---|---|---|
| 0.1.11 | 2026-11-29 | **Vue « Grouped » du projet** : troisième bouton à côté de Tree / List, sur la page Projet. Chaque objet une seule fois, avec la quantité de toutes les branches additionnées (ex. 48 Ferralith Ingot pour 12 outils Pyrelite au lieu de 8 lignes séparées) : « To craft » puis « Raw materials ». Coche et « have » pour l'objet entier, repris dans Tree et List. Essai réel sur le projet de Julien (8 outils Pyrelite : 60 lignes, aucun doublon). « Push direct » demandé | Julien (29/11) |
| 0.1.10 | 2026-11-29 | **Comparer les recettes** : bouton « Compare recipes » à côté du choix de recette (objets à plusieurs recettes, 652 dans le jeu). Tableau des 12 mêmes recettes que la liste : matières premières (unités), sortes, cases, nombre de fabrications, pour la quantité choisie et sans les coches ; « ★ Easiest », « Cheapest » (le moins d'unités), « In use » ; bouton « Use » pour prendre une recette. Se met à jour avec la quantité. Page d'un objet seulement. « Pour tester » (Julien). Déployée le 29/11 | Claude (idée n° 4), acceptée par Julien |
| 0.1.9 | 2026-11-29 | **« Still needed » rangé par métier** : un groupe par métier avec l'outil et son tier le plus haut (« Forestry · Axe T3 », « Mining · Pickaxe T3 », « Foraging · Machete T3 »…), puis Hunting, « Bought from a traveler », « Other sources » ; ordre fixe ; dans chaque groupe, les plus nombreuses d'abord. Bascule « By profession / All » gardée dans le navigateur ; le texte copié suit le rangement (titres en gras pour Discord). Objet et projet. Déployée le 29/11 | Claude (idée n° 3), choisie par Julien |
| 0.1.8 | 2026-11-29 | **Fluidité, sans rien enlever** : ordre par machine 75 fois plus rapide (2 à 3,5 s → 20 à 30 ms sur les plus gros objets ; résultat identique vérifié sur 4 306 cas) ; nombres écrits avec un format préparé une fois (≈ 200 ms gagnées à chaque dessin des gros arbres) ; recherche 6 fois plus rapide (résultats identiques sur 137 requêtes) ; le navigateur ne dessine que les cases visibles ; le serveur répond « rien n'a changé » (304) à un visiteur qui revient : 0,5 Mo de données non retéléchargées ; `calc.js` chargé en même temps que `app.js`. Bug corrigé : « Craft order » plantait si le navigateur interdit le stockage. Déployée le 29/11 (vérifié par Internet : 2ᵉ visite = 304, 0 octet) | Julien (passe d'optimisation) |
| 0.1.1 | 2026-11-26 | Glisser l'arbre ne sélectionne plus de texte | Julien |
| 0.1.1 | 2026-11-26 | Quantité : champ qui s'élargit + boutons −50 −5 −1 +1 +5 +50 ; plus de petites flèches dans les champs de nombres | Julien |
| 0.1.1 | 2026-11-26 | Boutons Tree / List : le bouton actif se met à jour | Julien |
| 0.1.1 | 2026-11-26 | Reset en rouge | Julien |
| 0.1.2 | 2026-11-28 | Bouton « Copy » sur « Still needed » : la liste en texte (une ligne par matière, tier, stacks) pour Discord ; si le navigateur refuse la copie, le texte s'affiche déjà sélectionné. Déployée le 28/11 | Julien (D-090 n° 1) |
| 0.1.4 | 2026-11-28 | **Feedback** : formulaire bug / idée enregistré sur le serveur, lu par Claude (DS-001, [demandes.md](demandes.md)). Audit de sécurité, puis déployée le 28/11 ; 2 demandes de test de Claude (pseudo « ClaudeTest ») dans le fichier, marquées lues | Julien (pour ses amis) |
| 0.1.7 | 2026-11-28 | **Accueil « Recently viewed »** : les 12 derniers objets consultés (quantité et progression si l'objet est commencé ; le lien rouvre la page avec la quantité et la recette choisies), bouton « Clear ». **Propre à chaque visiteur** (Julien) : gardé dans son navigateur, jamais envoyé au serveur. Raccourci « My project » sur l'accueil si le projet n'est pas vide. Déployée le 28/11 | Julien (D-090 n° 5) |
| 0.1.6 | 2026-11-28 | **Projet à plusieurs objets** : bouton « + Add to project » sur chaque objet (quantité et recette reprises, même objet = quantités additionnées, 30 objets au plus) ; page « Project » (lien du menu avec le nombre d'objets) : liste des objets (quantité, recette, retirer), arbre ou liste commune avec coches et « have », progression, « Still needed » mis en commun avec Copy, ordre par machine. Gardé dans le navigateur seulement. **En plus** (Julien) : **image de la machine** à côté de son nom dans « Craft order » (images du jeu, déjà sur le serveur ; 2 machines sans image) et **icône de l'onglet** (marteau sur une planche, dessinée par Claude). Déployée le 28/11 | Julien (D-090 n° 4) |
| 0.1.5 | 2026-11-28 | **Ordre de fabrication par machine** : « Craft order » rangé par machine (tout ce qu'on peut faire à une machine, puis la suivante), sans jamais fabriquer un objet avant ses ingrédients ; une machine revient plus loin si l'ordre l'impose. Bascule « By machine / Step by step » gardée dans le navigateur. Sur 474 objets réels : 16 % de changements de machine en moins. Déployée le 28/11 | Julien (D-090 n° 3) |
| 0.1.3 | 2026-11-28 | **Lien à partager** : l'adresse de la page contient l'objet, la quantité et la recette choisie (si ce n'est pas la plus facile), et se met à jour à chaque changement ; bouton « Share link » qui copie l'adresse. Un ami qui l'ouvre voit la même quantité et la même recette (ses propres coches restent les siennes). Déployée le 28/11 | Julien (D-090 n° 2) |

## À faire (D-090, dans l'ordre)
**Règle de Julien (28/11)** : une amélioration = une version, déployée avant de commencer la suivante, pour bien distinguer les fonctions.

1. ~~**Copier la liste**~~ : faite en 0.1.2.
2. ~~**Lien à partager**~~ : fait en 0.1.3.
3. ~~**Ordre de fabrication regroupé par machine**~~ : fait en 0.1.5.
4. ~~**Projet à plusieurs objets**~~ : fait en 0.1.6 (avec l'image des machines et l'icône de l'onglet, demande de Julien : tout dans la même version).
5. ~~**Accueil** : objets consultés récemment~~ : fait en 0.1.7. **Toutes les améliorations de D-090 sont faites** ; la suite viendra des demandes des amis (Feedback) et de Julien. **Propre à chaque visiteur** (Julien, 28/11) : historique gardé dans son navigateur, jamais sur le serveur ni partagé.

## Idées proposées par Claude (29/11)
1. ~~Projet partagé par lien~~ : **refusé** par Julien (29/11).
2. ~~Répartition entre joueurs~~ : **refusé** par Julien (29/11).
3. ~~**« Still needed » rangé par métier ou par outil**~~ : **accepté**, fait en 0.1.9.
4. ~~**Comparer les recettes**~~ : **accepté** « pour tester », fait en 0.1.10.
5. ~~Site installable sur le téléphone~~ : **refusé** (Julien, 29/11 : personne ne regarde le site sur téléphone).

## Refusé
- Projet partagé par lien ; répartition entre joueurs (Julien, 29/11).
- **Tout ce qui concerne le téléphone** (Julien, 29/11) : « on s'en fout du tel, personne ne regarde sur tel ce site ». Plus d'idée ni de test pour le téléphone ; l'affichage actuel reste tel quel.
- Outil du tier d'avant considéré comme déjà possédé (Julien, 28/11).

## Retours des amis
- Deux amis ont testé le site et l'aiment (28/11). Leurs demandes arrivent par le bouton Feedback (v0.1.4) : voir [demandes.md](demandes.md).

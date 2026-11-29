# Améliorations du site des recettes (phase « user-friendly »)

Suivi des demandes de Julien (et plus tard de ses amis). Décisions : D-077, D-090.

## Faites
| Version | Date | Amélioration | Demandée par |
|---|---|---|---|
| 0.1.8 | 2026-11-29 | **Fluidité, sans rien enlever** : ordre par machine 75 fois plus rapide (2 à 3,5 s → 20 à 30 ms sur les plus gros objets ; résultat identique vérifié sur 4 306 cas) ; nombres écrits avec un format préparé une fois (≈ 200 ms gagnées à chaque dessin des gros arbres) ; recherche 6 fois plus rapide (résultats identiques sur 137 requêtes) ; le navigateur ne dessine que les cases visibles ; le serveur répond « rien n'a changé » (304) à un visiteur qui revient : 0,5 Mo de données non retéléchargées ; `calc.js` chargé en même temps que `app.js`. Bug corrigé : « Craft order » plantait si le navigateur interdit le stockage. Prête, testée ; déploiement à valider par Julien | Julien (passe d'optimisation) |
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

## Idées proposées par Claude (29/11, en attente de l'avis de Julien)
1. **Projet partagé par lien** : comme « Share link », mais pour tout le projet (objets, quantités, recettes) ; un ami de la guilde ouvre la même liste chez lui.
2. **Répartition entre joueurs** : dans « Still needed », attribuer chaque matière à un joueur de la guilde, puis copier la liste de chacun pour Discord.
3. **« Still needed » rangé par métier ou par outil** : bois, minerai, plantes… pour préparer une tournée de récolte sans changer d'outil.
4. **Comparer les recettes** : à côté du choix de recette, le total de matières premières de chaque recette, pour voir la moins chère.
5. **Site installable sur le téléphone** : icône sur l'écran d'accueil, ouverture instantanée et consultation possible sans réseau.

## Refusé
- Outil du tier d'avant considéré comme déjà possédé (Julien, 28/11).

## Retours des amis
- Deux amis ont testé le site et l'aiment (28/11). Leurs demandes arrivent par le bouton Feedback (v0.1.4) : voir [demandes.md](demandes.md).

# D-119 — v0.5.2 : le bot entre seul dans le jeu, « @GPT » retiré ; règles du danger précisées

- **Statut** : Validée
- **Date** : 2026-12-12
- **Validée par** : Julien (« prépare la v0.5.2 maintenant »)
- **Liens** : D-118, D-052, D-054, Q-028, Q-037

## Réponses de Julien
- Eau : seulement peu profonde, jamais nager. « Déplacements » allumé par défaut. (Les deux points de D-118 sont confirmés.)
- **Ennemi encore là 5 minutes après une fuite** et qui empêche de travailler : le bot s'arrête.
- **À terre** : le plus important est de **récupérer le chariot avec son contenu**. Se relever, courir au chariot, le prendre, puis courir le plus loin possible. S'il retombe, il recommence. **Plus de 5 morts : arrêt.**

## Fait dans la v0.5.2
1. **Entrée dans le jeu** : quand c'est le bot qui a lancé le jeu, il clique sur l'accueil, puis sur « ENTER BITCRAFT ». Interrupteur « Entrer dans le jeu » (OPTIONS), allumé.
   - « LOG OUT » est 76 pixels sous le bouton. Le bot lit le mot, pose la souris, et ne clique que si le bouton est devenu **doré** (couleur du survol).
   - Pendant le chargement, les boutons sont 41 pixels plus haut ou gris : pas de clic.
   - Au plus 2 clics par écran, 5 minutes en tout. Les autres actions du bot restent bloquées hors du jeu.
2. **« @GPT » retiré** : le bot ne sait plus écrire dans le chat (frappe de texte, Entrée et Échap supprimées). L'archive locale du chat et la détection « chat ouvert » restent. Le dossier `phrases-chat` de Julien n'est pas effacé ; il ne sert plus.

## À décider à l'étape « Danger »
- Reprendre le chariot demande de **monter dessus**, ce qui est interdit au bot aujourd'hui (Maj + B, et M sur le chariot). L'exception serait limitée à ce cas : personnage tombé, chariot laissé sur place.

## Testé
942 tests verts (ceux du chat ont été supprimés avec lui). Bouton contrôlé sur 48 captures de l'écran de connexion et sur toutes les captures d'accueil et de chargement. **Pas encore essayé en vrai.**

## Essai du 12/12 au soir et du 13/12
Entrée dans le jeu **ratée** : accueil pris pour un écran appris, donc pas cliqué ; « ENTER BITCRAFT » jamais vu doré (cause inconnue). Détail : [passation](../archive/echanges/2026-12-13-passation-nouveau-claude.md).

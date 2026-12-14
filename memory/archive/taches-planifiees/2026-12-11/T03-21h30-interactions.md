# T03, 21:30 : interactions (ligne 3)

## Fait
- Fiche [03-interactions.md](../../../technique/client-profond/03-interactions.md) et sa [suite](../../../technique/client-profond/03-interactions-suite.md) (les 91 classes `Abilities`).
- Aucun sous-agent utilisé. Aucun changement dans `src/`.

## À retenir
1. M et clic droit font la même action ; M est plus sûr (il ne fait jamais marcher dans le vide).
2. M prend l'objet du dernier survol, recalculé toutes les 0,1 s si la souris est fixe : attendre 150 ms après un mouvement de caméra.
3. Contour rouge : M ferait quand même marcher jusqu'à l'arbre avant le refus. Le bot a raison de refuser.
4. Clic gauche sur un tronc : le personnage va derrière, pas à l'arbre.
5. Chariot : M monte ou descend. Le coffre s'ouvre par Maj + clic droit.
6. Le curseur du jeu (hache, main, bâtiment) sépare un arbre du chariot, d'une fougère et de la banque. Idée nouvelle pour le bot, à essayer.

## Pas fait
- Classes secondaires (inventaire, sièges, maître de jeu) : relevées par un script, pas lues en entier. Combat laissé à la ligne 9, transferts à la ligne 7.
- Rien n'a été vérifié en jeu.

## Pour la suite
- Ligne 4 : le rayon vise les capsules des modèles d'arbres, recopiées par `Feature.cs:199-241` (position, rotation et échelle locales du modèle).
- Ligne 5 : un clic gauche sur un objet ajoute « aller à côté » (`moveToNeighbor`, `PlayerActionController.cs:699-704`).
- Ligne 7 : banque = priorité 2000, fenêtre ouverte en local ; transferts : Maj = tout, Ctrl = 1 (`AbilityTransfer.cs:91-98`).
- Ligne 13 : proposer la lecture du curseur de Windows.

## Question pour Julien
D'accord pour que le bot lise l'image du curseur par Windows, comme il lit déjà l'écran ?

## Quota
Vers 21:38 : 85 % de la limite de 5 h, 32 % de la semaine. Remise à zéro à 23:30. **La tâche de 22:30 risque d'être coupée** ; la suivante la rattrape.

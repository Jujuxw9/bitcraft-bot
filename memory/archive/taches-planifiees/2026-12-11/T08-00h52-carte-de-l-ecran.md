# T08, 00:52 : carte de l'écran (ligne 8)

Tâche prévue à 01:30, lancée à la main à 00:52.

## Fait
- Fiche [08-carte-de-l-ecran.md](../../../technique/client-profond/08-carte-de-l-ecran.md) : positions du HUD, couleurs du thème sombre, fenêtres, états de l'écran, voile.
- Mesures sur 234 captures du 24/11 au 11/12, avec des scripts jetables hors du dépôt.
- Aucun sous-agent. Aucun changement dans `src/`.

## À retenir
1. Écran « inconnu » : le bot peut encore agir, et il ne cherche plus les fenêtres. À corriger en premier.
2. Voile de mort : calcul faux (mélange linéaire). Bornes justes dans la fiche, 2.6.
3. Fenêtres : chercher le cadre de 4 px (`#828286`, ou `#BA9B17` si inventaire actif), pas des taches de fond.
4. Case « 0 » de la barre = chèvre le 11/12 : touche non interdite par le bot.
5. Une capture montre banque et chariot actifs, sac non : piège de la fiche 7 confirmé comme possible.

## Pas fait
- Voile de mort, bandeau d'erreur, montée de niveau, dialogue et menu du clic droit : pas mesurés sur capture sombre.
- Écran de connexion : captures non ouvertes (l'e-mail de Julien peut y figurer).

## Pour la suite
- Ligne 9 : losange rouge et épées sous le portrait = combat ; mort à lire d'abord sur le serveur.
- Ligne 11 : reconnexion du client, icône après 10 s, écran plein après 180 s.
- Ligne 13 : proposer « écran inconnu = aucune action » comme principe ; l'écran ne sert qu'à dire si l'on peut agir et à confirmer l'objet survolé.

## Questions pour Julien
1. La case 10 (« 0 ») contient-elle toujours la chèvre ? L'interdire (recommandé : oui) ?
2. D'accord pour bloquer toute action sur un écran non reconnu (recommandé : oui) ?

## Quota
Vers 01:00 : 46 % de la limite de 5 h, 40 % de la semaine.

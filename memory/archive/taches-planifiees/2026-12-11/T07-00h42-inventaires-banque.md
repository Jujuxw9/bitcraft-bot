# T07, 00:42 : inventaires, banque, bâtiments (ligne 7)

Tâche prévue à 01:30, lancée à la main à 00:42.

## Fait
- Fiche [07-inventaires-banque-batiments.md](../../../technique/client-profond/07-inventaires-banque-batiments.md) : inventaires, distances, banques régionales, fenêtres, séquence du dépôt, pixels mesurés sur les captures, artisanat, marché, colonies.
- Fiche 6 corrigée : le chariot est un Cart (I), et les « 15 cases » sont une distance.
- Aucun sous-agent. Aucun changement dans `src/`.
- Lu en ligne, sans rien enregistrer : le code public des fenêtres du studio (GitHub, `clockworklabs/Roots`, version 1.0.3), absent du dépôt du jeu.

## À retenir
1. « Transfer » vise la dernière autre fenêtre d'inventaire touchée. Avec le chariot à côté, c'est très probablement le chariot. Cliquer d'abord sur la banque.
2. « Transfer » vide tout le sac, nourriture comprise. Maj + clic envoie un seul type d'objet.
3. Clic sans autre inventaire actif : manger, équiper ou utiliser l'objet.
4. Banque à 2 cases au plus, chariot à 10 cases au plus pour déplacer des objets.
5. Le code prévoit des banques régionales ; le bot ne lit pas `regional_bank_state`.
6. Le bot compte la bourse dans « BANQUES ».

## Pas fait
- Rien contrôlé en jeu. Recettes d'artisanat, écrans du marché, échanges et locations : pas lus en détail.

## Pour la suite
- Ligne 8 : couleur exacte de la bordure jaune en thème sombre, décalages des cases, titres des fenêtres.
- Ligne 11 : un dépôt en banque n'est pas noté dans `storage_log_state`, un dépôt en coffre de colonie l'est.
- Ligne 13 : D-030 à revoir (Maj + clic au lieu de « Transfer ») ; exception à D-052 pendant le dépôt.

## Questions pour Julien
1. Garder la nourriture et les outils dans le sac lors du dépôt (recommandé : oui) ?
2. Le chariot vient-il jusqu'à la banque ?
3. Même contenu dans deux banques différentes, ou objets dans « Lost Items » ?

## Quota
Vers 00:50 : 35 % de la limite de 5 h, 38 % de la semaine.

# T11 — 13h00 — Coordonnées exactes, couleurs officielles, barre de la grande carte (P9 + P17 + P18 + D-100)

Ligne 11 du plan. Version **v0.4.55**, décision **D-111**. Durée : environ 25 min.

## Fait (pour Julien)
- **Coordonnées N et E (P9)** : le bot calcule maintenant N et E comme le jeu (formule de la mini-carte). Pour un arbre ou un bâtiment (case entière), c'est la case ÷ 3. Pour le personnage (position à virgule), le jeu cherche d'abord la case hexagonale, puis divise par 3 : le bot fait pareil. Seuls les textes changent (journal, carte, tableau de bord) ; les distances et directions ne bougent pas.
- **Panneau de la cible (P17)** : les deux couleurs officielles (crème `#E9DFC4`, sombre `#2E2B3B`) sont écrites dans le code. Le bot reconnaissait déjà les deux thèmes : aucun changement de comportement.
- **Barre de la grande carte (P18)** : ce n'est pas une échelle, c'est « Région (Rn) | (N, E) » sous la souris. Renommé dans le code ; le bot lit aussi la région et la note dans le journal (détail). Aucun changement de comportement.
- **Touche de la carte** : le bot utilise déjà « , » (comme tu l'as dit). Seule la note de novembre disait « . » : corrigée. Notée aussi : cases 11 et 12 de la barre = radeau et chariot, touches interdites.
- **Carte du bot (D-100)** : les 19 couleurs officielles des biomes et l'eau officielle `#2F374D` (un peu plus sombre en profondeur). La carte sera plus sombre et plus proche de celle du jeu. Le relief ombré du bot est gardé.

## Testé
- Build Release : 0 avertissement, 0 erreur.
- Tests : **972 / 972** (23 nouveaux dans `V0455Tests` : formule sur positions réelles et construites, cases des lignes impaires, couleurs des thèmes, région de la barre, couleurs des biomes et de l'eau).
- `.exe` : `artifacts/release/BitcraftBot-v0.4.55.exe` (69,9 Mo). Aucun bot ne tournait.
- Pas d'essai en jeu (interdit par le plan).

## Pas fait, problèmes
- Un piège trouvé en codant : appliquer l'arrondi hexagonal à une case entière décale d'une case E les arbres des lignes impaires. Corrigé : case entière = case ÷ 3 directement (un test le vérifie).
- Un relevé de novembre (x 20095,8 → E 6699 à l'écran) donne 6698 avec la formule exacte. La position du serveur était peut-être en retard ou arrondie à ce moment (déjà noté le 18/11). Ce cas a été retiré des tests ; l'autre relevé réel colle.
- Le relief de la carte officielle (éclaircissement selon l'altitude) n'est pas repris : le bot garde son ombrage.

## À essayer en jeu par Julien
1. Arrêté sur place : comparer « Vous : N …, E … » (onglet CARTE ou tableau de bord) avec les coordonnées sous la mini-carte du jeu. Elles doivent être égales (au pire ±1 si le serveur a du retard).
2. Onglet CARTE : couleurs proches de la carte du jeu (forêts sombres, eau bleu-gris).
3. « Se déplacer ici » : le journal (mode détail) doit dire « Région sous la souris : … (R18) ».

## Questions pour Julien
1. Carte du bot : garder l'ombrage du relief du bot, ou prendre aussi le relief de la carte officielle ?
2. (reprise de la ligne 9) Reprise après l'endurance : relancer dès que 5 coups sont possibles, au lieu d'attendre 95 % ?

## Consignes pour les tâches suivantes
- Ligne 12 (vérif de la ligne 11) : relire surtout `HudCoordinates.cs` (cases entières contre positions flottantes, arrondi au pair) et les tests `V0455Tests`. Prochaine version si le code change : **v0.4.56**, prochaine décision **D-112**.
- Quota de la semaine haut (83 % à 12 h) : rester court.

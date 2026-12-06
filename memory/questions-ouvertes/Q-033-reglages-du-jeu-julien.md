# Q-033 — Réglages du jeu de Julien (contrôle, mini-carte, thème, barre, Foresterie)

- **Statut** : Réponse partielle (06/12)
- **Priorité** : Haute (premier coup et caméra)
- **Créée le** : 2026-12-06
- **Liens** : D-094, D-097, [impact-sur-le-bot.md](../technique/jeu-open-source/impact-sur-le-bot.md)

## Question
L'analyse du code du jeu montre que plusieurs comportements dépendent des réglages du joueur. Julien, dans ses options :
1. Quel mode de contrôle : « clic gauche pour bouger » (défaut), « clic gauche pour interagir » ou « WASD » (ZQSD) ?
2. La mini-carte est-elle verrouillée au nord (« Lock minimap ») ? Sans ce verrou, la carte tourne et le cône n'est pas affiché de la même façon.
3. Thème de l'interface : clair ou sombre ? (Panneau de la cible crème ou sombre.)
4. Que contiennent les cases 11 et 12 de la barre d'action (touches « - » et « = » en position US) ?
5. Touche de la carte et touche Interact : M (AZERTY) pour Interact, « , » pour la carte, sans conflit ?
6. Niveau de Foresterie actuel (20 / 30 / 40 / 50 requis pour T2 à T5) ?
7. Garder la machette hors de la ceinture pendant la coupe, pour que les fougères restent rouges ?

## Pistes / options
- Une partie se lit sans Julien : le niveau de Foresterie (`experience_state`) ; les remappages sont dans le registre (clés `EarlyAccess:BindingOverrides_<GUID>`), mais le registre contient aussi le jeton : ne jamais énumérer la ruche, ne lire que des clés nommées.
- Le plus simple : une capture des options par Julien.

## Ce qui bloque
Les réponses de Julien.

## Réponses de Julien (06/12)
- 2. Mini-carte **verrouillée au nord** : oui. Donc la carte ne tourne pas et le cône (direction de la caméra) est affiché.
- 3. Thème **sombre** : panneau de la cible `#2E2B3B`, texte `#E9DFC4`.
- 6. Foresterie **≈ 57** (« je crois ») : suffit pour T5 (50 requis). À relire dans `experience_state`.
- Carte aux couleurs officielles : oui → D-100.
- 1. Déjà répondu le 16/11 (session 04, `technique/raccourcis-du-jeu.md`) : ZQSD tourne la caméra, W recentre, clic gauche = aller, clic droit = cibler + aller + interagir. C'est le mode **par défaut** (« clic gauche pour bouger »).
- 5. Carte = « , » AZERTY (D-091), Interact = M AZERTY (D-080) : pas de conflit.
- Restent : 4 (cases 11 et 12), 7 (machette hors ceinture).

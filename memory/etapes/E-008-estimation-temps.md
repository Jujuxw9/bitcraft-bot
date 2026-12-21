# E-008 — Estimation du temps de coupe pour les arbres repérés

- **Version visée** : v0.5.9, branche `claude/project-thread-sso23u`, pas sur `main`
- **État** : codée, relue (GO), 1048 tests verts, sur la branche. Demandée par Julien le 19/12 (« calculer le temps passé à couper des arbres en incluant les pauses de repas et les refills de stamina, pour 5 ou 6 arbres que tu identifies sur la map »). **Go de Julien nécessaire avant la fusion.**

## Ce que fait le bot
1. Au **F3**, le bot repère les arbres qu'il va couper (palier choisi, à 5 cases du chariot, hors liste noire, dans l'ordre où il les prendra, **6 au plus**) et affiche une estimation :
   « 5 arbres T4 ≈ 1 h 32 : coupe 1 h 21, repos d'endurance 7 min, repas 1 min, marches 3 min ».
   Écrite au journal, dans une bulle de l'overlay et dans le rapport d'essai.
2. **Après chaque arbre abattu**, nouvelle estimation pour les arbres restants, avec le **rythme mesuré** sur les arbres déjà coupés.
3. Le calcul (avant le premier arbre, valeurs de départ) :
   - **coupe pure** = points de l'arbre (lus sur le serveur) ÷ rythme de coupe ;
   - **repos d'endurance** : cycles de ~6 min de coupe et ~35 s de repos **avec le bonus de repas actif** (essai du 19/12) ; **sans le bonus, ~18 min 20 de repos** par cycle (fiche 06 §2.4) : le bonus est lu par la fenêtre ;
   - **repas** : premier repas quand la faim passe sous 30 % (repas automatique), puis un par aliment ; ~15 s chacun (à vérifier) ;
   - **marches** : ~3 s par case entre deux arbres (à vérifier), plus ~10 s de premier coup ;
   - rythme de départ : **1 150 points par minute de coupe pure**, valable pour le T4 et la hache du 19/12 ; autre palier : « estimation grossière ».
4. **Après le premier arbre abattu**, le rythme mesuré (repos et repas **déjà compris**) remplace tout le calcul : pas de double compte.
5. Le message dit combien d'arbres sont mûrs ou jeunes (un mûr T4 ≈ 75 min, un jeune ≈ 19 min).

## Limites
- Valeurs de départ venues d'un seul essai (T4, 19/12) : **à vérifier** sur d'autres paliers ; l'estimation se corrige seule après le premier arbre.
- Ne compte pas les imprévus (replacement, relance de coupe, plan B, arbre cédé).
- Rien n'est envoyé au serveur ; aucun geste : c'est un calcul.

## Lots
- `CutTimeEstimator` (règle pure) ; `TreeChooser.Plan` (ordre des N prochains arbres, même règle que le choix) ; affichage au F3 et après chaque arbre.
- Tests : un Mature T4 ≈ 75 min (essai du 19/12) ; 5 arbres ; repas comptés ; rythme mesuré pris en compte ; aucun arbre.

## Relecture de la fiche
- Relecture critique (sous-agent Opus, 19/12) : NO GO, 2 graves et 3 moyens corrigés : rythme mesuré sans double compte des repos et repas, repos long sans bonus de repas, palier autre que T4 signalé, ordre des arbres identique au vrai choix (testé), repas à partir de la faim lue, mûrs et jeunes nommés. Noté : endurance de départ pas comptée (premier cycle).

## Relecture du code
- Relecture indépendante (sous-agent Opus, 19/12) : GO sous conditions, corrigé : bonus de repas lu au F3 transmis au moteur (journal et bulle d'accord), repos longs seulement jusqu'au premier repas, rythme mesuré en cumul et sans les coupes reprises en cours, arbre en cours ou du point de reprise en tête de l'estimation, arrondi des minutes. Noté : la bulle du F3 ne connaît pas la liste noire du point de reprise (seules les marches changent).
- 1048 tests verts, 0 avertissement. **Pas encore essayé en jeu.**

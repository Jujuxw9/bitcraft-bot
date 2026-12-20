# Pages Riverwood du site (Stats, Quêtes, Rappels)

20/12/2026, branche `claude/site-riverwood-pages` (pas encore sur main, pas encore en ligne). Plan validé par Julien le 20/12 (GO).

## Ce que font les pages (toutes protégées par mot de passe)
- **/stats** : relevé quotidien à 06h00 (heure de Paris) des membres de Riverwood (niveaux, XP, gains 1 j / 7 j / 30 j, dernière connexion, rangs) + trésor et réserves. Courbes à partir du premier relevé (BitJita n'a pas d'historique). Un rattrapage avant 06h00 compte pour la veille.
- **/quetes** : quêtes de voyageur R18 de chaque membre (menu ou pseudo ; pseudo hors Riverwood refusé), classées « À rendre maintenant » (gain net), « Il manque… » (prix d'achat R18), « Peu rentable ». Stock : sac, chariot, stash de Riverwood, coffres communs.
- **/rappels** : objets posés de tous les membres relus toutes les 30 min ; « Prêt maintenant », « Prêt à … », « En cours », « À entretenir » ; groupe « Dans l'eau » (Sift Collector, filets de pêche).
- La liste des membres est toujours relue chez BitJita (jamais figée).

## Fichiers
`bitjita.py` (seul appel à l'API), `access.py` (mot de passe, cookie, menu), `releve.py`, `stats_page.py`, `quetes.py`, `rappels.py`, `public/riverwood.css`, `tools/mot_de_passe.py`, tests `tests/test_riverwood.py`, `test_quetes.py`, `test_rappels.py`. Données dans `data/` (ignoré par Git). Réglages privés dans `riverwood.local.json` (ignoré par Git ; modèle `riverwood.example.json`).

## Mise en ligne (avec Julien, pas encore faite)
1. Copier le code dans `appdata/riverwood-recipes`, créer `riverwood.local.json` avec l'ID du claim (fiches du projet, jamais dans le repo).
2. Définir le mot de passe avec `tools/mot_de_passe.py` en tant que nobody (ou redémarrer le conteneur après).
3. Redémarrer ; vérifier deux relevés de suite et la connexion.
- Déconnexion de tout le monde : changer le mot de passe (un cookie reste valable 30 jours sinon).

## À vérifier
Conditions d'utilisation de BitJita ; durée de 8 h du Sift Collector (« jarre dans l'eau » de Julien, probable) ; sens de `needs_attention` ; « Prêt à HHhMM » jamais vu en réel ; recettes des objets manquants (renvoi au site des recettes).

# Vérification de la mémoire — 2026-11-28

- **Agent** : agent mémoire (Sonnet), lancé avec l'accord de Julien. Aucun commit, aucun autre agent.
- Fichiers exclus (une autre session y écrit) : `decisions/README.md`, `D-091*`, `D-092*`, `echanges/resume-global.md`, `technique/architecture*.md`, `journal/2026-11-28-v0437-*.md`. Seulement signalés. `website-recipes/` et `site-recettes/` : non touchés.

## Résultat des contrôles automatiques
Script `verifier-memoire.ps1` : **0 erreur, 2 attention** (279 fichiers lus).
- ATTENTION : `echanges/2026-11-15-prompt-init-repo.md` fait 304 lignes. Archive de la première session, sans enjeu (Julien accepte un peu plus de 300 lignes). Rien changé.
- ATTENTION : `echanges/resume-global.md` ne cite pas la version en cours v0.4.37 (il dit v0.4.34). Fichier de l'autre session.

## Incohérences de sens
1. **(sens) Résumé global périmé** — `resume-global.md`, titre « recadrage D-091 : v0.4.34 » et point 5 « **v0.4.34** (tests 757/757) ». La version réelle (`Directory.Build.props`, `artifacts/release/BitcraftBot-v0.4.37.exe`) est v0.4.37 ; les commits v0.4.35 / v0.4.36 et la v0.4.37 en cours (overlay, F1 à F8) n'y figurent pas. Correction : mettre à jour version, tests, état. À faire par l'autre session.
2. **(sens) Aucun journal de session pour le 28/11** — `journal/` ne contient rien après le 27/11, et `journal/README.md` n'a pas de ligne 28/11, alors que D-091, Q-030 et les v0.4.34 à v0.4.36 datent du 28/11 (règle B8). Seul le fichier `2026-11-28-v0437-*.md` est annoncé. Correction : une entrée pour le recadrage et les v0.4.34 à v0.4.36, citée dans l'index.
3. **(sens) Q-029 encore « Ouverte » alors qu'un point est tranché** — Q-029, point 1 : « Touche qui ouvre la grande carte : « . » du pavé numérique, ou Maj + « ; » ? ». D-091 point 6 répond : « , » AZERTY, scancode 0x32. Correction : noter la réponse dans Q-029 (le reste reste ouvert : reprise après fuite, eau peu profonde, 30 cases, cargo, interrupteur, Alt + Tab, 2 cases, premier coup). Julien décide s'il la ferme.
4. **(sens) D-091 dit Q-030 « encore ouverte »** — D-091, ligne Liens : « Q-030 (navigation de l'overlay encore ouverte) ». Mais Q-030 est « Résolue → D-091 (navigation horizontale ajoutée le 28/11) » et l'index le dit. Correction : retirer « encore ouverte » dans D-091 (autre session).
5. **(sens) Décisions sur le chat sans note après D-091** — D-091 point 5 retire l'onglet CHAT. D-061 (« onglet CHAT »), D-068 (« onglet CHAT avec tableau, recherche, filtre ») et D-073 (« chat en direct ») restent « Validée » sans note (règle B10). L'archive et le module @GPT continuent, seul l'onglet disparaît. Correction proposée : une note « onglet retiré par D-091 » dans D-061, D-068, D-073 ; Julien confirme.
6. **(sens) Overlay « sans touche » contre F1 à F8** — D-064 point 2 : « **Pas de touche** pour le masquer : seulement l'interrupteur dans le bot » ; D-065 parle d'une « touche tenue ». D-091 introduit F1 (afficher / cacher) à F8. Pas de note « remplacé en partie » dans D-064. Correction : ajouter la note dans D-064 (et D-091 doit citer D-064 dans ses liens).
7. **(sens) D-043 cite l'onglet Recettes** — D-043 tableau : « Recettes | Consulter ». D-083 a retiré l'onglet (27/11), D-091 garde CARTE, PERSONNAGE, VOYAGEURS. D-043 reste « Validée » sans note. Correction : statut « Validée ; onglets Recettes (D-083) et CHAT (D-091) retirés ».
8. **(sens) Fichiers technique non à jour pour la touche de la carte** — `technique/architecture-suite.md` ligne 126 et 130 : « `MapKey` 0x34 », « `MapKeyScanCode` (0x34) ». D-091 : 0x34 n'ouvre rien, la bonne touche est 0x32 (v0.4.34). Section 37 est la dernière, rien sur v0.4.34 à v0.4.37. `architecture.md` ligne 4 : « État actuel (v0.4.33) ». Correction : sections 38+ (v0.4.34 à v0.4.37) et note « corrigé en 0x32 » (autre session).
9. **(sens) Index des décisions : dates vides** — `decisions/README.md`, lignes D-061, D-062, D-063 : colonne Date vide. Les fichiers disent « Date : 2026-11-24 ». Correction mécanique (fichier de l'autre session, non corrigée ici) : ajouter `| 2026-11-24 |` à ces 3 lignes.
10. **(info) D-092** — pas encore créé au moment du contrôle (dernière décision : D-091). La série reste sans trou. Penser à l'ajouter à l'index et à la liste de Q-NNN si une question est liée.
11. **(info) B12, questions anciennes** — aucune question « Ouverte » sans mise à jour depuis plus de 30 jours (Q-028, Q-029 : 27/11). Q-001 et Q-018 « en partie résolues » datent du 15–16/11 : à clore ou reprendre avec Julien quand il aura le temps.
12. **(info) Questions encore sans réponse de Julien** (d'après le résumé global) : Q-028, Q-029, couleurs et relief de la carte, touches des capacités en jeu / Break the Roots / pêche, messages privés en direct, et anciennes (pause du chatbot, messages privés du chatbot, idée 8).

Contrôles sans problème : B1 (pas d'autre contradiction trouvée), B6 (français), B7 (aucune décision supprimée), B11 (pas de terme périmé relevé hors notes historiques), numéros D-001 à D-091 et Q-001 à Q-030 sans trou ni doublon, aucun jeton ni e-mail vu.

## Corrigé directement
Aucun fichier de `memory/` corrigé (les corrections mécaniques possibles touchaient les fichiers réservés à l'autre session). Seulement : ce rapport et sa ligne dans `journal/README.md`.

## À trancher par Julien
- Clore Q-029 en partie (touche de la carte, tranchée par D-091) ou la garder ouverte pour le reste ?
- Ajouter des notes « retiré par D-091 / remplacé en partie » dans D-061, D-068, D-073, D-043, D-064 ?
- Que faire de Q-001 et Q-018 (« en partie résolues » depuis le 15–16/11) ?

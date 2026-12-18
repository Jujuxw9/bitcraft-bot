# D-134 — Méthode de travail reprise du second bot

- **Statut** : Validée
- **Date** : 2026-12-18
- **Validée par** : Julien (« J'adore sa méthode, il faut que tu copies ça », puis « go copie la méthode du second bot » le 18/12)
- **Liens** : D-023, D-120, D-125, D-131 ; idées : [../echanges/2026-12-16-patch-111-et-second-bot.md](../echanges/2026-12-16-patch-111-et-second-bot.md)

## Contexte
Le second bot de Julien (dépôt privé) a une méthode solide : conception écrite avant le code, relecture par un autre agent, rapports d'essai, simulateur de nuit, plus de 1 300 tests. Mais il n'a presque rien fait en jeu. Ce bot-ci est l'inverse : moins de méthode, mais des gestes prouvés en jeu. Julien veut la méthode de l'un **au service du fonctionnel en jeu** de l'autre : « je veux du fonctionnel », « je veux que ça marche ».

## Décision
Chaque étape du plan (= une version) suit ce cycle :

1. **Fiche de conception avant le code.** Un fichier court dans `memory/etapes/` (gabarit dans son README) : le but, ce que le bot fera geste par geste, les risques, les garde-fous, l'essai prévu et son **critère de réussite chiffré, lu sur le serveur**. Julien la valide par un « go » (résumé en quelques lignes, il ne lit pas le code). Pas de ligne de code avant ce go.
2. **Code par petits lots.** Chaque lot compile, a ses tests et un compte rendu de deux ou trois lignes dans la fiche.
3. **Relecture indépendante obligatoire.** Un sous-agent qui n'a pas écrit le code (Opus pour ce qui touche au clavier, à la souris, au serveur ou à la sécurité ; Sonnet sinon, D-125) relit le lot avec la fiche. Il rend « go » ou « no go » avec ses raisons. Rien n'est livré sur un « no go ».
4. **Tests qui rejouent le réel.** En plus des tests unitaires : les journaux et images des essais de Julien deviennent des tests (cas réels rejoués). Un **simulateur de nuit** fera tourner le moteur des milliers de fois sans le jeu pour trouver les blocages (à construire, voir `PLAN.md`).
5. **Essai court et guidé.** Une fiche « marche à suivre » pour Julien, pas à pas : quoi lancer, quoi faire, quoi regarder, quand arrêter.
6. **Rapport d'essai automatique.** Le bot écrit à chaque essai un rapport : chaque geste, le signal attendu du serveur, le délai mesuré, réussi ou non, la raison de chaque arrêt. Julien n'a rien à raconter : Claude lit le rapport (à coder, voir `PLAN.md` ; en attendant, Claude lit les journaux).
7. **Peu de questions, posées juste après l'action** pendant un essai, jamais une longue liste à la fin.
8. **Une étape n'est finie que si l'essai en jeu est réussi.** Un test vert ne prouve rien en jeu.

Plus tard, au jalon 8 du plan : la **commande de production** (« 500 planches, 300 cailloux » : le bot choisit seul la tâche suivante d'après le coffre lu sur le serveur).

## Alternatives écartées
- Garder la méthode actuelle (essais directs sans conception écrite ni relecture) : trop de versions corrigées en jeu, trop de temps de Julien.
- Copier le code ou les rapports du second bot : son dépôt est privé, celui-ci est public (D-120). Seules les idées sont reprises, réécrites.

## Conséquences
- `CLAUDE.md` et les « Règles en vigueur » portent cette méthode.
- Nouveau dossier `memory/etapes/` (une fiche par étape).
- `PLAN.md` : rapport d'essai automatique au chantier 4, simulateur de nuit à partir du chantier 5.

# D-106 — Premier coup : taches vertes séparées, couleurs refusées, fougère, bas du tronc

- **Statut** : Validée
- **Date** : 2026-12-07
- **Validée par** : Julien (proposition P3 du plan du 07/12, validé le 06/12), ligne 5
- **Liens** : D-097, D-102, D-104, `technique/jeu-open-source/resume-technique.md` §7, `taches-planifiees/2026-12-07/T05-07h00-premier-coup-taches-vertes.md`

## Contexte
Le code du jeu (analyse du 06/12) montre que :
- survoler une ressource met **aussi** en contour vert les déployables du joueur à 15 cases au plus (le chariot, toujours sorti) ;
- le contour a quatre couleurs : vert (0,164,23) utilisable, rouge (147,16,16) refusé (outil ou niveau), orange (197,139,22) sans colonie ou place passager, bleu (84,109,125) personnage non joueur ;
- l'arbre n'a qu'un collider : le **tronc** ;
- le survol est recalculé toutes les 0,1 s.
Le bot prenait une seule boîte autour de tous les pixels verts apparus : arbre + chariot donnaient une boîte géante. La machette reste dans la ceinture : les fougères sont vertes elles aussi.

## Décision
1. Après chaque survol : 100 ms d'attente, puis les pixels verts **apparus** sont séparés en taches (composantes connexes). Seule la tache sous la souris (boîte agrandie de 40 px) compte ; une tache ailleurs (chariot) est ignorée. La tache doit se retrouver sur une **deuxième image** 50 ms plus tard.
2. Contour **rouge, orange ou bleu** apparu (≥ 120 pixels comptés) : pas de M sur ce point.
3. **Fougère** : tache < 200 pixels comptés refusée ; une petite ressource connue par le serveur (pas un arbre) plus près que l'arbre dans la même direction exige une tache ≥ 500 pixels. Les petites ressources ne décident pas de la direction (règle de la v0.4.44 gardée).
4. M visé sur le **bas du tronc** (même abscisse que le survol, 12 % au-dessus du bas de la tache, jamais sur l'interface) ; si le contour n'y est pas, retour au point survolé. Toujours contrôlé avant M.
5. Le contrôle par le serveur après M (D-102) reste le filet final. Une seule tentative (D-097).

## Alternatives écartées
- Différencier arbre et chariot par la forme seule : pas de données de forme fiables sans essai en jeu.
- Tolérances calculées sur le mélange alpha 0,835 : le vert mesuré en jeu (vert 160 à 210) est plus vif que la couleur officielle ; tolérances de 0,9 à 1,25 fois la couleur officielle.

## Conséquences
- v0.4.50. `Perception/Screen/OutlineScan.cs` (nouveau), `OutlinePick.Choose` (règle de taille, `KnownKind.Small`), `MainWindow.FirstHit.cs` (`LookUnderMouseAsync`, visée du tronc). Tests : `V0450Tests` (13).
- Seuils (200, 500, 120 pixels) à vérifier sur captures réelles : images du contour gardées dans `images\analyse`.

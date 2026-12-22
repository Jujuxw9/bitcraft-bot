# E-010 — Cycle complet autour de Riverwood

- **Versions** : v0.5.11 à v0.5.18, branche `claude/cycle-complet` (cde06bd9), pas sur `main`
- **État** : codée du 21 au 22/12, relue plusieurs fois (GO, sous réserve de l'essai) ; 1661 tests verts. **Jamais essayée en jeu.** Fiche écrite après le code (Julien a demandé d'avancer sans validation à chaque étape, D-137).

## But
Un seul F3, interrupteur « Cycle complet » allumé : le bot coupe autour de la base, dépose au stash et recommence, 8 h au plus.

## Ce que fait le bot, geste par geste
1. Sortir le chariot (Maj + V) et la chèvre (0), preuve sur le serveur.
2. Choisir un arbre **sauvage** du palier voulu : terrain plat, hors coin dangereux, à plus de 3 cases d'un arbre planté ou fertile, zones de la base vers l'extérieur.
3. Couper, avec repos, repas et capacités, jusqu'au chariot plein ou à 2 cases libres dans le sac.
4. Arrêter la coupe, prendre le chariot (Maj + B), long trajet en tronçons de 20 cases au plus, sans nager ni grimper.
5. Au Settlement Stash : vider chariot et chèvre, puis le sac pile par pile (nourriture et outils gardés), avec preuve sur le serveur.
6. Retour à la même zone, ou à la suivante si elle est vide ; attente de la repousse s'il n'y a plus rien.
7. Ennemi : fuite, abri, reprise ailleurs. À terre : « Get Up ». Panne passagère : relance seule, 6 fois par heure au plus.

## Ce qui manque (v0.5.18)
- Une touche Échap après 5 min de fenêtre bloquante (autorisée, D-137) : le bot attend que la fenêtre se ferme, il n'appuie jamais sur Échap.
- Déconnexion par le menu quand la fuite rate : bouton pas repéré ; le bot s'arrête, le personnage reste sur place.

## Risques et garde-fous
| Risque | Garde-fou |
|---|---|
| Arbre planté coupé | Liste blanche de noms, distance de 3 cases, relecture au serveur juste avant chaque coup ; coupe arrêtée aussitôt |
| Objets perdus au dépôt | Preuve à chaque pile, total avant = total après, sinon arrêt définitif |
| Personnage figé, eau, falaise | Tronçons vérifiés, obstacles appris, délai selon la distance |
| Abonnement refusé par le serveur | Requêtes nouvelles retirées en premier, dit au journal |

## Essai prévu : un tour complet, bois seulement (marche à suivre pour Julien)

**F8 arrête tout, à tout moment.** Les touches F marchent quand le jeu est la fenêtre active. Pendant l'essai, ne pas toucher à la souris : un mouvement pendant un geste du bot l'arrête (F7 puis F3 pour repartir). Noter l'heure de tout ce qui paraît bizarre : le journal dira le reste.

### Avant de lancer
| À préparer | Pourquoi |
|---|---|
| Jeu fermé, second bot fermé | Le bot se connecte **avant** le jeu, sinon le jeu est éjecté |
| « Seasonal weather effects » sur Disabled (Settings, Graphics) | La neige peut gêner la visée. Se règle une fois ; le bot prévient au F3 si elle est restée allumée |
| « Retaliate when attacked » décoché (Settings, Gameplay) | Sinon le personnage se bat au lieu de fuir |
| « Open nearby deploy storage » coché (Settings, Gameplay) | Sinon les fenêtres du chariot et de la chèvre ne s'ouvrent pas avec le stash : rien n'en sort |
| Une fois, à la main : chariot et chèvre sortis, ouvrir le stash et écarter les 4 fenêtres (sac, stash, chariot, chèvre) pour qu'aucune n'en touche une autre ; attendre 3 s, fermer | Le jeu retient leur place. Une fenêtre cachée ne peut pas être vidée |
| Chariot et chèvre rangés et **vides** | Tout ce qu'ils contiennent ira au stash, nourriture comprise |
| Chariot choisi comme véhicule **par défaut** dans le coffre (Vault) | Maj + V ne sort que celui-là |
| Hache à la ceinture ; dans le sac, à manger pour 2 h au moins et rien de précieux | Tout sauf la nourriture et les outils ira au stash |
| Laisser 4 ou 5 cases libres dans le sac (remplir avec de l'écorce, par exemple) | Le bot part déposer à 2 cases libres : le tour est plus court. Sans cela, compter environ 1 h de coupe en T4 |

### Les étapes
| | À faire ou à regarder | Ce que tu dois voir | Si ça cloche |
|---|---|---|---|
| 1 | Lancer le bot (v0.5.18 ou plus récent), ne rien toucher | Il se connecte, lance le jeu et y entre seul | Il reste sur l'accueil : entrer à la main, l'essai peut continuer |
| 2 | Aller à pied près d'arbres **sauvages** du palier voulu, à moins de 150 cases de la base, loin de tes arbres plantés | Le panneau du bot est affiché sur le jeu (F1) | Pas de panneau : cliquer une fois dans le jeu, puis F1 |
| 3 | Onglet BOT, OPTIONS : « Cycle complet (Riverwood) » allumé ; « Pierre au lieu du bois », « Cueillette au lieu du bois », « Plan B » et « Repas au stash » éteints ; « Arrêter après » vide. F6 pour le palier | Le panneau montre le bon palier | F6 ne monte pas plus haut : la hache ne le permet pas |
| 4 | **F3**, puis lâcher la souris et le clavier | Le chariot sort, une seule fois ; la chèvre reste rangée (option « Sortir la chèvre » éteinte) | « Refusé » : lire la raison sur le panneau. Un véhicule se range ou ressort : F8 |
| 5 | Regarder le premier coup | Contour vert sur un arbre sauvage, en terrain plutôt plat ; la coupe démarre. Il peut attendre jusqu'à 3 min avant, le temps de lire le relief | Il vise un arbre planté : **F8 tout de suite**. Il rate : le laisser, il passe à un autre arbre |
| 6 | Laisser couper | Les troncs vont dans le chariot, rien au sol | Des troncs ou des objets au sol : F8, noter où est le chariot |
| 7 | Chariot plein ou 2 cases libres : « Aller à Riverwood » | Il arrête la coupe, prend le chariot (à 1 ou 2 cases, sans détour), le tire jusqu'au stash | Il part sans le chariot, entre dans l'eau profonde ou tourne en rond plus de 2 min : F8 |
| 8 | « Déposer à Riverwood » | Il lâche le chariot, ouvre le stash, vide le chariot et la chèvre, puis le sac pile par pile. Nourriture et outils restent dans le sac | Il n'ouvre pas le stash, ou sa fenêtre ne montre pas le chariot : F8, noter à combien de cases il est. Un objet au sol ou une nourriture partie : F8 |
| 9 | Regarder le retour | Il ferme les fenêtres, repart vers les arbres et recommence à couper | Il s'arrête : lire la raison dans « Bilan de la nuit », en haut de l'onglet BOT |
| 10 | **F8** au premier arbre du deuxième tour, puis dire à Claude « essai fini » | Le bilan dit combien de troncs ont été déposés | Rien à faire : Claude lit le rapport d'essai et le journal |

**Si un ennemi arrive** : le bot fuit seul, attend à l'abri, puis reprend. Ne pas l'aider, sauf si le personnage va mourir. À terre : le bot fait « Get Up » ; jamais « Go Home ».

**Réussi si**, au rapport d'essai : un tour complet sans aide, total déposé = total coupé, 0 arbre planté touché, 0 objet au sol.
Ensuite seulement : 1 h surveillée, puis une nuit. Pierre et cueillette après (E-011, E-012).

## À vérifier en jeu (pour Claude, à lire dans le journal après l'essai)
Rassemblé de cette fiche, de [relecture-cycle-2026-12-22.md](../technique/relecture-cycle-2026-12-22.md), de [nuits-dures-2026-12-22.md](../technique/nuits-dures-2026-12-22.md) et de [danger.md](../technique/danger.md).

| Étape | Point |
|---|---|
| 1 | Le serveur accepte les nouvelles requêtes (ennemis, objets posés, véhicules, dégâts du climat) ; une requête refusée est retirée et dite au journal |
| 4 | Maj + V et 0 ne font rien de travers sur un véhicule déjà sorti ; numéros de modèle du chariot et de la chèvre |
| 4 | Avertissement « neige » au F3 si elle est allumée, absent sinon |
| 5 | Bilan « Terrain plat » du journal : arbres gardés et écartés, écarts mesurés, limite de 5 à régler (Q-047) ; relief lu en moins de 3 min |
| 6 | Distance où le butin entre dans le chariot ; sac ou véhicules remplis en premier (Q-044) |
| 7 | Clic au sol, même de côté : arrête bien la coupe |
| 7 | Maj + B prend le chariot à 1 ou 2 cases, sans marche avant |
| 7 | Clic au sol près du chariot : ne prend ni ne lâche rien, même chariot tiré |
| 7 | La chèvre suit pendant tout le trajet ; chariot tiré en eau peu profonde et en pente ; précision d'un clic au bord de l'eau |
| 8 | Position du stash ; à 3 ou 4 cases, l'étiquette est lue, M fait marcher puis ouvre la fenêtre |
| 8 | Le chariot lâché à l'arrivée apparaît dans la fenêtre du stash |
| 8 | Stash bien pris comme cible (cadre jaune), bouton Transfer ; Maj + clic vide la pile de la bonne case |
| Plus tard | « Repas au stash » allumé : bon plat, bonne case ([depot-stash.md](../technique/depot-stash.md)) ; où sont les troncs au sol et la fenêtre « Item Pouch » après une fuite (captures pour la demande 32) |
| Plus tard | Repas pendant une attente ; ennemis vus avant le premier coup ; froid sans fuite ; relance après une vraie déconnexion ; bouton de déconnexion du menu |

## Résultat de l'essai
- À faire. Simulation du 22/12, avec du relief (nuits de 8 h, v0.5.17 et demande 36) : 394 sur 400 au bout **avec** la touche Échap, que le vrai bot n'a pas ; 236 sur 400 **sans**. Une nuit simulée ne prouve rien en jeu.

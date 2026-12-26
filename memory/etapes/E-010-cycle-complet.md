# E-010 — Cycle complet autour de Riverwood

- **Versions** : v0.5.11 à **v0.5.30**, branche `claude/cycle-complet`, pas sur `main`
- **État** : codée du 21 au 22/12, relue plusieurs fois. **Un essai en jeu, le 22/12 (v0.5.20, 27 s)** : Maj + B a monté la chèvre au lieu de prendre le chariot. Corrigé en v0.5.21, pas revu en jeu. Essai du 23/12 (v0.5.22) : l'interrupteur « Cycle complet » était éteint, donc coupe simple ; le cycle n'a pas tourné. Essai du 24/12 vers 1 h (v0.5.23) : arrêt au premier trajet, aucun arbre coupé (grande carte zoomée pas reconnue, puis aucun tronçon accepté) ; corrigé en v0.5.24, pas revu en jeu. Fiche écrite après le code (Julien a demandé d'avancer sans validation à chaque étape, D-137).

## But
Un seul F3 (il lance toujours le cycle complet : un interrupteur « Cycle complet » éteint est rallumé tout seul, depuis la v0.5.25) : le bot coupe autour de la base, dépose au stash et recommence, 8 h au plus.

## Ce que fait le bot, geste par geste
1. Sortir le chariot (Maj + V), preuve sur le serveur. La chèvre sort et suit, et le chariot reste tiré pendant la coupe (D-139).
2. Choisir un arbre **sauvage** du palier voulu : terrain plat, hors coin dangereux, à plus de 3 cases d'un arbre planté ou fertile, zones de la base vers l'extérieur.
3. Couper, avec repos, repas et capacités, jusqu'au chariot et à la chèvre pleins, ou à 2 cases libres dans le sac.
4. Arrêter la coupe, prendre le chariot (Maj + B), long trajet en tronçons de 20 cases au plus, sans nager ni grimper.
5. Au Settlement Stash : garer le chariot à portée (par un autre côté si le passage est bloqué), le vider, puis le sac pile par pile (nourriture et outils gardés), avec preuve sur le serveur.
6. Retour à la même zone, ou à la suivante si elle est vide ; attente de la repousse s'il n'y a plus rien.
7. Ennemi : fuite, abri, reprise ailleurs. À terre : « Get Up ». Panne passagère : relance seule, 6 fois par heure au plus.

## Ce qui manque (v0.5.30)
- Déconnexion par le menu quand la fuite rate : bouton pas repéré ; le bot s'arrête, le personnage reste sur place.
- Échap qui ne ferme pas la fenêtre du premier coup : arrêt (une seule Échap par attente, D-138) ; la croix ou le bouton « Okay » passent avant (D-143).

## Pas encore prouvé en jeu (v0.5.30)
Tout le cycle : il n'a jamais fait un tour en jeu. Nouveau en v0.5.30 : après une fuite, l'attente à l'abri s'arrête après 20 s de panne du serveur. Nouveaux en v0.5.29 : plantation relue avant chaque coup et chaque relance, jeu planté relancé par Steam 6 fois étalées sur 1 h. Nouveaux en v0.5.28 : relance de la coupe 20 s après un repos d'endurance (6 relances au plus, replacement toutes les deux), chariot trop loin mais pas plein ramené près de l'arbre, détour autour du chariot caché par la végétation, pauses après des contours pas vus, repas pendant une attente, trace d'une étape ratée (état et image). Nouveaux en v0.5.27 : touche de la grande carte à un seul responsable, jeu planté pendant un trajet relancé tout de suite, voisin en pente laissé. Nouveaux en v0.5.26 : essai court d'un tour et son bilan des gestes, reprise de la coupe après l'endurance (le bot vise l'arbre), refus du départ sous 8 h de nourriture, usure de la hache lue, relance par Steam d'un jeu planté, touche de la grande carte pressée à l'aveugle, fuite par le chemin à pied. Nouveaux en v0.5.25 : onglet NUIT (carte, cases choisies, claim, chemins et bâtiments lus sur le serveur), F3 qui rallume toujours le cycle complet, réglages recommandés remis une fois au premier lancement, chemin du chariot vérifié case par case, obstacles appris gardés, attente du relief avant le départ (4 min au plus). Nouveaux en v0.5.24 :
- grande carte zoomée reconnue et refermée, trajets du premier départ (cause de l'essai raté du 24/12) ;
- relief attendu **avant** de sortir les véhicules (jusqu'à 3 min sur place : normal) ; chèvre sortie même chariot chargé ;
- lancement plus rapide ; option « Démarrer tout seul » éteinte, à ne pas allumer pour cet essai ;
- reprise seule après une vraie panne du serveur : voile « Signed out », lecteur reconnecté, « Logout » du menu si le jeu revient avant le bot, jusqu'à 6 entrées dans le jeu par attente ;
- croix d'une fenêtre inconnue et bouton « Okay » d'une annonce, avant Échap ;
- chariot chargé garé au stash vidé d'abord, fenêtres du dépôt refermées.

## Risques et garde-fous
| Risque | Garde-fou |
|---|---|
| Arbre planté coupé | Liste blanche de noms, distance de 3 cases, relecture au serveur juste avant chaque coup ; coupe arrêtée aussitôt |
| Objets perdus au dépôt | Preuve à chaque pile, total avant = total après, sinon arrêt définitif |
| Personnage figé, eau, falaise | Tronçons vérifiés, obstacles appris, délai selon la distance |
| Abonnement refusé par le serveur | Requêtes nouvelles retirées en premier, dit au journal |

## Essai prévu : un tour complet, bois seulement (marche à suivre pour Julien)

**F8 arrête tout, à tout moment.** Les touches F marchent quand le jeu est la fenêtre active. Pendant l'essai, ne pas toucher à la souris : un mouvement pendant un geste du bot l'arrête (F7 puis F3 pour repartir). Noter l'heure de tout ce qui paraît bizarre : le journal dira le reste.

### Trois arbres choisis un par un (v0.5.34 : à faire EN PREMIER)
1. Lancer le bot, le laisser entrer dans le jeu. Palier voulu avec F6.
2. Onglet **NUIT**, attendre que la carte se remplisse, **« Choisir mes arbres »**, cliquer trois arbres dans l'ordre (molette : zoom, bouton du milieu : déplacer). Un refus est dit tout de suite, avec la raison.
3. **« COUPER CES 3 ARBRE(S) »**, puis ne plus toucher la souris ni le clavier. F8 arrête.
4. Attendu au journal : « Arbres choisis, dans l'ordre », « un clic, le jeu fait le détour en N pas », « arbre 1 sur 3 coupé », dépôt quand il n'y a plus de place, dernier dépôt, puis « arbres choisis finis : 3 sur 3 ». Un arbre laissé a sa raison.

### Essai court d'un tour, en bref (ensuite)
Les réglages du jeu sont déjà faits (Julien, 24/12 : météo, riposte, « Open nearby deploy storage », Auto-Follow de la chèvre, chariot par défaut) : rien à refaire.
1. Chariot rangé et vide, chèvre rangée et vide, jeu et second bot fermés. Garde de nuit éteinte.
2. Lancer le bot, le laisser entrer dans le jeu. Les réglages recommandés sont remis tout seuls une fois : ne rien recocher.
3. Onglet **NUIT** : attendre que la carte se remplisse, puis **PROPOSER UNE SÉLECTION**. Garder peu de cases, près du stash, sans trait rouge entre elles et le stash.
4. Cocher **« Essai court : un seul tour »** (en bas, « AVANT DE LANCER »). Elle se décoche toute seule au F3 et à chaque lancement du bot : le F3 suivant lance la nuit normale. Le gardien ne relance jamais un essai court.
5. Marcher près des cases choisies ; le panneau doit dire « F3 lance : ESSAI COURT, un tour, bois T4, avec dépôt ».
6. F3, puis ne plus toucher la souris ni le clavier. Le bot coupe 10 min au plus (ou 3 arbres, ou chariot plein), dépose à Riverwood, revient à la coupe et **s'arrête tout seul** (environ 20 à 45 min). La règle des 8 h de nourriture ne bloque pas cet essai (2 h dans le sac suffisent).
7. À la fin, le journal (onglet BOT) donne le **bilan des gestes**, une ligne chacun : « vu », « raté » avec l'heure et la raison, ou « pas essayé ». Dire à Claude « essai fini » : il lit le rapport d'essai, qui a le même tableau.
Si le tour réussit : une nuit normale (case décochée). Simulateur (24/12, `--un-tour`) : réaliste 30 tours finis sur 30, dur 19 sur 20 (le raté : Échap sans effet, D-138), 0 objet perdu, 12 à 50 min.

Le tableau ci-dessous détaille chaque étape et ce qui doit inquiéter.

### Avant de lancer (déjà fait le 24/12, pour mémoire)
| À préparer | Pourquoi |
|---|---|
| Jeu fermé, second bot fermé | Le bot se connecte **avant** le jeu, sinon le jeu est éjecté |
| « Seasonal weather effects » sur Disabled (Settings, Graphics) | La neige peut gêner la visée. Se règle une fois ; le bot prévient au F3 si elle est restée allumée |
| « Retaliate when attacked » décoché (Settings, Gameplay) | Sinon le personnage se bat au lieu de fuir |
| « Open nearby deploy storage » coché (Settings, Gameplay) | Sinon les fenêtres du chariot et de la chèvre ne s'ouvrent pas avec le stash : rien n'en sort |
| Une fois, à la main : chariot sorti à côté du stash, ouvrir le stash et écarter les 3 fenêtres (sac, stash, chariot) pour qu'aucune n'en touche une autre ; attendre 3 s, fermer | Le jeu retient leur place. Une fenêtre cachée ne peut pas être vidée |
| Une fois : sortir la chèvre, ouvrir son menu, cliquer « Enable Auto-Follow ». Puis la ranger, **vide** | Sans cela elle ne suit pas : le bot la laisse rangée et le dit au journal. Le réglage reste |
| Ne pas appuyer sur **X** dans le jeu (« Hide Nearby Trees ») | Elle cache aussi les troncs : le bot ne peut plus les viser |
| Chariot rangé et **vide** | Tout ce qu'il contient ira au stash, nourriture comprise |
| Chariot choisi comme véhicule **par défaut** dans le coffre (Vault) | Maj + V ne sort que celui-là |
| Hache à la ceinture ; dans le sac, à manger pour 2 h au moins pour l'essai court, **8 h pour une vraie nuit** (sinon le F3 refuse le départ), et rien de précieux | Tout sauf la nourriture et les outils ira au stash |
| Laisser 4 ou 5 cases libres dans le sac (remplir avec de l'écorce, par exemple) | Le bot part déposer à 2 cases libres : le tour est plus court. Sans cela, compter environ 1 h de coupe en T4 |

### Les étapes
| | À faire ou à regarder | Ce que tu dois voir | Si ça cloche |
|---|---|---|---|
| 1 | Lancer le bot (**v0.5.30**, vérifier le numéro), ne rien toucher | Il se connecte, lance le jeu et y entre seul | Il reste sur l'accueil : entrer à la main, l'essai peut continuer |
| 2 | Onglet NUIT : PROPOSER UNE SÉLECTION, retoucher. Puis aller à pied près des cases choisies, loin de tes arbres plantés | Le panneau du bot est affiché sur le jeu (F1) | Pas de panneau : cliquer une fois dans le jeu, puis F1 |
| 3 | Rien à cocher : les options recommandées sont allumées d'office. F6 pour le palier | Le panneau dit « F3 lance : CYCLE COMPLET, bois T4, avec dépôt » | « RÉCOLTE SEULE » avant le F3 : rien à faire, le F3 rallume « Cycle complet » tout seul (le journal le dit). Encore « RÉCOLTE SEULE » après le F3 : F8 et le dire à Claude. F6 ne monte pas plus haut : la hache ne le permet pas |
| 4 | **F3**, puis lâcher la souris et le clavier | Le chariot sort, la chèvre aussi et elle suit. Le chariot peut se ranger et ressortir une fois : normal. Puis le bot le tire et le garde pendant la coupe | « Refusé » : lire la raison sur le panneau. Le personnage monte sur la chèvre, ou les véhicules sortent et se rangent sans arrêt : F8 |
| 5 | Regarder le premier coup | Contour vert sur un arbre sauvage **dans une case choisie**, en terrain plutôt plat ; la coupe démarre. Il peut attendre jusqu'à 3 min avant, le temps de lire le relief | Il vise un arbre planté : **F8 tout de suite**. Il rate : le laisser, il passe à un autre arbre |
| 6 | Laisser couper | Les troncs vont dans le chariot et la chèvre, rien au sol | Des troncs ou des objets au sol : F8, noter où est le chariot |
| 7 | Chariot et chèvre pleins, ou 2 cases libres : « Aller à Riverwood » | Il arrête la coupe, garde le chariot en main, le tire jusqu'au stash, et le gare tout près (il peut en faire le tour si le passage est bloqué) | Il part sans le chariot, entre dans l'eau profonde ou tourne en rond plus de 2 min : F8 |
| 8 | « Déposer à Riverwood » | Il lâche le chariot, ouvre le stash, vide le chariot, puis le sac pile par pile. Nourriture et outils restent dans le sac. Chariot trop loin : il attend 3 min et le rapproche. Dépôt raté : il attend 1 min et recommence. C'est normal | Il n'ouvre pas le stash, ou sa fenêtre ne montre pas le chariot : F8, noter à combien de cases il est. Un objet au sol ou une nourriture partie : F8 |
| 9 | Regarder le retour | Il ferme les fenêtres, repart vers les arbres et recommence à couper | Il s'arrête : lire la raison dans « Bilan de la nuit », en haut de l'onglet BOT |
| 10 | Essai court : le bot s'arrête seul au retour à la coupe. Nuit normale : **F8** au premier arbre du deuxième tour. Puis dire à Claude « essai fini » | Le bilan dit combien de troncs ont été déposés | Rien à faire : Claude lit le rapport d'essai et le journal |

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
| 7 | Chariot tiré en eau peu profonde et en pente ; précision d'un clic au bord de l'eau |
| 8 | Position du stash ; à 3 ou 4 cases, l'étiquette est lue, M fait marcher puis ouvre la fenêtre |
| 8 | Le chariot lâché à l'arrivée apparaît dans la fenêtre du stash |
| 8 | Stash bien pris comme cible (cadre jaune), bouton Transfer ; Maj + clic vide la pile de la bonne case |
| Plus tard | « Repas au stash » allumé : bon plat, bonne case ([depot-stash.md](../technique/depot-stash.md)) ; où sont les troncs au sol et la fenêtre « Item Pouch » après une fuite (captures pour la demande 32) |
| Plus tard | Repas pendant une attente ; ennemis vus avant le premier coup ; froid sans fuite ; relance après une vraie déconnexion ; bouton de déconnexion du menu |

## Résultat de l'essai
- 24/12 vers 1 h, v0.5.23 : raté au premier trajet (voir État). Essai de la v0.5.24 : pas fait ; essai de la v0.5.25 : pas fait ; essai de la v0.5.26 : pas fait (remplacée par la v0.5.27) ; essai de la v0.5.27 : pas fait (remplacée par la v0.5.28) ; essai de la v0.5.28 : pas fait (remplacée par la v0.5.29) ; essai de la v0.5.29 : pas fait (remplacée par la v0.5.30) ; essai de la v0.5.30 : à faire (essai court d'abord).
- **v0.5.30, 26/12 nuit** (PR 128, demande 129, run 51879423531, mêmes graines que la v0.5.29) : **444/540** (437 avant), réaliste **176/180**, dur 155/180, extrême 113/180 ; « toutes » dur 2 → 6, « toutes » extrême 0 → 3, les 25 autres cases identiques. Windows : 2307 réussis, 2 ignorés.
- **v0.5.29, 25/12 après-midi** (PR 121 à 125, demande 126, run 51805256496) : **437/540**, réaliste **176/180**, dur 151/180, extrême 110/180 ; sans « plantage » 397/480. Windows : 2305 réussis, 2 ignorés.
  Comparaison juste : code du bot v0.5.28 (e54f6705) et v0.5.29 avec le simulateur ACTUEL (18063d9d), mêmes graines, grande série complète (540 nuits ; demande 127, jamais fusionnée, run 51808581097) : **438 → 437**. 24 cases sur 27 identiques (mêmes réussites, même médiane de troncs) ; plantage extrême 1/20 dans les deux (médiane 1 298 → 2 007). Écarts : plantage dur 18 → 19 (74005 gagnée : 1 001 → 2 360 troncs) ; « toutes » dur 4 → 2 (74002 famine après 543 troncs, effet papillon déjà expliqué par la PR 125 ; 74008 « 14 lancements par Steam » sur la règle du simulateur).
  À savoir : la règle du simulateur « plus de 12 lancements par Steam dans la nuit = raté » date des 3 lancements par attente. Avec 6 lancements étalés sur 1 h (PR 125, D-144), 15 nuits la dépassent (3 avant) : en plantage extrême, 13 nuits ratées pour cette raison au lieu de « relance abandonnée » (1/20 dans les deux versions). Pas un recul en nuits, mais à trancher avec Julien : garder 6 lancements par attente ou remonter le seuil.
- **v0.5.28, 25/12 matin** (PR 112 à 119, demande 120, run 51737824590) : **431/540**, réaliste **177/180**, dur 149/180, extrême 105/180 ; sans « plantage » 395/480. Windows : 2292 réussis, 2 ignorés. PAS comparable aux chiffres de la v0.5.27 : la PR 117 a changé le simulateur (marche et chariot 2 fois plus lents, fin de la coupe faute d'endurance, famine 20 fois plus rapide, repousse ailleurs dans le morceau).
  Comparaison juste : code du bot v0.5.27 (a4909098) et v0.5.28 avec le simulateur ACTUEL, mêmes graines, 9 familles × réaliste et dur, 20 nuits chacune (360 nuits) : **322 → 326** réussies ; réaliste 175 → 177, dur 147 → 149. Gagnées : coupe dur 17 → 19, coupe réaliste 19 → 20, « toutes » réaliste 17 → 18, et 3 « N échecs de suite » de la v0.5.27 disparus. Médianes : « toutes » dur 359 → 483 troncs, le reste égal ou mieux. Trois nuits perdues, sans défaut du bot : dangers dur 74001 et 74014 (mort de froid à 1 951 et 1 387 troncs ; le bot ne fait rien contre le froid, choix de Julien), « toutes » dur 74015 (mort par un ennemi à 717 troncs, la v0.5.27 finissait à 602) : la nuit prend un autre chemin, dureté du profil.
  PR 119 (arrêt après 6 relances sans coup) : aucune nuit des 360 ni des 540 n'est finie par « relances sans reprise » ; 6 relances ratées ne font qu'UN échec (arbre écarté 20 min), la nuit ne s'arrête qu'après les échecs de suite habituels. PR 117 × 118 × 119 : rien de croisé trouvé.
  Défaut connu, présent aussi en v0.5.27, pas corrigé : coupe dur 74005, un arbre est planté par un joueur simulé à 1,8 case de l'arbre du bot pendant son second premier coup, et le M raté (panne simulée) le touche 4 s plus tard : arrêt « plantation touchée » (règle tenue : le bot s'arrête). Le bot ne relit pas les plantations entre le choix de l'arbre et le M ; très rare.
- **v0.5.27, 24/12 tard** (PR 109 et 110 ensemble, demande 111, run 51676241489, mêmes graines que la v0.5.26) : **427/540** (v0.5.26 : 413), réaliste **178/180** (174), dur 152/180 (151), extrême 97/180 (88). Sans « plantage » : 384/480 (371), réaliste 158/160 (155). Mieux : écran extrême 10 → 20/20, « toutes » réaliste 16 → 19, « toutes » dur 1 → 3, plantage réaliste 19 → 20. Windows : 2256 réussis, 2 ignorés.
  Deux nuits en moins, aucun défaut du bot : coupe dur 74005 (20 → 19) vient de la PR 109 : la v0.5.26 faisait ses troncs en coupant un pin mûr voisin sur une pente (écart > 5, le défaut corrigé) ; la v0.5.27 le laisse et, sur cette carte où 3 arbres sur 239 sont permis par la pente, finit la nuit « plus aucun arbre connu » à 869 troncs (limite de pente 5, Q-047). « toutes » extrême 75005 (1 → 0) : nuit à 0 tronc, morts en série, dureté du profil.
  Ancien simulateur sévère, mêmes graines, 8 h avec Échap : réaliste **60/60** (médiane 3 080, v0.5.26 : 3 088), dur **40/40** (38/40 ; 2 884 contre 2 680), dur sans ennemis **40/40** (34/40 ; 3 103) ; 0 objet perdu, aucune nuit sous 500 troncs.
- **v0.5.26, 24/12 soir** : grande série des tests corsés (demande 108, run 51662228870, 540 nuits = les 480 de la v0.5.25 + 60 de la nouvelle famille « plantage ») : **413/540**, réaliste **174/180**, dur 151/180, extrême 88/180. Sans « plantage » : **371/480** (v0.5.25 : 363/480) ; réaliste 155/160 (pareil), dur 132/160 (119), extrême 79/160 (89).
  Ce qui est comparable : le simulateur a changé entre les deux (hache qui ne casse plus #101, loups comme le jeu #105, grande carte zoomée fidèle #102, plantages #99). Dépôt, serveur, trajets, héritage : simulateur inchangé, résultats identiques ou mieux (trajets réaliste 19 → 20). PAS comparables : coupe (dur 15 → 20, en partie grâce à la hache qui ne casse plus ; extrême 4 → 1, même cause « contour vert pas vu » des deux côtés), dangers et « toutes » (loups changés : dangers dur 6 → 12, toutes dur au bout 5 → 13), écran (carte : extrême 13 → 10 réussies, au bout 19 → 20, voir défaut 1).
  Moteur v0.5.25 avec le simulateur actuel : impossible sans retouche (11 erreurs de compilation, les deux ont changé ensemble). À la place, ancien simulateur sévère de chaque version, mêmes graines, 8 h avec Échap : réaliste 60/60 et 60/60 au bout, médiane 3 088 et 3 088 ; sans ennemis 60/60 et 60/60, 3 198 contre 3 172 ; dur 38/40 et 38/40, 2 680 contre 2 429 ; **dur sans ennemis 34/40 contre 39/40** (6 arrêts « écran pas revenu après Échap », défaut 1) ; 0 objet perdu partout.
  Défauts du bot trouvés, signalés, PAS corrigés (pour la v0.5.27) : (1) **grande carte restée ouverte** que plus rien ne referme : touche de la carte à l'aveugle (#102) puis « carte oubliée refermée » qui appuie encore et la rouvre, ou carte ouverte sans le bot ; les trajets et la coupe refusent leurs gestes « carte du monde ouverte » pendant 27 à 38 min (écran extrême 75005, 9 nuits sur 20 ; toutes réaliste 73007), ou une fenêtre de quête arrive par-dessus et Échap la ferme sans fermer la carte : arrêt définitif (dur sans ennemis 74015, 6 sur 40). (2) **jeu planté pendant un trajet** : « jeu introuvable » pris pour un tronçon bloqué, cases marquées bloquées, pauses de 3 puis 10 min, 38 min avant la relance (toutes réaliste 73014). (3) arbre voisin du même palier frappé par erreur et gardé sans regarder la pente : abattu sur un écart de 18 (coupe extrême 75016 ; sans danger a priori, le personnage ne bouge pas).
  Dureté du profil : contour vert pas vu (coupe extrême 19 sur 20, 75001), morts en meute et froid (dangers dur 74001), « toutes » dur et extrême, Steam muet et replantages en série (plantage extrême 75004 : relance abandonnée après 3 lancements par attente, D-144), fenêtre inutilisable au dépôt (dépôt extrême). Choix de Julien : famine, sac sans nourriture = arrêt (19 nuits, dangers dur 74002). Limite connue : Échap sans effet (D-138, 2 nuits).
- **v0.5.25, 24/12 après-midi** : grande série des tests corsés (demande 92, 480 nuits, graines fixes) : **363/480** réussies, réaliste **155/160**. Ancien simulateur sévère, mêmes graines, comparé au code d'avant les familles (a36fa73e) : réaliste 60/60 au bout (avant 59/60), médiane 3 088 troncs (avant 3 006) ; dur 38/40 (avant 38/40), médiane 2 429 (avant 2 341) ; 0 objet perdu. Aucun recul.
  Défauts possibles du bot, signalés, PAS corrigés : (1) troncs tombés au sol quand chariot et chèvre se remplissent au milieu d'un arbre : le bot ne part qu'après la chute (trajets réaliste 73016, coupe dur 74017) ; (2) marche de 5 passée avec le chariot malgré la PR 90 (coupe dur 74014, N -22 E -6) ; (3) grande carte encore ouverte à la fin (écran dur 74006, tous dur 74011 et 74019 : fuite lancée pendant un tronçon). À voir : 28 à 32 min sans rien faire (écran extrême 75008, 75014).
  Dureté du profil ou choix connus : contour vert pas vu (coupe dur et extrême), morts en meute ou nid de tueurs (dangers dur et extrême ; « toutes » dur et extrême presque toujours), famine et froid (à trancher par Julien), stash plein ou fenêtre inutilisable au dépôt (arrêt expliqué), Échap sans effet (D-138).
- Campagne du 24/12 au matin sur le code de la v0.5.24 (commit 08319844), mêmes graines et même simulateur sévère, nuits de 8 h avec Échap : réaliste **60 sur 60** au bout, médiane 3 102 troncs, 2 nuits sous 1 500 (73010 : 520, deux morts ; 73029 : 1 278) ; dur **40 sur 40**, médiane 3 073. 0 objet perdu. Les deux nuits dures perdues au premier passage (74005, 74013 : trois entrées dans le jeu ratées, puis l'accueil jusqu'à l'abandon des 2 h) sont corrigées par les 6 essais d'entrée.
- Avant, campagne du 24/12 sur le code de la v0.5.23, simulateur plus sévère (gestes que le jeu peut refuser, fréquences estimées), nuits de 8 h avec Échap : réaliste 57 sur 60 au bout, médiane 3 077 troncs (graines 73001-73060) ; dur 35 sur 40, médiane 2 951 (74001-74040). Les 8 arrêts : 6 fenêtres qu'Échap n'a pas fermées du premier coup, 2 pannes du serveur pendant l'attente d'une relance. Avant ces corrections : 51 sur 83 et 8 sur 60. Une nuit simulée ne prouve rien en jeu.

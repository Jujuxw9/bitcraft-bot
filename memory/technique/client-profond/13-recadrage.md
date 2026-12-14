# Fiche 13 : recadrage du projet (pour Julien)

Nuit du 11 au 12/12/2026, ligne 13 du [plan](../../archive/taches-planifiees/2026-12-11/plan.md). Écrit à partir des 12 fiches de la nuit, toutes faites. **C'est une proposition** : rien n'est décidé ni codé. Les détails (fichiers, décisions une par une) sont dans la [suite](13-recadrage-suite.md). Les choix à faire sont dans [Q-036](../../questions-ouvertes/Q-036-recadrage-apres-analyse.md).

## 1. L'essentiel

1. Le but ne change pas : récolter, stocker, déposer à la banque, en sécurité.
2. Le bot **devine** encore des choses qu'il peut maintenant **calculer** : où est l'arbre à l'écran, si le personnage marche, combien de coups il reste, d'où vient le danger.
3. On garde environ 60 % du code, on en réécrit un quart, on en jette 14 %. On remplace la visée, la façon de redemander les données, et on sort les décisions de la fenêtre.
4. **Le plus important à savoir** : le studio surveille le **temps en ligne** pour repérer les robots. Une nuit entière est exactement ce qu'il cherche. Je recommande de ne pas la faire sur ton compte principal.
5. Aucun réglage ne rend le bot sûr : il est interdit par les règles du jeu. On peut seulement réduire la durée d'exposition.
6. Ordre proposé : d'abord de petites corrections sûres, puis les points dessinés sur les arbres, puis le premier coup calculé.
7. J'ai besoin de **six réponses** pour démarrer (section 5).

## 2. Vision : ce que le bot saura faire à la fin

Tu poses le chariot, tu choisis « Récolter la zone » dans l'overlay, et tu regardes.

| Étape | Ce que fait le bot | Comment il sait que c'est réussi |
|---|---|---|
| Préparer | vérifie hache, niveau, repas, place dans le chariot, ennemis, temps en ligne du jour | tout est lu sur le serveur ; sinon il dit ce qui manque |
| Choisir | prend l'arbre qui rapporte le plus en comptant la marche et les pauses, à 5 cases du chariot au plus | l'arbre existe encore, aucun ennemi agressif n'est proche |
| Aller | clique au sol si l'arbre est visible, sinon passe par la grande carte | position = destination, à portée de l'arbre |
| Frapper | calcule le point du tronc, y pose la souris, vérifie, appuie sur M | le serveur dit que **cet** arbre est frappé |
| Couper | laisse le jeu enchaîner, mange, attend l'endurance, annonce l'heure de fin | chaque coup est confirmé |
| Surveiller | lit les ennemis en continu, part **avant** le premier coup reçu | plus de menace, plus d'ennemi proche |
| Stocker | suit la place du sac et du chariot | rien ne tombe au sol |
| Déposer | va à la banque, dépose la récolte, garde nourriture et outils | total avant = total après, objet par objet |
| Finir | quitte le jeu par son menu et écrit un bilan | le personnage n'est plus en ligne |

**Et la nuit entière ?** Le bot doit être assez solide pour tenir des heures. Cela se prouve avec des sessions enregistrées et, si c'est possible, un serveur local sur ton PC. Sur le serveur officiel : sessions courtes, toi devant.

**« 100 % fiable », concrètement.** Je ne peux pas promettre zéro échec : le réseau, les autres joueurs et les mises à jour du jeu changent. Je propose ces objectifs, mesurés dans les journaux :
- 9 premiers coups réussis sur 10, et **jamais** un mauvais objet ;
- jamais une action quand l'écran n'est pas reconnu ;
- chaque arrêt a une raison écrite et vraie ;
- aucune perte d'objet.

## 3. Les cinq principes

1. **Le serveur dit la vérité.** Vie, endurance, position, coups, sac, ennemis : on les lit, on ne les lit plus à l'écran.
2. **Le calcul vise.** Point du tronc, durée, nombre de coups, trajet : calculés avant d'agir.
3. **L'écran confirme.** Il ne sert qu'à deux questions : « puis-je agir ? » et « la souris est-elle sur le bon objet ? ».
4. **Rien n'est deviné.** Donnée absente ou écran inconnu : pas d'action, et le bot dit pourquoi.
5. **Chaque action a sa preuve.** Un geste, une condition de réussite lue sur le serveur, un délai, une raison d'échec. Jamais deux gestes en même temps, jamais d'insistance à l'aveugle.

Exception : les fenêtres du jeu (banque, carte, chat) n'existent pas pour le serveur. Là, l'écran est la seule source.

## 4. Architecture cible

```
   Serveur (lecture seule)        Écran (image, curseur)
            │                              │
      ┌─────▼──────┐                ┌──────▼──────┐
      │   MONDE    │                │ CONFIRMATION│
      │ copie à    │                │ puis-je     │
      │ jour, heure│                │ agir ? bon  │
      │ du serveur │                │ objet ?     │
      └─────┬──────┘                └──────┬──────┘
            │        ┌──────────┐          │
            ├───────►│  CALCUL  │          │
            │        │ visée,   │          │
            │        │ récolte, │          │
            │        │ trajet,  │          │
            │        │ danger   │          │
            │        └────┬─────┘          │
            ▼             ▼                ▼
      ┌──────────────────────────────────────────┐
      │ MOTEUR : tâches faites d'étapes          │
      │ geste → preuve → étape suivante ou raison│
      └───────┬──────────────────────────┬───────┘
              ▼                          ▼
      ┌──────────────┐          ┌────────────────┐
      │   GESTES     │          │ FENÊTRE et     │
      │ souris,      │          │ OVERLAY :      │
      │ clavier,     │          │ affichent,     │
      │ sécurités    │          │ F1 à F8        │
      └──────────────┘          └────────────────┘
```

| Module | Rôle | Par rapport à aujourd'hui |
|---|---|---|
| **Monde** | une seule heure (celle du serveur), une seule conversion de cases, arbres, terrain, joueur, chariot, ennemis | réparé et complété |
| **Calcul** | fonctions pures, sans écran ni souris, donc faciles à tester | nouveau, sauf le terrain et la reprise d'endurance |
| **Moteur** | les tâches et leurs étapes, hors de la fenêtre | nouveau ; reprend ce qui est dispersé dans la fenêtre |
| **Confirmation** | état de l'écran, fenêtres, contour vert, curseur | simplifié |
| **Gestes** | contrôleur d'actions, seul passage vers la souris et le clavier | gardé, un peu complété |
| **Fenêtre et overlay** | afficher et transmettre tes touches | gardés, vidés de leurs décisions |
| **Rejeu** | rejouer une vraie session enregistrée dans les tests, sans le jeu | nouveau |

**Le danger passe avant tout** : le moteur regarde d'abord la sécurité et les ennemis, ensuite seulement la tâche.

**Une règle dès la prochaine version** : plus aucune nouvelle décision dans les fichiers de la fenêtre. Aujourd'hui ils font 7 900 lignes sur 26 000.

**Ce qu'on garde, réécrit, jette** (liste des fichiers : [suite](13-recadrage-suite.md), section 1) :
- **Gardé** : connexion et jeton, contrôleur d'actions, repas, carte, overlay, journal, sécurités, données du jeu.
- **Réécrit** : premier coup, reprise, trajets, fuite, abonnements, détection des fenêtres et du voile.
- **Jeté** : recherche de l'arbre par balayage de l'écran, apprentissage de la caméra par tes clics, vieux lecteurs de chiffres déjà inutilisés (≈ 940 lignes qui ne servent plus du tout).

## 5. Les choix importants

Les six premiers décident de la suite. « Oui à tout » suffit si tu es d'accord avec mes recommandations.

### À répondre avant de coder

| # | Choix | Recommandation | Pourquoi |
|---|---|---|---|
| **A** | Garder « une nuit en forêt » sur ton compte principal ? | **Non.** Le garder comme essai de solidité hors du serveur officiel | le studio a des seuils de temps en ligne pour « signaler un robot probable » ; ils sont inconnus |
| **B** | Durée d'une session, et plafond par jour (toi + bot) | **1 h au plus par session** (au lieu de 4 h). Plafond du jour : **à toi de donner le chiffre** | moins de temps exposé ; aucune valeur n'est garantie sûre |
| **C** | Chariot : tu le places, ou le bot apprend à le conduire ? | **Toi d'abord.** Arrêt quand il est plein ou que la zone est vide | le butin n'y va que si l'arbre est à 5 cases au plus ; il tient 500 troncs |
| **D** | Écran non reconnu : plus aucune action ? | **Oui** | aujourd'hui le bot peut cliquer à travers une fenêtre qu'il ne voit pas |
| **E** | Une version qui **dessine** les points sur les arbres, sans agir, avant de s'en servir ? | **Oui** | c'est l'essai qui valide tout le calcul, sans aucun risque |
| **F** | Lecteur du serveur : le remplacer par l'outil officiel (D-101), ou améliorer le nôtre ? | **Améliorer le nôtre** (change D-101) | voir ci-dessous |

**Choix F, en clair.** Les pointes de mémoire viennent très probablement de ce que le bot redemande toute la carte à chaque changement de zone. Le jeu, lui, ajoute et retire un morceau à la fois. Notre lecteur peut sans doute apprendre à le faire (À vérifier). L'outil officiel ne corrige pas ce point tout seul. Il a aussi un défaut probable : il attend des tables identiques à celles du code publié, donc une mise à jour du jeu pourrait le casser. Le nôtre lit la forme des tables sur le serveur à chaque connexion et s'adapte mieux. L'outil officiel reste le plan B si le serveur refuse les demandes par morceau.

### À répondre avant « Récolter la zone » et la banque

> Réponses du 12/12 : D-118. Tout est accepté, **sauf J** : jamais « Go Home ».

| # | Choix | Recommandation |
|---|---|---|
| **G** | Troncs : D-027 dit « écorce seulement, troncs au sol ». Avec le chariot, on les garde ? | Oui, on les garde tant qu'il y a de la place |
| **H** | Premiers essais longs | Arbres T1 à **Safe Meadows** : aucun ennemi agressif prévu dans les données, et les arbres reviennent en 10 min |
| **I** | Fuite ratée | Déconnexion par le menu |
| **J** | À terre avec un ennemi proche | « Go Home » (vie pleine ; le sac est gardé, le chariot reste sur place) |
| **K** | Dépôt à la banque | Maj + clic, objet par objet : « Transfer » viderait aussi ta nourriture |
| **L** | Réponses automatiques « @GPT » | Retirer du bot. Au minimum, coupées pendant la récolte : elles laissent une trace écrite et trompent les autres joueurs |
| **M** | Serveur local pour les essais longs | Étudier, sans s'engager (section 7) |

**À faire par toi dans le jeu** : Options, Gameplay, décocher « Retaliate when attacked ». Sinon ton personnage se bat tout seul au lieu de fuir.

Les réglages plus petits (nage, marches, chèvre, arbres plantés, curseur) sont dans la [fiche 12](12-controle.md), section 6. Sans avis contraire de ta part, je propose d'appliquer les réponses recommandées.

## 6. Feuille de route

Une étape = une version = un essai court avec toi. On ne passe à la suite que si l'essai est bon. Les numéros de version sont indicatifs.

| Étape | Ce qui change | Ton essai | Réussi si |
|---|---|---|---|
| **1. Socle sûr** (v0.4.60) | écran inconnu = rien ; fenêtres reconnues par leur cadre ; heure du serveur ; « en marche » corrigé ; capacités au bon moment ; faim et attaque distinguées ; touche de la chèvre interdite ; temps en ligne du jour affiché | 15 min de jeu normal, en ouvrant sac, chariot et banque | le bot nomme chaque fenêtre et n'agit jamais dedans ; plus d'appui trop tôt sur Hewing Strikes |
| **2. Points dessinés** (v0.4.61) | le bot dessine le point prévu sur chaque arbre proche, sans agir | devant 10 arbres, à l'arrêt, appuyer sur W et regarder | 9 points sur 10 tombent sur le tronc |
| **3. Premier coup calculé** (v0.4.62) | la souris va droit au point ; contour vert, curseur hache, puis M ; l'ancien balayage est retiré | F3 devant 10 arbres | 9 sur 10 du premier coup, 0 mauvais objet |
| **4. Moteur à part** | décisions sorties de la fenêtre ; rejeu des sessions dans les tests | refaire 3 arbres | rien ne change pour toi |
| **5. Données par morceau** | le bot ne redemande que ce qui est nouveau | marcher 10 min | carte sans trou, mémoire stable sous 800 Mo |
| **6. Danger** | ennemis lus et affichés ; d'abord alerte seule, puis fuite | au bord de Calm Forest, t'approcher d'un Jakyl | alerte **avant** le premier coup, dans la bonne direction |
| **7. Trajets courts** | clic au sol au lieu de la grande carte quand l'arbre est visible | 5 trajets de 3 à 10 cases | 5 sur 5, sans ouvrir la carte |
| **8. Récolter la zone** | T1, chariot placé par toi, place surveillée, sortie du jeu à la fin | une session surveillée, chariot à 5 cases des arbres | arbres enchaînés, rien au sol, bilan juste |
| **9. Banque** (v0.5, Release) | dépôt objet par objet | 3 objets, puis le sac complet | total avant = total après |
| **10. Boucle complète** | récolte → banque → retour ; puis conduite du chariot si tu la veux | une boucle entière surveillée | aucune aide de ta part |

- L'ordre de D-101 est gardé (points, moteur, données), avec deux changements : l'étape 1 d'abord, car elle corrige des risques présents et donne au calcul une heure et une position justes ; le premier coup calculé juste après les points.
- Danger avant « Récolter la zone » : le bot ne doit pas enchaîner des arbres sans voir les ennemis.
- Quota : la nuit a coûté 20 % de la semaine (27 à 47 %). Je conseille **une étape à la fois**, sans tâches planifiées en série.

## 7. Le serveur local, honnêtement

Le studio permet de faire tourner le jeu sur son propre PC pour le développement. Ce serait le seul terrain **sans risque pour ton compte**.
- Il faut : Unity 2022.3, Rust, l'outil SpacetimeDB, environ 25 Go (101 Go libres sur ton disque C:), une heure ou plus au premier lancement. Plusieurs installations, et peut-être des comptes à créer : **avec ton accord seulement**.
- Limite trouvée cette nuit : sans un module payant, le jeu local n'a **pas de contours**. La vérification par le contour vert ne s'y essaie donc pas. Trajets, endurance, sac et longue durée, oui ; les ennemis aussi, si l'on lance leur programme à part.
- Je conseille de le décider après l'étape 3. Le rejeu des sessions (étape 4) couvre déjà une partie du besoin.

## 8. Ce qui reste incertain

- Rien de cette nuit n'a été vu en jeu. Le calcul de la caméra est contrôlé sur deux captures du 23/11, pas encore sur des arbres. **L'étape 2 peut donc échouer** : on garde alors le balayage actuel et on cherche l'écart.
- Les capacités qui ne prennent pas : l'appui trop tôt est prouvé par tes journaux (181 ratés). Le changement de page de la barre, les 08 et 09/12, est seulement une piste. **As-tu changé de page ce soir-là ?**
- Les seuils du studio, les limites de l'hébergeur et les valeurs en ligne de certaines tables restent inconnus.
- Le code publié date du 04/12 : le jeu en ligne peut déjà être différent.

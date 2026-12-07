# T07 — 09h00 — P5 : raison de chaque arrêt lue sur le serveur

Ligne 7 du plan. Version **v0.4.52**, décision **D-108**. Durée : environ 20 min.

## Fait (pour Julien)
- Le bot écoute maintenant quatre « événements » du serveur, seulement pour ton personnage, en lecture seule :
  - **messages du jeu** (ceux que le jeu t'affiche) : traduits en français dans le journal (« Événements du jeu ») et en bulle. Exemples : « Not enough stamina! » → « Plus d'endurance », « Too far » → « Trop loin », inventaire plein, outil manquant, nage, permission de la colonie. Message inconnu : gardé en anglais. **Pas d'arrêt.** Le même message répété dans les 10 s ne rouvre pas de bulle ;
  - **déconnexion** (inactivité, admin, serveur) → bulle + **arrêt du bot** ;
  - **mort** → bulle + **arrêt du bot** ;
  - **déplacé par le serveur** (après la mort, ruine effondrée, maison déplacée…) → bulle + **arrêt du bot** (le bot ne sait plus où il est).
- Si le serveur refuse cette lecture, elle est retirée en premier ; le bot marche comme avant.
- Vérifié dans le code du serveur : les quatre tables sont publiques, et le jeu les lit avec les mêmes filtres.

## Testé
- Build Release : 0 avertissement, 0 erreur.
- Tests : **935 / 935** (16 nouveaux dans `V0452Tests` : traductions, message inconnu, message sans arrêt, mort / déconnexion / téléportation = arrêt, autres joueurs ignorés, requêtes en lecture seule et retirables, anti-répétition).
- `.exe` : `artifacts/release/BitcraftBot-v0.4.52.exe` (aucun bot ne tournait). v0.4.41 supprimée (10 anciennes gardées).
- Pas d'essai en jeu (interdit par le plan).

## Pas fait, problèmes
- **Limite importante** (lue dans le code du serveur) : les refus d'une action que **le jeu** a lancée (« Not enough stamina! » pendant une récolte, « You are too far. ») sont renvoyés **au jeu seul**, pas au bot. La notification publique sert surtout aux empires, colonies, maisons, chariots rangés. Le bot ne verra donc pas toujours « Plus d'endurance » ; le manque d'endurance reste lu par l'endurance du serveur (D-082). La traduction est prête si ces messages arrivent.
- Format réel des lignes (énumérations) non vu en vrai : trois formats sont acceptés, comme pour les autres tables.

## À essayer en jeu par Julien
1. Lancer le bot puis le jeu : le journal « Serveur » doit dire « Abonnement accepté » avec les 4 tables dans la liste, sans « Nouvel essai sans les événements du personnage ».
2. Si un message du jeu apparaît en haut de l'écran, regarder le journal « Événements du jeu » : y est-il ? (sinon c'est la limite ci-dessus).

## Questions pour Julien
1. Déplacé par le serveur pour une autre raison que la mort (ruine, maison) : j'arrête le bot par prudence. D'accord ?
2. (reprises de T01 à T06) Arbre voisin du même palier accepté ? M qui ne vise rien : bulle seule ou arrêt complet ? À 25 min sans action : alerte seule ? Arbre lointain à petite tache : refus prudent ?

## Consignes pour les tâches suivantes
- Ligne 8 (vérif) : relire le commit de la ligne 7, surtout `ServerReader` (tables d'événements hors de la copie locale, ordre des refus) et `MainWindow.Events.cs` (arrêt).
- Prochaine version : **v0.4.53**. Prochaine décision libre : **D-109**.

## Quota
- Facultatif pour une ligne « Code » : non relevé.

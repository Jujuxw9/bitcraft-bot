# E-009 — Sac qui déborde : alerte et arrêt ; session de 6 h

- **Version visée** : v0.5.10, branche `claude/v0.5.10-sac-plein-6h` (partie de la v0.5.9, `claude/project-thread-sso23u`), pas sur `main`
- **État** : codée le 20/12 au soir ; sur `main` depuis le 21/12 (1049 tests verts sur le PC) ; session passée à 8 h en v0.5.12 (D-137) ; relecture indépendante ci-dessous. **Go de Julien** : message du 20/12, 15 h 25 (D-136). Essai en jeu à faire.

## Ce que fait le bot
1. **Sac qui déborde** pendant la coupe (écorce, sève qui tombent au sol dans un tas à ton nom, lu sur le serveur) :
   - le bot écrit une alerte au journal, **arrête proprement la récolte** et **ne la relance pas** seul (reprise retenue jusqu'au prochain F3) ;
   - **notification** : bulle **rouge** d'alerte sur l'overlay (avant : bulle verte « fin ») et **son d'alerte Windows** ;
   - l'interrupteur « Arrêter si le sac déborde » (OPTIONS) est **allumé à chaque démarrage**, même s'il avait été éteint en v0.5.9. Éteint à la main : simple alerte jusqu'au prochain démarrage.
2. **Durée de session** : plafond de **6 h** au lieu de 2 h (case « Durée max » coupée = 6 h ; la case allumée accepte jusqu'à 360 min). La limite de **8 h par jour** (Julien et bot confondus) reste.
3. Rien d'autre ne change. Le **dépôt** quand le sac est plein n'est **pas** codé (chantier 6, D-136).

## Limites
- La bulle reste 4 s ; l'alerte reste au journal et dans le rapport d'essai. Pas d'alerte téléphone (« bien plus tard »).
- Une nuit de plus de 6 h demande toujours une relance (le gardien reprend le temps déjà fait, il ne remet pas le compteur à zéro).

## Essai prévu
1. Lancer la v0.5.10, couper avec un sac presque plein.
**Réussi si** : au premier objet au sol, bulle rouge + son, tâche « Fin : sac plein », aucune relance seule.

## Lots de code
- Lot 1 : `OnlineTime.SessionLimit` 6 h ; textes (infobulle, journal du gardien) ; test du plafond (359 min encore actif, 7 h arrêté) et test « 6 h ».
- Lot 2 : `LocalSettings.StopOnBagFullEnabled` allumé par défaut et forcé au chargement ; bulle d'alerte + son à la fin « sac plein » ; message d'arrêt ; test : la raison commence par « sac plein » (lue par la fenêtre).

## Relecture indépendante
- Relu par : sous-agent Opus 5.5, 20/12 au soir. Verdict : NO GO (1 grave : test `Une_session_s_arrete_a_2_h_au_plus` attendait encore 120 min) → corrigé (360 min, test renommé) ; commentaires « 2 h » mis à jour. Après correction : GO. Mineur noté : la fenêtre reconnaît l'arrêt par le début « sac plein » (protégé par un test) ; une constante partagée serait plus solide.

## Résultat de l'essai
- À faire.

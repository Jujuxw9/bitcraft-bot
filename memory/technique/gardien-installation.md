# Installer le gardien (Julien le fait lui-même, ~5 min)

Le gardien relance le bot s'il plante ou se fige pendant la nuit. Il ne fait **rien** tant que l'interrupteur « Garde de nuit (gardien) » du bot est éteint. Claude ne l'installe pas : c'est une tâche planifiée sur ton PC.

## Avant
- Version **0.5.9 ou plus** fabriquée : `artifacts\release\` contient `BitcraftBot-v0.5.9.exe` **et** `Gardien-BitcraftBot.exe`.

## Créer la tâche planifiée
1. Touche Windows, taper **Planificateur de tâches**, l'ouvrir.
2. À droite : **Créer une tâche…** (pas « tâche de base »).
3. Onglet **Général** :
   - Nom : `Gardien BitcraftBot`.
   - Cocher **« Exécuter seulement si l'utilisateur est connecté »** (obligatoire : sinon le bot tournerait dans une session invisible, sans écran).
   - Ne **pas** cocher « Exécuter avec les autorisations maximales ».
4. Onglet **Déclencheurs** → **Nouveau…** :
   - « Lancer la tâche » : **À l'ouverture de session**.
   - Cocher **« Répéter la tâche toutes les »** : **5 minutes**, « pendant » : **Indéfiniment**. OK.
5. Onglet **Actions** → **Nouveau…** :
   - Programme : **Parcourir…** → `C:\Users\throj\Desktop\bitcraft-bot\artifacts\release\Gardien-BitcraftBot.exe`.
   - « Commencer dans » : `C:\Users\throj\Desktop\bitcraft-bot\artifacts\release`. OK.
6. Onglet **Conditions** : décocher « Ne démarrer la tâche que si l'ordinateur est relié au secteur ».
7. Onglet **Paramètres** : « Si la tâche s'exécute déjà » : **Ne pas démarrer une nouvelle instance**. OK.

## Chaque nuit
1. Lancer le bot comme d'habitude, lancer la récolte (F3).
2. Dans le bot, onglet OPTIONS : allumer **« Garde de nuit (gardien) »**. Elle s'éteint seule après 12 h.
3. **Ne pas verrouiller le PC** (Windows + L) : session verrouillée = le gardien ne fait rien (le bot ne peut pas cliquer). Mettre plutôt l'écran en veille seule (le bot empêche déjà la mise en veille du PC).

## Pour jouer
- **Fermer le bot normalement** (ou éteindre la garde) : un bot fermé proprement n'est jamais relancé.
- Le gardien ne fait rien non plus si tu as touché la souris ou le clavier depuis moins de 10 min, ni si **ton** jeu est ouvert (il ne ferme que le jeu lancé par le bot).

## Le matin
- Journal du gardien : `artifacts\release\journaux\gardien.log` (chaque décision, chaque relance).
- Après un redémarrage de Windows (mises à jour), la session n'est plus ouverte : le gardien attend ton ouverture de session.

## Enlever le gardien
Planificateur de tâches → `Gardien BitcraftBot` → clic droit → **Supprimer**.

# Installer le gardien (Julien le fait lui-même, ~5 min)

Le gardien relance le bot s'il plante ou se fige pendant la nuit.

**Important** : depuis la v0.5.10, le bot s'arrête de lui-même au bout de **6 h de session au plus** (D-136, avant 2 h), relances du gardien comprises (le temps déjà fait est repris). Pour une nuit, décoche « Durée max » (sinon 15 min) ou mets 360. La limite de **8 h de jeu par jour** reste : la journée commence à 6 h et ton propre temps de jeu compte (D-116, D-136). Il ne fait **rien** tant que l'interrupteur « Garde de nuit (gardien) » du bot est éteint. Claude ne l'installe pas : c'est une tâche planifiée sur ton PC.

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
7. Onglet **Paramètres** : « Si la tâche s'exécute déjà » : **Exécuter une nouvelle instance en parallèle** (le gardien refuse lui-même de tourner deux fois ; ainsi, même si Windows croit la tâche encore en cours pendant que le bot relancé tourne, les passages suivants ont bien lieu). OK.

## Chaque nuit
1. Lancer le bot comme d'habitude, lancer la récolte (F3).
2. Dans le bot, onglet OPTIONS : allumer **« Garde de nuit (gardien) »**. Elle s'éteint seule après 12 h.
3. **Ne pas verrouiller le PC** (Windows + L) : session verrouillée = le gardien ne fait rien (le bot ne peut pas cliquer). Mettre plutôt l'écran en veille seule (le bot empêche déjà la mise en veille du PC).
4. Une fois pour toutes, vérifier que Windows ne verrouille pas tout seul :
   - Paramètres → Comptes → Options de connexion → « Si vous avez été absent, quand Windows doit-il vous demander de vous reconnecter ? » : **Jamais**.
   - Même page : **Verrouillage dynamique** décoché.
   - Paramètres → Personnalisation → Écran de verrouillage → Écran de veille : « À la reprise, afficher l'écran d'ouverture de session » **décoché**.

## Pour jouer
- **Fermer le bot normalement** (ou éteindre la garde) : un bot fermé proprement n'est jamais relancé. Un bot sans récolte en cours (ou en pause F7) n'est jamais relancé non plus.
- Le gardien ne fait rien non plus si tu as touché la souris ou le clavier depuis moins de 10 min, ni si **ton** jeu est ouvert (il ne ferme que le jeu lancé par le bot).

## Le matin
- Journal du gardien : `artifacts\release\journaux\gardien.log` (chaque décision, chaque relance).
- Après un redémarrage de Windows (mises à jour), la session n'est plus ouverte : le gardien attend ton ouverture de session.

## À vérifier au premier essai
- Dans le Planificateur, la tâche doit repasser à « Prêt » après chaque passage (le gardien se ferme tout de suite, même quand il relance le bot).

## Enlever le gardien
Planificateur de tâches → `Gardien BitcraftBot` → clic droit → **Supprimer**.

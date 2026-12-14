# T01 — 03h00 — P2 : contrôle par le serveur après M

Ligne 1 du plan. Version **v0.4.46**, commit `d6e1e49`, décision **D-102**. Durée : environ 15 min.

## Fait (pour Julien)
- Le bot lit maintenant sur le serveur si ton personnage est **monté** (chariot, monture). Nouvelle lecture, seulement pour ton personnage, en lecture seule.
- **Avant** le premier coup : déjà monté → le bot ne fait rien, alerte et s'arrête.
- **Après M**, pendant une demi-seconde, il lit la **cible** que le jeu a enregistrée :
  - c'est l'arbre visé → il continue comme avant (la récolte confirme ensuite) ;
  - c'est un arbre voisin du même palier → accepté, comme avant ;
  - c'est autre chose (fougère, chariot…) → journal, bulle, **arrêt du bot** ;
  - rien n'a changé → bulle « M n'a rien visé : clique toi-même », pas de second essai.
- Monté à n'importe quel moment de l'attente → alerte « Monté sur le chariot : bot arrêté, descends toi-même ». **Le bot n'appuie jamais sur Maj + B.**
- Si le serveur refuse la nouvelle lecture, elle est retirée en premier et le bot garde le comportement d'avant.
- Petite correction au passage : le refus du chariot n'était pas oublié à la reconnexion ; il l'est maintenant.

## Testé
- Build Release : 0 avertissement, 0 erreur.
- Tests : **892 / 892** (7 nouveaux dans `V0446Tests` : bonne cible, autre cible, aucune cible, monté, table refusée, requête, lecture du serveur).
- `.exe` : `artifacts/release/BitcraftBot-v0.4.46.exe` (aucun bot ne tournait). v0.4.35 supprimée (10 anciennes gardées).
- Pas d'essai en jeu (interdit par le plan).

## Pas fait, problèmes
- Délai du serveur : si la cible arrive après 500 ms, le bot pourrait abandonner à tort. Protection : si une récolte ou une marche a déjà commencé, il n'abandonne pas et attend la confirmation habituelle.
- `references/` : une recherche sur tout le dossier a été trop longue (arrêtée) ; les colonnes ont été lues dans `components.rs` (tables publiques).

## À essayer en jeu par Julien
1. Un premier coup normal sur un arbre : rien ne doit changer ; le journal « Premier coup » montre « Cible confirmée par le serveur » (niveau détail).
2. Monter toi-même sur le chariot, puis lancer une tâche : le bot doit refuser et s'arrêter.

## Questions pour Julien
1. Arbre **voisin** du même palier visé par M : je l'accepte toujours (ton choix du 29/11). Le plan disait « autre id = abandon ». On garde l'acceptation ?
2. M qui ne vise rien : abandon sans arrêt du bot (bulle seulement). Tu préfères un arrêt complet ?

## Consignes pour les tâches suivantes
- Ligne 2 (vérif) : relire `d6e1e49`, surtout `StopOnTarget` et la fenêtre de 500 ms dans `InteractAndConfirmAsync`.
- Prochaine version : **v0.4.47**. Prochaine décision libre : **D-103**.
- Attention : écrire les fichiers sans BOM (PowerShell `Set-Content -Encoding utf8` en ajoute un).

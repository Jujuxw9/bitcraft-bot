# Module danger (chantier 7) — branche `claude/danger-fuite`, 21/12/2026

Règles de Julien appliquées : toujours fuir (D-072) ; à terre « Get Up », jamais « Go Home » (D-118, D-119) ; arrêt après 5 morts ; fuite ratée = déconnexion par le menu du jeu. Chiffres : [fiche 9](client-profond/09-danger-et-mort.md).

## Ce que fait le bot
1. **Lit les ennemis** sur le serveur (lecture seule, requêtes du jeu) : `threat_state` qui me vise, `enemy_state` + position des morceaux de carte autour, `target_state`, `enemy_desc`. Retirés en premier si le serveur refuse l'abonnement. Gibier jamais pris pour un danger.
2. **Niveaux** (`DangerWatch`) : Vigilance (agressif ≤ 15 cases ou il m'a remarqué), Fuite (il me poursuit, ou à portée d'attaque + 2 cases, ou vie qui baisse sans faim avec un ennemi agressif à ≤ 15 cases ; ennemis lus et personne autour = climat, pas de fuite), À terre.
3. **Gardes** : Fuite ou À terre arrête l'étape en cours (`StopKind.Attaque`) **avant le premier coup reçu**, à toutes les étapes.
4. **Fuite** (`DangerHandler`) : point à l'opposé des ennemis, 8 à 30 cases, jamais vers un ennemi, 7 directions essayées ; ennemi pas localisé = demi-tour par le dernier pas ; sprint si endurance ≥ 50 ; un nouvel ordre si le personnage s'arrête.
5. **Fin réussie** : plus de menace, aucun agressif à ≤ 14 cases, 5 s de calme. L'endroit devient un **coin dangereux** (idée #20) évité 2 h, reprise à 40 cases au moins.
6. **Fuite ratée** (poursuivi > 20 s, vie < 50 %, 90 s en tout, serveur illisible, aucun point cliquable) : **déconnexion par le menu**, arrêt.
7. **À terre** : mort comptée (5e = arrêt, personnage laissé à terre), 15 s d'attente, « Get Up », preuve sur le serveur (vie > 0) en 10 s, puis fuite si besoin. 60 s sans preuve : arrêt avec message.
8. Plus de 10 fuites dans une tâche : arrêt (coin trop dangereux).

## Branchement (fil du PC)
- Boucle : `catch (TaskStoppedException ex) when (DangerRecovery.Handles(ex.End))` → `await DangerRecovery.RecoverAsync(ctx, ex.End, hint)` : null = reprendre, sinon fin de tâche.
- Application : l'adaptateur `ISkills` implémente aussi `IDangerSkills` (clic au sol vers un point, Get Up existant, menu Échap → déconnexion).
- Choix d'arbre : `DangerRecovery.TreeAllowed(snapshot, arbre, now)`.

## À vérifier en jeu
- Le serveur accepte les requêtes des ennemis (sinon retirées, ligne au journal).
- Format réel de `enemy_type` et noms de `enemy_desc`.
- Avance réelle de `threat_state` avant le premier coup ; un Jakyl abandonne vers 17 cases.
- Chemin exact du menu pour la déconnexion (D-095 : « à vérifier avec Julien »).
- « Retaliate when attacked » à décocher par Julien (sinon le jeu riposte).

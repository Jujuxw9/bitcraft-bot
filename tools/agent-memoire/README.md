# Agent mémoire

But : garder la mémoire du projet (`memory/`) juste et cohérente, sans y passer de temps. Demande de Julien (2026-11-22). Structure refaite le 2026-12-14 (D-126, D-130).

## Comment s'en servir
1. Après une grosse session, ou une fois par semaine : lancer l'agent (sous-agent Sonnet, ou nouveau chat Claude Code avec Sonnet, D-125).
2. Lui donner le contenu de [PROMPT.md](PROMPT.md) (le bloc sous la ligne).
3. Lire son rapport : la partie « À trancher par Julien » demande une réponse.

## Contrôle rapide sans agent (obligatoire avant chaque commit)
```powershell
powershell -ExecutionPolicy Bypass -File tools/agent-memoire/verifier-memoire.ps1
```
Liens cassés, numéros et index des décisions et questions, historique continu, longueur de `ETAT.md` / `PASSATION.md` / `CLAUDE.md`, version, jeton ou e-mail. `memory/archive/` et `memory/site-recettes/` sont ignorés pour la forme. Bilan en une ligne ; 0 erreur exigé.

## Fichiers
- [PROMPT.md](PROMPT.md) — le prompt de l'agent.
- [REGLES.md](REGLES.md) — les règles contrôlées (A : automatiques, B : de sens).
- `verifier-memoire.ps1` — les contrôles automatiques.

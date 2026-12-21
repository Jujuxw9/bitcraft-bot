# Q-044 — Réglage « remplir d'abord le véhicule » actif chez toi ?

- **Statut** : Ouverte
- **Priorité** : Moyenne
- **Créée le** : 2026-12-21
- **Liens** : analyse du dépôt (dossier du projet Claude, `nuit/depot-sac-plein.md`, 21/12), [D-136](../decisions/D-136-sac-plein-arret-session-6h-depot-riverwood.md), [PLAN.md](../PLAN.md) chantiers 5-6

## Question
Par défaut le jeu range le butin dans le **sac d'abord**, puis dans le chariot proche ; le chariot passe avant seulement si ce réglage est actif. D-096 dit « chariot avant le sac ». Le réglage est-il actif dans ton jeu ?

## Où en est le code (22/12)
Le bot lit ce réglage sur le serveur depuis la v0.5.11 (« véhicule d'abord ») et le cycle marche dans les deux cas. Reste à noter sa valeur au premier essai.

## Ce qui bloque
Ta réponse (ou un coup d'œil aux réglages au prochain essai).

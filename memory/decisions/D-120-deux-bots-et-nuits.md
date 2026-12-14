# D-120 — Deux bots, nuits entières, reprise du chariot

- **Statut** : Validée ; complétée par D-127 (limites retirées, risques acceptés)
- **Date** : 2026-12-12
- **Validée par** : Julien (réponses à Q-037 et à la question sur le chariot)
- **Liens** : Q-037, D-116, D-119

## Décision
1. **Reprendre le chariot après une mort** : permis. Souris sur le chariot, clic, et le personnage le tire derrière lui (un peu plus lent). Dans le code du jeu et dans nos notes, cela s'appelle « monter » : c'est le même geste. Permis dans ce seul cas ; Maj + V et Maj + B restent interdits.
2. **Jamais les deux bots en même temps.** Julien s'en charge pour ses propres lancements. **Garde-fou pour Claude** : avant tout essai qui lance un bot, vérifier que ni l'autre bot ni le jeu ne tournent (règle ajoutée à `CLAUDE.md`).
3. **Le bot doit pouvoir tourner toute la nuit** (annule D-116, point A).
4. **À terme, un seul bot** : réunir le meilleur des deux dans un nouveau projet, très propre.

## Conséquences
- Les limites codées (2 h par session, 8 h par jour) restent telles quelles pour l'instant : la récolte ne s'enchaîne pas encore seule. À revoir avec Julien avant la première nuit, car elles l'empêcheraient.
- Risque connu et accepté par Julien (D-001) : le studio regarde les longs temps en ligne.
- Garde-fou dans le programme (refuser de se connecter si l'autre bot tourne) : à coder quand le second bot aura un .exe, son nom n'existe pas encore.

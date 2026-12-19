# Q-039 — Après une relance par le gardien, la récolte peut-elle repartir seule ?

- **Statut** : Ouverte
- **Priorité** : Haute (avant d'allumer la garde de nuit)
- **Créée le** : 2026-12-19
- **Liens** : [etapes/E-006](../etapes/E-006-gardien.md), [etapes/E-003](../etapes/E-003-point-de-reprise.md), D-133

## Question
E-003 dit : « reprise au F3, jamais seule ». Avec le gardien (garde de nuit allumée par toi), un bot relancé la nuit ne peut pas attendre ton F3. Le code de la branche `claude/project-thread-sso23u` fait : une fois le personnage en jeu, la récolte repart **seule**, **seulement** depuis un point de reprise valable (moins de 2 h, même palier, chariot à sa place, revérifié sur le serveur) ; sinon rien, le bot t'attend. D'accord ?

## Ce qui bloque
Ta réponse (dimanche). Sans ton accord, ne pas allumer la garde de nuit.

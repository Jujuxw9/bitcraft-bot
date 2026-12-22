# PASSATION — fichier roulant (réécrit en fin de chaque session)

- **Dernière session** : nuit du 21 au 22/12, projet Claude « BOT BITCRAFT » (plusieurs fils en même temps).
- **Version** : **v0.5.15** sur `claude/cycle-complet` (191f9fb), 1603 tests verts, cycle **jamais essayé en jeu**. `main` = v0.5.10 (ea80709).

## Fait la nuit du 21 au 22/12
- **v0.5.14** : relecture du cycle entier, 7 défauts entre les morceaux corrigés ([relecture](technique/relecture-cycle-2026-12-22.md)).
- **v0.5.15** : nuits dures ([mesures](technique/nuits-dures-2026-12-22.md)), bilan du matin, froid ou ennemi, avertissement neige.
- **Pierre** ([E-011](etapes/E-011-recolte-pierre.md)) et **cueillette** ([E-012](etapes/E-012-cueillette.md)) codées, éteintes par défaut : à essayer après le bois.
- **GitHub** : tests Windows à chaque demande de fusion ; nuits simulées quand le moteur change, grande série par étiquette ([mode d'emploi](technique/simulateur-nuit-github.md)).
- Code officiel du jeu 1.1 comparé à notre copie ([changements-1.1.md](technique/jeu-open-source/changements-1.1.md)). La copie `references/` n'est **pas** refaite.

## À faire ensuite, dans l'ordre
1. **Essai d'un tour complet avec Julien** : marche à suivre en 10 étapes dans [E-010](etapes/E-010-cycle-complet.md) ; rapport d'essai et points « à vérifier en jeu » lus juste après.
2. Corriger, puis 1 h surveillée, puis une nuit. Fusion sur `main` après l'essai réussi et le go de Julien.
3. Avant une nuit seule : coder la touche Échap (une fois, après 5 min de fenêtre bloquante, puis relire l'écran ; autorisée, D-137).
4. Déconnexion par le menu (filet d'une fuite ratée) : repérer le bouton avec Julien.
5. Sur le PC : `tools/maj-bitcraftpublic.ps1` (copie du code du jeu 1.1).

## Questions ouvertes
- [Q-039](questions-ouvertes/Q-039-reprise-seule-gardien.md) reprise seule après le gardien ; [Q-044](questions-ouvertes/Q-044-reglage-remplir-vehicule.md) réglage « véhicule d'abord » ; Q-032 relais bitcraftsync.
- Tickets #12 et #15 à fermer, branches déjà fusionnées à supprimer : à demander à Julien.

## À ne pas toucher
- `memory/site-recettes/`, `website-recipes/` : site des recettes. `memory/archive/` : lecture seule.
- BitJita : mémoire et site seulement, hors plan du bot.

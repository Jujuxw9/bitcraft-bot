# Session « site des recettes » — 2026-11-26 au 2026-11-28 — Cadrage, proposition, maquette, mise en ligne

- **Agent** : Claude Code (Opus 5.5), session à part (D-064)
- **Durée / poste** : soirée du 26/11, PC de Julien

## Objectif
Suivre le prompt `echanges/2026-11-26-prompt-site-recettes.md` : cadrage, proposition, maquette du site des recettes.

## Réalisé
- Lecture du dépôt privé DOGGO-ESPORT (modèle d'hébergement) ; rien de privé recopié ici.
- Cadrage avec Julien (`site-recettes/cadrage.md`) : 5 cas concrets, anglais, PC + téléphone, pas de compte, pas de mot de passe pour l'instant.
- Recherches (`site-recettes/recherches.md`) : BitCraft Codex, bitjita, brico.app ; table des supplies du claim ; pas d'image officielle publique.
- Proposition validée (D-077) ; organisation avec la session du bot (`site-recettes/organisation.md`).
- **Maquette** (`website-recipes/`, `site-recettes/maquette.md`, `site-recettes/architecture.md`) : tout le jeu, recherche tolérante aux fautes, arbre zoomable avec coches et « have », totaux mis en commun, ordre de fabrication, stacks, « Where to get it », « Used in », pages Supplies et Tools, version téléphone. 33 tests automatiques ; essai réel dans le navigateur.
- Méthode de Julien notée (besoin → plan → recherches → réalisation → tests → GitHub) ; il garde une seule session et fait des « compacts ».

- **Mise en ligne** (`site-recettes/mise-en-ligne.md`), étape par étape avec Julien : lanceur du conteneur (mise à jour des données chaque nuit, relance après déploiement), script de déploiement ; copie sur Unraid ; conteneur `Riverwood-Recipes` (python:3.13-slim, port 8790) ; DNS OVH (erreur de Claude : ancienne adresse de la box, corrigée) ; Nginx Proxy Manager, certificat, Force SSL, HSTS ; test 4G réussi.
- **v0.1.1** (retours de Julien) : quantité par boutons ±1 ±5 ±50, bascule Tree/List corrigée, Reset rouge, pas de sélection de texte en glissant l'arbre ; déployée le 28/11. Mise à jour de la nuit vérifiée.
- DynHost OVH noté en détail pour plus tard (ne plus en parler à Julien).

## Décisions prises (liens D-NNN)
- [D-090](../../decisions/D-090-site-recettes-ameliorations.md) : améliorations retenues ; outil du tier d'avant refusé.
- [D-077](../../decisions/D-077-site-recettes-proposition.md) : proposition validée, recette la plus facile, arbre zoomable avec stacks, anglais, sous-domaine `bitcraft-riverwood`, dossier `website-recipes/`.

## Questions ouvertes créées (liens Q-NNN)
- Aucune Q-NNN. Questions posées à Julien en fin de message : essai de la maquette, taille des stacks, worktree.

## Prochaines étapes
- Améliorations D-090 dans l'ordre ; retours des amis. Reprise : `echanges/2026-11-28-passation-site-recettes.md`.

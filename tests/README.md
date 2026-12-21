# Tests automatiques

Un seul projet xUnit : `BitcraftBot.Tests` (1293 tests à la v0.5.13, tous verts sur le PC de Julien). Lancer depuis la racine :

```powershell
dotnet test
```

## Organisation

- **Un fichier par version** : `VXYZTests.cs` = ce qui a été ajouté ou corrigé dans la version X.Y.Z (ex. `V0429Tests` = « Se déplacer ici », `V0433Tests` = cas limites ajoutés au contrôle du dépôt du 27/11/2026).
- **Moteur** : dossier `Engine/` (récolte, cycle complet, trajets, dépôt, danger, véhicules, zones, relance).
- **Fichiers par sujet** (plus anciens) : `H1ServerTests` (lecture du serveur), `H2MapTests` / `H2TargetTests` (carte, cible), `GameDataTests`, `GptChatTests`, `RecipePlannerTests`, `RawMaterialsTests`, `TravelerTaskTests`.
- Quelques tests lisent de vraies captures du jeu dans `images/reference-ui/` (versionnées, sans chat ni nom de joueur).

## Sur GitHub

`.github/workflows/tests.yml` compile et lance toute la suite sous Windows à chaque demande de fusion vers le dépôt et à chaque envoi sur `main` ou `claude/cycle-complet`.

- Premier passage le 22/12 (v0.5.13) : 1290 verts, 1 ignoré, 0 échec, en moins de 5 min.
- **Captures absentes** : les captures de Julien (`images/analyse/`) ne sont jamais dans Git (D-026). Les 3 cas de mini-carte de `V0439Tests` y sont **ignorés**, avec la raison (`LocalCaptureTheory`). Ils tournent sur le PC.
- Quelques tests plus anciens (`V0500`, `V0502`, `V0504`, `BagDepositTests`) passent sans rien vérifier quand leurs captures manquent : leur vert ne compte que sur le PC.

`simulateur.yml` y ajoute des nuits simulées : [simulateur-nuit-github.md](../memory/technique/simulateur-nuit-github.md).

## Règles

- Les tests ne touchent jamais au jeu ni au serveur : clavier, souris, écran et horloge sont simulés.
- Jetons dans les tests : toujours faux (ex. `eyJhbGciOi.secret.sig`).
- Chaque nouvelle version ajoute ses tests ; build sans avertissement et tests verts avant toute publication.

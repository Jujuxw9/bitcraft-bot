# T09 — 11h00 — P6 + P10 + P14 : niveau de métier, reprise après l'endurance, repousse sur place

Ligne 9 du plan. Version **v0.4.54**, décision **D-110**. Durée : environ 25 min.

## Fait (pour Julien)
- **Niveau de métier (P6)** : le bot et la carte ne montrent plus seulement ce que la hache permet, mais aussi ce que ton niveau de **Foresterie** permet (20 pour le bois T2, 30 pour T3, 40 pour T4, 50 pour T5, chiffres lus dans les recettes). Le menu des tâches aussi. Les « bonus exigés » d'une recette (nouveauté du serveur du 04/12) sont pris en compte s'ils apparaissent dans les données. Tant que les métiers ne sont pas lus : pas de filtre, comme avant. Le journal « Outils » dit maintenant aussi « Foresterie niv. N ».
- **Reprise après l'endurance (P10)** : le bot attendait 95 % d'endurance. Il attend maintenant 95 % **et** assez pour 5 coups (coût d'un coup lu dans la recette). En pratique, ça ne change que pour les récoltes très chères en endurance (il attend alors le plein). La santé de l'arbre est relue juste avant de relancer : arbre épuisé = pas de relance.
- **Repousse sur place (P14)** : un chêne ou un hêtre abattu (ils repoussent au même endroit en 10 min) n'est plus oublié : il reste pâle sur la carte, et le survol dit « abattue, revient vers HH:MM ». Il disparaît quand l'arbre est revenu (même type à moins de 2 cases) ou 15 min après l'heure prévue. Le bot ne le vise jamais. La page Système de l'overlay compte les arbres qui repoussent.

## Testé
- Build Release : 0 avertissement, 0 erreur.
- Tests : **950 / 950** (11 nouveaux dans `V0454Tests` : métier qui limite le palier, métiers inconnus, métier absent = niveau 1, bonus exigé, seuil d'endurance, pas de relance sous le seuil, arbre épuisé, arbre abattu gardé, oubli au retour, oubli après la marge, pas proposé comme cible).
- `.exe` : `artifacts/release/BitcraftBot-v0.4.54.exe` (aucun bot ne tournait). v0.4.43 supprimée (10 anciennes gardées).
- Pas d'essai en jeu (interdit par le plan).

## Pas fait, problèmes
- `required_buffs` n'existe pas encore dans les données communautaires (vérifié : 0 recette) : sans effet pour l'instant. La ligne 15 (P8, données lues sur le serveur) pourra l'apporter.
- Les arbres qui repoussent ne sont pas gardés sur le disque (10 min seulement : inutile).
- Choix prudent (P10) : je n'ai **pas** avancé la relance avant 95 %, même si 5 coups sont possibles plus tôt.

## À essayer en jeu par Julien
1. Journal « Outils » : la ligne « Ceinture : … ; Foresterie niv. N » doit donner ton vrai niveau.
2. Carte : les arbres d'un palier que ta Foresterie ne permet pas ne doivent plus apparaître.
3. Abattre un chêne : il doit rester pâle sur la carte, survol « abattue, revient vers HH:MM », puis disparaître quand il revient.

## Questions pour Julien
1. Reprise après l'endurance : relancer plus tôt (dès 5 coups possibles) au lieu d'attendre 95 % ?
2. (reprises) Arbre voisin du même palier accepté ? M qui ne vise rien : bulle seule ou arrêt ? À 25 min sans action : alerte seule ? Téléporté par un objet hors bot : l'alerte te gêne-t-elle ?

## Consignes pour les tâches suivantes
- Ligne 10 (vérif) : relire le commit de la ligne 9, surtout `HarvestReach.PlayerAllows` (métier absent = niveau 1), `ResourceMemory.ForgetRegrown` et l'appel de la carte (`MainWindow.Map.cs`).
- Prochaine version : **v0.4.55**. Prochaine décision libre : **D-111**.
- Quota de la semaine élevé (82 % à 10 h 15) : rester court.

## Quota
- Facultatif pour une ligne « Code » : non relevé.
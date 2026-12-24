# D-139 — La chèvre toujours sortie et qui suit

- **Statut** : Validée
- **Date** : 2026-12-23
- **Validée par** : Julien (« la chèvre, elle sert pour stocker du bois. Donc en fait, elle doit toujours être en mode follow-up »)
- **Liens** : Q-048 (réponse), D-137, D-132 (point 7, précisé), D-120

## Décision
1. La chèvre est sortie et suit pendant tout le cycle. L'option « Sortir la chèvre » est allumée par défaut.
2. Choix de Claude pour que ce soit fiable : le chariot **reste tiré** pendant la coupe, et n'est lâché qu'au stash. Maj + B prend le véhicule le plus proche : lâché dans la forêt, il ne pourrait plus être repris à côté d'une chèvre chargée.
3. Chariot vide et chèvre plus proche : Maj + V deux fois (rangé, ressorti aux pieds), puis Maj + B.
   **24/12, F3 avec un chariot déjà chargé** (essai de Julien) : la chèvre sort quand même. Le bot prend le chariot, le lâche (il est alors tout contre), sort la chèvre, s'écarte de 2 à 3 cases et revient : elle reste derrière, il reprend le chariot. Si elle gêne encore, elle est rangée, vide : rien ne tombe. Chariot plein, ou garé chargé au stash : dépôt d'abord.
4. Le bot ne part déposer que quand chariot **et** chèvre sont pleins, ou le sac presque plein.
5. Pas de clic sur le chariot : la règle de D-120 ne change pas.

## Alternatives écartées
- Cliquer sur le chariot : pas nécessaire.
- Livrer avec la chèvre seule quand elle gêne : long, et inutile si le chariot n'est jamais lâché chargé.

- Chariot chargé : aller déposer d'abord. Écarté : long si le stash est loin, et le premier arbre attendrait un dépôt.

## Conséquences
- « Auto-Follow » est à allumer une fois par Julien sur la chèvre.
- Dans la v0.5.23. Jamais essayé en jeu.
- Règles et points à vérifier : [gestes-vehicules.md](../technique/gestes-vehicules.md).

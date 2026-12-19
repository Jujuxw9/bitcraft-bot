# E-007 — Contrôle avant départ, objectif de la nuit, plan B plutôt qu'arrêt

- **Version visée** : v0.5.9 (avec E-002 à E-006), branche `claude/project-thread-sso23u`, pas sur `main`
- **État** : codée, relue (GO), 1039 tests verts, sur la branche. Idées n° 4, 5, 7 et 8 (en partie) du tableau d'autonomie du 19/12 (`weekend/idees-final.md`). Rien ne change une règle validée : l'objectif et le plan B sont **éteints par défaut**. **Go de Julien nécessaire avant la fusion.**
- Écartée : idée n° 6 (terrains des autres) : position des terrains encore « à vérifier ». Idée 8 complète (racheter à la banque) : attend le dépôt (chantier 6).

## Ce que fait le bot
1. **Contrôle avant départ (F3)** (idées 5 et 8) : avant de lancer la récolte, le bot fait la liste de ce qui manque et l'écrit au journal et dans une bulle :
   - **bloquant** (pas de départ) : aucun chariot sorti ;
   - **avertissements** (départ quand même) : **réserve de repas** pour moins de 2 h (faim actuelle + nourriture du sac, à la baisse mesurée de ~1 par minute) ; potion avant la nourriture dans le sac ; repas automatique coupé ; reprise des récoltes coupée ; faim sous 30 %.
   Les contrôles qui existent déjà (serveur, position, palier limité par la hache) ne changent pas.
2. **Objectif de la nuit** (idée 4) : deux réglages dans OPTIONS, vides par défaut : « Arrêter après N arbres » et « Arrêter à HH:MM ». Atteint → **fin propre** de la tâche (« objectif atteint : 40 arbres » / « heure de fin atteinte (07:00) »), entre deux arbres, jamais au milieu d'une coupe (un T4 commencé avant l'heure peut finir jusqu'à ~75 min après). Le nombre d'arbres compte aussi ceux d'avant un point de reprise. L'heure de fin est fixée au premier F3 (prochaine fois que HH:MM arrive, minuit compris) et **gardée dans le point de reprise** : une relance après l'heure ne la repousse pas au lendemain. Le dépôt, le rangement du chariot et la déconnexion viendront avec la banque (chantier 6).
3. **Plan B plutôt qu'arrêt** (idée 7) : interrupteur « Plan B : attendre et réessayer » (OPTIONS, **éteint par défaut**). Allumé, au lieu de s'arrêter sur « plus d'arbre à portée du chariot » ou « 3 échecs de suite », le bot contrôle d'abord la faim (repas si besoin), attend **10 min** (attente surveillée par les gardes, sans geste), vide la liste noire et les échecs, puis réessaie. **3 plans B au plus par tâche**, et **un nouveau plan B seulement si au moins un coup a été donné depuis le précédent** (jamais 30 min sans action : la déconnexion du serveur à 30 min est « à vérifier »). Compteur de plans B gardé dans le point de reprise. Repousse des arbres en 10 min : à vérifier. Jamais pour un arrêt de sécurité, la famine, le chariot plein ou F8.

## Risques et garde-fous
| Risque | Garde-fou |
|---|---|
| Plan B qui boucle | 3 au plus par tâche ; jamais sur sécurité, famine, chariot plein, F8 |
| Réessayer un arbre dangereux | La liste noire est vidée seulement après 10 min ; les gardes (attaque, sécurité) restent actives pendant l'attente |
| Objectif mal compris | Vide = pas d'objectif ; fin seulement entre deux arbres |
| Réserve de repas fausse | Avertissement seulement, jamais bloquant |

## Lots
- Lot 1 : `Preflight` (règle pure) + appel au F3.
- Lot 2 : objectif dans `HarvestOptions` (arbres, heure) + réglages.
- Lot 3 : plan B dans `HarvestWoodLoop` + interrupteur.
- Tests : chaque contrôle ; objectif en arbres et en heure (pas au milieu d'une coupe) ; plan B qui réussit au 2e essai ; plan B épuisé ; pas de plan B sur sécurité / chariot plein.

## Relecture de la fiche
- Relecture critique (sous-agent Opus, 19/12) : GO sous réserve, 4 moyens et 7 faibles pris en compte : plan B sans coup depuis le précédent = arrêt, heure de fin et plans B gardés dans le point de reprise, objectif qui compte les arbres repris, faim contrôlée avant l'attente, limites écrites.

## Relecture du code
- Relecture indépendante (sous-agent Opus, 19/12) : GO sous réserve, 2 moyens et 4 faibles corrigés : l'heure de fin du point de reprise n'est gardée que pour une relance du gardien (un F3 de Julien prend le réglage du moment) ; pas de plan B si l'attente ferait plus de 20 min sans aucun coup ; drapeau « coup depuis le plan B » sauvé, point sauvé avant l'attente ; réserve de repas comptée sur les vrais repas seulement (pas les potions ni les thés) ; bulle d'avertissement seulement si la tâche part ; objectif sauvé aussi sur Entrée, saisie incomprise signalée au journal.
- 1039 tests verts, 0 avertissement. **Pas encore essayé en jeu.**

## Relecture globale (19/12)
- Corrigé : pas de plan B si l'heure de fin tombe pendant l'attente ou si l'objectif est atteint.
- Noté : le moment du dernier coup n'est pas repris du point de reprise (sans danger : une relance remet aussi à zéro la déconnexion du serveur). Avec la limite de 2 h par session (D-116), « Arrêter à 07:00 » ne fait pas tenir le bot toute la nuit.

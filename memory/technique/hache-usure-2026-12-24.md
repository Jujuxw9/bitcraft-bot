# Hache avant la nuit (24/12/2026)

But : avertir au F3 et dans l'onglet Nuit si la hache peut casser avant 8 h. Avertissement seulement : jamais d'annulation, ni de changement ou de réparation d'outil.

## Ce qui est prouvé (code serveur, `references/BitCraftPublic`)
- Ceinture = inventaire d'indice 1 du personnage ; poche d'un outil = type d'outil − 1 (hache : poche 0) (`tool.rs`, `get_slot_from_tool_type_id`).
- Pile = `[item_id, quantité, type, durabilité]`, durabilité = `Option<i32>` (`game_util.rs`).
- Chaque coup de récolte ôte `extraction_recipe_desc.tool_durability_lost` à la hache, seulement si sa durabilité existe ; coup bonus de métier : rien (`extract.rs`, `reduce_tool_durability`). À 0 : l'outil disparaît ou devient `convert_to_on_durability_zero`.
- Objet créé sans durabilité si `item_desc.durability ≤ 0` (`item_stack.rs`).

## Données du jeu 1.1 (BitCraft_GameData, branche cereal/cs, lues le 24/12)
- 816 recettes d'extraction : `tool_durability_lost` = 0 partout. 8 743 objets : `durability` = 0 partout.
- Donc aujourd'hui une hache ne s'use pas. La « hache cassée » du simulateur (tests corsés, coupe dur 74018) est inventée.

## Code
- `Engine/AxeWear.cs` (règle pure), `MainWindow.Axe.cs`, ligne « Hache » de la carte AVANT DE LANCER, avertissement dans `Preflight` (pas aux relances).
- États : ceinture pas lue ; pas de hache (avertit) ; sans usure (ne casse pas) ; usure lue mais vitesse pas prouvée (affiche) ; tient 8 h ; peut casser (avertit). 8 h de coups SANS ARRÊT = borne haute.

## À voir en jeu
- La ligne « Hache » de l'onglet Nuit avec le bot connecté (attendu : « sans usure »).
- Si une usure apparaît un jour : vérifier qu'elle baisse au fil des coups.

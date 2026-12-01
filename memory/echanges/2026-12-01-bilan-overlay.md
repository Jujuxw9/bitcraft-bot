# Bilan du chantier overlay — 1er décembre 2026 (v0.4.42)

Julien, voici ce qui a été fait pendant ta journée. Rien n'a été essayé dans le jeu : le bot et le jeu n'ont pas été lancés. L'essai, c'est toi ce soir.

## Ce qui a changé à l'écran
- **Menu** : un panneau vertical à gauche de l'écran, centré en hauteur. Il ne couvre ni la barre d'action ni la mini-carte.
- **6 pages** : Tâches, État, Inventaire, Réglages, Journal, Système.
- **Ligne choisie** : surlignée en or. Un fil d'Ariane en haut (« Menu › Tâches »). Une barre des touches en bas du panneau.
- **Pastille d'état** (en bas, plus grande) : trois voyants (serveur, écran, repas), une ligne « ce que fait le bot », une barre de santé de l'arbre, le nombre d'arbres coupés.
- **Bulles** : elles apparaissent en haut au centre et s'effacent seules après 4 secondes (3 au plus). Elles annoncent : fin de tâche, premier coup réussi, alerte, pause, arrêt.
- **Style** : fond bleu nuit, or pour les titres, texte crème, coins arrondis, ombre douce, fondu à l'ouverture.
- **Onglet OPTIONS** du bot : un bloc « Overlay du jeu » (taille, position, opacité).

## Les touches (quand le jeu est la fenêtre active)
- **F1** : afficher ou masquer le menu.
- **F2** : monter dans la liste (précédent).
- **F3** : valider.
- **F4** : descendre dans la liste (suivant).
- **F5** : retour.
- **F6** : changer la valeur (taille, position, opacité, palier du bois…).
- **F7** : pause ou reprise.
- **F8** : arrêt.

## L'essai à faire ce soir, pas à pas
1. Ferme le jeu et le bot s'ils sont ouverts.
2. Lance `artifacts\release\BitcraftBot-v0.4.42.exe` (le bot d'abord).
3. Lance ensuite le jeu.
4. Appuie sur F1 : le menu doit apparaître à gauche, en fondu.
5. Ouvre chaque page avec F2 / F4 et F3 : Tâches, État, Inventaire, Réglages, Journal, Système. F5 pour revenir.
6. Dans Réglages, change la taille avec F6 (S, M, L, XL). Regarde si c'est lisible. Essaie aussi la position et l'opacité.
7. Vérifie que le menu ne gêne pas la barre d'action ni la mini-carte, et que les clics passent à travers.
8. Dans Tâches, choisis « récolter du bois », palier T3 (F6 pour changer le palier), puis valide.
9. Regarde la pastille : voyants, ligne d'activité, barre de santé de l'arbre, compte des arbres.
10. Dis-moi « go » quand tu as fini (ou dis ce qui ne va pas, avec une capture si possible).

## Choix faits à ta place (modifiables)
- Taille **L** par défaut (environ 1,5 fois l'ancien).
- Panneau **à gauche** (centre ou droite possibles).
- Couleurs : bleu nuit translucide (88 %), or, crème ; vert = actif, ambre = en attente, rouge doux = alerte, gris = coupé.
- Bulles 4 secondes, 3 au plus, en haut au centre.
- Journal : les 6 derniers événements.
- Plan complet : `memory/technique/plan-overlay-2026-12-01.md`.

## Ce qui n'est pas fini ou pas vérifié
- **Aucun essai réel** : tout est testé par les tests automatiques (873 réussis), pas en jeu.
- À vérifier : les polices « Segoe UI Variable » et « Segoe Fluent Icons » sont-elles sur ton PC (sinon des polices de secours servent) ?
- À vérifier : la santé de l'arbre lue sur le serveur baisse-t-elle à chaque coup (sinon la barre reste pleine) ?
- À vérifier : le serveur ne distingue pas chariot et chèvre : une seule ligne « Chariot et monture ».
- À vérifier : fondu fluide, ombre visible, bulles sans gêne en 1920 × 1080 (écran de Julien, D-006).
- Pas de Release GitHub (la prochaine sera en 0.5.x).
- L'essai du premier coup (v0.4.41) reste à faire.

## Questions encore sans réponse
- 16 questions de la nuit (résumé du bilan ; Q-028, Q-029).
- (v0.4.18) Couleurs et relief de la carte ?
- (v0.4.17) Touches des capacités en jeu, Break the Roots en boucle ? Pêche ?
- (v0.4.16) Messages privés en direct ?
- Anciennes à trier : pause du chatbot quand Julien écrit, messages privés du chatbot, idée 8 (IA).
- Nouveau : la taille L, le panneau à gauche et les couleurs te conviennent-ils ?

# Arrêts définitifs posés par la fenêtre du bot

Relevé du 24/12 : chaque `_actions.Halt` de `src/BitcraftBot.App`. Un arrêt posé ici finit la nuit : la relance ne lève que la déconnexion par le jeu. Un test (`ScreenTourTests.AucunNouvelArretSansJustification`) échoue si un arrêt est ajouté sans mettre cette liste à jour.

**Principe** : un écran mal reconnu ou en retard n'est jamais une raison d'arrêter. `ScreenGate` refuse déjà tous les gestes tant que l'écran n'est pas « en jeu » : il suffit d'attendre.

## Gardés, justifiés
| Fichier | Cause | Pourquoi |
|---|---|---|
| xaml.cs | fermeture du bot | rien ne doit partir après |
| Engine, Cycle, Reposition (3) | geste interrompu par le moteur | passager : levé par le même geste |
| Engine | F7, F8 | Julien |
| Safety | erreur inattendue du programme | état inconnu |
| Events | mort hors cycle, déconnexion, déplacement par le serveur | la déconnexion par le jeu est relancée |
| Screen | voile lu (mort hors cycle, compte ailleurs), ou voile sans texte pendant 10 s | jamais deux connexions |
| Restart | écran pas revenu 15 s après la seule Échap | peut-être le menu du jeu ; une Échap par blocage (Julien) |
| FirstHit (2) | récolte interdite, inconnue, ou pas prouvée arrêtée | arbres plantés |
| FirstHit | M sans récolte alors qu'autre chose est visé, ou écran normal sans explication | un objet a pu être touché |
| FirstHit | M a lancé une autre action qu'une récolte | effet inconnu |
| FirstHit | M a fait monter sur un véhicule (ou lâcher le chariot hors cycle) | chariot perdu |
| Reposition | clic au sol : autre action qu'une marche | effet inconnu |
| Reposition | chariot pris ou lâché pendant un replacement | chariot perdu |
| Travel | position qui saute après « Get Up » | « Go Home » par erreur, cargo loin |
| ActionController | souris bougée pendant un geste | Julien est là |

## Corrigés le 24/12
- **Grande carte peut-être restée ouverte** : plus d'arrêt. La touche ne part que si la carte est vue ouverte ; « fermée » exige les barres du jeu visibles (`MapCloser`). Pas prouvé : la carte est refermée avant le geste suivant ou pendant l’attente d’une relance (`MapKeyOwner`, seul responsable de la touche depuis la v0.5.27), jamais si Julien a touché à quelque chose depuis.
- **Carte lente à s'ouvrir** : 4 s de regards au lieu de 1,4 s (`MapOpener`) ; barre relue trois fois.
- **Voile sans texte lu** : 10 lectures au lieu de 2 (un chargement sombre suffisait).
- **M sans récolte avec une fenêtre à l'écran** : simple échec ; la relance envoie son unique Échap après 5 min.
- **Ressource sauvage touchée à la place** : simple échec si la récolte est prouvée arrêtée, comme dans le moteur.
- **Chariot lâché par M pendant le cycle** : simple échec, le cycle le reprend avant le trajet.
- **Barres du jeu cachées depuis 5 min** pendant une relance : comptées comme écran inconnu, donc une Échap. Avant : attente de 2 h.

## À vérifier en jeu
Rien de ceci n'a été vu en jeu. Au journal : « Carte refermée … (barres du jeu visibles, 1 touche(s)) ». Boîte « oui / non » du jeu et chat resté ouvert : toujours aucune sortie seule.

## Limites connues
- Voile dont le titre n'est jamais lu, suivi de l'écran de connexion : reconnexion interdite, dans le doute (peut-être « Logged in elsewhere »). Un jeu qui plante pendant un fondu sombre peut donc coûter la nuit.
- Carte visible mais touche refusée sans fin : la relance réessaie, plus lentement (45 s par tour).
- Les méthodes de la fenêtre WPF ne sont pas exécutées par les tests ; leur logique d'écran est dans `MapSteps.cs`, `VeilWatch.cs` et `ScreenGate.cs`.

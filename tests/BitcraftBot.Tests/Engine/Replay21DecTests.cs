using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// Rejeu dans le moteur de l'essai réel du 21/12 au soir (v0.5.8, « Récolter du bois T4 », Pine Woods, forêt sombre),
// d'après le rapport d'essai et le journal de la session. Seules des valeurs sont reprises (positions en cases, noms
// d'arbres, temps, endurance) : aucun identifiant. Le moteur rejoué est celui de cette version (anti-blocage E-002 compris).
public class Replay21DecTests
{
    private static ServerPosition At(double east, double north) => new(east * 3, north * 3);

    // Le lieu de l'essai est à ~6 cases de la base (stash de Riverwood) : depuis la v0.5.12, un arbre si près n'est permis
    // que si les objets posés autour ont été lus (Planting). Les arbres rejoués sont lus « rien autour » (Clear).
    private static NearbyResource Tree(ulong id, string name, double east, double north, int health, PlantingCheck planting = PlantingCheck.Clear) =>
        new(id, WildTrees.IdOf(name), name, 4, "Tree", At(east, north), 0) { Health = health, MaxHealth = health, Planting = planting };

    private const int Trunk = 250000;
    private const double MaxStamina = 305;

    private static CartInfo CartWith(ServerPosition at, params CargoSlot[] slots) =>
        new(77, at, false, slots.Count(s => !s.IsEmpty), slots.Length, slots.Count(s => s.Quantity < s.Capacity)) { Slots = slots };

    private static CartInfo AddTrunk(CartInfo c)
    {
        var slots = c.Slots.ToList();
        var i = slots.FindIndex(s => s.IsEmpty);
        if (i < 0)
        {
            return c;
        }
        slots[i] = slots[i] with { ItemId = Trunk, Quantity = 1 };
        return CartWith(c.Position, slots.ToArray());
    }

    // Personnage et chariot attelé en N 9370, E 6804 (chariot à 0,0 case), endurance pleine (305), chariot « used »/« cases ».
    // Le 21/12, le chariot avait déjà 1 case pleine sur 2 ; ici ses cases sont vides et comptées pour finir au « chariot plein »
    // juste après les arbres rejoués (un tronc présent au départ n'est pas une cargaison apprise : la fin serait autre).
    private static EngineHarness World(int cases, int used, params NearbyResource[] trees)
    {
        var h = new EngineHarness();
        var me = At(6804, 9370);
        h.World.Snapshot = new PlayerSnapshot
        {
            Position = me, Destination = me, Health = 150, Satiation = 100, Stamina = MaxStamina, MaxStamina = MaxStamina, Resources = trees,
        };
        var slots = Enumerable.Range(0, cases).Select(i => i < used ? new CargoSlot(Trunk, 1, 1) : new CargoSlot(null, 0, 1)).ToArray();
        h.World.Cart = CartWith(me, slots);
        return h;
    }

    private static void Strike(EngineHarness h, ulong id) =>
        h.World.Update(s => s with { Action = new ActionInfo("Extract", 0, 1000, id, null), LastExtract = new ExtractInfo(id, 10) });

    private static void Fell(EngineHarness h, ulong id)
    {
        h.World.Update(s => s with { Resources = s.Resources.Where(r => r.EntityId != id).ToList(), Action = null });
        h.World.UpdateCart(AddTrunk);
    }

    // Coupe lue le 19 et le 21/12 : ~175 points toutes les 10 s, 36 coups (6 min) jusqu'à l'endurance vide (1/305).
    // Retourne l'instant (depuis maintenant) où l'endurance tombe à 1.
    private static TimeSpan CutUntilExhausted(EngineHarness h, ulong id, int health, TimeSpan from, int hits = 36)
    {
        var t = from;
        for (var i = 1; i <= hits; i++)
        {
            t += TimeSpan.FromSeconds(10);
            var hp = health - i * 175;
            var stamina = Math.Max(1, MaxStamina - i * MaxStamina / 36);
            h.Clock.At(t, () => h.World.Update(s => s with
            {
                Stamina = stamina,
                LastExtract = new ExtractInfo(id, 10),
                Resources = s.Resources.Select(r => r.EntityId == id ? r with { Health = hp } : r).ToList(),
            }));
        }
        t += TimeSpan.FromSeconds(5);
        h.Clock.At(t, () => h.World.Update(s => s with { Action = null, Stamina = 1 }));
        return t;
    }

    // Repos d'endurance lu le 21/12 (20/305 à 21:07:04, 158/305 à 21:07:18 : ~10 par seconde) : pleine en ~34 s.
    private static TimeSpan Rest(EngineHarness h, TimeSpan from)
    {
        var t = from;
        foreach (var stamina in new[] { 50.0, 100, 150, 200, 250, MaxStamina })
        {
            t += TimeSpan.FromSeconds(34.0 / 6);
            var st = stamina;
            h.Clock.At(t, () => h.World.Update(s => s with { Stamina = st }));
        }
        return t;
    }

    // 21:00:54 → 21:09:59 : coupe d'un Mature Pine Tree T4 ; endurance vide à 21:06:59 (1/305) ; la reprise automatique
    // échoue (« aucun clic retenu ») et la recherche à l'écran ne voit aucun contour vert (forêt sombre, nuit du jeu) ;
    // la v0.5.8 attend alors le filet des 3 min sans coup : « coupe bloquée » à 21:09:59 et l'arbre part en liste noire.
    // Cette version : l'endurance est pleine ~34 s après, aucune action ni coup depuis 15 s (45 s avant le 25/12) : coupe ARRÊTÉE (CutStallWatch),
    // relancée par un nouveau premier coup bien avant les 3 min, et l'arbre est abattu.
    [Fact]
    public async Task BlockedCutOf21DecIsRelaunchedBeforeTheThreeMinuteNet()
    {
        var h = World(1, 0, Tree(1, "Mature Pine Tree", 6802.4, 9370, 80000));
        var start = h.Clock.Now;
        TimeSpan? relaunchAt = null;
        h.Skills.Hit = (tree, _) =>
        {
            Strike(h, tree.EntityId);
            if (h.Skills.Hits.Count == 1)
            {
                var exhausted = CutUntilExhausted(h, tree.EntityId, 80000, TimeSpan.Zero);
                Rest(h, exhausted);
                // Reprise ratée : plus rien jusqu'à la relance du bot.
            }
            else
            {
                relaunchAt = h.Clock.Now - start;
                h.Clock.At(TimeSpan.FromSeconds(20), () => Fell(h, tree.EntityId));
            }
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };

        var stop = await h.RunAsync(new HarvestWoodLoop(4));

        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Contains("chariot plein", stop.Reason);
        Assert.Equal([1UL, 1UL], h.Skills.Hits.ToArray());
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.Relaunches]);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
        // Endurance vide à 6 min 05, pleine à ~6 min 39, + 15 s de grâce après un repos (25/12, avant 45 s) ; la v0.5.8 a attendu
        // jusqu'à 9 min 05.
        Assert.NotNull(relaunchAt);
        Assert.InRange(relaunchAt!.Value, TimeSpan.FromSeconds(365 + 34 + 15) - TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(365 + 34 + 45) - TimeSpan.FromSeconds(10));
        Assert.DoesNotContain(h.Log.Lines, l => l.Message.Contains("aucun coup en", StringComparison.Ordinal));
    }

    // 20:48:10 → 21:00:54 : « Mature Pine Tree » à 1,2 case, premier coup raté (faux bleu, forêt sombre), replacement à
    // 2,5 cases, second essai raté : liste noire. Voisin « Mature Pine Tree » à 0,9 case : raté, et pendant ce temps la
    // reprise automatique relance la coupe d'un « Young Pine Tree » commencée par Julien : pas de replacement (une récolte est
    // en cours), liste noire. La coupe du Young Pine Tree est suivie sans nouveau coup, avec un repos d'endurance, jusqu'à
    // sa chute (11 min 48) ; puis le bot frappe un Mature Pine Tree sorti de liste noire. Jamais « 3 échecs de suite ».
    [Fact]
    public async Task MissedFirstHitsOf21DecThenTheResumedCutIsFollowed()
    {
        // Positions du rapport : A en N 9371, E 6805 à 1,2 case ; B en N 9371, E 6802, à 0,9 case après le replacement.
        var a = Tree(1, "Mature Pine Tree", 6805, 9370.6, 80000);
        var b = Tree(2, "Mature Pine Tree", 6802, 9371, 80000);
        var c = Tree(3, "Young Pine Tree", 6804, 9370.5, 20000) with { Health = 19973 };
        var h = World(2, 0, a, b, c);
        var start = h.Clock.Now;
        TimeSpan? youngFell = null;
        TimeSpan? lastHitAt = null;
        h.Skills.Reposition = (tree, _, _) =>
        {
            // Replacement à 2,4 cases à l'ouest de l'arbre (journal : « à 2,5 cases de l'arbre »).
            var p = new ServerPosition(tree.Position.X - 2.4 * 3, tree.Position.Z);
            h.World.Update(s => s with { Position = p, Destination = p });
            return Task.FromResult(SkillResult.Ok());
        };
        h.Skills.Hit = (tree, _) =>
        {
            var n = h.Skills.Hits.Count;
            if (n <= 3)
            {
                if (tree.EntityId == 2)
                {
                    // Pendant ce coup raté, la reprise relance la coupe du Young Pine Tree (endurance revenue).
                    Strike(h, 3);
                    var exhausted = CutUntilExhausted(h, 3, 19973, TimeSpan.Zero);
                    var back = Rest(h, exhausted) + TimeSpan.FromSeconds(5);
                    h.Clock.At(back, () => Strike(h, 3));
                    // Reprise : 29 coups de plus (4 min 50), puis l'arbre tombe : ~11 min 40 en tout (11 min 48 le 21/12).
                    var fell = CutUntilExhausted(h, 3, 19973 - 36 * 175, back, hits: 29) + TimeSpan.FromSeconds(3);
                    h.Clock.At(fell, () =>
                    {
                        youngFell = h.Clock.Now - start;
                        Fell(h, 3);
                    });
                }
                return Task.FromResult(SkillResult.Failed("premier coup pas donné (aucun contour vert)", canRetry: true));
            }
            lastHitAt = h.Clock.Now - start;
            Strike(h, tree.EntityId);
            h.Clock.At(TimeSpan.FromSeconds(30), () => Fell(h, tree.EntityId));
            return Task.FromResult(SkillResult.Ok(tree.EntityId));
        };

        var stop = await h.RunAsync(new HarvestWoodLoop(4));

        Assert.True(stop.Kind == StopKind.Fin, $"{stop.Reason} ; coups {string.Join(",", h.Skills.Hits)} ; replacés {string.Join(",", h.Skills.Repositioned)}");
        Assert.Contains("chariot plein", stop.Reason);
        var hits = h.Skills.Hits.ToArray();
        // A, A après replacement, B ; jamais le Young Pine Tree (coupe déjà en cours : suivie).
        Assert.Equal([1UL, 1UL, 2UL], hits.Take(3));
        Assert.DoesNotContain(3UL, hits);
        Assert.Equal([1UL], h.Skills.Repositioned.ToArray());
        Assert.Equal(2, h.Runner.Status.Counters[HarvestWoodLoop.TreesCut]);
        Assert.Equal(1, h.Runner.Status.Counters[HarvestWoodLoop.Repositions]);
        Assert.False(h.Runner.Status.Counters.ContainsKey(HarvestWoodLoop.Relaunches));
        Assert.NotNull(youngFell);
        Assert.True(lastHitAt > youngFell, "le Mature Pine Tree est frappé après la chute du Young Pine Tree");
        Assert.Contains(h.Log.Lines, l => l.Message.Contains("déjà en cours : suivie", StringComparison.Ordinal));
    }

    // Même lieu, objets posés PAS lus (lecture du serveur absente) : à 6 cases de la base, la v0.5.13 ne devine pas et ne
    // frappe aucun arbre (Julien plante autour de la base). La v0.5.8 du 21/12 n'avait pas cette garde.
    [Fact]
    public async Task SameSpotWithoutPlacedObjectsReadIsNeverCut()
    {
        var h = World(2, 0,
            Tree(1, "Mature Pine Tree", 6805.2, 9370, 80000, PlantingCheck.Unknown),
            Tree(2, "Mature Pine Tree", 6803.1, 9370, 80000, PlantingCheck.Unknown));
        var stop = await h.RunAsync(new HarvestWoodLoop(4));
        Assert.Contains("plus d'arbre", stop.Reason);
        Assert.Empty(h.Skills.Hits);
    }
}

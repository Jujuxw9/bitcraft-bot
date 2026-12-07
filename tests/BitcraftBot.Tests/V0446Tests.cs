using System.Text.Json;
using BitcraftBot.Server.Protocol;
using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.46 (P2, D-102) : contrôle par le serveur après M (target_state, mounting_state).
public class V0446Tests
{
    private const ulong Tree = 500;
    private const ulong Cart = 900;
    private static readonly TimeSpan Late = InteractCheck.Window;

    private static Row Json(object o) => Row.Parse(JsonSerializer.Serialize(o), null);

    private static InteractVerdict Judge(ulong? before, ulong? now, bool windowOver = false, ulong? mounted = null,
        bool targetReadable = true, bool mountingReadable = true) =>
        InteractCheck.Judge(Tree, before, now, targetReadable, mounted, mountingReadable, windowOver);

    [Fact]
    public void RightTargetIsConfirmed()
    {
        Assert.Equal(InteractVerdict.Confirmed, Judge(before: null, now: Tree));
        // Même arbre qu'avant M (reprise) : confirmé aussi, la récolte décidera ensuite.
        Assert.Equal(InteractVerdict.Confirmed, Judge(before: Tree, now: Tree, windowOver: true));
    }

    [Fact]
    public void NewOtherTargetIsRefused()
    {
        Assert.Equal(InteractVerdict.OtherTarget, Judge(before: null, now: Cart));
        Assert.Equal(InteractVerdict.OtherTarget, Judge(before: 77, now: Cart));
    }

    [Fact]
    public void NoTargetWaitsForTheWindowThenGivesUp()
    {
        Assert.Equal(InteractVerdict.Pending, Judge(before: null, now: null));
        Assert.Equal(InteractVerdict.NoTarget, Judge(before: null, now: null, windowOver: true));
        // Cible d'avant inchangée (M sur le sol) : pas une nouvelle cible, donc rien visé.
        Assert.Equal(InteractVerdict.Pending, Judge(before: 77, now: 77));
        Assert.Equal(InteractVerdict.NoTarget, Judge(before: 77, now: 77, windowOver: true));
        Assert.True(Late.TotalMilliseconds is >= 300 and <= 500);
    }

    [Fact]
    public void MountedAlwaysWins()
    {
        Assert.Equal(InteractVerdict.Mounted, Judge(before: null, now: Tree, mounted: Cart));
        Assert.Equal(InteractVerdict.Mounted, Judge(before: null, now: null, mounted: Cart, targetReadable: false));
        // Table refusée : l'état « monté » est ignoré, la cible est contrôlée seule.
        Assert.Equal(InteractVerdict.Confirmed, Judge(before: null, now: Tree, mounted: Cart, mountingReadable: false));
        Assert.Contains("Maj + B", InteractCheck.Explain(InteractVerdict.Mounted, "Chêne"), StringComparison.Ordinal);
    }

    [Fact]
    public void RefusedTargetTableKeepsTheOldBehaviour()
    {
        Assert.Equal(InteractVerdict.Unchecked, Judge(before: null, now: null, windowOver: true, targetReadable: false));
        Assert.Equal(InteractVerdict.Unchecked, Judge(before: null, now: Cart, targetReadable: false));
    }

    [Fact]
    public void MountingQueryIsReadOnlyFilteredAndCanBeLeftOut()
    {
        var with = Queries.FollowPlayer("ab", 7, null);
        var query = Assert.Single(with, q => q.Contains("mounting_state", StringComparison.Ordinal));
        Assert.Equal("SELECT * FROM mounting_state WHERE entity_id = 7", query);
        Assert.Contains(with, q => q == "SELECT * FROM target_state WHERE entity_id = 7");
        Assert.DoesNotContain(Queries.FollowPlayer("ab", 7, null, withMounting: false), q => q.Contains("mounting_state", StringComparison.Ordinal));
        // Sans le sac (inventory refusé), ni la cible ni l'état « monté » ne sont demandés.
        Assert.DoesNotContain(Queries.FollowPlayer("ab", 7, null, withInventory: false), q => q.Contains("mounting_state", StringComparison.Ordinal));
    }

    [Fact]
    public void SnapshotReadsTargetAndMount()
    {
        var cache = new TableCache();
        cache.Apply(new TableChange("user_state", [Json(new { identity = "0xab", entity_id = 7, can_sign_in = true })], []));
        cache.Apply(new TableChange("target_state", [Json(new { entity_id = 7, target_entity_id = Tree })], []));
        cache.Apply(new TableChange("mounting_state", [Json(new { entity_id = 7, deployable_entity_id = Cart, deployable_slot = 0 })], []));
        var snap = SnapshotBuilder.Build(cache, "ab", _ => null);
        Assert.Equal(Tree, snap.Target);
        Assert.Equal(Cart, snap.MountedOn);

        var walking = new TableCache();
        walking.Apply(new TableChange("user_state", [Json(new { identity = "0xab", entity_id = 7, can_sign_in = true })], []));
        // Ligne d'un autre joueur : ignorée.
        walking.Apply(new TableChange("mounting_state", [Json(new { entity_id = 8, deployable_entity_id = Cart, deployable_slot = 0 })], []));
        var foot = SnapshotBuilder.Build(walking, "ab", _ => null);
        Assert.Null(foot.MountedOn);
        Assert.Null(foot.Target);
    }
}

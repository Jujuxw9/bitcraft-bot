using BitcraftBot.Input.Actions;
using BitcraftBot.Server.Aim;
using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.48 (ligne 3 du 07/12, D-104) : caméra remise par W seul (P4) et alerte d'inactivité (P7).
public class V0448Tests
{
    // Position en cases affichées (le serveur compte 3 fois plus).
    private static ServerPosition At(double east, double north) => new(east * 3, north * 3);

    [Fact]
    public void CameraResetIsWOnly()
    {
        Assert.Equal([GameKeys.W], GameKeys.CameraReset);
        Assert.DoesNotContain(GameKeys.S, GameKeys.CameraReset);
        Assert.DoesNotContain(GameKeys.Z, GameKeys.CameraReset);
        // Le jeu met 0,3 s ; le bot attend 0,5 s.
        Assert.Equal(TimeSpan.FromMilliseconds(500), GameKeys.CameraResetSettle);
    }

    [Fact]
    public void FacingFollowsTheLastMove()
    {
        var f = new FacingTracker();
        Assert.Null(f.Heading);
        f.Update(At(100, 100), null, 1_000);
        Assert.Null(f.Heading);
        // Petit écart à l'arrêt : pas de direction.
        f.Update(At(100.3, 100.2), null, 2_000);
        Assert.Null(f.Heading);
        // Marche vers l'est.
        f.Update(At(105, 100), new ActionInfo("PlayerMove", 2_500, 0, null, null), 3_000);
        Assert.Equal(90, f.Heading!.Value, 1);
        // Puis vers le nord-ouest.
        f.Update(At(103, 102), null, 4_000);
        Assert.Equal(315, f.Heading!.Value, 1);
    }

    [Fact]
    public void FacingIsLostAfterAnActionTowardATarget()
    {
        var f = new FacingTracker();
        f.Update(At(0, 0), null, 1_000);
        f.Update(At(0, -4), null, 2_000);
        Assert.Equal(180, f.Heading!.Value, 1);
        // Action plus ancienne que le déplacement : la direction reste.
        f.Update(At(0, -4), new ActionInfo("Extract", 1_500, 1_000, 5, null), 3_000);
        Assert.NotNull(f.Heading);
        // Récolte commencée après : le personnage s'est tourné vers l'arbre.
        f.Update(At(0, -4), new ActionInfo("Extract", 2_500, 1_000, 5, null), 4_000);
        Assert.Null(f.Heading);
        Assert.Contains("après le dernier déplacement", f.Why, StringComparison.Ordinal);
        f.Reset();
        Assert.Null(f.Heading);
    }

    [Fact]
    public void IdleWarnsOnceAt25Minutes()
    {
        var w = new IdleWatch();
        var t0 = new DateTime(2026, 12, 7, 5, 0, 0);
        var still = new PlayerSnapshot { Position = At(10, 10), SignedIn = true };
        Assert.False(w.Update(still, t0));
        Assert.Equal(IdleLevel.Active, w.Level(t0));
        Assert.False(w.Update(still, t0.AddMinutes(24.9)));
        Assert.True(w.Update(still, t0.AddMinutes(25)));
        Assert.Equal(IdleLevel.Warning, w.Level(t0.AddMinutes(25)));
        Assert.Equal(5, w.MinutesLeft(t0.AddMinutes(25)));
        // Une seule alerte par période d'inactivité.
        Assert.False(w.Update(still, t0.AddMinutes(27)));
        Assert.Equal(0, w.MinutesLeft(t0.AddMinutes(31)));
    }

    [Fact]
    public void GameActionsResetTheIdleCounter()
    {
        var t0 = new DateTime(2026, 12, 7, 5, 0, 0);
        var still = new PlayerSnapshot { Position = At(10, 10) };

        var moved = new IdleWatch();
        moved.Update(still, t0);
        Assert.False(moved.Update(still with { Position = At(12, 10) }, t0.AddMinutes(20)));
        Assert.False(moved.Update(still with { Position = At(12, 10) }, t0.AddMinutes(30)));
        Assert.True(moved.Update(still with { Position = At(12, 10) }, t0.AddMinutes(45)));

        var hit = new IdleWatch();
        hit.Update(still with { LastExtract = new ExtractInfo(5, 3) }, t0);
        hit.Update(still with { LastExtract = new ExtractInfo(5, 4) }, t0.AddMinutes(20));
        Assert.Equal(t0.AddMinutes(20), hit.LastActivity);

        var target = new IdleWatch();
        target.Update(still, t0);
        target.Update(still with { Target = 77 }, t0.AddMinutes(10));
        Assert.Equal(t0.AddMinutes(10), target.LastActivity);
        // Cible perdue (null) : ce n'est pas une action de Julien.
        target.Update(still, t0.AddMinutes(12));
        Assert.Equal(t0.AddMinutes(10), target.LastActivity);

        var action = new IdleWatch();
        action.Update(still with { Action = new ActionInfo("Extract", 1, 1, null, null) }, t0);
        action.Update(still with { Action = new ActionInfo("Extract", 2, 1, null, null) }, t0.AddMinutes(5));
        Assert.Equal(t0.AddMinutes(5), action.LastActivity);
    }
}

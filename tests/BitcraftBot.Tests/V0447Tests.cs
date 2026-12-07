using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.47 (vérification de la ligne 1 du 07/12, D-103) : fenêtre du contrôle après M et effets de M.
public class V0447Tests
{
    private const ulong Tree = 500;

    [Fact]
    public void WindowCoversTheMeasuredServerDelay()
    {
        // Journaux de Julien : récolte visible sur le serveur 350 à 620 ms après M.
        Assert.True(InteractCheck.Window >= TimeSpan.FromMilliseconds(1000));
        Assert.True(InteractCheck.Window <= TimeSpan.FromSeconds(2));
        // À 620 ms, sans cible nouvelle, rien n'est encore décidé.
        var over = TimeSpan.FromMilliseconds(620) >= InteractCheck.Window;
        Assert.Equal(InteractVerdict.Pending, InteractCheck.Judge(Tree, null, null, true, null, true, over));
        Assert.Contains("1.5 s", InteractCheck.Explain(InteractVerdict.NoTarget, "Chêne").Replace(',', '.'), StringComparison.Ordinal);
    }

    [Fact]
    public void NoTargetIsOnlyRetainedWithoutAnyEffect()
    {
        const long sent = 10_000;
        Assert.False(InteractCheck.InteractHadEffect(null, null, walking: false, sent));
        Assert.True(InteractCheck.InteractHadEffect("Extract", 9_000, walking: false, sent));
        Assert.True(InteractCheck.InteractHadEffect(null, null, walking: true, sent));
        // Action autre qu'une récolte lancée après M (ex. monter, poser) : la confirmation habituelle arrête le bot.
        Assert.True(InteractCheck.InteractHadEffect("Deploy", 10_200, walking: false, sent));
        // Action plus ancienne que M : pas un effet de M.
        Assert.False(InteractCheck.InteractHadEffect("Craft", 9_000, walking: false, sent));
    }
}

using BitcraftBot.Input.Actions;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.34 : touche de la grande carte du jeu = « , » à droite du N en AZERTY (Julien, 28/11).
public class V0434Tests
{
    [Fact]
    public void MapKeyIsAzertyComma()
    {
        Assert.Equal((ushort)0x32, GameKeys.MapKey);
        Assert.True(GameKeys.Allowed.ContainsKey(GameKeys.MapKey));
        Assert.False(GameKeys.IsForbidden([GameKeys.MapKey]));
        Assert.Contains("« , »", GameKeys.Name(GameKeys.MapKey));
    }
}

using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.53 (vérification de la ligne 7, D-108) : ordre des traductions des messages du jeu.
public class V0453Tests
{
    [Theory]
    [InlineData("You don't have permission to use this tool", "Pas la permission sur cette colonie")]
    [InlineData("Cannot use this tool while swimming", "Impossible en nageant")]
    [InlineData("Requires a tool", "Outil manquant ou trop faible")]
    [InlineData("Not enough stamina to use this tool", "Plus d'endurance")]
    public void MostPreciseReasonWins(string english, string french) =>
        Assert.Equal(french, PlayerEvents.TranslateMessage(english));
}

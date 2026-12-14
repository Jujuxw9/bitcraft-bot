using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.37 : zoom de la carte borné à 0,05 (le menu de l'overlay est retiré en v0.5.7, D-133).
public class V0437Tests
{
    [Fact]
    public void MapZoomStaysAboveMeasurableScale()
    {
        // Journal du 28/11 : à 0,02 case/pixel, refus « échelles différentes » ; le zoom visé ne descend plus sous 0,05.
        Assert.Equal(MapScale.MinAimCellsPerPixel, MapScale.WantedScale(3));
        Assert.False(MapScale.ScaleFits(0.020, 4));
        Assert.True(MapScale.ScaleFits(0.05, 4));
    }
}

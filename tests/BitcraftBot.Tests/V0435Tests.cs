using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.35 : mesure de la grande carte avec les lectures réelles de l'essai du 28/11.
public class V0435Tests
{
    [Fact]
    public void AcceptsJuliensUsualZoom()
    {
        // 14:09:43 : centre (8999, 6818), à droite (8999, 6990), en bas (8800, 6818), ordre (N, E).
        var (scale, refusal) = MapScale.Calibrate((8999, 6818), (8999, 6990), (8800, 6818), 960, 540, 200, 200,
            new ServerPosition(6818 * 3, 9000 * 3));
        Assert.Null(refusal);
        Assert.True(scale!.FirstIsNorth);
        Assert.InRange(scale.CellsPerPixelX, 0.85, 0.87);
    }

    [Fact]
    public void AcceptsCenterAFewCellsAway()
    {
        // 14:11:19 : centre N 8999 alors que le serveur dit N 9003 (personnage encore en marche).
        var (scale, refusal) = MapScale.Calibrate((8999, 6819), (8999, 6877), (8935, 6819), 960, 540, 200, 200,
            new ServerPosition(6819 * 3, 9003 * 3));
        Assert.Null(refusal);
        Assert.NotNull(scale);
    }

    [Fact]
    public void StillRefusesVeryZoomedOutMap()
    {
        var (scale, refusal) = MapScale.Calibrate((8999, 6818), (8999, 7218), (8599, 6818), 960, 540, 200, 200);
        Assert.Null(scale);
        Assert.Contains("molette", refusal);
    }
}

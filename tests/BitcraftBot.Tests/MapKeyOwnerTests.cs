using BitcraftBot.Perception.Screen;

namespace BitcraftBot.Tests;

// v0.5.27 : le seul responsable de la touche de la grande carte (un interrupteur). Jamais deux touches sans preuve entre elles.
public class MapKeyOwnerTests
{
    private static readonly DateTime T0 = new(2026, 12, 24, 22, 0, 0, DateTimeKind.Utc);

    private static DateTime At(double seconds) => T0.AddSeconds(seconds);

    [Fact]
    public void PasDeSecondeToucheAvantDeVoirLEffetDeLaPremiere()
    {
        var key = new MapKeyOwner();
        key.Saw(MapSight.Ouverte, At(0));
        Assert.Null(key.WhyNot(MapSight.Ouverte, MapSight.Ouverte, At(7)));
        key.Pressed(MapSight.Ouverte, At(7));
        // Jeu lent : carte encore ouverte 2, 5, 11 s après : aucune touche (v0.5.26 : une toutes les 2 s, écran extrême 75005).
        foreach (var s in new[] { 9.0, 12, 18, 27 })
        {
            Assert.NotNull(key.WhyNot(MapSight.Ouverte, MapSight.Ouverte, At(s)));
        }
        // 21 s sans effet : touche perdue, une autre permise.
        Assert.NotNull(key.WhyNot(MapSight.Ouverte, MapSight.Ouverte, At(19.5)));
        Assert.Null(key.WhyNot(MapSight.Ouverte, MapSight.Ouverte, At(28.5)));
    }

    [Fact]
    public void ImageEnRetardNePasseJamaisPourUnePreuve()
    {
        var key = new MapKeyOwner();
        key.Saw(MapSight.Ouverte, At(0));
        key.Pressed(MapSight.Ouverte, At(7));
        key.Saw(MapSight.Fermee, At(8));
        // Image d'avant la touche, lue après (écran dur 74015, 22:07:49) : la carte paraît encore ouverte. Pas de touche.
        Assert.NotNull(key.WhyNot(MapSight.Ouverte, MapSight.Ouverte, At(9)));
        // Et pas d'ouverture tout de suite non plus sur une image « fermée » suivie d'une « ouverte ».
        Assert.NotNull(key.WhyNot(MapSight.Fermee, MapSight.Fermee, At(10)));
        Assert.Null(key.WhyNot(MapSight.Fermee, MapSight.Fermee, At(16)));
    }

    // Dur sans ennemis 74015 : touche d'ouverture vue en retard, après l'abandon du tronçon ; la carte n'était plus surveillée.
    [Fact]
    public void CarteOuverteEnRetardRefermeeParLeBot()
    {
        var key = new MapKeyOwner();
        key.Saw(MapSight.Fermee, At(0));
        key.Pressed(MapSight.Fermee, At(10));
        key.Saw(MapSight.Fermee, At(14));
        // Nouvel essai d'ouverture refusé : la première touche peut encore agir.
        Assert.NotNull(key.WhyNot(MapSight.Fermee, MapSight.Fermee, At(15)));
        key.Saw(MapSight.Ouverte, At(15.5));
        Assert.True(key.BotOpened);
        Assert.True(key.ShouldCloseStray(At(22), DateTime.MinValue, MapSight.Ouverte, inUse: false));
        // Pas deux tours en moins de 10 s.
        Assert.False(key.ShouldCloseStray(At(23), DateTime.MinValue, MapSight.Ouverte, inUse: false));
    }

    [Fact]
    public void JamaisLaCarteDeJulien()
    {
        var key = new MapKeyOwner();
        key.Pressed(MapSight.Fermee, At(0));
        key.Saw(MapSight.Ouverte, At(1));
        Assert.False(key.ShouldCloseStray(At(20), At(5), MapSight.Ouverte, inUse: false));
        // Carte refermée pour de bon, puis ouverte sans touche du bot : pas la sienne.
        var other = new MapKeyOwner();
        other.Pressed(MapSight.Ouverte, At(0));
        other.Saw(MapSight.Fermee, At(1));
        other.Saw(MapSight.Fermee, At(30));
        other.Saw(MapSight.Ouverte, At(60));
        Assert.False(other.BotOpened);
        Assert.False(other.ShouldCloseStray(At(70), DateTime.MinValue, MapSight.Ouverte, inUse: false));
        // Le bot s'en sert (trajet en cours) : il ne la referme pas.
        Assert.False(key.ShouldCloseStray(At(20), DateTime.MinValue, MapSight.Ouverte, inUse: true));
    }

    [Fact]
    public void UneSeuleToucheALAveugle()
    {
        var key = new MapKeyOwner();
        key.Saw(MapSight.Ouverte, At(0));
        Assert.Null(key.WhyNotBlind(At(5)));
        key.Pressed(MapSight.Ouverte, At(5), blind: true);
        // Écran toujours « sans barres » (aucune vue claire) : jamais de seconde touche à l'aveugle, même longtemps après.
        Assert.NotNull(key.WhyNotBlind(At(16)));
        Assert.NotNull(key.WhyNotBlind(At(120)));
        // Carte vue fermée en dernier : pas d'aveugle.
        var closed = new MapKeyOwner();
        closed.Saw(MapSight.Fermee, At(0));
        Assert.NotNull(closed.WhyNotBlind(At(10)));
    }
}

using System.Text.Json;
using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// 24/12 : hache avant la nuit. Usure lue dans la ceinture (4e champ de la pile), avertissement au F3, jamais bloquant.
public class AxeWearTests
{
    private const int Axe = 1300001;

    private static IReadOnlyList<PocketInfo> Belt(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return Inventories.ParsePocketDetails(doc.RootElement.Clone());
    }

    private static IReadOnlyList<PocketInfo> BeltWith(int? durability) =>
        [new PocketInfo(1, new ItemStackInfo(Axe, 1, false, durability)), new PocketInfo(1, null)];

    [Fact]
    public void Usure_lue_dans_les_formes_du_serveur()
    {
        var some = Belt("""[[1, {"some": [1300001, 1, {"Item": []}, {"some": 432}]}, false]]""");
        Assert.Equal(432, some[0].Contents!.Durability);
        var none = Belt("""[[1, {"some": [1300001, 1, {"Item": []}, {"none": []}]}, false]]""");
        Assert.Null(none[0].Contents!.Durability);
        var array = Belt("""[[1, [0, [1300001, 1, [0, []], [0, 77]]], false]]""");
        Assert.Equal(77, array[0].Contents!.Durability);
        var arrayNone = Belt("""[[1, [0, [1300001, 1, [0, []], [1, []]]], false]]""");
        Assert.Null(arrayNone[0].Contents!.Durability);
        var obj = Belt("""[{"volume": 1, "contents": {"some": {"item_id": 1300001, "quantity": 1, "item_type": "Item", "durability": {"some": 9}}}, "locked": false}]""");
        Assert.Equal(9, obj[0].Contents!.Durability);
    }

    [Fact]
    public void Ceinture_pas_lue_inconnue_sans_avertir()
    {
        var r = AxeWear.Check(null);
        Assert.Equal(AxeWearState.Unknown, r.State);
        Assert.False(r.Warn);
    }

    [Fact]
    public void Pas_de_hache_avertit()
    {
        var r = AxeWear.Check([new PocketInfo(1, null), new PocketInfo(1, new ItemStackInfo(42, 1, false))]);
        Assert.Equal(AxeWearState.NoAxe, r.State);
        Assert.True(r.Warn);
    }

    [Fact]
    public void Hache_sans_usure_ne_casse_pas()
    {
        var r = AxeWear.Check(BeltWith(null), _ => "Pyrelite Axe", wearPerHit: 5, secondsPerHit: 2);
        Assert.Equal(AxeWearState.NoWear, r.State);
        Assert.False(r.Warn);
        Assert.Contains("Pyrelite Axe", r.Text);
    }

    [Fact]
    public void Usure_sans_vitesse_prouvee_affiche_sans_avertir()
    {
        var r = AxeWear.Check(BeltWith(300), wearPerHit: 0, secondsPerHit: 2);
        Assert.Equal(AxeWearState.WearNoSpeed, r.State);
        Assert.False(r.Warn);
        Assert.Contains("usure 300", r.Text);
    }

    [Fact]
    public void Usure_courte_avertit_avec_les_chiffres()
    {
        // 8 h à 2 s le coup = 14 400 coups au plus ; 1 000 d'usure à 1 par coup = 1 000 coups.
        var r = AxeWear.Check(BeltWith(1000), maxDurability: new Dictionary<int, int> { [Axe] = 5000 }, wearPerHit: 1, secondsPerHit: 2);
        Assert.Equal(AxeWearState.Risk, r.State);
        Assert.True(r.Warn);
        Assert.Equal(1000, r.HitsLeft);
        Assert.Equal(14400, r.HitsIn8h);
        Assert.Contains("1000 / 5000", r.Text);
    }

    [Fact]
    public void Usure_large_tient_la_nuit()
    {
        var r = AxeWear.Check(BeltWith(20000), wearPerHit: 1, secondsPerHit: 2);
        Assert.Equal(AxeWearState.Enough, r.State);
        Assert.False(r.Warn);
    }

    [Fact]
    public void Preflight_avertit_sans_bloquer_et_pas_aux_relances()
    {
        var risk = AxeWear.Check(BeltWith(10), wearPerHit: 1, secondsPerHit: 2);
        var input = new PreflightInput(true, 100, 100, 500, false, true, true, Axe: risk);
        var first = Preflight.Check(input);
        Assert.True(first.CanStart);
        Assert.Contains(first.Warnings, w => w.Contains("peut casser avant 8 h"));
        var relaunch = Preflight.Check(input with { Relaunch = true });
        Assert.DoesNotContain(relaunch.Warnings, w => w.Contains("hache"));
    }
}

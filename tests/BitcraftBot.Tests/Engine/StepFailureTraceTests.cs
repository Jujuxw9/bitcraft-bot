using BitcraftBot.Engine;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// 25/12 : une étape ratée laisse l'état lu au journal (et une image côté application), pour comprendre l'échec sans refaire l'essai.
public class StepFailureTraceTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 26, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public void La_ligne_dit_position_marche_monture_endurance_ecran_fenetres_et_vehicules()
    {
        var s = new PlayerSnapshot
        {
            Position = new ServerPosition(300, 600), Destination = new ServerPosition(309, 600), MountedOn = 77,
            Stamina = 12, MaxStamina = 100, Health = 80, MaxHealth = 100,
        };
        var line = StepFailureTrace.Line("Aller à Riverwood", s, "chariot sorti, tiré", "EnJeu (repères du HUD)", TimeSpan.FromSeconds(10), ["carte du monde"]);
        Assert.StartsWith("État à l'échec de « Aller à Riverwood » : position N 200, E 100", line);
        Assert.Contains("en marche vers N 200, E 103 (3,0 cases)", line);
        Assert.Contains("monté sur le véhicule n° 77", line);
        Assert.Contains("endurance 12/100", line);
        Assert.Contains("santé 80/100", line);
        Assert.Contains("écran : EnJeu (repères du HUD) (lu il y a 10 s)", line);
        Assert.Contains("fenêtre(s) : carte du monde", line);
        Assert.Contains("véhicules : chariot sorti, tiré", line);
    }

    [Fact]
    public void Rien_de_lu_est_dit_tel_quel()
    {
        var line = StepFailureTrace.Line("Contrôles", null, null, null, null, []);
        Assert.Equal("État à l'échec de « Contrôles » : position pas lue ; écran pas lu ; aucune fenêtre du jeu.", line);
    }

    [Fact]
    public void Une_image_au_plus_toutes_les_30_s()
    {
        Assert.True(StepFailureTrace.ImageDue(null, T0));
        Assert.False(StepFailureTrace.ImageDue(T0, T0.AddSeconds(29)));
        Assert.True(StepFailureTrace.ImageDue(T0, T0.AddSeconds(30)));
    }

    [Fact]
    public async Task Le_moteur_previent_a_chaque_etape_ratee_et_une_erreur_de_l_abonne_ne_l_arrete_pas()
    {
        var h = new EngineHarness();
        h.World.Snapshot = new PlayerSnapshot { Position = new ServerPosition(300, 300), Health = 100 };
        var seen = new List<(string Step, string Reason)>();
        h.Runner.StepFailed += (step, reason) => seen.Add((step, reason));
        h.Runner.StepFailed += (_, _) => throw new InvalidOperationException("abonné cassé");
        var stop = await h.RunAsync(new ScriptTask("t", ctx =>
        {
            ctx.BeginStep("Prendre le chariot");
            ctx.FailStep("chariot pas pris");
            ctx.BeginStep("Contrôles");
            ctx.EndStep("ok");
            return Task.FromResult(TaskEnd.Finished("fin"));
        }));
        Assert.Equal(StopKind.Fin, stop.Kind);
        Assert.Equal([("Prendre le chariot", "chariot pas pris")], seen);
    }
}

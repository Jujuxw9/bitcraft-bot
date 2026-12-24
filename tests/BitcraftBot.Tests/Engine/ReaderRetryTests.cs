using System.Reflection;
using BitcraftBot.Core.Logging;
using BitcraftBot.Server;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests.EngineTests;

// 22/12 : après un refus de l'abonnement, le nouvel essai complet (1 min plus tard) redemande aussi les ennemis et les objets
// posés. Avant, ils restaient perdus : plus d'ennemis vus, plus aucune coupe à 60 cases du stash, et le journal disait l'inverse.
public class ReaderRetryTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly Area Near = new(20000, 20100, 27000, 27100);

    private sealed class Bench
    {
        public DateTimeOffset Now = T0;

        public ServerReader Reader { get; }

        public Bench()
        {
            Reader = new ServerReader(new SessionLog(Directory.CreateTempSubdirectory("bitcraft-refus").FullName, "test"), _ => null, () => Now);
            Set("_identity", "ab");
            typeof(ServerReader).GetProperty("_entityId", Flags)!.SetValue(Reader, 7UL);
            typeof(ServerReader).GetProperty("_area", Flags)!.SetValue(Reader, Near);
        }

        private const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Instance;

        private void Set(string field, object value) => typeof(ServerReader).GetField(field, Flags)!.SetValue(Reader, value);

        private bool Asks(string table) => Reader.FollowQueries(7, Near).Any(q => q.Contains(table));

        public (bool Enemies, bool Placed, bool Climate) Asked =>
            (Asks("enemy_state"), Asks("placeable_state"), ClimateDamage.Query(7) is var c && Reader.FollowQueries(7, Near).Contains(c));

        // Dernier abonnement envoyé (sans liaison, l'essai n'envoie rien).
        public void Sent(uint id) => Set("_requestId", id);

        public void Refuse(int times)
        {
            for (var i = 0; i < times; i++)
            {
                Reader.OnSubscriptionRefused("essai");
            }
        }
    }

    [Fact]
    public void RetryAsksAgainForEnemiesAndPlacedObjects()
    {
        var b = new Bench();
        Assert.Equal((true, true, true), b.Asked);
        b.Refuse(3);
        Assert.Equal((false, false, false), b.Asked);
        b.Reader.MaybeRetryRefused();
        Assert.Equal((false, false, false), b.Asked);
        b.Now += ServerReader.RefusedRetryDelay;
        b.Reader.MaybeRetryRefused();
        // Le climat seul n'est pas redemandé (inconnu du serveur, il ferait échouer l'essai).
        Assert.Equal((true, true, false), b.Asked);
        b.Reader.OnRetryAccepted();
        Assert.Equal((true, true, false), b.Asked);
        Assert.Single(b.Reader.Degraded);
        Assert.False(b.Reader.PlaceablesRefused);
    }

    // Nouvel essai refusé aussi : retour exact aux parties qui marchaient, dites perdues, sans autre essai.
    [Fact]
    public void RefusedRetryGoesBackToWhatWorked()
    {
        var b = new Bench();
        b.Refuse(3);
        b.Now += ServerReader.RefusedRetryDelay;
        b.Reader.MaybeRetryRefused();
        b.Refuse(1);
        Assert.Equal((false, false, false), b.Asked);
        Assert.True(b.Reader.PlaceablesRefused);
        Assert.Equal(3, b.Reader.Degraded.Count);
        b.Now += TimeSpan.FromHours(1);
        b.Reader.MaybeRetryRefused();
        Assert.Equal((false, false, false), b.Asked);
    }

    // Seulement les objets posés perdus : les ennemis ne sont pas touchés par le retour en arrière.
    [Fact]
    public void RefusedRetryKeepsTheEnemiesThatWereRead()
    {
        var b = new Bench();
        b.Refuse(2);
        Assert.Equal((true, false, false), b.Asked);
        b.Now += ServerReader.RefusedRetryDelay;
        b.Reader.MaybeRetryRefused();
        b.Refuse(1);
        Assert.Equal((true, false, false), b.Asked);
    }

    // Réponse en retard à l'abonnement d'avant (sans objets posés) pendant le nouvel essai : rien n'est dit lu avant la bonne réponse.
    [Fact]
    public void ALateAnswerDoesNotProveTheRetry()
    {
        var b = new Bench();
        b.Refuse(3);
        b.Now += ServerReader.RefusedRetryDelay;
        b.Reader.MaybeRetryRefused();
        b.Sent(5);
        b.Reader.OnMessage(Answer(4));
        Assert.Equal(3, b.Reader.Degraded.Count);
        Assert.False(b.Reader.PlaceablesLive);
        b.Reader.OnMessage(Answer(5));
        Assert.Single(b.Reader.Degraded);
        Assert.True(b.Reader.PlaceablesLive);
        // Serveur sans numéro de réponse : comme avant.
        b.Reader.OnMessage(Answer(0));
        Assert.True(b.Reader.PlaceablesLive);
    }

    private static string Answer(int id) => """
        { "InitialSubscription": { "database_update": { "tables": [ { "table_id": 1, "table_name": "user_state", "num_rows": 1,
          "updates": [ { "deletes": [], "inserts": [ "{\"identity\":\"0xab\",\"entity_id\":7}" ] } ] } ] }, "request_id": NUM } }
        """.Replace("NUM", id.ToString());

    // Nouvelle liaison : tout est redemandé (aucun envoi : jeton d'annulation déjà posé).
    [Fact]
    public async Task ANewConnectionStartsWithEverything()
    {
        var b = new Bench();
        b.Refuse(3);
        try
        {
            await b.Reader.ConnectAsync("jeton-essai", 18, discover: false, new CancellationToken(true));
        }
        catch (OperationCanceledException)
        {
            // Voulu.
        }
        Assert.False(b.Reader.PlaceablesRefused);
        Assert.Equal((true, true, true), b.Asked);
    }

    // 24/12 : la carte de la base (onglet Nuit) est retirée la première après un refus, sans rien faire perdre d'autre.
    [Fact]
    public void BaseMapIsDroppedFirstWithoutLosingAnything()
    {
        var b = new Bench();
        b.Reader.BaseCenter = new ServerPosition(6800 * 3, 9376 * 3);
        Assert.Contains(b.Reader.FollowQueries(7, Near), q => q.Contains(BaseMap.ClaimTable));
        b.Refuse(1);
        Assert.True(b.Reader.BaseMapRefused);
        Assert.Empty(b.Reader.Degraded);
        Assert.Equal((true, true, true), b.Asked);
        Assert.DoesNotContain(b.Reader.FollowQueries(7, Near), q => q.Contains(BaseMap.ClaimTable));
        b.Refuse(1);
        Assert.Single(b.Reader.Degraded);
    }

    // Sans centre, la carte de la base n'est jamais demandée, et un refus ne la vise pas.
    [Fact]
    public void NoBaseCenterNoBaseMap()
    {
        var b = new Bench();
        Assert.DoesNotContain(b.Reader.FollowQueries(7, Near), q => q.Contains(BaseMap.ClaimTable));
        b.Refuse(1);
        Assert.False(b.Reader.BaseMapRefused);
        Assert.Single(b.Reader.Degraded);
    }
}

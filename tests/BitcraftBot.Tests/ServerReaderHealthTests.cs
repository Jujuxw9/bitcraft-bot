using BitcraftBot.Core.Logging;
using BitcraftBot.Server;
using BitcraftBot.Server.Protocol;
using BitcraftBot.Server.World;

namespace BitcraftBot.Tests;

// Santé du lecteur du serveur (sans réseau, horloge injectée) : erreurs de traitement, silence, refus d'abonnement.
public sealed class ServerReaderHealthTests : IDisposable
{
    private const string Id = "c200aaaabbbbccccddddeeeeffff00001111222233334444555566667777cc03";
    private static readonly DateTimeOffset T0 = new(2026, 12, 14, 2, 0, 0, TimeSpan.Zero);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bitcraftbot-tests", Guid.NewGuid().ToString("N"));
    private readonly SessionLog _log;
    private DateTimeOffset _now = T0;

    public ServerReaderHealthTests() => _log = new SessionLog(_root, "0.0.0");

    public void Dispose()
    {
        _log.Dispose();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private ServerReader NewReader() => new(_log, _ => null, () => _now);

    // Le journal est encore ouvert en écriture : lecture partagée.
    private string LogText()
    {
        using var stream = new FileStream(_log.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var text = new StreamReader(stream);
        return text.ReadToEnd();
    }

    private static string IdentityMessage =>
        $$"""{ "IdentityToken": { "identity": { "__identity__": "0x{{Id}}" }, "token": "x", "connection_id": { "__connection_id__": 1 } } }""";

    private static string PlayerFound =>
        H1ServerTests.Initial(H1ServerTests.Table("user_state",
            H1ServerTests.Rows($$"""{"identity":{"__identity__":"0x{{Id}}"},"entity_id":77,"can_sign_in":true}""")));

    private const string EmptyTransaction = """{ "TransactionUpdate": { "status": { "Committed": { "tables": [] } } } }""";

    private const string Refused = """{ "SubscriptionError": { "request_id": 3, "error": "trop lourd" } }""";

    [Fact]
    public void Une_erreur_de_traitement_ne_tue_pas_la_lecture_et_est_comptee()
    {
        var reader = NewReader();
        var dispatch = new MessageDispatch();
        dispatch.Failed += reader.OnReadError;
        Action<string> handler = json =>
        {
            if (json == "panne")
            {
                throw new InvalidCastException("valeur inattendue");
            }
            reader.OnMessage(json);
        };

        Assert.True(dispatch.Deliver(handler, IdentityMessage));
        reader.SetState(ReaderState.Connecte, "Lecture en direct.");
        Assert.True(dispatch.Deliver(handler, "panne"));
        Assert.Equal(1, dispatch.Errors);
        Assert.Equal(1, reader.ReadErrors);
        // Une erreur en cours : prudence, aucune action jusqu'au prochain message bien lu.
        Assert.Equal("erreur de lecture (1 de suite)", reader.Trouble);

        // La lecture continue : le message suivant est traité et la série d'erreurs est finie.
        Assert.True(dispatch.Deliver(handler, EmptyTransaction));
        Assert.Equal(0, dispatch.Consecutive);
        Assert.Null(reader.Trouble);
        // Le message en panne a planté avant le lecteur : deux messages lus.
        Assert.Equal(2, reader.MessageCount);
        var log = LogText();
        Assert.Contains("InvalidCastException : valeur inattendue", log);
        Assert.Contains("lecture continuée", log);
    }

    [Fact]
    public void Trop_d_erreurs_de_suite_arretent_la_lecture_et_Trouble_le_dit()
    {
        var reader = NewReader();
        var dispatch = new MessageDispatch();
        dispatch.Failed += reader.OnReadError;
        Action<string> handler = json => throw new FormatException("ligne illisible");
        reader.OnMessage(IdentityMessage);
        reader.SetState(ReaderState.Connecte, "Lecture en direct.");

        for (var i = 1; i < MessageDispatch.MaxConsecutiveErrors; i++)
        {
            Assert.True(dispatch.Deliver(handler, "x"));
        }
        // Seuil atteint : la boucle de réception s'arrête et prévient (Closed), comme SpacetimeConnection.
        Assert.False(dispatch.Deliver(handler, "x"));
        Assert.Equal(MessageDispatch.MaxConsecutiveErrors, reader.ReadErrors);
        reader.OnClosed($"trop d'erreurs de lecture ({MessageDispatch.MaxConsecutiveErrors} messages de suite)");

        Assert.Equal(ReaderState.Perdu, reader.State);
        Assert.StartsWith("lecteur arrêté : liaison terminée : trop d'erreurs de lecture", reader.Trouble);
    }

    [Fact]
    public void Un_abonne_qui_plante_dans_le_signalement_n_arrete_pas_la_lecture()
    {
        var dispatch = new MessageDispatch();
        dispatch.Failed += (_, _) => throw new InvalidOperationException("journal cassé");
        Assert.True(dispatch.Deliver(_ => throw new InvalidOperationException("x"), "m"));
        Assert.True(dispatch.Deliver(_ => { }, "m"));
        Assert.Equal(1, dispatch.Errors);
    }

    // Relecture du 24/12 : pas interrompu (prise du chariot) sans message de fin : « marche encore » ne dure pas toujours.
    [Fact]
    public void Un_pas_jamais_fini_ne_dit_plus_marche_apres_4_secondes()
    {
        var reader = NewReader();
        reader.OnMessage(IdentityMessage);
        reader.OnMessage(PlayerFound);
        string Row(int from, int to) => H1ServerTests.Rows($$"""{"entity_id":77,"location_x":{{from}},"location_z":0,"destination_x":{{to}},"destination_z":0,"dimension":1}""");
        string Step(string row, string old = "[]") => """{ "TransactionUpdateLight": { "update": { "tables": [ """
            + H1ServerTests.Table("mobile_entity_state", row, old)
            + " ] } } }";
        reader.OnMessage(Step(Row(1000, 5000)));
        Assert.True(reader.Snapshot().Walking);
        _now = _now.AddSeconds(3.9);
        Assert.True(reader.Snapshot().Walking);
        _now = _now.AddSeconds(0.2);
        Assert.False(reader.Snapshot().Walking);
        Assert.True(reader.Snapshot().MoveStale);
        // Pas suivant : de nouveau en marche, puis arrêt normal.
        reader.OnMessage(Step(Row(5000, 9000), Row(1000, 5000)));
        Assert.True(reader.Snapshot().Walking);
        reader.OnMessage(Step(Row(9000, 9000), Row(5000, 9000)));
        Assert.False(reader.Snapshot().Walking);
    }

    [Fact]
    public void Silence_au_dela_du_delai_donne_Trouble_puis_disparait_au_message_suivant()
    {
        var reader = NewReader();
        reader.OnMessage(IdentityMessage);
        reader.SetState(ReaderState.Connecte, "Lecture en direct.");
        Assert.Null(reader.Trouble);

        _now = T0.AddSeconds(30);
        Assert.Null(reader.Trouble);
        reader.CheckHealth(_now);
        Assert.DoesNotContain("serveur muet", LogText());

        _now = T0.AddSeconds(52);
        Assert.Equal("serveur muet depuis 52 s", reader.Trouble);
        Assert.True(reader.Clock.IsLateAt(_now));
        reader.CheckHealth(_now);
        reader.CheckHealth(_now.AddSeconds(5));
        var log = LogText();
        Assert.Contains("serveur muet depuis 52 s : liaison gelée ou lecture bloquée", log);
        // Une seule alerte, pas une toutes les 5 s.
        Assert.Equal(1, log.Split("liaison gelée").Length - 1);

        _now = T0.AddSeconds(60);
        reader.OnMessage(EmptyTransaction);
        Assert.Null(reader.Trouble);
        Assert.Contains("Serveur de nouveau entendu", LogText());
    }

    [Fact]
    public void Pas_de_Trouble_si_deconnecte_volontairement_mais_lecteur_perdu_bloque()
    {
        var reader = NewReader();
        Assert.Null(reader.Trouble);
        reader.OnMessage(IdentityMessage);
        reader.OnClosed("erreur réseau (connexion coupée)");
        Assert.Equal("lecteur arrêté : liaison terminée : erreur réseau (connexion coupée)", reader.Trouble);
    }

    [Fact]
    public void Refus_d_abonnement_partie_perdue_puis_un_nouvel_essai_complet_qui_la_retrouve()
    {
        var reader = NewReader();
        reader.OnMessage(IdentityMessage);
        reader.OnMessage(PlayerFound);
        // Premier refus : seuls les dégâts du froid sont retirés (table du jeu 1.1).
        reader.OnMessage(Refused);
        Assert.False(reader.DescRefused);
        reader.OnMessage(Refused);
        Assert.True(reader.DescRefused);
        Assert.Equal(2, reader.Degraded.Count);
        Assert.Contains("Nouvel essai complet dans 60 s", LogText());

        // Avant 60 s : pas de nouvel essai.
        _now = T0.AddSeconds(30);
        reader.OnMessage(EmptyTransaction);
        Assert.True(reader.DescRefused);

        // Après 60 s : la requête complète est redemandée, puis acceptée.
        _now = T0.AddSeconds(61);
        reader.OnMessage(EmptyTransaction);
        Assert.False(reader.DescRefused);
        reader.OnMessage(PlayerFound);
        // Le climat n'est pas redemandé.
        Assert.Single(reader.Degraded);
        Assert.Contains("Nouvel essai complet accepté", LogText());
    }

    [Fact]
    public void Nouvel_essai_refuse_retour_aux_parties_qui_marchaient_pour_la_session()
    {
        var reader = NewReader();
        reader.OnMessage(IdentityMessage);
        reader.OnMessage(PlayerFound);
        // Premier refus : seuls les dégâts du froid sont retirés (table du jeu 1.1).
        reader.OnMessage(Refused);
        Assert.False(reader.DescRefused);
        reader.OnMessage(Refused);
        _now = T0.AddSeconds(61);
        reader.OnMessage(EmptyTransaction);
        reader.OnMessage(Refused);
        Assert.True(reader.DescRefused);
        Assert.False(reader.EventsRefused);
        Assert.Equal(2, reader.Degraded.Count);
        Assert.Contains("abandonnées pour la session", LogText());

        // Plus jamais de nouvel essai dans cette session.
        _now = T0.AddSeconds(200);
        reader.OnMessage(EmptyTransaction);
        Assert.True(reader.DescRefused);
    }

    [Fact]
    public void Climat_seul_refuse_ne_gaspille_pas_l_unique_nouvel_essai()
    {
        var reader = NewReader();
        reader.OnMessage(IdentityMessage);
        reader.OnMessage(PlayerFound);
        reader.OnMessage(Refused);
        reader.OnMessage(PlayerFound);
        _now = T0.AddSeconds(61);
        reader.OnMessage(EmptyTransaction);
        Assert.Single(reader.Degraded);
        Assert.DoesNotContain("Nouvel essai complet", LogText());

        // Refus passager plus tard : la partie perdue est bien retrouvée.
        reader.OnMessage(Refused);
        Assert.True(reader.DescRefused);
        _now = T0.AddSeconds(130);
        reader.OnMessage(EmptyTransaction);
        reader.OnMessage(PlayerFound);
        Assert.False(reader.DescRefused);
        Assert.Single(reader.Degraded);
    }

    private static string Transaction(params string[] tables) =>
        $$"""{ "TransactionUpdate": { "status": { "Committed": { "tables": [ {{string.Join(",", tables)}} ] } } } }""";

    private static string Health(double health, double? before = null) => H1ServerTests.Table("health_state",
        H1ServerTests.Rows($$"""{"entity_id":77,"health":{{health}}}"""),
        before is { } b ? H1ServerTests.Rows($$"""{"entity_id":77,"health":{{b}}}""") : "[]");

    private static string Cold(double damage, int player = 77) => H1ServerTests.Table(BitcraftBot.Server.World.ClimateDamage.Table,
        H1ServerTests.Rows($$"""{"player_entity_id":{{player}},"damage":{{damage}}}"""));

    [Fact]
    public void Degats_du_froid_comptes_avec_la_baisse_de_vie_du_meme_message()
    {
        var reader = NewReader();
        reader.OnMessage(IdentityMessage);
        reader.OnMessage(PlayerFound);
        reader.OnMessage(Transaction(Health(100)));
        Assert.Equal((100d, 0d), (reader.Snapshot().Health ?? 0, reader.Snapshot().ClimateDamage));

        // Vie d'abord, événement ensuite : l'ordre des tables ne compte pas.
        reader.OnMessage(Transaction(Health(98, 100), Cold(2)));
        Assert.Equal((98d, 2d), (reader.Snapshot().Health ?? 0, reader.Snapshot().ClimateDamage));
        reader.OnMessage(Transaction(Cold(1), Health(97, 98)));
        Assert.Equal((97d, 3d), (reader.Snapshot().Health ?? 0, reader.Snapshot().ClimateDamage));

        // Le froid d'un autre joueur et une valeur négative ne comptent pas ; rien n'est compté deux fois.
        reader.OnMessage(Transaction(Cold(50, player: 78), Cold(-4)));
        reader.OnMessage(EmptyTransaction);
        Assert.Equal(3, reader.Snapshot().ClimateDamage);
    }
}

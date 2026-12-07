using System.Text.Json;
using BitcraftBot.Server.Protocol;
using BitcraftBot.Server.World;
using Xunit;

namespace BitcraftBot.Tests;

// v0.4.52 (P5, D-108) : raison de chaque arrêt lue sur le serveur (messages du jeu, déconnexion, mort, téléportation).
public class V0452Tests
{
    private const ulong Me = 7;
    private const string MyIdentity = "c2000000000000000000000000000000000000000000000000000000000000ab";

    private static Row Json(object o) => Row.Parse(JsonSerializer.Serialize(o), null);

    private static PlayerEvent? One(string table, object row) =>
        Assert.Single(PlayerEvents.FromChange(new TableChange(table, [Json(row)], []), Me, MyIdentity)) is var ev ? ev : null;

    [Theory]
    [InlineData("Not enough stamina!", "Plus d'endurance")]
    [InlineData("Not enough stamina.", "Plus d'endurance")]
    [InlineData("Too far", "Trop loin")]
    [InlineData("You are too far.", "Trop loin")]
    [InlineData("Too far from target inventory", "Trop loin")]
    [InlineData("Deposit already depleted.", "Ressource déjà épuisée")]
    [InlineData("Your inventory is full", "Inventaire plein")]
    [InlineData("You need a better tool", "Outil manquant ou trop faible")]
    [InlineData("Action disallowed while swimming", "Impossible en nageant")]
    [InlineData("You don't have permission to forage on this claim.", "Pas la permission sur cette colonie")]
    public void KnownMessagesAreTranslated(string english, string french) =>
        Assert.Equal(french, PlayerEvents.TranslateMessage(english));

    [Fact]
    public void UnknownMessageKeepsTheOriginalText()
    {
        Assert.Equal("Message du jeu : « Something new »", PlayerEvents.TranslateMessage("  Something new "));
        Assert.Equal("Message vide du jeu", PlayerEvents.TranslateMessage(""));
    }

    [Fact]
    public void NotificationIsShownWithoutStoppingTheBot()
    {
        var ev = One(PlayerEvents.NotificationTable, new { scheduled_id = 1, player_entity_id = Me, message = "Not enough stamina!", severity = new object[] { 1, Array.Empty<object>() } });
        Assert.NotNull(ev);
        Assert.Equal(PlayerEventKind.Notification, ev.Kind);
        Assert.Equal("Plus d'endurance", ev.French);
        Assert.Equal("ActionDenied", ev.Severity);
        Assert.False(ev.StopsBot);
    }

    [Fact]
    public void DeathAndSignOutStopTheBot()
    {
        var death = One(PlayerEvents.DeathTable, new { player_entity_id = Me });
        Assert.True(death!.StopsBot);
        Assert.Equal(PlayerEventKind.Death, death.Kind);

        var signedOut = One(PlayerEvents.SignedOutTable, new { identity = "0x" + MyIdentity, reason = new object[] { 0, Array.Empty<object>() } });
        Assert.True(signedOut!.StopsBot);
        Assert.Equal("Inactivity", signedOut.Raw);
        Assert.Contains("inactivité", signedOut.French, StringComparison.Ordinal);

        var teleport = One(PlayerEvents.TeleportTable, new { player_entity_id = Me, reason = new Dictionary<string, object[]> { ["PlayerDied"] = [] } });
        Assert.True(teleport!.StopsBot);
        Assert.Contains("mort", teleport.French, StringComparison.Ordinal);
    }

    [Fact]
    public void OtherPlayersAndOtherTablesAreIgnored()
    {
        Assert.Empty(PlayerEvents.FromChange(new TableChange(PlayerEvents.DeathTable, [Json(new { player_entity_id = 99 })], []), Me, MyIdentity));
        Assert.Empty(PlayerEvents.FromChange(new TableChange(PlayerEvents.SignedOutTable, [Json(new { identity = "0xdead", reason = 0 })], []), Me, MyIdentity));
        Assert.Empty(PlayerEvents.FromChange(new TableChange("health_state", [Json(new { entity_id = Me })], []), Me, MyIdentity));
        // Suppression de la ligne « minuterie » : pas un nouvel événement.
        Assert.Empty(PlayerEvents.FromChange(new TableChange(PlayerEvents.NotificationTable, [], [Json(new { player_entity_id = Me, message = "Too far" })]), Me, MyIdentity));
    }

    [Fact]
    public void QueriesAreReadOnlyFilteredAndCanBeLeftOut()
    {
        var with = Queries.FollowPlayer("ab", Me, null);
        Assert.Contains("SELECT * FROM player_notification_event WHERE player_entity_id = 7", with);
        Assert.Contains("SELECT * FROM player_signed_out_event WHERE identity = 0xab", with);
        Assert.Contains("SELECT * FROM player_death_event WHERE player_entity_id = 7", with);
        Assert.Contains("SELECT * FROM server_teleport_event WHERE player_entity_id = 7", with);
        Assert.All(with, q => Assert.StartsWith("SELECT", q, StringComparison.Ordinal));
        var without = Queries.FollowPlayer("ab", Me, null, withEvents: false);
        Assert.DoesNotContain(without, q => PlayerEvents.Tables.Any(t => q.Contains(t, StringComparison.Ordinal)));
    }

    [Fact]
    public void RepeatedMessagesOpenOneBubbleButStopsAlwaysPass()
    {
        var throttle = new PlayerEventThrottle();
        var t0 = new DateTime(2026, 12, 7, 9, 0, 0);
        var tired = new PlayerEvent(PlayerEventKind.Notification, "Not enough stamina!", "Plus d'endurance", false);
        Assert.True(throttle.ShouldNotify(tired, t0));
        Assert.False(throttle.ShouldNotify(tired, t0.AddSeconds(5)));
        Assert.True(throttle.ShouldNotify(tired, t0.AddSeconds(11)));
        var death = new PlayerEvent(PlayerEventKind.Death, "", "Personnage mort", true);
        Assert.True(throttle.ShouldNotify(death, t0));
        Assert.True(throttle.ShouldNotify(death, t0.AddSeconds(1)));
    }
}

using System.Reflection;
using Hawkeye.Engine.PacketProcessing.Routing;
using Hawkeye.Engine.Services.Arena;
using Hawkeye.Engine.Services.Entity;
using Hawkeye.Engine.Services.Session;
using Hawkeye.Engine.Services.Timed;
using Hawkeye.Engine.Settings;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hawkeye.Tests;

/// <summary>
/// Arena mode (v0.2.26), from the owner's recorded 1v1 (2026-11-23, won 3-0, rating 1500 to 1525, the opponent a
/// Sorcerer who used Defiance once). Real messages; names and character numbers swapped for made-up ones
/// (same lengths), so "OwnerName" is you and "Rival123" the opponent.
/// </summary>
public sealed class ArenaTests : IDisposable
{
    private const string Roster = "B90119E3BCD309010000000B00000000000000070000000201A205000000000000A20500000100000000000000000A0B0C0000001F0508526976616C3132331A000000012D000000000000001F05A20500000000000001A205000000000000000200A20500000002DC05000000000000DC0500000100000000000000000D0E0F0000001805094F776E65724E616D6522000000012D000000000000001805DC0500000000000001DC05000000000000000000DC05000000";
    private const string YouKillThem = "1625E30D0E0F00000018050A0B0C0000001F05";
    private const string Result1525 = "1928E302F505000003010D0E0F000000180503000003";
    private const string StandingsBefore = "312AE30301DC05000000000000000000000002DC05000000000000000000000003FC050000000000000907000004";
    private const string StandingsAfter = "312AE30301F505000000000000010000000102DC05000000000000000000000003FC050000000000000907000004";
    // The opponent (entity 3311) casting Defiance (Sorcerer's, 15240000); the cast says its cooldown: 51,300 ms.
    private const string TheirDefiance = "1B0238EF1900408BE8004A00EF19C05CB042EE5501E49003";
    private const int Opponent = 3311;

    private readonly string path = Path.Combine(Path.GetTempPath(), $"hawkeye-test-{Guid.NewGuid():N}.json");
    private readonly EntityTracker entities = new();
    private DateTime clock = new(2026, 11, 23, 15, 17, 59);
    private readonly ArenaTracker arena;

    public ArenaTests()
    {
        entities.SetSessionPlayerName(1, "OwnerName", 0, isUser: true);
        entities.SetSessionPlayerName(Opponent, "Rival123", 0);
        arena = new ArenaTracker(entities, null, () => clock);
    }

    public void Dispose() { if (File.Exists(path)) File.Delete(path); }

    private static byte[] Hex(string h) => Convert.FromHexString(h);

    [Fact]
    public void Messages_AreRead()
    {
        var players = ArenaParser.ParseRoster(Hex(Roster))!;
        Assert.Equal(2, players.Count);
        Assert.Equal(("Rival123", 1442, 1, 1311), (players[0].Name, players[0].Rating, players[0].Team, players[0].Server));
        Assert.Equal(("OwnerName", 1500, 2), (players[1].Name, players[1].Rating, players[1].Team));

        var kill = ArenaParser.ParseKill(Hex(YouKillThem))!.Value;
        Assert.Equal((players[1].Key, players[0].Key), (kill.Killer, kill.Victim));
        Assert.Equal(1525, ArenaParser.ParseResultRating(Hex(Result1525)));

        var after = ArenaParser.ParseStandings(Hex(StandingsAfter))!;
        Assert.Equal(3, after.Count);
        Assert.Equal(new ArenaParser.Standing(1, 1525, 1, 0), after[0]);
        Assert.Equal(new ArenaParser.Standing(3, 1532, 9, 7), after[2]);
    }

    [Fact]
    public void AMatch_ScoreDefianceAndResult()
    {
        arena.OnStandings(ArenaParser.ParseStandings(Hex(StandingsBefore))!);
        Assert.False(arena.Showing);

        arena.OnRoster(ArenaParser.ParseRoster(Hex(Roster))!);
        Assert.True(arena.Showing);                       // a match loading switches the arena view on
        var foe = Assert.Single(arena.Match!.Enemies);
        Assert.Equal(("Rival123", 1442), (foe.Name, foe.Rating));
        Assert.Equal(TimeSpan.Zero, arena.DefianceLeft(foe));   // not used yet: ready

        for (int i = 0; i < 3; i++) arena.OnKill(ArenaParser.ParseKill(Hex(YouKillThem))!.Value);
        Assert.Equal((3, 0), (arena.Match.OurKills, arena.Match.TheirKills));

        arena.OnSkillCast(Opponent, ArenaTracker.DefianceName, TimeSpan.FromMilliseconds(51_300));
        Assert.Equal(TimeSpan.FromMilliseconds(51_300), arena.DefianceLeft(foe));
        clock = clock.AddSeconds(30);
        Assert.Equal(TimeSpan.FromMilliseconds(21_300), arena.DefianceLeft(foe));
        clock = clock.AddSeconds(30);
        Assert.Equal(TimeSpan.Zero, arena.DefianceLeft(foe));   // back

        arena.OnResult(1525);
        Assert.Equal((1, 0, 25, 1525), (arena.Wins, arena.Losses, arena.RatingChange, arena.Rating));
        Assert.True(arena.Match.Won);

        arena.OnStandings(ArenaParser.ParseStandings(Hex(StandingsAfter))!);   // leaving the arena
        Assert.False(arena.Showing);                      // back to the view you had
        Assert.Equal(1, arena.Wins);                      // not counted twice
    }

    [Fact]
    public void TheDefianceCast_IsReadWithItsCooldown()
    {
        var settings = new SettingsService(path);
        var sessions = new CombatSessionManager(entities, NullLoggerFactory.Instance, settings, new TimedEventTracker(), new TimedEventTracker());
        var type = typeof(ArenaTracker).Assembly.GetType("Hawkeye.Engine.PacketProcessing.Processors.SkillCastProcessor")!;
        var cast = (IOpcodeProcessor)Activator.CreateInstance(type, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
            null, [sessions, arena], null)!;

        arena.OnRoster(ArenaParser.ParseRoster(Hex(Roster))!);
        cast.Process(new Packet { Data = Hex(TheirDefiance) });
        var foe = arena.Match!.Enemies[0];
        Assert.Equal(Opponent, foe.EntityId);
        Assert.Equal(TimeSpan.FromMilliseconds(51_300), foe.DefianceCooldown);
    }

    [Fact]
    public void InAnArenaMatch_DefianceIsTracked_WithoutPvpMode()
    {
        // Owner, 2026-11-27: "ensure defiance only works in arena". An arena match switches the view on by itself and
        // tracks the opponent's Defiance; PvP mode (needed in v0.2.36 to 0.2.41) plays no part any more.
        arena.OnRoster(ArenaParser.ParseRoster(Hex(Roster))!);
        Assert.True(arena.DefianceTracked);
        arena.OnSkillCast(Opponent, ArenaTracker.DefianceName, TimeSpan.FromSeconds(37));
        Assert.NotNull(Assert.Single(arena.Match!.Enemies).DefianceAt);
    }

    [Fact]
    public void AStrangersDefiance_IsNeverAdded()
    {
        // Until v0.2.42 anyone casting Defiance who was not on the list was added as an enemy.
        arena.OnRoster(ArenaParser.ParseRoster(Hex(Roster))!);
        entities.SetSessionPlayerName(999, "Stranger", 0);
        arena.OnSkillCast(999, ArenaTracker.DefianceName, TimeSpan.FromSeconds(28));
        Assert.Null(Assert.Single(arena.Match!.Enemies).DefianceAt);
    }

    [Fact]
    public void ABattlefield_TracksNoDefiance_AndIsNotCounted()
    {
        // Owner, 2026-11-27: "not in battlefield as I don't wanna see defiance for 12 other people". A battlefield
        // loads with the arena's roster message; it is told apart by the number of players casting skills.
        arena.OnRoster(ArenaParser.ParseRoster(Hex(Roster))!);
        arena.OnSkillCast(Opponent, ArenaTracker.DefianceName, TimeSpan.FromSeconds(37));
        for (int id = 5000; id < 5000 + ArenaTracker.BattlefieldCasters; id++) arena.OnSkillCast(id, "Some Skill", TimeSpan.FromSeconds(5));
        Assert.True(arena.Match!.IsBattlefield);
        Assert.False(arena.DefianceTracked);
        // v0.2.51 (owner, 2026-12-05: "doesn't switch to it when I am doing battlefield"): the view stays on.
        Assert.True(arena.Showing);
        Assert.Null(arena.Match.Enemies[0].DefianceAt);    // the Defiance seen before is dropped
        arena.OnSkillCast(Opponent, ArenaTracker.DefianceName, TimeSpan.FromSeconds(37));
        Assert.Null(arena.Match.Enemies[0].DefianceAt);

        arena.OnResult(1525);
        Assert.Equal((0, 0), (arena.Wins, arena.Losses));  // not an arena result
        Assert.True(arena.Match!.Over);                    // shown as over until you leave
        Assert.True(arena.Showing);

        // Leaving (the standings come with the zone change): the view it switched on goes off.
        arena.OnStandings(ArenaParser.ParseStandings(Hex(StandingsBefore))!);
        arena.OnStandings(ArenaParser.ParseStandings(Hex(StandingsBefore))!);
        Assert.False(arena.Showing);
    }

    [Fact]
    public void ABattlefield_CountsYourKillsAndDeaths()
    {
        const int Enemy = 4401, Stranger = 4402;
        entities.SetSessionPlayerName(Enemy, "FoeOne", 0);
        arena.OnRoster(ArenaParser.ParseRoster(Hex(Roster))!);
        for (int id = 5000; id <= 5000 + ArenaTracker.BattlefieldCasters; id++) arena.OnSkillCast(id, "Some Skill", TimeSpan.FromSeconds(5));

        arena.OnDeath(new Hawkeye.Engine.Services.Pvp.PvpParser.Death(Enemy, 1, "OwnerName", "", 1304));   // you kill a player
        arena.OnDeath(new Hawkeye.Engine.Services.Pvp.PvpParser.Death(Stranger, 1, "OwnerName", "", 1304)); // not a player: a mob
        arena.OnDeath(new Hawkeye.Engine.Services.Pvp.PvpParser.Death(1, Enemy, "FoeOne", "", 2303));       // you die
        arena.OnDeath(new Hawkeye.Engine.Services.Pvp.PvpParser.Death(Enemy, 77, "Someone", "", 1304));     // someone else's kill
        Assert.Equal((1, 1), (arena.Match!.YouKilled, arena.Match.YouDied));
    }

    [Fact]
    public void EnemyDefiance_RaisesTheSoundEvent()
    {
        int heard = 0;
        arena.DefianceUsed += (_, _) => heard++;
        arena.OnSkillCast(Opponent, ArenaTracker.DefianceName, TimeSpan.FromSeconds(37));   // no match: nothing
        arena.OnRoster(ArenaParser.ParseRoster(Hex(Roster))!);
        arena.OnSkillCast(Opponent, ArenaTracker.DefianceName, TimeSpan.FromSeconds(37));
        arena.OnSkillCast(Opponent, "Some Skill", TimeSpan.FromSeconds(5));
        Assert.Equal(1, heard);
    }

    [Fact]
    public void AnArenaMatch_WithItsUsualCasters_StaysAnArenaMatch()
    {
        // The owner's 1v1 matches saw up to 8 casters (you, the opponent, summons).
        arena.OnRoster(ArenaParser.ParseRoster(Hex(Roster))!);
        for (int id = 5000; id < 5008; id++) arena.OnSkillCast(id, "Some Skill", TimeSpan.FromSeconds(5));
        Assert.False(arena.Match!.IsBattlefield);
        Assert.True(arena.DefianceTracked);
    }

    [Fact]
    public void DefianceOutsideAMatch_IsIgnored()
    {
        // In the open Abyss other players cast Defiance too (seen in the same recording after the match).
        arena.OnSkillCast(Opponent, ArenaTracker.DefianceName, TimeSpan.FromSeconds(37));
        Assert.Null(arena.Match);

        arena.OnRoster(ArenaParser.ParseRoster(Hex(Roster))!);
        arena.OnResult(1525);
        arena.OnSkillCast(Opponent, ArenaTracker.DefianceName, TimeSpan.FromSeconds(37));   // match over
        Assert.Null(arena.Match!.Enemies[0].DefianceAt);
    }

    [Fact]
    public void ALoss_AndAMissedResult_AreCounted()
    {
        arena.OnStandings(ArenaParser.ParseStandings(Hex(StandingsBefore))!);
        arena.OnRoster(ArenaParser.ParseRoster(Hex(Roster))!);
        arena.OnResult(1480);                             // rating went down: a loss
        Assert.Equal((0, 1, -20), (arena.Wins, arena.Losses, arena.RatingChange));

        // Next match: the result message is missed, the standings at the zone change settle it (a win).
        var before = ArenaParser.ParseStandings(Hex(StandingsBefore))!;
        arena.OnStandings(before);
        arena.OnRoster(ArenaParser.ParseRoster(Hex(Roster))!);
        arena.OnStandings(ArenaParser.ParseStandings(Hex(StandingsAfter))!);
        Assert.Equal((1, 1), (arena.Wins, arena.Losses));
    }

    // Owner, 2026-11-23: "I just won an arena but it counts 0-5 lost". Hawkeye had restarted mid-game and did not know
    // his name, so he was put on the enemy team. You are now found by your key (0xE343 as you enter, or the result).
    [Fact]
    public void YouAreFoundByYourKey_EvenWithoutYourName()
    {
        var stranger = new EntityTracker();
        var a = new ArenaTracker(stranger, null, () => clock);   // your name not known
        var ownKey = Hex("4643E3030D0E0F000000180501000000005478" + "3D09A20100000D0E0F00000018050200000000" +
                         "54783D09A20100000D0E0F000000180503000000005478" + "3D09A2010000");
        Assert.Equal(ArenaParser.ParseRoster(Hex(Roster))![1].Key, ArenaParser.ParseOwnKey(ownKey));

        a.OnOwnKey(ArenaParser.ParseOwnKey(ownKey)!.Value);
        a.OnRoster(ArenaParser.ParseRoster(Hex(Roster))!);
        Assert.Equal("Rival123", Assert.Single(a.Match!.Enemies).Name);
        a.OnKill(ArenaParser.ParseKill(Hex(YouKillThem))!.Value);
        Assert.Equal((1, 0), (a.Match.OurKills, a.Match.TheirKills));
    }

    [Fact]
    public void WithoutTheEntryMessage_TheResultStillFindsYou()
    {
        var a = new ArenaTracker(new EntityTracker(), null, () => clock);
        a.OnRoster(ArenaParser.ParseRoster(Hex(Roster))!);
        Assert.Equal(2, a.Match!.Enemies.Count);              // not sure who you are yet
        for (int i = 0; i < 3; i++) a.OnKill(ArenaParser.ParseKill(Hex(YouKillThem))!.Value);
        a.OnResult(1525, ArenaParser.ParseResultKey(Hex(Result1525)));
        Assert.Equal("Rival123", Assert.Single(a.Match.Enemies).Name);
        Assert.Equal((3, 0, true, 1, 25), (a.Match.OurKills, a.Match.TheirKills, a.Match.Won, a.Wins, a.RatingChange));
    }

    [Theory]
    [InlineData(1304, "eu-kaisinel")]    // the owner's
    [InlineData(1305, "eu-yustiel")]     // confirmed on a real profile
    [InlineData(2311, "eu-ludra")]       // confirmed on a real profile
    [InlineData(1311, null)]             // TAH: shugo.gg's name for it is not known (eu-tahabata: page not found)
    [InlineData(2301, "eu-israphel")]
    [InlineData(2303, "eu-triniel")]
    [InlineData(2302, "eu-zikel")]       // an opponent's current server, real profile; "SIE" in the Korean list
    [InlineData(2318, "eu-baba")]        // from the pattern; the opponent above had it in the key, not after the name
    [InlineData(1316, "eu-bakarma")]     // an opponent's real profile, 2026-11-27
    [InlineData(2305, "eu-marchutan")]   // an opponent's real profile, 2026-11-27
    [InlineData(1306, "eu-ariel")]       // from the pattern (Korean id + 300)
    [InlineData(2310, null)]             // HAD: no such EU server on shugo.gg
    [InlineData(1313, null)]             // PER: no such EU server on shugo.gg
    [InlineData(1302, "eu-nezekan")]     // an opponent's real profile
    [InlineData(2304, "eu-lumiel")]      // an opponent's real profile
    [InlineData(9999, null)]
    public void ServerIds_GiveShugoLinks(int server, string? slug) =>
        Assert.Equal(slug, Hawkeye.Engine.Services.Pvp.ShugoLinks.SlugFor(server));

    // Owner, 2026-11-23: a match against a player called "X" showed no opponent: names under 2 letters were skipped.
    [Fact]
    public void AOneLetterName_IsRead()
    {
        var roster = Roster.Replace("08526976616C313233", "0158").Replace("B90119E3", "B20119E3");
        var players = ArenaParser.ParseRoster(Hex(roster))!;
        Assert.Equal(new[] { "X", "OwnerName" }, players.Select(p => p.Name));
        Assert.Equal(1442, players[0].Rating);
    }

    // Owner, 2026-11-23: "SIE is shown for a Zikel player". The server is the one after the name (the player's current
    // server), not the one in the key: an opponent had 2318 in the key and 2302 after the name; his profile says Zikel.
    [Fact]
    public void TheServer_IsTheOneAfterTheName()
    {
        var roster = Roster.Replace("1A000000012D000000000000001F05", "1A000000012D00000000000000FE08");
        var rival = ArenaParser.ParseRoster(Hex(roster))![0];
        Assert.Equal(("Rival123", 2302), (rival.Name, rival.Server));
        Assert.Equal("Zikel", Hawkeye.Engine.Services.Pvp.ShugoLinks.Code(2302));
        Assert.Equal("#1311", Hawkeye.Engine.Services.Pvp.ShugoLinks.Code(1311));
    }

    [Fact]
    public void AppServiceSetup_CanBuildIt()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton(services, typeof(Microsoft.Extensions.Logging.ILogger<>), typeof(NullLogger<>));
        Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<EntityTracker>(services);
        Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<ArenaTracker>(services);
        Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<ArenaHistory>(services);
        using var provider = Microsoft.Extensions.DependencyInjection.ServiceCollectionContainerBuilderExtensions.BuildServiceProvider(services);
        Assert.NotNull(provider.GetService(typeof(ArenaTracker)));
        Assert.NotNull(provider.GetService(typeof(ArenaHistory)));
    }

    // ---- arena history (v0.2.42; owner: "autosaves into a separate tab, so after a version update I do not lose my
    // stats of the arena") ----

    [Fact]
    public void AFinishedMatch_IsSaved_AndStillThereAfterARestart()
    {
        var history = new ArenaHistory(path);
        arena.MatchEnded += (_, m) => history.Add(ArenaRecord.From(m, "OwnerName"));
        arena.OnRoster(ArenaParser.ParseRoster(Hex(Roster))!);
        for (int i = 0; i < 3; i++) arena.OnKill(ArenaParser.ParseKill(Hex(YouKillThem))!.Value);
        arena.OnResult(1525);
        arena.OnStandings(ArenaParser.ParseStandings(Hex(StandingsBefore))!);   // no second save for the same match
        history.FlushAsync().Wait();

        var again = new ArenaHistory(path);                 // Hawkeye started again (an update)
        var r = Assert.Single(again.Records);
        Assert.Equal(("OwnerName", true, 3, 0, 1500, 1525, 25, "1v1"),
            (r.Character, r.Won, r.OurKills, r.TheirKills, r.RatingBefore, r.RatingAfter, r.RatingChange, r.Mode));
        var foe = Assert.Single(r.Opponents);
        Assert.Equal(("Rival123", 1311, 1442), (foe.Name, foe.Server, foe.Rating));

        again.Delete([r.Id]);
        again.FlushAsync().Wait();
        Assert.Empty(new ArenaHistory(path).Records);
    }

    [Fact]
    public void AMissedResult_IsSavedFromTheStandings()
    {
        var saved = new List<ArenaMatch>();
        arena.MatchEnded += (_, m) => saved.Add(m);
        arena.OnStandings(ArenaParser.ParseStandings(Hex(StandingsBefore))!);
        arena.OnRoster(ArenaParser.ParseRoster(Hex(Roster))!);
        arena.OnStandings(ArenaParser.ParseStandings(Hex(StandingsAfter))!);   // the win shows in the counts
        Assert.True(Assert.Single(saved).Won);
    }

    [Fact]
    public void ABattlefield_IsNotSaved()
    {
        var saved = new List<ArenaMatch>();
        arena.MatchEnded += (_, m) => saved.Add(m);
        arena.OnRoster(ArenaParser.ParseRoster(Hex(Roster))!);
        for (int id = 5000; id <= 5000 + ArenaTracker.BattlefieldCasters; id++) arena.OnSkillCast(id, "Some Skill", TimeSpan.FromSeconds(5));
        arena.OnResult(1525);
        Assert.Empty(saved);
    }
}

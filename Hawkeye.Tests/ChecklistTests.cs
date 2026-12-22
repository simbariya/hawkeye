using System.Text;
using Hawkeye.Engine.Services.Checklist;
using Xunit;

namespace Hawkeye.Tests;

/// <summary>The weekly checklist (Extras, v0.2.44): the game's character list, counts, resets, main, order.</summary>
public class ChecklistTests : IDisposable
{
    private readonly string path = Path.Combine(Path.GetTempPath(), $"hawkeye-checklist-{Guid.NewGuid():N}.json");
    private DateTime now = new(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);   // a Saturday

    public void Dispose() { if (File.Exists(path)) File.Delete(path); }

    private WeeklyChecklist New() => new(path) { UtcNow = () => now };

    /// <summary>
    /// A character list (0x3626) in the layout of the owner's recordings, with made-up names: per entry the key
    /// [u32 id][u16 0][u16 server][u32 0][u64 ms], appearance bytes, then [len][name][u32][01][02][level].
    /// </summary>
    private static byte[] List(params (string Name, int Server, int Level)[] chars)
    {
        var b = new List<byte> { 0xB4, 0x53, 0x26, 0x36, 0x00, 0x00, (byte)chars.Length };
        b.AddRange(new byte[40]);
        uint id = 0x032604;
        foreach (var (name, server, level) in chars)
        {
            b.AddRange(BitConverter.GetBytes(id++)); b.AddRange([0, 0]); b.AddRange(BitConverter.GetBytes((ushort)server));
            b.AddRange(new byte[4]); b.AddRange(BitConverter.GetBytes(1_790_000_000_000L));
            b.AddRange(Enumerable.Range(0, 380).Select(i => (byte)(i % 7 == 0 ? 0x64 : 0)));   // appearance
            if (name.Length > 0)
            {
                var n = Encoding.UTF8.GetBytes(name);
                b.Add((byte)n.Length); b.AddRange(n); b.AddRange(BitConverter.GetBytes(14u)); b.AddRange([0x01, 0x02, (byte)level]);
                b.AddRange(new byte[60]);
            }
        }
        return b.ToArray();
    }

    [Fact]
    public void TheCharacterList_GivesNamesServersAndLevels()
    {
        var list = CharacterListParser.Parse(List(("Alpha", 1304, 45), ("Bétà", 1304, 12), ("", 1304, 0)));
        Assert.Equal([("Alpha", 1304, 45), ("Bétà", 1304, 12)], list.Select(c => (c.Name, c.Server, c.Level)));
    }

    [Fact]
    public void Resets_AreDailyAt7Utc_AndWeeklyOnWednesday()
    {
        Assert.Equal(new DateTime(2026, 11, 28, 7, 0, 0, DateTimeKind.Utc), ChecklistResets.DailyStart(now));
        Assert.Equal(new DateTime(2026, 11, 27, 7, 0, 0, DateTimeKind.Utc), ChecklistResets.DailyStart(new DateTime(2026, 11, 28, 6, 59, 0, DateTimeKind.Utc)));
        Assert.Equal(new DateTime(2026, 11, 25, 7, 0, 0, DateTimeKind.Utc), ChecklistResets.WeeklyStart(now));
        Assert.Equal(new DateTime(2026, 12, 2, 7, 0, 0, DateTimeKind.Utc), ChecklistResets.NextWeekly(now));
    }

    [Fact]
    public void TheCorridor_ClearsAtEachSiege_Thursday_AndSaturday_9pmUkTime()
    {
        // Owner: "The corridors don't reset every wednesday - only when the siege happens, which is 9pm UK time on
        // Thursday and Saturday". November: UK time is UTC.
        Assert.Equal(new DateTime(2026, 11, 26, 21, 0, 0, DateTimeKind.Utc), ChecklistResets.SiegeStart(now));
        Assert.Equal(new DateTime(2026, 11, 28, 21, 0, 0, DateTimeKind.Utc), ChecklistResets.NextSiege(now));
        // July: UK summer time, so 21:00 UK is 20:00 UTC.
        Assert.Equal(new DateTime(2026, 7, 2, 20, 0, 0, DateTimeKind.Utc), ChecklistResets.NextSiege(new DateTime(2026, 7, 2, 12, 0, 0, DateTimeKind.Utc)));

        var c = New();
        c.AddKnown("Alpha");
        var id = c.Characters[0].Id;
        var corridor = ChecklistActivities.Find("corridor")!;
        c.Step(id, "corridor", 1);
        now = new DateTime(2026, 11, 28, 20, 59, 0, DateTimeKind.Utc);
        Assert.Equal(1, c.Value(id, corridor));
        now = new DateTime(2026, 11, 28, 21, 0, 0, DateTimeKind.Utc);   // Saturday's siege
        Assert.Equal(0, c.Value(id, corridor));
    }

    [Fact]
    public void WithNoMainStarred_TheServersFirstRowIsTheMain()
    {
        var c = New();
        c.OnCharacterList(CharacterListParser.Parse(List(("Alpha", 1304, 45), ("Bravo", 1304, 40))));
        var (a, b) = (c.Characters[0].Id, c.Characters[1].Id);
        Assert.Equal((true, false), (c.IsMain(a), c.IsMain(b)));
        c.ToggleMain(b);
        Assert.Equal((false, true), (c.IsMain(a), c.IsMain(b)));
        c.ToggleMain(b);
        c.SetHidden(a, true);                                    // a hidden first row is not the main
        Assert.True(c.IsMain(b));
    }

    [Fact]
    public void ACount_GoesUpToItsGoal_AndClearsAtTheReset()
    {
        var c = New();
        c.OnCharacterList(CharacterListParser.Parse(List(("Alpha", 1304, 45))));
        var id = c.Characters[0].Id;
        var trial = ChecklistActivities.Find("ascension")!;
        var duty = ChecklistActivities.Find("duty")!;
        for (int i = 0; i < 5; i++) c.Step(id, "ascension", 1);
        c.Step(id, "duty", 1);
        Assert.Equal(3, c.Value(id, trial));                     // 3 of 3, no further
        c.Step(id, "ascension", -1);
        Assert.Equal(2, c.Value(id, trial));

        now = new DateTime(2026, 11, 29, 7, 0, 0, DateTimeKind.Utc);   // Sunday's daily reset
        Assert.Equal(0, c.Value(id, duty));                      // daily: cleared
        Assert.Equal(2, c.Value(id, trial));                     // weekly: kept
        now = new DateTime(2026, 12, 2, 7, 0, 0, DateTimeKind.Utc);    // Wednesday
        Assert.Equal(0, c.Value(id, trial));
    }

    // History (v0.2.50). One character on a server is its main: daily = Kinah 1 + Supply 10 + Duty 5 = 16; weekly =
    // Ascension 3 + Shugo 9 + Transcendence 10 + Battlefield 3 + Daily Dungeon 14 + Supply 10 + Morph 20 + Buy 20 +
    // Collect 30 (a tick before v0.2.65) + Commands 12 + Abyss 20 + Field Bosses 5 (v0.2.71) = 156. Corridor and Nightmare are not scored.
    [Fact]
    public void History_ScoresEachDay_CarriesTheWeekForward_AndOutlivesTheReset()
    {
        var c = New();
        c.OnCharacterList(CharacterListParser.Parse(List(("Alpha", 1304, 45))));
        var id = c.Characters[0].Id;

        c.Step(id, "kinah", 1);                                  // Saturday 28th
        for (int i = 0; i < 10; i++) c.Step(id, "supply-day", 1);
        for (int i = 0; i < 3; i++) c.Step(id, "ascension", 1);
        c.Step(id, "corridor", 1);                               // not scored
        now = now.AddDays(1);                                    // Sunday
        for (int i = 0; i < 5; i++) c.Step(id, "duty", 1);
        now = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);  // Wednesday: a new week

        var weeks = c.History(4);
        Assert.Equal(2, weeks.Count);                            // nothing before the first saved day
        Assert.True(weeks[0].Current);
        Assert.Equal(new ChecklistScore(0, 16), weeks[0].Days[0].Daily);
        Assert.Equal(new ChecklistScore(0, 156), weeks[0].Weekly);

        var last = weeks[1];
        Assert.Equal(new DateTime(2026, 11, 25, 7, 0, 0, DateTimeKind.Utc), last.Start);
        Assert.Equal([false, false, false, true, true, true, true], last.Days.Select(d => d.Known));   // Wed to Fri before the first record
        Assert.Equal(new ChecklistScore(11, 16), last.Days[3].Daily);       // Saturday: 68%
        Assert.Equal(68, last.Days[3].Daily.Percent);
        Assert.Equal(new ChecklistScore(3, 156), last.Days[3].Weekly);
        Assert.Equal(new ChecklistScore(5, 16), last.Days[4].Daily);        // Sunday: only Sunday's own daily
        Assert.Equal(new ChecklistScore(3, 156), last.Days[4].Weekly);      // the week carried forward
        Assert.Equal(new ChecklistScore(0, 16), last.Days[6].Daily);        // Tuesday: nothing done
        Assert.Equal(new ChecklistScore(3, 156), last.Weekly);
        Assert.Equal("Alpha", last.Days[3].Characters.Single().Name);

        Assert.Equal(0, c.Value(id, ChecklistActivities.Find("ascension")!));  // the live count did reset
        c.FlushAsync().Wait();                                                // and the history was saved
        Assert.Equal(new ChecklistScore(11, 16), New().History(4)[1].Days[3].Daily);
    }

    [Fact]
    public void History_KeepsWhoWasShownEachDay()
    {
        var c = New();
        c.OnCharacterList(CharacterListParser.Parse(List(("Alpha", 1304, 45), ("Bravo", 1304, 40))));
        var (a, b) = (c.Characters[0].Id, c.Characters[1].Id);
        c.Step(b, "kinah", 1);                                   // Saturday: both shown
        now = now.AddDays(1);
        c.SetHidden(b, true);                                    // Sunday: Bravo hidden
        now = now.AddDays(1);                                    // Monday: no change, Sunday's list carries on

        var days = c.History(1)[0].Days;
        Assert.Equal(["Alpha", "Bravo"], days[3].Characters.Select(x => x.Name));
        Assert.Equal(new ChecklistScore(1, 1 + 10 + 1 + 10 + 5), days[3].Daily);   // Bravo's Kinah of both rows' daily (Duty on the main only)
        Assert.Equal(["Alpha"], days[4].Characters.Select(x => x.Name));
        Assert.Equal(["Alpha"], days[5].Characters.Select(x => x.Name));
        Assert.Equal(1, days[3].Characters[1].Daily.Done);
    }

    [Fact]
    public void History_StartsFromTheCountsAlreadySaved()
    {
        var id = Guid.NewGuid();
        File.WriteAllText(path, $$"""
            { "Characters": [ { "Id": "{{id}}", "Name": "Alpha", "Server": 1304 } ],
              "Marks": { "c:{{id}}:kinah": { "Value": 1, "At": "2026-11-28T10:00:00Z" },
                         "c:{{id}}:nightmare": { "Value": 6, "At": "2026-11-27T10:00:00Z" } } }
            """);
        var weeks = New().History(2);
        Assert.Single(weeks);
        Assert.Equal(new ChecklistScore(1, 16), weeks[0].Days[3].Daily);      // Saturday's Kinah
        Assert.False(weeks[0].Days[2].Known);                                // Friday's Nightmare reading is not a task
    }

    [Fact]
    public void ServerWideCounts_AreSharedOnAServer_AndTheMainMorphsTwenty()
    {
        var c = New();
        c.OnCharacterList(CharacterListParser.Parse(List(("Alpha", 1304, 45), ("Bravo", 1304, 40))));
        c.OnCharacterList(CharacterListParser.Parse(List(("Charlie", 2303, 45))));
        var (a, b, ch) = (c.Characters[0].Id, c.Characters[1].Id, c.Characters[2].Id);
        var commands = ChecklistActivities.Find("commands")!;
        c.Step(a, "commands", 1);
        c.Step(b, "commands", 1);
        Assert.Equal(2, c.Value(a, commands));
        Assert.Equal(2, c.Value(b, commands));
        Assert.Equal(0, c.Value(ch, commands));                  // another server

        var dungeon = ChecklistActivities.Find("daily-dungeon")!;  // shared: every row counts, every row shows it
        c.Step(a, "daily-dungeon", 1);
        c.Step(b, "daily-dungeon", 1);
        c.Step(b, "daily-dungeon", 1);
        Assert.Equal(3, c.Value(a, dungeon));
        Assert.Equal(3, c.Value(b, dungeon));
        Assert.Equal(0, c.Value(ch, dungeon));
        for (int i = 0; i < 20; i++) c.Step(a, "daily-dungeon", 1);
        Assert.Equal(14, c.Value(b, dungeon));                   // 14 for the whole server

        var morph = ChecklistActivities.Find("morph")!;
        for (int i = 0; i < 30; i++) c.Step(b, "morph", 1);
        Assert.Equal(4, c.Value(b, morph));                      // an alt: 4
        c.ToggleMain(a);
        for (int i = 0; i < 30; i++) c.Step(a, "morph", 1);
        Assert.Equal(20, c.Value(a, morph));                     // the main: 4 + 16
        c.ToggleMain(b);                                         // one main per server
        Assert.Equal([false, true, false], c.Characters.Select(x => x.Main));
    }

    [Fact]
    public void NightmareTickets_CountUpTwoADay_ToFourteen()
    {
        var c = New();
        c.AddKnown("Alpha");
        var id = c.Characters[0].Id;
        Assert.False(c.Nightmare(id).Known);
        for (int i = 0; i < 9; i++) c.StepNightmare(id, 1);
        Assert.Equal((9, false), (c.Nightmare(id).Count, c.Nightmare(id).Estimated));
        now = now.AddDays(1);                                    // one daily reset
        Assert.Equal((11, true), (c.Nightmare(id).Count, c.Nightmare(id).Estimated));
        now = now.AddDays(5);
        Assert.Equal(14, c.Nightmare(id).Count);                 // full: no further
        c.StepNightmare(id, -1);                                 // a run
        Assert.Equal((13, false), (c.Nightmare(id).Count, c.Nightmare(id).Estimated));
    }

    private static byte[] Fixture(string name) =>
        Convert.FromHexString(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", $"counters-{name}.hex")).Trim());

    [Theory]
    [InlineData("nightmare-2-3", 2, 3)]    // owner, 2026-11-28, Nightmare page on the sorcerer: "2(+3)/14"
    [InlineData("nightmare-5", 5, 0)]      // the main: "5/14"
    [InlineData("altb-250-345", 14, 9)]    // older fixtures (Odyle's): the layout reads on them too
    [InlineData("main-60-360", 6, 0)]
    public void NightmareTickets_AreReadFromTheCountersMessage(string fixture, int count, int extra)
    {
        Assert.Equal((count, extra), NightmareParser.Parse(Fixture(fixture)));
    }

    [Theory]
    [InlineData("0E0C610004040000000403", 4, 0)]      // the owner's main after a Nightmare run, 2026-11-28 (5 before)
    [InlineData("0E0C610008040000000203", 0, 2)]      // the 14 used up, 2 blue extra left (0 is left out, as at login)
    public void ARunsTicketUpdate_IsRead(string hex, int count, int extra)
    {
        Assert.Equal((count, extra), NightmareParser.ParseUpdate(Convert.FromHexString(hex)));
    }

    [Theory]
    [InlineData("0E0C6100040C0000000E02")]            // counter 12 changed at the same moment: not the tickets
    [InlineData("100C61000C01879303A8052803")]        // an Odyle update (cube loot): not the tickets
    public void OtherCounterUpdates_AreNotTickets(string hex)
    {
        Assert.Null(NightmareParser.ParseUpdate(Convert.FromHexString(hex)));
        Assert.Null(Hawkeye.Engine.Services.Odyle.OdyleParser.ParseUpdate(Convert.FromHexString("0E0C610004040000000403"), Hawkeye.Engine.Services.Odyle.OdyleParser.DefaultKey));
    }

    [Fact]
    public void ARun_UsesTheFourteenFirst_ThenTheBlueExtra_AndAReadingReplacesTheCount()
    {
        // Owner: "you can recharge nightmare with the extra content ticket which adds that + value in blue, but the game
        // always uses the main tickets first".
        var c = New();
        c.OnGameNightmare("Alpha", 1, 2, now);                   // read at a login: 1 (+2)
        var id = c.Characters.Single(x => x.Name == "Alpha").Id;
        Assert.Equal((1, 2, true), (c.Nightmare(id).Count, c.Nightmare(id).Extra, c.Nightmare(id).FromGame));
        c.StepNightmare(id, -1);
        Assert.Equal((0, 2), (c.Nightmare(id).Count, c.Nightmare(id).Extra));
        c.StepNightmare(id, -1);
        Assert.Equal((0, 1), (c.Nightmare(id).Count, c.Nightmare(id).Extra));
        now = now.AddDays(1);
        Assert.Equal((2, 1), (c.Nightmare(id).Count, c.Nightmare(id).Extra));   // +2 a day goes to the 14, not the extra
        c.OnGameNightmare("Alpha", 5, 0, now);                   // the next switch tells the truth
        Assert.Equal((5, 0, true, false), (c.Nightmare(id).Count, c.Nightmare(id).Extra, c.Nightmare(id).FromGame, c.Nightmare(id).Estimated));
    }

    [Fact]
    public void RowsMoveByDragging_AndEverythingIsThereAfterARestart()
    {
        var c = New();
        c.OnCharacterList(CharacterListParser.Parse(List(("Alpha", 1304, 45), ("Bravo", 1304, 40), ("Charlie", 1304, 30))));
        var ids = c.Characters.Select(x => x.Id).ToArray();
        c.Move(ids[0], ids[2]);                                  // Alpha down onto Charlie: after it
        Assert.Equal(["Bravo", "Charlie", "Alpha"], c.Characters.Select(x => x.Name));
        c.Move(ids[2], ids[1]);                                  // Charlie up onto Bravo: before it
        Assert.Equal(["Charlie", "Bravo", "Alpha"], c.Characters.Select(x => x.Name));
        c.Step(ids[1], "battlefield", 1);
        c.SetHidden(ids[0], true);
        c.FlushAsync().Wait();

        var again = New();
        Assert.Equal(["Charlie", "Bravo", "Alpha"], again.Characters.Select(x => x.Name));
        Assert.Equal(1, again.Value(ids[1], ChecklistActivities.Find("battlefield")!));
        Assert.True(again.Characters.Single(x => x.Name == "Alpha").Hidden);
    }

    [Fact]
    public void AppServiceSetup_CanBuildIt_AndItsListReader()
    {
        // Two constructors: the service setup must be able to pick one (I15). Only reads the real file, never writes.
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton(services, typeof(Microsoft.Extensions.Logging.ILogger<>), typeof(Microsoft.Extensions.Logging.Abstractions.NullLogger<>));
        Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<WeeklyChecklist>(services);
        Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<Hawkeye.Engine.PacketProcessing.Processors.CharacterListProcessor>(services);
        using var provider = Microsoft.Extensions.DependencyInjection.ServiceCollectionContainerBuilderExtensions.BuildServiceProvider(services);
        Assert.NotNull(provider.GetService(typeof(Hawkeye.Engine.PacketProcessing.Processors.CharacterListProcessor)));
    }

    [Fact]
    public void ACharacterSeenBeforeItsList_GetsItsServerFromTheList()
    {
        var c = New();
        c.AddKnown("Alpha");                                     // from Odyle: server not known
        c.AddKnown("Player_123");                                // a placeholder: never a row
        c.OnCharacterList(CharacterListParser.Parse(List(("Alpha", 1304, 45), ("Bravo", 1304, 40))));
        Assert.Equal([("Alpha", 1304), ("Bravo", 1304)], c.Characters.Select(x => (x.Name, x.Server)));
    }

    // Quest counters (v0.2.65). Real messages from the owner's 2026-12-10 recording (numbers and times only): the Collect
    // Odyle quest 234211300 at 14 (rewards claimed 0) and at 20 (1 claimed, after the 10 reward).
    private const string Collect14 = "18845601E4C7F50D0E0000005851A960A201000000";
    private const string Collect20 = "18845601E4C7F50D14000000961EAD60A201000001";
    private const string PlayTime = "188456011837B70D0F0100008407A960A201000000";   // another counter: 271, a minute apart

    private static byte[] QuestList(params (int Id, int Count, long Ms, byte Claimed)[] records)
    {
        var b = new List<byte> { 0xDC, 0xBB, 0x02, 0x83, 0x56 };
        int n = records.Length;
        do { byte x = (byte)(n & 0x7F); n >>= 7; b.Add(n > 0 ? (byte)(x | 0x80) : x); } while (n > 0);
        foreach (var r in records)
        {
            b.AddRange(BitConverter.GetBytes(r.Id)); b.AddRange(BitConverter.GetBytes(r.Count));
            b.AddRange(BitConverter.GetBytes(r.Ms)); b.Add(r.Claimed);
        }
        b.AddRange(new byte[131]);                                // the list's unread tail
        return b.ToArray();
    }

    private static long Ms(DateTime utc) => new DateTimeOffset(utc).ToUnixTimeMilliseconds();

    // Season 2 (v0.2.71): the same quest renumbered 234411300, from the owner's 2026-12-18 recording (the first two gathers).
    private const string S2Collect1 = "1884560124D5F80D01000000CD55CB86A201000000";
    private const string S2Collect2 = "1884560124D5F80D02000000646FCB86A201000000";

    [Fact]
    public void AQuestUpdate_IsRead_AndOnlyTrackedQuestsAreKept()
    {
        var q = QuestProgressParser.Parse(Convert.FromHexString(Collect14))!.Single();
        Assert.Equal((234211300, 14, 0), (q.Id, q.Count, q.Claimed));
        Assert.Equal(new DateTime(2026, 12, 10, 15, 53, 58, 872, DateTimeKind.Utc), q.AtUtc);
        Assert.Empty(QuestProgressParser.Parse(Convert.FromHexString(Collect20), ChecklistActivities.QuestTracked)!);   // the pre-Season 2 number: gone from the game
        Assert.Empty(QuestProgressParser.Parse(Convert.FromHexString(PlayTime), ChecklistActivities.QuestTracked)!);
        var s2 = QuestProgressParser.Parse(Convert.FromHexString(S2Collect1), ChecklistActivities.QuestTracked)!.Single();
        Assert.Equal((234411300, 1, 0), (s2.Id, s2.Count, s2.Claimed));
        Assert.Equal(new DateTime(2026, 12, 18, 1, 36, 42, 445, DateTimeKind.Utc), s2.AtUtc);
        Assert.Equal(2, QuestProgressParser.Parse(Convert.FromHexString(S2Collect2), ChecklistActivities.QuestTracked)!.Single().Count);
        Assert.True(ChecklistActivities.QuestTracked(ChecklistActivities.Find("collect")!.QuestId));
    }

    [Fact]
    public void TheQuestList_IsRead_AndOtherMessagesAreNot()
    {
        var list = QuestProgressParser.Parse(QuestList((230111000, 2765, Ms(now), 2), (234211300, 0, 0, 0), (234211700, 5, Ms(now), 1)))!;
        Assert.Equal([(230111000, 2765), (234211300, 0), (234211700, 5)], list.Select(x => (x.Id, x.Count)));
        Assert.Null(list[1].AtUtc);                              // never started: time 0
        Assert.Null(QuestProgressParser.Parse(Convert.FromHexString("0E0C610004040000000403")));   // a Nightmare update
        Assert.Null(QuestProgressParser.Parse(new byte[64]));
        var badTime = Convert.FromHexString(Collect14);
        badTime[19] = 0x7F;                                      // a time far past 2100: not this layout
        Assert.Null(QuestProgressParser.Parse(badTime));
    }

    [Fact]
    public void CollectOdyle_FollowsTheGame_ToThirty_AndLastWeeksCountReadsZero()
    {
        // Owner, 2026-12-10: "the quest is 14/20 but there are 3 levels /10 /20 and /30"; "ideally the tracker tracks 1 by 1".
        var c = New();
        var collect = ChecklistActivities.Find("collect")!;
        Assert.Equal(30, collect.Goal);
        Assert.Equal([10, 20, 30], collect.Milestones!);
        const int Q = ChecklistActivities.Quests.CollectOdyle;
        c.OnGameQuests("Alpha", [new(Q, 14, 1, now.AddHours(-1))]);
        var id = c.Characters.Single(x => x.Name == "Alpha").Id;
        Assert.Equal(14, c.Value(id, collect));
        Assert.Equal(10, collect.MilestoneAt(14));
        Assert.True(c.Mark(id, collect)!.FromGame);
        c.OnGameQuests("Alpha", [new(Q, 15, 1, now)]);   // one gathered
        Assert.Equal(15, c.Value(id, collect));
        c.OnGameQuests("Alpha", [new(Q, 31, 3, now)]);   // kept to the goal
        Assert.Equal(30, c.Value(id, collect));

        c.OnGameQuests("Bravo", [new(Q, 0, 0, null)]);   // never started: 0
        Assert.Equal(0, c.Value(c.Characters.Single(x => x.Name == "Bravo").Id, collect));
        c.OnGameQuests("Charlie", [new(Q, 30, 3, new DateTime(2026, 11, 24, 20, 0, 0, DateTimeKind.Utc))]);
        Assert.Equal(0, c.Value(c.Characters.Single(x => x.Name == "Charlie").Id, collect));   // last week's 30

        c.OnGameQuests("Player_12", [new(Q, 5, 0, now)]);  // a placeholder name: never a row
        Assert.DoesNotContain(c.Characters, x => x.Name == "Player_12");
        Assert.Equal(30, c.History(1)[0].Days[3].Characters.Single(x => x.Name == "Alpha").Weekly.Done);   // in today's history
    }

    [Fact]
    public void AnAscensionTrial_IsServerWide_ReadFromTheMainOnly()
    {
        // Season 2 (owner, 2026-12-18: "ascension trial became now server wide, so just need to do 3 times on the main").
        // The record as the main's 2026-12-18 login list carried it (234411200 = 1, set 12-16 10:12:30), put in a 0x5684;
        // the alts' lists carry it at 0, never set.
        var q = QuestProgressParser.Parse(Convert.FromHexString("18845601C0D4F80D010000008CD7567EA201000000"), ChecklistActivities.QuestTracked)!.Single();
        Assert.Equal((234411200, 1), (q.Id, q.Count));
        // The pre-Season 2 trial quest is gone from the game: not followed.
        Assert.Empty(QuestProgressParser.Parse(Convert.FromHexString("18845601F0C5F50D010000001D10BD60A201000000"), ChecklistActivities.QuestTracked)!);

        var trial = ChecklistActivities.Find("ascension")!;
        Assert.Equal((ChecklistScope.Server, ChecklistActivities.MainOnly, 3), (trial.Scope, trial.Group, trial.Goal));
        var c = New();
        c.OnCharacterList(CharacterListParser.Parse(List(("Alpha", 1304, 45), ("Bravo", 1304, 45))));
        var (main, alt) = (c.Characters[0].Id, c.Characters[1].Id);
        c.OnGameQuests("Alpha", [new(q.Id, 1, 0, now.AddHours(-2))]);
        Assert.Equal(1, c.Value(main, trial));
        c.OnGameQuests("Bravo", [new(q.Id, 0, 0, null)]);       // an alt's list: does not wipe the main's
        Assert.Equal(1, c.Value(main, trial));
        c.OnGameQuests("Alpha", [new(q.Id, 2, 0, now)]);
        Assert.Equal(2, c.Value(main, trial));
        Assert.Equal(2, c.Value(alt, trial));                   // one count for the server (the table shows it on the main only)
    }

    [Fact]
    public void FieldBosses_FollowTheGame_FiveAWeek()
    {
        // Owner, 2026-12-18: "5 field bosses on each character - need this for sync stones". The update as sent on the
        // main at 2026-12-17 02:25:51, about 50 s before Hawkeye saved its Kernon of the West fight: 2 of 5.
        var q = QuestProgressParser.Parse(Convert.FromHexString("1884560118D7F80D02000000A7F7D181A201000001"), ChecklistActivities.QuestTracked)!.Single();
        Assert.Equal((234411800, 2), (q.Id, q.Count));
        Assert.Equal(new DateTime(2026, 12, 17, 2, 25, 51, 15, DateTimeKind.Utc), q.AtUtc);
        var a = ChecklistActivities.Find("field-boss")!;
        Assert.Equal((ChecklistActivities.Weekly, ChecklistScope.Character, ChecklistReset.Weekly, 5), (a.Group, a.Scope, a.Reset, a.Goal));
        var c = New();
        c.OnGameQuests("Alpha", [new(q.Id, 6, 5, now)]);         // kept to the goal
        Assert.Equal(5, c.Value(c.Characters.Single().Id, a));
    }

    // The purchase limits the game sent at a login on 2026-12-18 13:47:57 (Odyle bought: 0), and as the owner "just
    // bought 4 character odyle from the shop" at 14:07:14 (limit 100339 = 4, until Wednesday 12-23 07:00 UTC).
    private const string ShopList0 = "D9018E5600000D9104000000000000801DB3A1A20100009404000000000000801DB3A1A2010000E6040000000000008075D52ABB030000EE0400000000000080590CD0A201000092870100000000008075D52ABB030000F387010000000000801DB3A1A2010000F487010000000000801DB3A1A2010000F987010000000000801DB3A1A2010000FA87010000000000801DB3A1A2010000FB8701001C000000801DB3A1A2010000FC87010000000000801DB3A1A20100000288010000000000801DB3A1A20100000388010000000000801DB3A1A2010000";
    private const string ShopBought4 = "198E56000001F387010004000000801DB3A1A2010000";

    [Fact]
    public void PurchaseLimits_AreRead_AndOtherMessagesAreNot()
    {
        var list = ShopLimitParser.Parse(Convert.FromHexString(ShopList0))!;
        Assert.Equal(13, list.Count);
        Assert.Equal((100339, 0), (list[5].Id, list[5].Count));
        Assert.Equal((100347, 28), (list[9].Id, list[9].Count));
        var bought = ShopLimitParser.Parse(Convert.FromHexString(ShopBought4))!.Single();
        Assert.Equal((100339, 4, new DateTime(2026, 12, 23, 7, 0, 0, DateTimeKind.Utc)), (bought.Id, bought.Count, bought.ResetUtc));
        Assert.Null(ShopLimitParser.Parse(Convert.FromHexString(ShopBought4)[..^1]));            // cut short
        Assert.Null(ShopLimitParser.Parse(Convert.FromHexString("18845601B4D6F80D040000006D10F57EA201000001")));   // a quest update
        Assert.Null(ShopLimitParser.Parse(new byte[64]));

        // Only the Odyle limits are followed (the character's and the account's), as read now.
        var at = new DateTime(2026, 12, 18, 14, 7, 14, DateTimeKind.Utc);
        var qs = ShopLimitParser.ToQuests(ShopLimitParser.Parse(Convert.FromHexString(ShopList0))!, at);
        Assert.Equal([(ChecklistActivities.Quests.BuyOdyle, 0, (DateTime?)at), (ChecklistActivities.Quests.AccountBuyOdyle, 0, at)],
            qs.Select(q => (q.Id, q.Count, q.AtUtc)));
        // Read after its reset has passed: 0 since then.
        var late = ShopLimitParser.ToQuests([bought], new DateTime(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc)).Single();
        Assert.Equal((0, bought.ResetUtc), (late.Count, late.AtUtc));
    }

    [Fact]
    public void BuyOdyle_FollowsTheGame_AndOnTheMain_NeverLowersTheExtraYouClicked()
    {
        // Owner, 2026-11-28: "buy 4 odyle from the shop on each alt and 16 extra that is server wide on the main".
        var buy = ChecklistActivities.Find("shop")!;
        Assert.True(ChecklistActivities.FromGame(buy));
        var c = New();
        c.OnCharacterList(CharacterListParser.Parse(List(("Alpha", 1304, 45), ("Bravo", 1304, 45))));
        var (main, alt) = (c.Characters[0].Id, c.Characters[1].Id);
        var reset = ChecklistResets.NextWeekly(now);
        QuestProgress Bought(int n) => ShopLimitParser.ToQuests([new ShopLimit(100339, n, reset)], now).Single();

        c.OnGameQuests("Bravo", [Bought(4)]);
        Assert.Equal(4, c.Value(alt, buy));
        Assert.True(c.Mark(alt, buy)!.FromGame);
        c.OnGameQuests("Bravo", [Bought(0)]);                    // the game is followed down too on an alt
        Assert.Equal(0, c.Value(alt, buy));

        c.OnGameQuests("Alpha", [Bought(4)]);
        Assert.Equal(4, c.Value(main, buy));
        c.Step(main, "shop", 16);                                // the 16 extra, clicked
        Assert.Equal(20, c.Value(main, buy));
        c.OnGameQuests("Alpha", [Bought(4)]);                    // the next login's list: the extra stays
        Assert.Equal(20, c.Value(main, buy));

        now = reset.AddHours(1);                                 // next week: all back to 0, then the game again
        Assert.Equal(0, c.Value(main, buy));
        c.OnGameQuests("Alpha", [ShopLimitParser.ToQuests([new ShopLimit(100339, 2, ChecklistResets.NextWeekly(now))], now).Single()]);
        Assert.Equal(2, c.Value(main, buy));
    }

    // The morph as the owner "just morphed 4 on sorc", 2026-12-18 14:42:35 (request) and 14:42:38 (done: recipe
    // 31070002, 4 made, 4 this week); and one of another recipe on 12-13 (2 made, 3 in the account's count, 0 in the
    // character's).
    private const string MorphAsked4 = "2F878D0000013217DA0151053217DA0104000000000000000000000000000000000000000000000000000000";
    private const string MorphDone4 = "2F8B8D0000013217DA0150053217DA0104000000040000000000000000000000000000000000000004000000";
    private const string MorphDoneOther = "2F8B8D0000010E564B0450050E564B0402000000020000000000000000000000000000000300000000000000";

    [Fact]
    public void Morphs_AreRead_FromTheGame()
    {
        Assert.Equal((31070002, 4, 0, 4), MorphParser.ParseDone(Convert.FromHexString(MorphDone4)));
        Assert.Equal((72046094, 2, 3, 0), MorphParser.ParseDone(Convert.FromHexString(MorphDoneOther)));
        Assert.Equal(4, MorphParser.DoneCount(MorphParser.ParseDone(Convert.FromHexString(MorphDone4))!.Value));
        Assert.Null(MorphParser.ParseDone(Convert.FromHexString(MorphAsked4)));                  // the request is not the result
        Assert.Null(MorphParser.ParseDone(Convert.FromHexString(ShopBought4)));
        Assert.Null(MorphParser.ParseCounts(Convert.FromHexString("0C8F8D000001000000")));       // picking a recipe: no counts

        // The morph window on a character that had morphed its 4 this week (12-18 13:08:20): 160 recipes.
        var counts = MorphParser.ParseCounts(Convert.FromHexString(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "morph-counts-4.hex")).Trim()))!;
        Assert.Equal(160, counts.Count);
        Assert.Contains((31070002, 4), counts);
        Assert.Contains((31070001, 0), counts);
        var qs = MorphParser.ToQuests(counts, now);                                              // only Odyle is followed
        Assert.Equal([(ChecklistActivities.Quests.AccountMorphOdyle, 0, (DateTime?)now), (ChecklistActivities.Quests.MorphOdyle, 4, now)],
            qs.Select(q => (q.Id, q.Count, q.AtUtc)));

        var morph = ChecklistActivities.Find("morph")!;
        Assert.True(ChecklistActivities.FromGame(morph));
        var c = New();
        c.OnGameQuests("Alpha", MorphParser.ToQuests([(31070002, 4)], now));
        Assert.Equal(4, c.Value(c.Characters.Single().Id, morph));
        Assert.True(c.Mark(c.Characters.Single().Id, morph)!.FromGame);
    }

    // The main's account-wide Odyle, 2026-12-18 (owner: "the 0/16 is the account wide"): one bought at 16:14:27 (limit
    // 100340, seconds after the main's own 4) and one morphed at 16:15:15 (recipe 31070001: 1 in the account's slot).
    private const string AccountBought1 = "198E56000001F487010001000000801DB3A1A2010000";
    private const string AccountMorphed1 = "2F8B8D0000013117DA0150053117DA0101000000010000000000000000000000000000000100000000000000";

    [Fact]
    public void TheAccountsOdyle_CountsOnTheMain_WhereverItWasDone()
    {
        var bought = ShopLimitParser.Parse(Convert.FromHexString(AccountBought1))!.Single();
        Assert.Equal((100340, 1), (bought.Id, bought.Count));
        var morphed = MorphParser.ParseDone(Convert.FromHexString(AccountMorphed1))!.Value;
        Assert.Equal((31070001, 1, 1, 0), morphed);
        Assert.Equal(1, MorphParser.DoneCount(morphed));                                         // the account's slot
        Assert.True(ChecklistActivities.AccountCounter(ChecklistActivities.Quests.AccountBuyOdyle));
        Assert.False(ChecklistActivities.AccountCounter(ChecklistActivities.Quests.BuyOdyle));

        var (buy, morph) = (ChecklistActivities.Find("shop")!, ChecklistActivities.Find("morph")!);
        var c = New();
        c.OnCharacterList(CharacterListParser.Parse(List(("Alpha", 1304, 45), ("Bravo", 1304, 45))));
        var (main, alt) = (c.Characters[0].Id, c.Characters[1].Id);
        var reset = ChecklistResets.NextWeekly(now);
        IReadOnlyList<QuestProgress> Limits(params (int Id, int N)[] l) => ShopLimitParser.ToQuests(l.Select(x => new ShopLimit(x.Id, x.N, reset)), now);

        c.OnGameQuests("Alpha", Limits((100339, 4)));
        c.OnGameQuests("Alpha", Limits((100340, 1)));
        Assert.Equal(5, c.Value(main, buy));                                                     // its own 4 and the account's 1
        Assert.Equal(0, c.Value(alt, buy));
        c.OnGameQuests("Bravo", Limits((100339, 4)));
        c.OnGameQuests("Bravo", Limits((100340, 3)));                                            // 2 more for the account, bought on the alt
        Assert.Equal((7, 4), (c.Value(main, buy), c.Value(alt, buy)));
        c.OnGameQuests("Alpha", Limits((100339, 4), (100340, 3)));                               // the whole list at the next login
        Assert.Equal(7, c.Value(main, buy));
        c.OnGameQuests("Alpha", Limits((100339, 4), (100340, 16)));
        Assert.Equal(20, c.Value(main, buy));

        c.OnGameQuests("Alpha", MorphParser.ToQuests([(31070002, 4)], now));
        c.OnGameQuests("Alpha", MorphParser.ToQuests([(morphed.Recipe, MorphParser.DoneCount(morphed))], now));
        Assert.Equal(5, c.Value(main, morph));
        Assert.True(c.Mark(main, morph)!.FromGame);

        // A main whose own 4 was read before v0.2.73 (kept only as the column's value): the account's count adds to it.
        c.FlushAsync().Wait();
        var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
        var marks = json["Marks"]!.AsObject();
        foreach (var k in marks.Select(kv => kv.Key).ToList())
            if (k.StartsWith("game:", StringComparison.Ordinal)) marks.Remove(k);
        marks[$"c:{main}:shop"] = System.Text.Json.Nodes.JsonNode.Parse($$"""{"Value":4,"At":"{{now:O}}","FromGame":true}""");
        File.WriteAllText(path, json.ToJsonString());
        var old = New();
        var oldMain = old.Characters[0].Id;
        Assert.Equal(4, old.Value(oldMain, buy));
        old.OnGameQuests("Bravo", Limits((100340, 1)));
        Assert.Equal(5, old.Value(oldMain, buy));
        old.OnGameQuests("Bravo", Limits((100340, 2)));
        Assert.Equal(6, old.Value(oldMain, buy));                                                // seeded once, not added again

        now = reset.AddHours(1);                                                                 // next week: 0, then the game again
        Assert.Equal(0, c.Value(main, buy));
        c.OnGameQuests("Bravo", ShopLimitParser.ToQuests([new ShopLimit(100340, 2, ChecklistResets.NextWeekly(now))], now));
        Assert.Equal(2, c.Value(main, buy));                                                     // last week's own 4 no longer counts
    }

    // Bound Kinah gained today (0xFFA7), 2026-12-19: the day's first gain on the main (13:09:30, 303) and the reading
    // as the owner said "it is now at 170113" (16:29:22).
    private const string Kinah303 = "16A7FF2F0100000000000065F56B8EA2010000";
    private const string Kinah170113 = "16A7FF8198020000000000A2ED228FA2010000";

    [Fact]
    public void BoundKinah_IsReadFromTheGame_AsAPercentOfTheCap()
    {
        var first = BoundKinahParser.Parse(Convert.FromHexString(Kinah303))!.Value;
        Assert.Equal(303, first.Total);
        Assert.Equal(new DateTime(2026, 12, 19, 13, 9, 29, DateTimeKind.Utc), first.AtUtc.AddTicks(-(first.AtUtc.Ticks % TimeSpan.TicksPerSecond)));
        var now17 = BoundKinahParser.Parse(Convert.FromHexString(Kinah170113))!.Value;
        Assert.Equal(170_113, now17.Total);
        Assert.Equal(17, BoundKinahParser.Percent(now17.Total));
        Assert.Equal(100, BoundKinahParser.Percent(1_250_000));
        Assert.Null(BoundKinahParser.Parse(Convert.FromHexString(Kinah303)[..^1]));               // cut short
        Assert.Null(BoundKinahParser.Parse(Convert.FromHexString(ShopBought4)));

        var kinah = ChecklistActivities.Find("kinah")!;
        Assert.True(kinah.Percent);
        Assert.True(ChecklistActivities.FromGame(kinah));
        now = new DateTime(2026, 12, 19, 16, 30, 0, DateTimeKind.Utc);
        var c = New();
        c.OnGameQuests("Alpha", [new QuestProgress(ChecklistActivities.Quests.BoundKinah, (int)now17.Total, 0, now17.AtUtc)]);
        var id = c.Characters.Single().Id;
        Assert.Equal(170_113, c.Value(id, kinah));
        Assert.True(c.Mark(id, kinah)!.FromGame);
        c.Step(id, "kinah", 1);                                                                  // a click fills it
        Assert.Equal(1_000_000, c.Value(id, kinah));
        c.Step(id, "kinah", -1);                                                                 // a right click clears it
        Assert.Equal(0, c.Value(id, kinah));
        c.OnGameQuests("Alpha", [new QuestProgress(ChecklistActivities.Quests.BoundKinah, 2_000_000, 0, now)]);
        Assert.Equal(1_000_000, c.Value(id, kinah));                                             // never above the cap
        now = new DateTime(2026, 12, 20, 7, 0, 1, DateTimeKind.Utc);                             // the daily reset
        Assert.Equal(0, c.Value(id, kinah));
    }

    [Fact]
    public void AKinahTick_FromBefore_IsTheFullCap_AndScoresAsOneBox()
    {
        var id = Guid.NewGuid();
        File.WriteAllText(path, $$"""
            { "Characters": [ { "Id": "{{id}}", "Name": "Alpha", "Server": 1304 } ], "CollectCounts": true,
              "Marks": { "c:{{id}}:kinah": { "Value": 1, "At": "2026-11-28T10:00:00Z" } },
              "History": { "2026-11-28": { "Characters": [ { "Id": "{{id}}", "Name": "Alpha", "Server": 1304 } ], "Values": { "c:{{id}}:kinah": 1 } } } }
            """);
        var c = New();
        Assert.Equal(1_000_000, c.Value(id, ChecklistActivities.Find("kinah")!));
        c.FlushAsync().Wait();
        Assert.Contains("1000000", File.ReadAllText(path));
        var days = System.Text.Json.JsonSerializer.Deserialize<WeeklyChecklist.Data>(File.ReadAllText(path))!.History;
        var day = ChecklistHistory.Weeks(days, now, 1).Single().Days.Single(d => d.Known && d.Daily.Goal > 0);
        var kinahOnly = day.Characters.Single().Daily;
        Assert.Equal(1, kinahOnly.Done);                                                        // one box, done
    }

    [Fact]
    public void TheShugoEvent_FollowsTheGame()
    {
        // Season 2: quest 234411700, the update as sent after a run on 2026-12-16 13:05:19 (4, first reward claimed).
        var q = QuestProgressParser.Parse(Convert.FromHexString("18845601B4D6F80D040000006D10F57EA201000001"), ChecklistActivities.QuestTracked)!.Single();
        Assert.Equal((234411700, 4, 1), (q.Id, q.Count, q.Claimed));
        var c = New();
        c.OnGameQuests("Alpha", [new(234411700, 1, 0, now), new(234411300, 20, 2, now)]);
        var id = c.Characters.Single().Id;
        Assert.Equal(1, c.Value(id, ChecklistActivities.Find("shugo")!));
        Assert.Equal(20, c.Value(id, ChecklistActivities.Find("collect")!));
    }

    [Theory]
    [InlineData("transcendence", 232410900, 10)]   // Season 2: counted 1 to 10 in the 2026-12-16 recording
    [InlineData("battlefield", 234411600, 3)]      // Season 2: in every list at 0, not seen moving yet
    public void TranscendenceAndBattlefield_FollowTheGame(string activity, int questId, int goal)
    {
        var a = ChecklistActivities.Find(activity)!;
        Assert.Equal((questId, goal), (a.QuestId, a.Goal));
        Assert.True(ChecklistActivities.QuestTracked(questId));
        var c = New();
        c.OnGameQuests("Alpha", [new(questId, goal, 3, now)]);
        Assert.Equal(goal, c.Value(c.Characters.Single().Id, a));
    }

    [Theory]
    [InlineData("nightmare-2-3", 0, 27)]          // counter 101 in the 2026-11-26 fixtures: whites used, 27 blue
    [InlineData("nightmare-5", 0, 27)]
    public void DailyDungeonEntries_AreReadFromTheCountersMessage(string fixture, int white, int blue)
    {
        Assert.Equal((white, blue), NightmareParser.ParseCounter(Fixture(fixture), NightmareParser.DailyDungeonNo));
    }

    [Fact]
    public void DailyDungeon_CountsWhiteEntriesUsed_OncePerServer()
    {
        // Owner, 2026-12-10: "14 white entries a week ... I am at 0(+18)/14 - but we wanna track only the white".
        var c = New();
        c.OnCharacterList(CharacterListParser.Parse(List(("Alpha", 1304, 45), ("Bravo", 1304, 40))));
        var (a, b) = (c.Characters[0].Id, c.Characters[1].Id);
        var dd = ChecklistActivities.Find("daily-dungeon")!;
        c.OnGameDailyDungeon("Alpha", 14, 18, now);              // none used yet
        Assert.Equal((0, 0), (c.Value(a, dd), c.Value(b, dd)));
        c.OnGameDailyDungeon("Bravo", 9, 18, now);               // 5 used on the server
        Assert.Equal((5, 5), (c.Value(a, dd), c.Value(b, dd)));
        Assert.True(c.Mark(a, dd)!.FromGame);
        c.OnGameDailyDungeon("Alpha", 0, 17, now);               // all 14 used; the blue run changes nothing here
        Assert.Equal(14, c.Value(b, dd));
        Assert.True(ChecklistActivities.FromGame(dd));
    }

    [Theory]
    [InlineData("0E0C610008650000001103", 0, 17)]   // the owner's blue run, 2026-12-10 16:18:49: "should be now 0(+17)"
    [InlineData("0E0C61000C65000000090003", 9, 0)]      // made-up: 9 white left
    public void ADailyDungeonUpdate_IsRead(string hex, int white, int blue)
    {
        Assert.Equal((white, blue), NightmareParser.ParseCounterUpdate(Convert.FromHexString(hex), NightmareParser.DailyDungeonNo));
        Assert.Null(NightmareParser.ParseUpdate(Convert.FromHexString(hex)));
    }

    // Supply Requests (v0.2.65). The board as sent at the owner's zone change 2026-12-10 16:05 (tab and card numbers and
    // delivered counts only), and the four full cards' rewards handed in after it.
    private static byte[] SupplyBoardFixture() =>
        Convert.FromHexString(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "supply-board-1210.hex")).Trim());

    private const string WeeklyReward1 = "233FE26D6E520005720F00000000000237337037240400002333703722100000";      // 16:21:49
    private const string DailyReward1 = "233FE2646E5200706D0F000000000002373370378601000023337037FA050000";       // 16:21:52, "390 / 1.5K"
    private const string DailyReward2 = "233FE2646E52006F6D0F000000000002373370378601000023337037FA050000";       // 16:23:38
    private const string WeeklyReward2 = "233FE26D6E5200FA710F000000000002373370375A05000023337037D2140000";      // 16:28:55

    [Fact]
    public void TheSupplyBoard_SaysWhichTabIsDailyAndWhichWeekly()
    {
        var tabs = SupplyRequestParser.ParseBoard(SupplyBoardFixture());
        Assert.Equal(5402212, tabs[SupplyRequestParser.Emergency]);
        Assert.Equal(5402221, tabs[SupplyRequestParser.Weekly]);
        Assert.Equal([5403141, 5403131], [tabs[3], tabs[4]]);
        Assert.Empty(SupplyRequestParser.ParseBoard(Convert.FromHexString(WeeklyReward1)));
    }

    [Fact]
    public void FullSupplyCards_CountOnTheirColumn_Once()
    {
        // Owner: "on cleric i am currently at 5/10 done daily and 2/10 done weekly"; then one of each, another daily and
        // another weekly: 7/10 and 4/10 (both checked on the owner's screenshots).
        var board = new SupplyBoard();
        Assert.Null(board.ColumnFor(5402212, 1, "Alpha"));        // no board seen yet: not placed
        board.OnBoard(SupplyRequestParser.ParseBoard(SupplyBoardFixture()));
        var c = New();
        c.OnCharacterList(CharacterListParser.Parse(List(("Alpha", 1304, 45))));
        var id = c.Characters.Single().Id;
        for (int i = 0; i < 5; i++) c.Step(id, "supply-day", 1);
        for (int i = 0; i < 2; i++) c.Step(id, "supply-week", 1);
        foreach (var hex in new[] { WeeklyReward1, DailyReward1, DailyReward2, WeeklyReward2, DailyReward2 })   // the last: a repeat
        {
            var r = SupplyRequestParser.ParseReward(Convert.FromHexString(hex))!.Value;
            if (board.ColumnFor(r.Tab, r.Card, "Alpha") is { } column) c.OnGameDelivered("Alpha", column);
        }
        Assert.Equal(7, c.Value(id, ChecklistActivities.Find("supply-day")!));
        Assert.Equal(4, c.Value(id, ChecklistActivities.Find("supply-week")!));
        Assert.True(c.Mark(id, ChecklistActivities.Find("supply-week")!)!.FromGame);
    }

    [Fact]
    public void AnAlt_HandingInTheSameCards_CountsToo()
    {
        // Owner, 2026-12-14: "daily supply requests dont count on chanter". Every character gets the same cards: the
        // chanter's five rewards at 12:08 were cards the main had handed in at 11:11 (owner's recording).
        var board = new SupplyBoard();
        board.OnBoard(SupplyRequestParser.ParseBoard(SupplyBoardFixture()));
        var r = SupplyRequestParser.ParseReward(Convert.FromHexString(DailyReward1))!.Value;
        Assert.Equal("supply-day", board.ColumnFor(r.Tab, r.Card, "Main"));
        Assert.Null(board.ColumnFor(r.Tab, r.Card, "Main"));                       // the same character again: a repeat
        Assert.Equal("supply-day", board.ColumnFor(r.Tab, r.Card, "Chanter"));     // another character: counts
    }

    [Fact]
    public void AnOldCollectTick_IsThirtyNow()
    {
        var id = Guid.NewGuid();
        File.WriteAllText(path, $$"""
            { "Characters": [ { "Id": "{{id}}", "Name": "Alpha", "Server": 1304 } ],
              "Marks": { "c:{{id}}:collect": { "Value": 1, "At": "2026-11-28T10:00:00Z" } },
              "History": { "2026-11-28": { "Values": { "c:{{id}}:collect": 1 }, "Characters": [] } } }
            """);
        var c = New();
        Assert.Equal(30, c.Value(id, ChecklistActivities.Find("collect")!));
        c.FlushAsync().Wait();
        var again = New();                                       // migrated once: a later 1 from the game stays 1
        again.OnGameQuests("Alpha", [new(ChecklistActivities.Quests.CollectOdyle, 1, 0, now)]);
        Assert.Equal(1, again.Value(id, ChecklistActivities.Find("collect")!));
        again.FlushAsync().Wait();
        Assert.Equal(1, New().Value(id, ChecklistActivities.Find("collect")!));
    }
    // Daily Duty (v0.2.68). The board (0x8D1C) at the owner's login 2026-12-11 15:09 (yesterday's: 5 accepted, 5 done,
    // expired 12-11 07:00) and after the second completion at 15:17:07 (6, 2, expires 12-12 07:00).
    private static byte[] DutyFixture(string name) =>
        Convert.FromHexString(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", $"daily-duty-1211-{name}.hex")).Trim());

    [Fact]
    public void DailyDutyBoard_IsRead()
    {
        Assert.Equal(new DailyDutyBoard(5, 5, new DateTime(2026, 12, 11, 7, 0, 0, DateTimeKind.Utc)), DailyDutyParser.Parse(DutyFixture("login-expired")));
        Assert.Equal(new DailyDutyBoard(6, 2, new DateTime(2026, 12, 12, 7, 0, 0, DateTimeKind.Utc)), DailyDutyParser.Parse(DutyFixture("done-2")));
        Assert.Null(DailyDutyParser.Parse(Convert.FromHexString("0C1C8D0100000002000000")));   // too short to be the board
    }

    [Fact]
    public void DailyDuty_FillsTheServerCount_IgnoresAnExpiredBoard_AndNeverGoesDown()
    {
        // Owner, 2026-12-11: "ok i took 5 dailies", "completed one daily now", "finished one more just now".
        now = new DateTime(2026, 12, 11, 15, 17, 7, DateTimeKind.Utc);
        var c = New();
        c.OnCharacterList(CharacterListParser.Parse(List(("Alpha", 1304, 45), ("Bravo", 1304, 40))));
        var (a, b) = (c.Characters[0].Id, c.Characters[1].Id);
        var duty = ChecklistActivities.Find(ChecklistActivities.DailyDutyId)!;
        Assert.True(ChecklistActivities.FromGame(duty));

        var today = new DateTime(2026, 12, 12, 7, 0, 0, DateTimeKind.Utc);
        c.OnGameDailyDuty("Alpha", 5, today.AddDays(-1));       // the login board: yesterday's 5
        Assert.Equal(0, c.Value(a, duty));
        c.OnGameDailyDuty("Alpha", 1, today);
        c.OnGameDailyDuty("Alpha", 2, today);
        Assert.Equal((2, 2), (c.Value(a, duty), c.Value(b, duty)));   // one count for the server
        Assert.True(c.Mark(a, duty)!.FromGame);
        c.OnGameDailyDuty("Bravo", 0, today);                    // an alt's board: does not wipe it
        Assert.Equal(2, c.Value(a, duty));
        c.OnGameDailyDuty("Alpha", 9, today);                    // never more than 5
        Assert.Equal(5, c.Value(a, duty));

        now = today.AddMinutes(1);                               // after the reset: 0 until a new board
        Assert.Equal(0, c.Value(a, duty));
    }
}

using Hawkeye.Engine.Services.Entity;
using Hawkeye.Engine.Services.Checklist;
using Hawkeye.Engine.Services.Odyle;

namespace Hawkeye.Tests;

/// <summary>
/// Odyle from the counters message (0x610B). The fixtures are the real messages from three of the owner's
/// characters, whose numbers the owner read from the game (2026-11-21).
/// </summary>
public sealed class OdyleTests : IDisposable
{
    private readonly string path = Path.Combine(Path.GetTempPath(), $"hawkeye-chars-{Guid.NewGuid():N}.json");
    private DateTime clock = new(2026, 11, 21, 15, 0, 0);

    public void Dispose() => File.Delete(path);

    private static byte[] Fixture(string name) =>
        Convert.FromHexString(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", $"counters-{name}.hex")).Trim());

    [Theory]
    [InlineData("altb-250-345", 250, 345)]
    [InlineData("alta-480-295", 480, 295)]
    [InlineData("cleric-760-40", 760, 40)]
    [InlineData("main-60-360", 60, 360)]
    public void ReadsOdyle_AsTheGameShowsIt(string fixture, int current, int pool)
    {
        var r = OdyleParser.Parse(Fixture(fixture));
        Assert.NotNull(r);
        Assert.Equal(current, r.Value.Current);
        Assert.Equal(pool, r.Value.Pool);
    }

    [Fact]
    public void CubeLoot_Update_IsRead()
    {
        // cleric looted a double cube: 760 (+40) -> 680 (+40). The real 0x610C message:
        var r = OdyleParser.ParseUpdate(Convert.FromHexString("100C61000C01879303A8052803"), OdyleParser.DefaultKey);
        Assert.Equal((680, 40), r);
    }

    [Theory]
    [InlineData("0F0C61000C01000000050103")]   // entry 1 of another counter (key 0): not Odyle
    [InlineData("0E0C6100040C0000000E02")]     // entry 12: not Odyle
    public void OtherCounterUpdates_AreNotOdyle(string hex)
    {
        Assert.Null(OdyleParser.ParseUpdate(Convert.FromHexString(hex), OdyleParser.DefaultKey));
    }

    [Fact]
    public void LiveUpdate_GoesToTheCharacterYouAreOn()
    {
        var entities = new EntityTracker();
        entities.SetSessionPlayerName(1, "cleric", 0, isUser: true);
        var odyle = new OdyleTracker(entities, path, clock: () => clock);
        odyle.OnUpdate(680, 40);
        Assert.Equal(("cleric", 680, 40), (odyle.Current!.Name, odyle.Current.Current, odyle.Current.Pool));
    }

    [Fact]
    public void SomethingElse_IsNotMistakenForOdyle()
    {
        Assert.Null(OdyleParser.Parse(Convert.FromHexString("0B21 8D92 F802 0001".Replace(" ", ""))));
        Assert.Null(OdyleParser.Parse(new byte[64]));
    }

    [Fact]
    public void QuestCounters_WaitForTheName_AndAGatherGoesToYou()
    {
        // v0.2.65: the quest list 0x5683 comes with the Odyle reading, before the name; 0x5684 when one moves.
        var entities = new EntityTracker();
        var odyle = new OdyleTracker(entities, path, clock: () => clock);
        var got = new List<(string, int)>();
        using var done = new SemaphoreSlim(0);
        odyle.QuestsRead += (name, q) => { lock (got) got.Add((name, q.Single().Count)); done.Release(); };

        odyle.OnQuestList([new(234211300, 14, 1, null)]);
        odyle.OnQuestUpdate([new(234211300, 99, 0, null)]);       // nobody named yet: dropped
        clock = clock.AddSeconds(4);
        entities.SetSessionPlayerName(1, "AltB", 0, isUser: true);
        Assert.True(done.Wait(2000));
        odyle.OnQuestUpdate([new(234211300, 15, 1, null)]);
        Assert.True(done.Wait(2000));
        Assert.Equal([("AltB", 14), ("AltB", 15)], got);
    }

    [Fact]
    public void PurchaseLimits_AtALogin_JoinTheQuestList_AndAPurchaseGoesToYou()
    {
        // v0.2.72: the limits came 9 s after the quest list on 2026-12-18 (13:47:48 / 13:47:57), the name later still.
        var entities = new EntityTracker();
        var odyle = new OdyleTracker(entities, path, clock: () => clock);
        var got = new List<(string, string)>();
        using var done = new SemaphoreSlim(0);
        odyle.QuestsRead += (name, q) => { lock (got) got.Add((name, string.Join(",", q.Select(x => $"{x.Id}={x.Count}")))); done.Release(); };
        const int Buy = ChecklistActivities.Quests.BuyOdyle;

        odyle.OnQuestList([new(234411300, 14, 1, null)]);
        odyle.OnGameCounters([new(Buy, 0, 0, null)]);
        clock = clock.AddSeconds(4);
        entities.SetSessionPlayerName(1, "AltB", 0, isUser: true);
        Assert.True(done.Wait(2000));
        odyle.OnGameCounters([new(Buy, 4, 0, null)]);
        Assert.True(done.Wait(2000));
        Assert.Equal([("AltB", $"234411300=14,{Buy}=0"), ("AltB", $"{Buy}=4")], got);
    }

    [Fact]
    public void BoundKinah_GoesToYou_OnlyAsItsPercentMoves()
    {
        // v0.2.74: the game sends the day's total at every gain (once a second while farming).
        var entities = new EntityTracker();
        var odyle = new OdyleTracker(entities, path, clock: () => clock);
        var got = new List<(string, int)>();
        using var done = new SemaphoreSlim(0);
        odyle.QuestsRead += (name, q) => { lock (got) got.Add((name, q.Single().Count)); done.Release(); };
        entities.SetSessionPlayerName(1, "AltB", 0, isUser: true);
        var at = new DateTime(2026, 12, 19, 13, 9, 29, DateTimeKind.Utc);

        void Gain(long total, int expected)
        {
            odyle.OnBoundKinah(total, at);
            at = at.AddSeconds(1);
            for (int i = 0; i < expected; i++) Assert.True(done.Wait(2000));
        }
        Gain(303, 1);                                            // the day's first: passed on
        Gain(773, 0);                                            // still 0%
        Gain(10_000, 1);                                         // 1%
        Gain(19_999, 0);
        Gain(170_113, 1);                                        // 17%
        entities.SetSessionPlayerName(2, "AltC", 0, isUser: true);
        Gain(229, 1);                                            // another character: its own count
        at = at.AddDays(1);
        entities.SetSessionPlayerName(1, "AltB", 0, isUser: true);
        Gain(56, 1);                                             // the next day: passed on again at 0%
        Assert.False(done.Wait(200));
        Assert.Equal([("AltB", 303), ("AltB", 10_000), ("AltB", 170_113), ("AltC", 229), ("AltB", 56)], got);
    }

    [Fact]
    public void DailyDutyBoard_AtALogin_WaitsForTheName_ThenCountsLive()
    {
        // The board comes with the quest list, before the name (owner's login 2026-12-11 15:09:43).
        var entities = new EntityTracker();
        var odyle = new OdyleTracker(entities, path, clock: () => clock);
        var got = new List<(string, int)>();
        using var done = new SemaphoreSlim(0);
        odyle.DailyDutyRead += (name, n, _) => { lock (got) got.Add((name, n)); done.Release(); };
        var until = new DateTime(2026, 12, 12, 7, 0, 0, DateTimeKind.Utc);

        odyle.OnQuestList([new(234211300, 14, 1, null)]);
        odyle.OnDailyDutyBoard(new DailyDutyBoard(6, 2, until));
        clock = clock.AddSeconds(4);
        entities.SetSessionPlayerName(1, "AltB", 0, isUser: true);
        Assert.True(done.Wait(2000));
        odyle.OnDailyDutyBoard(new DailyDutyBoard(6, 3, until));   // completing one: the character you are on
        Assert.True(done.Wait(2000));
        Assert.Equal([("AltB", 2), ("AltB", 3)], got);
    }

    [Fact]
    public void Reading_GoesToTheCharacterNamedRightAfter_AndIsRemembered()
    {
        var entities = new EntityTracker();
        var odyle = new OdyleTracker(entities, path, clock: () => clock);

        odyle.OnReading(250, 345);                                 // the game sends Odyle first...
        clock = clock.AddSeconds(4);
        entities.SetSessionPlayerName(1, "AltB", 0, isUser: true);   // ...then says who you are

        clock = clock.AddMinutes(2);
        odyle.OnReading(480, 295);
        clock = clock.AddSeconds(4);
        entities.SetSessionPlayerName(2, "alta", 0, isUser: true);

        var list = odyle.Characters;
        Assert.Equal(2, list.Count);
        // In your order since v0.2.50: a new character goes to the end.
        Assert.Equal(("AltB", 250, 345), (list[0].Name, list[0].Current, list[0].Pool));
        Assert.Equal(("alta", 480, 295), (list[1].Name, list[1].Current, list[1].Pool));
        Assert.Equal("alta", odyle.Current!.Name);

        odyle.FlushAsync().Wait(); // saved off the packet thread
        var reloaded = new OdyleTracker(new EntityTracker(), path, clock: () => clock);
        Assert.Equal(2, reloaded.Characters.Count);
    }

    [Fact]
    public void YourOrderAndHiddenRows_AreKept_AndAnOldFileStartsMostOdyleFirst()
    {
        // A characters.json from before v0.2.50: no order saved, listed in the order first seen. (Read "in the future"
        // so no refill estimate is added and the test does not depend on today's date.)
        File.WriteAllText(path, """
            [ { "Name": "Low", "Current": 100, "VerifiedAt": "2099-01-01T00:00:00" },
              { "Name": "High", "Current": 700, "VerifiedAt": "2099-01-01T00:00:00" },
              { "Name": "Mid", "Current": 400, "VerifiedAt": "2099-01-01T00:00:00" } ]
            """);
        var odyle = new OdyleTracker(new EntityTracker(), path, clock: () => clock);
        Assert.Equal(["High", "Mid", "Low"], odyle.Characters.Select(c => c.Name));

        odyle.Move("Low", "High");          // dragged to the top
        odyle.SetHidden("Mid", true);
        Assert.Equal(["Low", "High", "Mid"], odyle.Characters.Select(c => c.Name));

        odyle.FlushAsync().Wait();
        var reloaded = new OdyleTracker(new EntityTracker(), path, clock: () => clock);
        Assert.Equal(["Low", "High", "Mid"], reloaded.Characters.Select(c => c.Name));
        Assert.Equal([false, false, true], reloaded.Characters.Select(c => c.Hidden));
    }

    [Fact]
    public void Reading_WithNoSwitchAfter_BelongsToTheCharacterYouAreOn()
    {
        var entities = new EntityTracker();
        entities.SetSessionPlayerName(1, "Main", 0, isUser: true);
        var odyle = new OdyleTracker(entities, path, clock: () => clock);

        odyle.OnReading(100, 50);
        clock = clock.AddSeconds(30);
        odyle.Settle();

        Assert.Equal(("Main", 100, 50), (odyle.Current!.Name, odyle.Current.Current, odyle.Current.Pool));
    }
}

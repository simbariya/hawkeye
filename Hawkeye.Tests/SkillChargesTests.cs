using Hawkeye.Engine.PacketProcessing.Processors;
using Hawkeye.Engine.PacketProcessing.Routing;
using Hawkeye.Engine.Services.Entity;
using Hawkeye.Engine.Services.Session;
using Hawkeye.Engine.Services.Timed;
using Hawkeye.Engine.Settings;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hawkeye.Tests;

/// <summary>
/// Skills with charges (v0.2.74; owner, 2026-12-22: "when tracking focused block, i want to see how many uses there is
/// left as there are max 3 uses, and if lvl 20, and needs to track cooldown of each use as well"). Real Focused Block
/// casts from that morning's recording (entity 13475, the skill at level 16: 2 charges, 9,050 ms each).
/// </summary>
public sealed class SkillChargesTests : IDisposable
{
    private readonly string settingsPath = Path.Combine(Path.GetTempPath(), $"hawkeye-charges-{Guid.NewGuid():N}.json");
    public void Dispose() { try { File.Delete(settingsPath); } catch (IOException) { } }

    private const int Me = 13475;
    private const int FocusedBlock = 19350000;

    // 11:19:01.164, from 2 of 2: mask 0x0C, cooldown 0, 1 left, next back in 9,050 ms.
    private const string FromFull = "1C0238A3690C0E4227014100A3690892BCC2904E010001DA46";
    // 11:19:02.068, 0.9 s later: mask 0x08 (no count = 0 left), next back in 7,950 ms.
    private const string Second = "1B0238A369080E4227015100A369BD15D7C2904E01008E3E";

    private static Packet Msg(string hex) => new() { Data = Convert.FromHexString(hex) };

    private sealed class Clock { public DateTime Now = new(2026, 12, 22, 11, 19, 1, DateTimeKind.Utc); }

    private (SkillCastProcessor Casts, SkillCharges Charges, TimedEventTracker Cooldowns, Clock Clock) World()
    {
        var clock = new Clock();
        var entities = new EntityTracker();
        entities.MarkCurrentPlayer(Me);
        var settings = new SettingsService(settingsPath);
        var charges = new SkillCharges(null, () => clock.Now);
        var cooldowns = new TimedEventTracker();
        var sessions = new CombatSessionManager(entities, NullLoggerFactory.Instance, settings, new TimedEventTracker(), cooldowns,
            skillCharges: charges);
        return (new SkillCastProcessor(sessions), charges, cooldowns, clock);
    }

    [Fact]
    public void ACastWithCharges_IsRead_NotTakenForAPotion()
    {
        var w = World();
        w.Casts.Process(Msg(FromFull));

        var c = Assert.IsType<SkillCharges.State>(w.Charges.Get(FocusedBlock));
        Assert.Equal(2, c.Max);
        Assert.Equal(1, c.Available);
        Assert.Equal(TimeSpan.FromMilliseconds(9_050), c.NextIn);
        Assert.Equal(TimeSpan.FromMilliseconds(9_050), c.Recharge);
        Assert.Null(w.Cooldowns.Get(FocusedBlock));   // no cooldown timer: the charges are the timer
    }

    [Fact]
    public void ChargesComeBack_OneAfterAnother()
    {
        var w = World();
        w.Casts.Process(Msg(FromFull));
        w.Clock.Now = w.Clock.Now.AddMilliseconds(1_100);
        w.Casts.Process(Msg(Second));

        var empty = w.Charges.Get(FocusedBlock)!.Value;
        Assert.Equal(0, empty.Available);
        Assert.Equal(TimeSpan.FromMilliseconds(7_950), empty.NextIn);
        Assert.Equal(TimeSpan.FromMilliseconds(9_050), empty.Recharge);   // the second cast did not shorten it

        w.Clock.Now = w.Clock.Now.AddMilliseconds(8_000);                 // the first is back, the second on its way
        var one = w.Charges.Get(FocusedBlock)!.Value;
        Assert.Equal(1, one.Available);
        Assert.True(one.Recharging);
        Assert.Equal(TimeSpan.FromMilliseconds(9_000), one.NextIn);

        w.Clock.Now = w.Clock.Now.AddMilliseconds(9_000);
        var full = w.Charges.Get(FocusedBlock)!.Value;
        Assert.Equal(2, full.Available);
        Assert.False(full.Recharging);
    }

    [Fact]
    public void FocusedBlock_HasThreeCharges_AtLevel20()
    {
        Assert.Equal(2, SkillCharges.KnownMax(FocusedBlock, 16));
        Assert.Equal(3, SkillCharges.KnownMax(FocusedBlock, 20));
        Assert.Null(SkillCharges.KnownMax(14090000, 20));   // others: learned from the casts
    }

    [Fact]
    public void TheMax_IsLearnedFromTheCasts()
    {
        var clock = new Clock();
        var charges = new SkillCharges(null, () => clock.Now);
        // A templar's Judgment from full (2026-12-21 recording): 4 left, 5,800 ms.
        charges.OnCast(12240000, 4, TimeSpan.FromMilliseconds(5_800));
        var c = charges.Get(12240000)!.Value;
        Assert.Equal(5, c.Max);
        Assert.Equal(4, c.Available);
    }

    [Fact]
    public void SomeoneElsesCharges_AreNotYours()
    {
        var w = World();
        // The same cast by entity 9632 (another brawler in the party; varint A0 4B).
        w.Casts.Process(Msg("1C0238A04B0C0E4227014100A04B0892BCC2904E010001DA46"));
        Assert.Null(w.Charges.Get(FocusedBlock));
    }
}

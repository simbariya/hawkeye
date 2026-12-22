using Hawkeye.Engine.PacketProcessing.Processors;
using Hawkeye.Engine.PacketProcessing.Routing;
using Hawkeye.Engine.Services.Entity;
using Hawkeye.Engine.Services.Session;
using Hawkeye.Engine.Services.Timed;
using Hawkeye.Engine.Settings;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hawkeye.Tests;

/// <summary>
/// Hits, ticks and lost hits (v0.2.74; owner, 2026-12-22: "we do similar damage, but the dps meter counts for drill dart
/// his is triple of mine"; "fix that ... check for other skills that might be wrong also, check that crit rate is correct
/// too"). Real messages from a 113 s boss fight that night: another ranger (entity 15364) on the boss (187723).
/// </summary>
public sealed class DamageAccuracyTests : IDisposable
{
    private readonly string settingsPath = Path.Combine(Path.GetTempPath(), $"hawkeye-accuracy-{Guid.NewGuid():N}.json");
    public void Dispose() { try { File.Delete(settingsPath); } catch (IOException) { } }

    private const int Ranger = 15364;

    // Drill Dart (14050457, mask 0x26) critical: 98,200 with 4 extra hits of 9,820 in it.
    private const string DrillDartCrit = "2F0438CBBA0B260084789964D6005D03080002CF4BBF5301000000A58E0198FF0504DC4CDC4CDC4CDC4C0100";
    // Drill Dart, not critical: 25,790 with 4 extra hits of 2,579.
    private const string DrillDart = "2F0438CBBA0B260084789964D6008502040000CF4BBF5301000000A58E01BEC9010493149314931493140100";
    // Its damage-over-time tick (1405000022): 583.
    private const string DrillDartTick = "170538CBBA0B0A8478035699BE53C7049964D600";
    // Deadshot (14010464), mask 0x24: a multi-hit with the 8-byte block. 83,435 with 4 extra hits of 8,343. Until v0.2.74
    // the reader threw on it and the hit was lost.
    private const string DeadshotMask24 = "2C0438CBBA0B2400847860C8D50073028B45825301000000A58E01EB8B050497419741974197410100";

    private static Packet Msg(string hex) => new() { Data = Convert.FromHexString(hex) };

    private (DamagePacketProcessor Hits, DotDamagePacketProcessor Ticks, CombatSessionManager Sessions) World()
    {
        var entities = new EntityTracker();
        var settings = new SettingsService(settingsPath);
        settings.Update(s => s.BossOnlyCapture = false);   // the boss's mob code is not sent in these tests
        var sessions = new CombatSessionManager(entities, NullLoggerFactory.Instance, settings, new TimedEventTracker(), new TimedEventTracker());
        return (new DamagePacketProcessor(entities, sessions, NullLogger<DamagePacketProcessor>.Instance),
                new DotDamagePacketProcessor(entities, sessions, NullLogger<DotDamagePacketProcessor>.Instance),
                sessions);
    }

    [Fact]
    public void AMultiHit_WithTheShortBlock_IsRead_NotLost()
    {
        var w = World();
        w.Hits.Process(Msg(DeadshotMask24));

        var hit = Assert.Single(w.Sessions.GetPlayerCombatLog(Ranger));
        Assert.Equal(83_435, hit.Damage);
        Assert.Equal(4, hit.MultihitCunt);
        Assert.Equal(4 * 8_343, hit.MultihitDamage);
    }

    [Fact]
    public void Ticks_AreNotHits_AndDoNotWaterDownTheCritRate()
    {
        var w = World();
        w.Hits.Process(Msg(DrillDartCrit));
        w.Hits.Process(Msg(DrillDart));
        for (int i = 0; i < 6; i++) w.Ticks.Process(Msg(DrillDartTick));

        var dd = Assert.Single(w.Sessions.GetPlayerSkillStats(Ranger));
        Assert.Equal(98_200 + 25_790 + 6 * 583, dd.TotalDamage);   // the ticks stay in the damage
        Assert.Equal(2, dd.HitCount);                               // was 8
        Assert.Equal(6, dd.TickCount);
        Assert.Equal(6 * 583, dd.TickDamage);
        Assert.Equal(50, dd.CriticalRate);                          // 1 of 2 hits; was 1 of 8 = 12.5%
        Assert.Equal(100, dd.MultihitRate);
        Assert.Equal(25_790, dd.SafeMinHit);                        // was 583, a tick
        Assert.Equal((98_200 + 25_790) / 2.0, dd.AverageDamage);

        var me = Assert.Single(w.Sessions.PlayerStats);
        Assert.Equal(2, me.HitCount);
        Assert.Equal(50, me.CriticalRate);
    }

    [Fact]
    public void ASkillThatOnlyTicks_StillShows_WithItsTicks()
    {
        var w = World();
        for (int i = 0; i < 3; i++) w.Ticks.Process(Msg(DrillDartTick));

        var dd = Assert.Single(w.Sessions.GetPlayerSkillStats(Ranger));
        Assert.Equal(0, dd.HitCount);
        Assert.Equal(3, dd.TickCount);
        Assert.Equal(583, dd.SafeMinHit);
        Assert.Equal(583, dd.AverageDamage);
        Assert.Single(w.Sessions.PlayerStats);   // a player with only ticks is still listed
    }
}

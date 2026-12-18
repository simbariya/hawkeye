using Hawkeye.Engine.PacketProcessing.Processors;
using Hawkeye.Engine.PacketProcessing.Routing;
using Hawkeye.Engine.Services.Entity;

namespace Hawkeye.Tests;

/// <summary>
/// A mob appearing (0x3641) after the Season 2 patch of 2026-12-16, which put two new bytes after the flags. Real messages
/// from the owner's first recording after it. Before v0.2.70 these were read as the wrong mob, so no boss fight showed.
/// </summary>
public sealed class MobSpawnTests
{
    private static Hawkeye.Core.Models.Mob? Spawn(string hex, int entity)
    {
        var entities = new EntityTracker();
        new MobPacketProcessor(entities).Process(new Packet { Data = Convert.FromHexString(hex) });
        return entities.GetTargetMob(entity);
    }

    [Fact]
    public void ABoss_AfterSeason2_IsKnownWithItsHp()
    {
        // 10:33:39 Executor of the Magical Sword (2340255), 180,000,000 HP, entity 20679: the world boss fought at 10:33:42.
        var boss = Spawn("9B014136C7A1010C300000009FB5230000022EBF9E45D9BEA0C1000064C400F82C43007B0180AAEA5580AAEA55640000006400000000000000000000000000000000000000F0490200F049020002000000000000000000000000000000000000000601110181969800FFFFFFFFFFFFFFFF8075D52ABB030000C7A10101022EBF9E45D9BEA0C1000064C406001400000056490F00B09D364600", 20679);

        Assert.NotNull(boss);
        Assert.Equal(2340255, boss.MobCode);
        Assert.Equal(180_000_000L, boss.HpTotal);
        Assert.True(boss.IsBoss);
    }

    [Fact]
    public void AnOrdinaryMob_AfterSeason2_ReadsToTheEnd()
    {
        // 10:17:52: until v0.2.70 this one threw "Need 52 bytes but only 51 remain".
        var mob = Spawn("6C4136D3E401042000000001B82C00000209AF6A473DB85F460062FA4600B0C742004701A958A9586400000064000000000000000000000000000000000000006400000064000000010000000000000000000000000000000000000003000100200000006D1F921D00", 29267);

        Assert.NotNull(mob);
        Assert.Equal(2930689, mob.MobCode);
        Assert.Equal(11_305L, mob.HpTotal);
    }
}

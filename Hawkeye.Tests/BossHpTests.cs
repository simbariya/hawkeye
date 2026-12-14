using Hawkeye.Engine.PacketProcessing.Processors;
using Hawkeye.Engine.Services.Entity;

namespace Hawkeye.Tests;

/// <summary>
/// Boss HP (0x8D00) for the meter's HP line (v0.2.69). Real messages from the owner's recording of 2026-12-11.
/// </summary>
public sealed class BossHpTests
{
    [Fact]
    public void ABoss_ThatRaisesItsMaxHp_ShowsTheNewMax()
    {
        // 18:35:28.370 boss 22643 (code 2356709) appears with 17,544,000 max HP; 100 ms later its max becomes
        // 20,175,600 (id 7), then its current HP is set to that (id 0), then the fight takes it down.
        var entities = new EntityTracker();
        var boss = entities.CreateOrUpdateTargetEntity(22643, 2356709, 17_544_000);

        foreach (var hex in new[] { "14008DF3B001020107F0DA330100000000", "14008DF3B001020100F0DA330100000000", "14008DF3B0010201005AC9330100000000" })
        {
            var hp = RemainHp.Parse(Convert.FromHexString(hex))!.Value;
            Assert.Equal(22643, hp.Entity);
            if (hp.Max is { } max) entities.UpdateTargetEntityHpTotal(hp.Entity, max);
            if (hp.Current is { } current) entities.UpdateTargetEntityHpCurrent(hp.Entity, current);
        }

        Assert.Equal((20_171_098L, 20_175_600L), (boss.HpCurrent, boss.HpTotal));
    }

    [Fact]
    public void TheHpMessage_ReadsBothValues_AndSkipsPlayersOtherValues()
    {
        var both = RemainHp.Parse(Convert.FromHexString("1C008DB2620202001EA1000000000000071EA1000000000000"))!.Value;
        Assert.Equal((12594, 41246L, 41246L), (both.Entity, both.Current, both.Max));

        var killed = RemainHp.Parse(Convert.FromHexString("14008DF3B0010201000000000000000000"))!.Value;
        Assert.Equal(0L, killed.Current);

        // Kinds 1 and 3 carry 4-byte values (players): until v0.2.69 these were read as HP from the wrong bytes.
        Assert.Null(RemainHp.Parse(Convert.FromHexString("0F008DEE1E010101180C0000")));
        Assert.Null(RemainHp.Parse(Convert.FromHexString("19008DB26203010ACC81020001077D5B000000000000")));
        Assert.Null(RemainHp.Parse(Convert.FromHexString("14008DF3B00102010000")));   // cut short
    }
}

using Hawkeye.Engine.Services.Alerts;
using Xunit;

namespace Hawkeye.Tests;

/// <summary>Event alerts (v0.2.66): the Shugo Event schedule and "Cube nearby".</summary>
public class AlertTests
{
    private static DateTime At(int hour, int minute, int second = 0) => new(2026, 12, 10, hour, minute, second, DateTimeKind.Utc);

    [Fact]
    public void Shugo_CountsDownFromTheChosenMinutes_ThenIsOpenForThree()
    {
        // Owner: "shugo is every hr on the hr, but it gives 3 min to enter it before game starts".
        Assert.Equal((ShugoSchedule.Phase.None, TimeSpan.Zero), ShugoSchedule.At(At(15, 50), 3));
        Assert.Equal((ShugoSchedule.Phase.Soon, TimeSpan.FromMinutes(3)), ShugoSchedule.At(At(15, 57), 3));
        Assert.Equal((ShugoSchedule.Phase.Soon, TimeSpan.FromSeconds(41)), ShugoSchedule.At(At(15, 59, 19), 3));
        Assert.Equal((ShugoSchedule.Phase.Soon, TimeSpan.FromMinutes(10)), ShugoSchedule.At(At(15, 50), 10));
        Assert.Equal((ShugoSchedule.Phase.Open, TimeSpan.FromMinutes(3)), ShugoSchedule.At(At(16, 0), 3));
        Assert.Equal((ShugoSchedule.Phase.Open, TimeSpan.FromSeconds(1)), ShugoSchedule.At(At(16, 2, 59), 3));
        Assert.Equal(ShugoSchedule.Phase.None, ShugoSchedule.At(At(16, 3), 3).Phase);
        Assert.Equal(ShugoSchedule.Phase.Soon, ShugoSchedule.At(At(23, 59), 1).Phase);   // across midnight
    }

    // The cube in the owner's 2026-12-06 recording (21:05:44), and its "out of view" message.
    private const string CubeAppeared = "3D3436959F010400A74F1200B72ABC47E8CB2848009CBF4600000000003CA543010101FDE8254DA201000000000000000000004483C5E5070000";
    private const string CubeOutOfView = "0C3536959F01010100";

    [Fact]
    public void ACubeUnderWater_IsACubeToo()
    {
        // The owner, 2026-12-10 17:36: "near one now, see it underwater" (recording, 17:36:20).
        var o = CubeWatcher.ParseAppear(Convert.FromHexString("3D3436C5D2010400A94F1200A3BBEC47D3D9BD4786B36346000000000000000001010143159360A201000000000000000000005C8A9044070000"))!.Value;
        Assert.Equal(1200041u, o.Code);
        var cubes = new CubeWatcher(() => At(17, 36));
        cubes.OnObjectAppeared(o.Entity, o.Code);
        Assert.Equal(1, cubes.InView);
    }

    [Fact]
    public void ACube_ShowsWhileInView_AndNothingElseDoes()
    {
        var t = At(21, 5);
        var cubes = new CubeWatcher(() => t);
        int sounds = 0;
        cubes.Appeared += () => sounds++;

        var o = CubeWatcher.ParseAppear(Convert.FromHexString(CubeAppeared))!.Value;
        Assert.Equal((20373, 1200039u), (o.Entity, o.Code));
        cubes.OnObjectAppeared(o.Entity, o.Code);
        cubes.OnObjectAppeared(o.Entity, o.Code);                // seen again: no second sound
        cubes.OnObjectAppeared(777, 1100045);                    // a gathering node: not a cube
        Assert.Equal((1, 1), (cubes.InView, sounds));

        cubes.OnObjectGone(CubeWatcher.ParseEntity(Convert.FromHexString(CubeOutOfView))!.Value);
        Assert.Equal(0, cubes.InView);

        cubes.OnObjectAppeared(o.Entity, o.Code);                // back in view: shows (and sounds) again
        Assert.Equal((1, 2), (cubes.InView, sounds));
        t = t.Add(CubeWatcher.MaxShown).AddSeconds(1);           // never told it left: stops showing anyway
        Assert.Equal(0, cubes.InView);
    }
}

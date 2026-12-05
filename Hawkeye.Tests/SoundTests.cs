using System.Text.Json;
using Hawkeye.Engine.Services.Entity;
using Hawkeye.Engine.Services.Sounds;
using Hawkeye.Engine.Services.Theostone;
using Hawkeye.Engine.Settings;

namespace Hawkeye.Tests;

/// <summary>
/// Sound alerts and the new pop-up steps (v0.2.51; owner, 2026-12-05: "a sound feature ... enemy uses defiance, your
/// godstone or their godstone procs, buff or cooldown is ready"; "instead of 3-5-10-15 sec, let's have 2-3-5-10 sec").
/// </summary>
public sealed class SoundTests : IDisposable
{
    private const int Me = 12526, Enemy = 2751, Bystander = 4000, Mob = 90001;
    private readonly string settingsPath = Path.Combine(Path.GetTempPath(), $"hawkeye-sound-{Guid.NewGuid():N}.json");

    public void Dispose() { if (File.Exists(settingsPath)) File.Delete(settingsPath); }

    [Fact]
    public void EveryBuiltInSound_IsAPlayableWav()
    {
        Assert.InRange(SoundLibrary.All.Count, 3, 5);
        foreach (var s in SoundLibrary.All)
        {
            var wav = SoundLibrary.Wav(s.Id)!;
            Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(wav, 0, 4));
            Assert.Equal("WAVE", System.Text.Encoding.ASCII.GetString(wav, 8, 4));
            Assert.Equal(wav.Length - 8, BitConverter.ToInt32(wav, 4));
            Assert.Equal(wav.Length - 44, BitConverter.ToInt32(wav, 40));
            double seconds = (wav.Length - 44) / 2.0 / 44100;
            Assert.InRange(seconds, 0.2, 1.5);                       // short alerts
            short peak = 0;
            for (int i = 44; i < wav.Length; i += 2) peak = Math.Max(peak, Math.Abs(BitConverter.ToInt16(wav, i)));
            Assert.InRange(peak, 8_000, short.MaxValue);             // audible, not clipped past full scale
        }
        Assert.Null(SoundLibrary.Wav("nope"));
    }

    [Fact]
    public void Theostone_RaisesProcced_ForYoursAndOnYou_EvenWithTheTilesOff()
    {
        var settings = new SettingsService(settingsPath);
        settings.Update(s => { s.TheostoneAlertsYours = false; s.TheostoneAlertsOnYou = false; });
        var entities = new EntityTracker();
        entities.SetSessionPlayerName(Me, "Alpha", 0, isUser: true);
        entities.SetSessionPlayerName(Enemy, "Bravo", 0);
        var alerts = new TheostoneAlerts(entities, settings);
        var heard = new List<bool>();
        alerts.Procced += (_, yours) => heard.Add(yours);

        alerts.OnHit(Me, Mob, "Theostone: Tassin's Command", 12_000);
        alerts.OnHit(Enemy, Me, "Theostone: Mahisha's Wrath", 8_000);
        alerts.OnHit(Bystander, Enemy, "Theostone: Aulvicar's Hex", 5_000);   // not about you
        Assert.Equal([true, false], heard);
        Assert.Empty(alerts.Showing);                                          // tiles stay off
    }

    [Fact]
    public void SoundAlerts_AreOffByDefault_AndSaved()
    {
        var settings = new SettingsService(settingsPath);
        Assert.False(settings.Current.SoundDefiance.On || settings.Current.SoundTheostoneYours.On
                     || settings.Current.SoundTheostoneOnYou.On || settings.Current.SoundSkillReady.On);
        settings.Update(s => { s.SoundDefiance.On = true; s.SoundDefiance.Sound = SoundLibrary.FileId; s.SoundDefiance.File = @"C:\x\horn.mp3"; });

        var again = new SettingsService(settingsPath).Current;
        Assert.Equal((true, "file", @"C:\x\horn.mp3"), (again.SoundDefiance.On, again.SoundDefiance.Sound, again.SoundDefiance.File));
        Assert.True(again.TrackedSkills.All(t => t.Sound));
    }

    [Fact]
    public void PopUp_OldFifteenSeconds_LoadsAsTen()
    {
        var old = JsonSerializer.Deserialize<HawkeyeSettings>("""{"TrackedSkills":[{"SkillId":1,"PopUpSeconds":15},{"SkillId":2,"PopUpSeconds":2}]}""")!;
        Assert.Equal([10, 2], old.TrackedSkills.Select(t => t.PopUpSeconds));
        Assert.True(old.TrackedSkills.All(t => t.Sound));   // older files: every skill keeps its sound
    }
}

using Hawkeye.Engine.Services.Entity;
using Hawkeye.Engine.Services.Odyle;
using Hawkeye.Engine.Services.Timed;
using Hawkeye.Engine.Settings;
using Xunit;

namespace Hawkeye.Tests;

/// <summary>
/// One skill tracker layout per character (v0.2.71; owner, 2026-12-18: "per char layout for skill tracker? So for example
/// when i switch to alts i dont see all the chosen skills on my ranger when im on a cleric").
/// </summary>
public sealed class TrackerLayoutTests : IDisposable
{
    private readonly string settingsPath = Path.Combine(Path.GetTempPath(), $"hawkeye-layouts-{Guid.NewGuid():N}.json");
    private readonly string charsPath = Path.Combine(Path.GetTempPath(), $"hawkeye-layouts-chars-{Guid.NewGuid():N}.json");

    public void Dispose()
    {
        foreach (var p in new[] { settingsPath, charsPath })
            if (File.Exists(p)) File.Delete(p);
    }

    // The owner's list before v0.2.71 (2026-12-18): Ranger skills on, the class 15 and 17 ones switched off by hand
    // while on the Ranger. Plus a potion.
    private static HawkeyeSettings OwnersList() => new()
    {
        TrackedSkills =
        [
            new() { SkillId = 14010000, Left = 1627, Top = 621 },
            new() { SkillId = 14090000, Mode = TrackMode.Buff },
            new() { SkillId = 17060000, Active = false },
            new() { SkillId = 15060000, Active = false },
            new() { SkillId = 15040000, Active = false },
            new() { SkillId = 2020101 },
        ],
    };

    [Fact]
    public void OldSkills_GoToTheFirstCharacterOfTheirClass_SwitchedOn()
    {
        var s = OwnersList();
        Assert.Equal(3, TrackerLayouts.Claim(s, "Ranger", 14));       // two Ranger skills and the potion
        Assert.Equal([14010000, 14090000, 2020101], s.TrackedFor("Ranger").Select(t => t.SkillId));
        var deadshot = s.FindTracked("Ranger", 14010000)!;
        Assert.Equal((1627d, 621d), (deadshot.Left!.Value, deadshot.Top!.Value));   // its spot kept
        Assert.Equal(TrackMode.Buff, s.FindTracked("Ranger", 14090000)!.Mode);

        Assert.Equal(1, TrackerLayouts.Claim(s, "Cleric", 17));
        Assert.True(s.FindTracked("Cleric", 17060000)!.Active);           // was off only to hide it on the Ranger
        Assert.Equal(0, TrackerLayouts.Claim(s, "SecondRanger", 14));   // already taken
        Assert.Empty(s.TrackedFor("SecondRanger"));
        Assert.Equal(0, TrackerLayouts.Claim(s, "Unknown", 0));          // class not known yet: waits
        Assert.Equal(2, s.TrackedFor("").Count());                       // the class 15 ones wait for their character
    }

    [Fact]
    public void ACharacterKeepsAtMostTen()
    {
        var s = new HawkeyeSettings();
        for (int i = 0; i < 12; i++) s.TrackedSkills.Add(new TrackedSkill { SkillId = 14010000 + i * 10000 });
        Assert.Equal(TrackerLayouts.MaxPerCharacter, TrackerLayouts.Claim(s, "Ranger", 14));
        Assert.Equal(2, s.TrackedFor("").Count());
    }

    [Fact]
    public void SwitchingCharacter_ShowsThatCharactersLayout_AndIsRemembered()
    {
        File.WriteAllText(charsPath, """[{"Name":"Ranger","ClassId":14},{"Name":"Cleric","ClassId":17}]""");
        var settings = new SettingsService(settingsPath);
        settings.Update(s => s.TrackedSkills = OwnersList().TrackedSkills);
        var entities = new EntityTracker();
        var layouts = new TrackerLayouts(settings, entities, new OdyleTracker(entities, charsPath));
        Assert.Equal("", layouts.Character);
        Assert.Equal(6, settings.Current.TrackedFor("").Count());          // before any character: the old list as it was

        entities.SetSessionPlayerName(1, "Ranger", 0, isUser: true);
        Assert.Equal("Ranger", layouts.Character);
        Assert.Equal(3, settings.Current.TrackedFor("Ranger").Count());

        entities.SetSessionPlayerName(2, "Cleric", 0, isUser: true);
        Assert.Equal("Cleric", layouts.Character);
        Assert.Equal([17060000], settings.Current.TrackedFor("Cleric").Select(t => t.SkillId));
        settings.Update(s => s.TrackedSkills.Add(new TrackedSkill { SkillId = 14010000, Character = "Cleric" }));   // same skill, own entry
        Assert.Null(settings.Current.FindTracked("Cleric", 14010000)!.Left);
        Assert.Equal(1627d, settings.Current.FindTracked("Ranger", 14010000)!.Left);

        Assert.Equal("Cleric", new SettingsService(settingsPath).Current.TrackerCharacter);   // saved for the next start
    }

    // v0.2.74 (owner, 2026-12-21: "can the always show skill tracker be also per alt so i have it always on for some
    // chars and not for others?").
    [Fact]
    public void AlwaysShow_IsPerCharacter_AndOthersKeepTheOldSwitch()
    {
        var settings = new SettingsService(settingsPath);
        settings.Update(s => s.TrackerAlwaysVisible = true);   // the one switch of before
        Assert.True(settings.Current.AlwaysShowFor("Ranger"));
        Assert.True(settings.Current.AlwaysShowFor(""));

        settings.Update(s => s.TrackerAlwaysShowFor["Cleric"] = false);
        Assert.False(settings.Current.AlwaysShowFor("Cleric"));
        Assert.True(settings.Current.AlwaysShowFor("Ranger"));

        settings.Update(s => { s.TrackerAlwaysVisible = false; s.TrackerAlwaysShowFor["Ranger"] = true; });
        var reloaded = new SettingsService(settingsPath).Current;   // kept across a restart
        Assert.True(reloaded.AlwaysShowFor("Ranger"));
        Assert.False(reloaded.AlwaysShowFor("Cleric"));
        Assert.False(reloaded.AlwaysShowFor("Sorcerer"));   // not set: the old switch, now off
    }
}

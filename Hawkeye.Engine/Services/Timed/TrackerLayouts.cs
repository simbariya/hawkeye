using Hawkeye.Engine.Services.Entity;
using Hawkeye.Engine.Services.Odyle;
using Hawkeye.Engine.Settings;

namespace Hawkeye.Engine.Services.Timed
{
    /// <summary>
    /// One skill tracker layout per character (v0.2.71; owner, 2026-12-18: "per char layout for skill tracker? So for
    /// example when i switch to alts i dont see all the chosen skills on my ranger when im on a cleric"). Each
    /// <see cref="TrackedSkill"/> names its character; the tracker shows the skills of
    /// <see cref="HawkeyeSettings.TrackerCharacter"/>, which follows the character the game says you are on
    /// (<see cref="EntityTracker.CurrentUserNamed"/>) and is saved, so the last one's icons show at start-up.
    /// <para>Skills tracked before v0.2.71 have no character. Each goes to the first character of its class that Hawkeye
    /// sees (a skill id's class is its first two digits: 14xxxxxx Ranger, the same numbers as the characters' classes),
    /// switched on, since unticking was how skills were kept off other characters until now. Potions and other skills of
    /// no class go with the first character that takes any.</para>
    /// </summary>
    public sealed class TrackerLayouts
    {
        /// <summary>Most skills one character tracks.</summary>
        public const int MaxPerCharacter = 10;

        private readonly ISettingsService settings;
        private readonly EntityTracker entities;
        private readonly OdyleTracker odyle;

        public TrackerLayouts(ISettingsService settings, EntityTracker entities, OdyleTracker odyle)
        {
            this.settings = settings;
            this.entities = entities;
            this.odyle = odyle;
            entities.CurrentUserNamed += OnNamed;
            odyle.Changed += (_, _) => ClaimForCurrent();   // a character's class can be learned after its name
            ClaimForCurrent();
        }

        /// <summary>The character whose layout is shown ("" until one is known).</summary>
        public string Character => settings.Current.TrackerCharacter;

        private void OnNamed(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.StartsWith("Player_", StringComparison.Ordinal)) return;
            if (name == Character) { ClaimForCurrent(); return; }
            int classId = ClassOf(name);
            settings.Update(s =>
            {
                s.TrackerCharacter = name;
                Claim(s, name, classId);
            });
        }

        private void ClaimForCurrent()
        {
            var name = Character;
            if (name.Length == 0) return;
            int classId = ClassOf(name);
            if (classId == 0 || !HasClaimable(settings.Current, classId)) return;
            settings.Update(s => Claim(s, name, classId));
        }

        private int ClassOf(string name)
        {
            int known = odyle.Characters.FirstOrDefault(c => c.Name == name)?.ClassId ?? 0;
            return known != 0 ? known : name == entities.CurrentUserName ? entities.CurrentUserClassId : 0;
        }

        /// <summary>A class skill (potions and the like are below 10,000,000, as in the skill picker).</summary>
        public static bool IsClassSkill(int skillId) => skillId > 10_000_000;

        public static int ClassOfSkill(int skillId) => skillId / 1_000_000;

        private static bool HasClaimable(HawkeyeSettings s, int classId) =>
            s.TrackedSkills.Any(t => t.Character.Length == 0 && IsClassSkill(t.SkillId) && ClassOfSkill(t.SkillId) == classId);

        /// <summary>
        /// Gives <paramref name="character"/> (of class <paramref name="classId"/>) the skills tracked before v0.2.71 that
        /// are of its class, plus the class-less ones (potions) if it takes any, switched on, up to
        /// <see cref="MaxPerCharacter"/>. Returns how many it took.
        /// </summary>
        public static int Claim(HawkeyeSettings s, string character, int classId)
        {
            if (character.Length == 0 || classId == 0 || !HasClaimable(s, classId)) return 0;
            int room = MaxPerCharacter - s.TrackedFor(character).Count();
            var legacy = s.TrackedSkills.Where(t => t.Character.Length == 0).ToList();
            var take = legacy.Where(t => IsClassSkill(t.SkillId) && ClassOfSkill(t.SkillId) == classId)
                .Concat(legacy.Where(t => !IsClassSkill(t.SkillId)))
                .Where(t => s.FindTracked(character, t.SkillId) is null)
                .Take(Math.Max(0, room))
                .ToList();
            foreach (var t in take)
            {
                t.Character = character;
                t.Active = true;
            }
            return take.Count;
        }
    }
}

using Hawkeye.Engine.Services.Skills;

namespace Hawkeye.Engine.Services.Timed
{
    /// <summary>
    /// Skills with charges (v0.2.74; owner, 2026-12-22, on the brawler: "when tracking focused block, i want to see how
    /// many uses there is left as there are max 3 uses, and if lvl 20, and needs to track cooldown of each use as well").
    ///
    /// The game's cast message (0x3802) for such a skill has no cooldown (0). Instead it says how many charges are LEFT
    /// after this use (0 when the field is missing) and how long until the next one comes back. Charges come back one
    /// after another, each taking the full recharge: in the 2026-12-22 recording a cast from 2 of 2 always said
    /// "1 left, 9,050 ms", and a second cast 1.1 s later "0 left, 7,950 ms". So two numbers per cast give the state at
    /// any moment. About 20 skills in every class work this way (Judgment 5 charges, Healing Light 3, Marking Shot 2...);
    /// before this they never showed a timer at all, because a cast with cooldown 0 was taken for a potion.
    ///
    /// The max is learned from the casts (charges left + 1, the highest seen), and for Focused Block from your skill
    /// level too: 2 charges, 3 at level 20 (owner). A new skill list (it comes at every teleport, the arena raises every
    /// level to 20) forgets the learned maxes, so the arena's 3 do not stay after it.
    /// </summary>
    public sealed class SkillCharges
    {
        public readonly record struct State(int Max, int Available, TimeSpan NextIn, TimeSpan Recharge)
        {
            public bool Recharging => Available < Max;
            /// <summary>How far the charge coming back is, 0 (just started) to 1 (back).</summary>
            public double Progress => Recharge > TimeSpan.Zero && Recharging
                ? Math.Clamp(1 - NextIn.TotalMilliseconds / Recharge.TotalMilliseconds, 0, 1) : 1;
        }

        private sealed class Entry
        {
            public int Left;            // charges left right after the last cast
            public DateTime NextAtUtc;  // when the next one comes back
            public TimeSpan Recharge;   // how long one charge takes
            public int SeenMax;         // the most charges the game has shown
        }

        /// <summary>Focused Block (brawler): 2 charges, 3 at level 20 (owner, 2026-12-22).</summary>
        public const int FocusedBlock = 19350000;

        private readonly Lock gate = new();
        private readonly Dictionary<int, Entry> entries = new();
        private readonly SkillLevels? levels;
        private readonly Func<DateTime> clock;

        public SkillCharges(SkillLevels? levels = null, Func<DateTime>? clock = null)
        {
            this.levels = levels;
            this.clock = clock ?? (() => DateTime.UtcNow);
            if (levels is not null)
                levels.Changed += (_, _) => { lock (gate) foreach (var e in entries.Values) e.SeenMax = 0; };
        }

        /// <summary>The most charges a skill can hold, from what is known about it (null: nothing known).</summary>
        public static int? KnownMax(int skillId, int? level) => skillId switch
        {
            FocusedBlock => level >= 20 ? 3 : 2,
            _ => null,
        };

        /// <summary>Your cast of a skill with charges: <paramref name="left"/> after it, the next back in <paramref name="nextIn"/>.</summary>
        public void OnCast(int skillId, int left, TimeSpan nextIn)
        {
            var now = clock();
            lock (gate)
            {
                if (!entries.TryGetValue(skillId, out var e)) entries[skillId] = e = new Entry();
                e.SeenMax = Math.Max(e.SeenMax, left + 1);
                int max = MaxOf(skillId, e);
                // A cast from full starts a fresh recharge, so its time is the whole length. Otherwise the time is what
                // is left of the one already running, never more than the whole (unless a buff changed it: take it).
                if (left + 1 >= max || e.Recharge <= TimeSpan.Zero || nextIn > e.Recharge) e.Recharge = nextIn;
                e.Left = Math.Max(0, left);
                e.NextAtUtc = now + nextIn;
            }
        }

        /// <summary>Whether the game has shown this skill with charges.</summary>
        public bool Has(int skillId)
        {
            lock (gate) return entries.ContainsKey(skillId);
        }

        /// <summary>The charges now, or null if this skill has not been cast with charges.</summary>
        public State? Get(int skillId)
        {
            var now = clock();
            lock (gate)
            {
                if (!entries.TryGetValue(skillId, out var e)) return null;
                int max = MaxOf(skillId, e);
                int have = Math.Min(e.Left, max);
                var next = e.NextAtUtc;
                if (have < max && now >= next)
                {
                    long back = e.Recharge > TimeSpan.Zero ? 1 + (long)((now - next).Ticks / e.Recharge.Ticks) : max;
                    have = (int)Math.Min(max, have + back);
                    next += TimeSpan.FromTicks(e.Recharge.Ticks * Math.Min(back, max));
                }
                return have >= max
                    ? new State(max, max, TimeSpan.Zero, e.Recharge)
                    : new State(max, have, next - now, e.Recharge);
            }
        }

        /// <summary>For "Preview timers" in Settings: two charges used, the first on its way back.</summary>
        public void Preview(int skillId, int max, TimeSpan recharge)
        {
            var now = clock();
            lock (gate)
            {
                if (!entries.TryGetValue(skillId, out var e)) entries[skillId] = e = new Entry();
                e.SeenMax = Math.Max(e.SeenMax, max);
                e.Recharge = recharge;
                e.Left = Math.Max(0, MaxOf(skillId, e) - 2);
                e.NextAtUtc = now + recharge;
            }
        }

        public void Clear()
        {
            lock (gate) entries.Clear();
        }

        private int MaxOf(int skillId, Entry e) =>
            Math.Max(Math.Max(1, e.SeenMax), KnownMax(skillId, levels?.LevelOf(skillId)) ?? 0);
    }
}

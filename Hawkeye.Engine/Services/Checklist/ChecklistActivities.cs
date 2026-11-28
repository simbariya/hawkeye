namespace Hawkeye.Engine.Services.Checklist
{
    public enum ChecklistReset { Daily, Weekly }

    /// <summary>Character: each character has its own count. Server: one count shared by your characters on a server.</summary>
    public enum ChecklistScope { Character, Server }

    /// <summary>
    /// One column of the weekly checklist. <paramref name="Goal"/> is the full count; <paramref name="MainGoal"/> (when
    /// above 0) replaces it on the character marked as your main on that server. <paramref name="Milestones"/> are
    /// counts that pay a reward on the way (shown lighter until the goal).
    /// </summary>
    public sealed record ChecklistActivity(string Id, string Short, string Name, string Tip, ChecklistReset Reset,
        ChecklistScope Scope, int Goal, int MainGoal = 0, int[]? Milestones = null)
    {
        public int GoalFor(bool main) => main && MainGoal > 0 ? MainGoal : Goal;

        /// <summary>The highest milestone reached at <paramref name="value"/> (0 if none).</summary>
        public int MilestoneAt(int value) => Milestones?.Where(m => m <= value).DefaultIfEmpty(0).Max() ?? 0;
    }

    /// <summary>
    /// The activities, as the owner listed them (2026-11-28): "Ascension Trial 3/3. Shugo event either 3, 6 or 9 (they
    /// give 20k AP for a milestone ...). Transcendence 10 (3/6/10 milestones for 4 sync stones each) runs for the sync
    /// stones. Battlefield 3 wins for AP and medals. Daily Duty quests (5 per server). Weekly commands (12 per server).
    /// Weekly Abyss commands (20 per server). Check for supply requests daily and weekly on all chars ... Nightmare
    /// tickets ... Corridors (... Thursday and Saturday ...)", and "Morph 4 Odyle on each alt + 16 extra on the main and
    /// buy 4 odyle from the shop on each alt and 16 extra that is server wide on the main", and "collect 30 odyle on each
    /// alt" (weekly assumed; not said). Nightmare tickets are a
    /// count of their own (<see cref="NightmareTickets"/>), not a column here.
    /// </summary>
    public static class ChecklistActivities
    {
        public static readonly IReadOnlyList<ChecklistActivity> All =
        [
            new("ascension", "Asc", "Ascension Trial", "Ascension Trial: 3 entries a week", ChecklistReset.Weekly, ChecklistScope.Character, 3),
            new("shugo", "Shugo", "Shugo event", "Shugo event: 20k AP at 3, 6 and 9 runs", ChecklistReset.Weekly, ChecklistScope.Character, 9, Milestones: [3, 6, 9]),
            new("transcendence", "Trans", "Transcendence", "Transcendence: 4 sync stones each at 3, 6 and 10 runs", ChecklistReset.Weekly, ChecklistScope.Character, 10, Milestones: [3, 6, 10]),
            new("battlefield", "BF", "Battlefield", "Battlefield: 3 wins a week for AP and medals", ChecklistReset.Weekly, ChecklistScope.Character, 3),
            new("duty", "Duty", "Daily Duty quests", "Daily Duty quests: 5 a day, shared by your characters on this server", ChecklistReset.Daily, ChecklistScope.Server, 5),
            new("commands", "Cmd", "Weekly commands", "Weekly commands: 12 a week, shared by your characters on this server", ChecklistReset.Weekly, ChecklistScope.Server, 12),
            new("abyss", "Abyss", "Weekly Abyss commands", "Weekly Abyss commands: 20 a week, shared by your characters on this server", ChecklistReset.Weekly, ChecklistScope.Server, 20),
            new("morph", "Morph", "Morph Odyle", "Morph Odyle: 4 a week on each character, 20 on your main (16 extra for the server)", ChecklistReset.Weekly, ChecklistScope.Character, 4, MainGoal: 20),
            new("shop", "Shop", "Buy Odyle", "Buy Odyle from the shop: 4 a week on each character, 20 on your main (16 extra for the server)", ChecklistReset.Weekly, ChecklistScope.Character, 4, MainGoal: 20),
            new("collect", "Ody 30", "Collect 30 Odyle", "Collect 30 Odyle on this character", ChecklistReset.Weekly, ChecklistScope.Character, 1),
            new("supply-day", "Sup D", "Daily supply requests", "Daily supply requests checked", ChecklistReset.Daily, ChecklistScope.Character, 1),
            new("supply-week", "Sup W", "Weekly supply requests", "Weekly supply requests checked", ChecklistReset.Weekly, ChecklistScope.Character, 1),
            new("corridor-thu", "Cor Th", "Corridor (Thursday)", "Corridor on Thursday: before the next siege", ChecklistReset.Weekly, ChecklistScope.Character, 1),
            new("corridor-sat", "Cor Sa", "Corridor (Saturday)", "Corridor on Saturday: before the next siege", ChecklistReset.Weekly, ChecklistScope.Character, 1),
        ];

        public static ChecklistActivity? Find(string id) => All.FirstOrDefault(a => a.Id == id);
    }

    /// <summary>
    /// When the game's counters reset. Global servers: every day at 07:00 UTC, the weekly ones on Wednesday at that
    /// time (community guides, 2026-11-28; NC has not published one master time). Not checked in game yet.
    /// </summary>
    public static class ChecklistResets
    {
        public static readonly TimeSpan ResetUtc = TimeSpan.FromHours(7);
        public const DayOfWeek WeeklyDay = DayOfWeek.Wednesday;

        /// <summary>The last daily reset at or before <paramref name="nowUtc"/>.</summary>
        public static DateTime DailyStart(DateTime nowUtc)
        {
            var today = DateTime.SpecifyKind(nowUtc.Date, DateTimeKind.Utc) + ResetUtc;
            return nowUtc >= today ? today : today.AddDays(-1);
        }

        /// <summary>The last weekly reset at or before <paramref name="nowUtc"/>.</summary>
        public static DateTime WeeklyStart(DateTime nowUtc)
        {
            var d = DailyStart(nowUtc);
            while (d.DayOfWeek != WeeklyDay) d = d.AddDays(-1);
            return d;
        }

        public static DateTime Start(ChecklistReset reset, DateTime nowUtc) =>
            reset == ChecklistReset.Daily ? DailyStart(nowUtc) : WeeklyStart(nowUtc);

        public static DateTime NextDaily(DateTime nowUtc) => DailyStart(nowUtc).AddDays(1);
        public static DateTime NextWeekly(DateTime nowUtc) => WeeklyStart(nowUtc).AddDays(7);

        /// <summary>How many daily resets happened in (fromUtc, toUtc].</summary>
        public static int DailyResetsBetween(DateTime fromUtc, DateTime toUtc) =>
            toUtc <= fromUtc ? 0 : (int)Math.Round((DailyStart(toUtc) - DailyStart(fromUtc)).TotalDays);
    }

    /// <summary>
    /// Nightmare tickets: 2 a day per character, stored up to 14; any more are lost (owner: "so we know when nightmare
    /// tickets are full 14/14 so they don't burn"). Guides say 2 a day; that they come at the daily reset is assumed.
    /// </summary>
    public static class NightmareTickets
    {
        public const int Cap = 14;
        public const int PerDay = 2;

        /// <summary>Tickets now, from the count you set and the daily resets since. Estimated: at least one was added.</summary>
        public static (int Count, bool Estimated) Estimate(int setCount, DateTime setAtUtc, DateTime nowUtc)
        {
            int days = ChecklistResets.DailyResetsBetween(setAtUtc, nowUtc);
            return (Math.Min(Cap, setCount + days * PerDay), days > 0 && setCount < Cap);
        }
    }
}

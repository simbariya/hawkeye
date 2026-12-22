namespace Hawkeye.Engine.Services.Checklist
{
    /// <summary>When a count clears: every day, every Wednesday, or at every siege (Thursday and Saturday, v0.2.45).</summary>
    public enum ChecklistReset { Daily, Weekly, Siege }

    /// <summary>
    /// Character: each character has its own count. Server: one count for the server, done on your main and shown only
    /// on its row (v0.2.45; owner: "you can only do per server ... I tend to do them on the main only"). Shared: one
    /// count for the server, shown and counted on every character's row (v0.2.49; owner: "daily dungeon is server wide,
    /// so count it across all characters").
    /// </summary>
    public enum ChecklistScope { Character, Server, Shared }

    /// <summary>
    /// One column of the checklist. <paramref name="Name"/> is its heading (short, may wrap to two lines) under the group
    /// heading <paramref name="Group"/>. <paramref name="Goal"/> is the full count; <paramref name="MainGoal"/> (when
    /// above 0) replaces it on your main. <paramref name="Milestones"/> are counts that pay a reward on the way.
    /// <paramref name="QuestId"/> (when not 0, v0.2.65): the game's quest counter that fills it in by itself
    /// (<see cref="QuestProgressParser"/>); negative for a purchase limit (v0.2.72, <see cref="ShopLimitParser"/>).
    /// <paramref name="AccountQuestId"/> (when not 0, v0.2.73): the game's account-wide counter for the main's extra
    /// (MainGoal minus Goal): on the main the column reads the character's count plus this one.
    /// <paramref name="Percent"/> (v0.2.74): shown as the percent of the goal, a click fills it or clears it, and the
    /// history counts it as one box, done at the goal (Kinah: a count to 1 million).
    /// </summary>
    public sealed record ChecklistActivity(string Id, string Group, string Name, string Tip, ChecklistReset Reset,
        ChecklistScope Scope, int Goal, int MainGoal = 0, int[]? Milestones = null, int QuestId = 0, int AccountQuestId = 0, bool Percent = false)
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
    /// tickets ... Corridors (abyss instance ... important to complete them on all alts before the next siege)", "Morph 4
    /// Odyle on each alt + 16 extra on the main and buy 4 odyle from the shop on each alt and 16 extra that is server
    /// wide on the main", "collect 30 odyle on each alt" (weekly assumed), and "daily 1million kinah cap per alt farmed
    /// ... just a check box". Nightmare tickets are a count of their own (<see cref="NightmareTickets"/>). Listed in
    /// display order, by group.
    /// </summary>
    public static class ChecklistActivities
    {
        public const string Weekly = "WEEKLY", Odyle = "ODYLE (WEEKLY)", Daily = "DAILY", MainOnly = "MAIN ONLY", Siege = "SIEGE";

        /// <summary>Filled from the game's counter 101 (v0.2.65), not a quest: <see cref="WeeklyChecklist.OnGameDailyDungeon"/>.</summary>
        public const string DailyDungeonId = "daily-dungeon";

        /// <summary>Filled from the game's Daily Duty board (v0.2.68): <see cref="WeeklyChecklist.OnGameDailyDuty"/>.</summary>
        public const string DailyDutyId = "duty";

        /// <summary>A column the game fills in (v0.2.65): a quest counter, Daily Dungeon's entries, Supply Requests (counted as handed in) or Daily Duty (v0.2.68).</summary>
        public static bool FromGame(ChecklistActivity a) => a.QuestId != 0 || a.Id is DailyDungeonId or DailyDutyId or "supply-day" or "supply-week";

        /// <summary>
        /// The game's weekly quest numbers. Season 2 (patch of 2026-12-16) renumbered them: the third digit went from 2 to
        /// 4 (234211300 became 234411300 and so on), and the old numbers are no longer in the game's list, so from 12-16
        /// nothing was read until v0.2.71. Found in the owner's 12-16 to 12-18 recordings: Collect Odyle 234411300 counted
        /// 1 to 30 one gather at a time (12-18 01:36 to 01:55); Shugo 234411700 moved at five past each hour (0 to 9, rewards
        /// claimed 1 to 3); Transcendence 232410900 counted 1 to 10. Battlefield 234411600 is in every list at 0 (no
        /// battlefield played since the patch: not seen moving). Ascension: the old trial quest (234210800) is gone, its
        /// 2344108xx twin does not exist; 234411200 is in every character's list, 1 on the main only (12-16 10:12, the week
        /// the owner ticked one trial) and 0 on the alts, which fits the owner's "ascension trial became now server wide, so
        /// just need to do 3 times on the main". Likely, not proven by a trial seen live.
        /// </summary>
        public static class Quests
        {
            public const int Ascension = 234411200, Shugo = 234411700, Transcendence = 232410900, Battlefield = 234411600,
                CollectOdyle = 234411300;

            /// <summary>
            /// Field bosses, 5 a week (v0.2.71; owner, 2026-12-18: "5 field bosses on each character - need this for sync
            /// stones"). On the main it went 2, 3, 4 at 02:25:51, 02:28:05, 02:30:47 on 12-17, each about 50 s before
            /// Hawkeye saved the fights with Kernon of the West, Neikel of the East and Rotten Kutar (field bosses 2100050,
            /// 2100003, 2100040; a fight is saved about that long after it ends), then 5 at 02:35:36; the 12-18 lists show 5 with 5 rewards
            /// claimed. Still 5 after the 12-18 daily reset: weekly.
            /// </summary>
            public const int FieldBosses = 234411800;

            /// <summary>
            /// Odyle bought from the shop, 4 a week on each character (v0.2.72): the game's purchase limit 100339
            /// (<see cref="ShopLimitParser"/>), not a quest; went 0 to 4 at 14:07:14 on 12-18 as the owner "just bought 4
            /// character odyle from the shop".
            /// </summary>
            public const int BuyOdyle = -100339;

            /// <summary>
            /// Odyle morphed, 4 a week on each character (v0.2.72): the weekly count of morph recipe 31070002
            /// (<see cref="MorphParser"/>), not a quest; 4 made and 4 this week at 14:42:38 on 12-18 as the owner "just
            /// morphed 4 on sorc".
            /// </summary>
            public const int MorphOdyle = -31070002;

            /// <summary>
            /// The 16 more Odyle bought on the account, on top of each character's 4 (v0.2.73): purchase limit 100340,
            /// next to 100339 in the list; went 0 to 1 at 16:14:27 on 12-18 on the main, seconds after its own 4 (owner:
            /// "the 0/16 is the account wide").
            /// </summary>
            public const int AccountBuyOdyle = -100340;

            /// <summary>
            /// The 16 more Odyle morphed on the account (v0.2.73): morph recipe 31070001. Its count is in the morph
            /// window's first list (the account's; 31070002 is in the second, the character's) and in a morph's result
            /// in the slot before the character's count (<see cref="MorphParser"/>): 1 made, 1 there, at 16:15:15 on 12-18.
            /// </summary>
            public const int AccountMorphOdyle = -31070001;

            /// <summary>
            /// The bound Kinah gained today (v0.2.74): not a game number but the 0xFFA7 total (<see cref="BoundKinahParser"/>),
            /// carried like the others. Negative and below every limit (6 digits) and recipe (8 digits).
            /// </summary>
            public const int BoundKinah = -1;
        }

        /// <summary>
        /// A purchase limit as a column's <see cref="ChecklistActivity.QuestId"/>: negative, so it never meets a quest's
        /// number. Limits have 6 digits and morph recipes 8 (<see cref="MorphRecipe"/>), so those never meet either.
        /// </summary>
        public static int ShopLimit(int limitId) => -limitId;

        /// <summary>A morph recipe's weekly count as a column's <see cref="ChecklistActivity.QuestId"/>: negative, like <see cref="ShopLimit"/>.</summary>
        public static int MorphRecipe(int recipe) => -recipe;

        public static readonly IReadOnlyList<ChecklistActivity> All =
        [
            // v0.2.65: read from the game's quest counter (owner, 2026-12-10: "should go from 0/3 to 1/3. The missions go
            // in 3 batches /3 /6 and /9"; it moved 0 to 1 as the run ended). Number: see Quests.
            new("shugo", Weekly, "Shugo Event", "Shugo event runs: 20k AP at 3, 6 and 9. Read from the game", ChecklistReset.Weekly, ChecklistScope.Character, 9, Milestones: [3, 6, 9], QuestId: Quests.Shugo),
            // v0.2.65 (owner, 2026-12-10: "transcendence is 0/3-6-10, battlfield wins are probably all trackable the same
            // way"). Matched on the 2026-12-06 recordings' login lists against the owner's own ticks that week.
            new("transcendence", Weekly, "Transcen­dence", "Transcendence runs: 4 sync stones each at 3, 6 and 10. Read from the game", ChecklistReset.Weekly, ChecklistScope.Character, 10, Milestones: [3, 6, 10], QuestId: Quests.Transcendence),
            new("field-boss", Weekly, "Field Bosses", "Field bosses: 5 a week for sync stones. Read from the game", ChecklistReset.Weekly, ChecklistScope.Character, 5, QuestId: Quests.FieldBosses),
            new("battlefield", Weekly, "Battlefield Wins", "Battlefield: 3 wins for AP and medals. Read from the game", ChecklistReset.Weekly, ChecklistScope.Character, 3, QuestId: Quests.Battlefield),
            // Owner, 2026-11-28: "there are always 10 daily and 10 weekly ... have a tracker for 0/10" (v0.2.46; a tick before).
            // Owner, 2026-11-28: "daily dungeon which is 14/14 entries renewed every week, so it's a weekly check to do all 14".
            new("daily-dungeon", Weekly, "Daily Dungeon", "Daily Dungeon: 14 white entries a week for the server, shared by all your characters there (blue ones not counted). Read from the game", ChecklistReset.Weekly, ChecklistScope.Shared, 14),
            new("supply-week", Weekly, "Supply Requests", "Weekly supply requests (Weekly tab): 10. Each full card counts as you hand it in; click for ones done while Hawkeye was off", ChecklistReset.Weekly, ChecklistScope.Character, 10),
            // v0.2.72: the 4 a character can morph and buy are read from the game (Quests.MorphOdyle, Quests.BuyOdyle).
            // v0.2.73: the main's 16 extra are the account's counters (Quests.AccountMorphOdyle, Quests.AccountBuyOdyle),
            // added to the main's own 4 wherever they were done.
            new("morph", Odyle, "Morph", "Morph Odyle: 4 on each character, plus 16 for the account on your main (20). Read from the game as you morph, or open the morph window", ChecklistReset.Weekly, ChecklistScope.Character, 4, MainGoal: 20, QuestId: Quests.MorphOdyle, AccountQuestId: Quests.AccountMorphOdyle),
            new("shop", Odyle, "Buy", "Buy Odyle from the shop: 4 on each character, plus 16 for the account on your main (20). Read from the game", ChecklistReset.Weekly, ChecklistScope.Character, 4, MainGoal: 20, QuestId: Quests.BuyOdyle, AccountQuestId: Quests.AccountBuyOdyle),
            // v0.2.65 (owner, 2026-12-10: "can we make it more automated ... gather 30 odyle is a quest for abyss"; "there
            // are 3 levels /10 /20 and /30"): a count to 30, read from the game's quest counter (Quests.CollectOdyle).
            new("collect", Odyle, "Collect", "Collect Odyle quest: 30, rewards at 10, 20 and 30. Read from the game", ChecklistReset.Weekly, ChecklistScope.Character, 30, Milestones: [10, 20, 30], QuestId: Quests.CollectOdyle),
            // v0.2.74 (owner, 2026-12-19: "there is an actual tracker in game for 1mil bound kinah daily gain limit ...
            // think we can make that automatic also showing the % instead of the tickbox?"): read from the game.
            new("kinah", Daily, "Kinah 1M", "Bound Kinah gained today, against the daily 1 million cap. Read from the game as you gain it; click to mark it full", ChecklistReset.Daily, ChecklistScope.Character, BoundKinahParser.DailyCap, QuestId: Quests.BoundKinah, Percent: true),
            new("supply-day", Daily, "Supply Requests", "Daily supply requests (Emergency tab): 10. Each full card counts as you hand it in; click for ones done while Hawkeye was off", ChecklistReset.Daily, ChecklistScope.Character, 10),
            // v0.2.71 (owner, 2026-12-18: "ascension trial became now server wide, so just need to do 3 times on the
            // main"): one count per server on the main's row, read only from the main's quest list (the alts read 0).
            new("ascension", MainOnly, "Ascension Trial", "Ascension Trial: 3 a week for the server, done on your main. Read from the game", ChecklistReset.Weekly, ChecklistScope.Server, 3, QuestId: Quests.Ascension),
            new("duty", MainOnly, "Daily Duty", "Daily Duty quests: 5 a day for the server. Read from the game as you complete them", ChecklistReset.Daily, ChecklistScope.Server, 5),
            new("commands", MainOnly, "Commands", "Weekly commands: 12 a week for the server", ChecklistReset.Weekly, ChecklistScope.Server, 12),
            new("abyss", MainOnly, "Abyss Commands", "Weekly Abyss commands: 20 a week for the server", ChecklistReset.Weekly, ChecklistScope.Server, 20),
            new("corridor", Siege, "Corridor", "Corridor done before the next siege", ChecklistReset.Siege, ChecklistScope.Character, 1),
        ];

        public static ChecklistActivity? Find(string id) => All.FirstOrDefault(a => a.Id == id);

        private static readonly HashSet<int> QuestIds = All.SelectMany(a => new[] { a.QuestId, a.AccountQuestId }).Where(id => id != 0).ToHashSet();
        private static readonly HashSet<int> AccountIds = All.Where(a => a.AccountQuestId != 0).Select(a => a.AccountQuestId).ToHashSet();

        /// <summary>A quest counter some column follows (v0.2.65), an account counter included (v0.2.73).</summary>
        public static bool QuestTracked(int questId) => QuestIds.Contains(questId);

        /// <summary>An account-wide counter (v0.2.73): the same on every character, added to the main's own.</summary>
        public static bool AccountCounter(int questId) => AccountIds.Contains(questId);
    }

    /// <summary>
    /// When the game's counters reset. Global servers: every day at 07:00 UTC, the weekly ones on Wednesday at that
    /// time (community guides, 2026-11-28; NC has not published one master time). Sieges, which reset the Corridor: 21:00
    /// UK time on Thursday and Saturday (owner, 2026-11-28: "The corridors don't reset every wednesday - only when the
    /// siege happens, which is 9pm UK time on Thursday and Saturday"; UK time, so it follows summer time).
    /// </summary>
    public static class ChecklistResets
    {
        public static readonly TimeSpan ResetUtc = TimeSpan.FromHours(7);
        public const DayOfWeek WeeklyDay = DayOfWeek.Wednesday;
        public static readonly TimeSpan SiegeTime = TimeSpan.FromHours(21);
        public static readonly DayOfWeek[] SiegeDays = [DayOfWeek.Thursday, DayOfWeek.Saturday];

        private static readonly TimeZoneInfo Uk = FindUk();

        private static TimeZoneInfo FindUk()
        {
            foreach (var id in new[] { "GMT Standard Time", "Europe/London" })
                try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch (Exception) { /* try the next name */ }
            return TimeZoneInfo.Utc;
        }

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

        /// <summary>The siege at <paramref name="ukDate"/> (a UK date), in UTC.</summary>
        private static DateTime SiegeOn(DateTime ukDate) =>
            TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(ukDate.Date + SiegeTime, DateTimeKind.Unspecified), Uk);

        /// <summary>The last siege at or before <paramref name="nowUtc"/>.</summary>
        public static DateTime SiegeStart(DateTime nowUtc)
        {
            var ukToday = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, Uk).Date;
            for (int back = 0; back <= 7; back++)
            {
                var day = ukToday.AddDays(-back);
                if (SiegeDays.Contains(day.DayOfWeek) && SiegeOn(day) is var at && at <= nowUtc) return at;
            }
            return nowUtc.AddDays(-7);
        }

        /// <summary>The next siege after <paramref name="nowUtc"/>.</summary>
        public static DateTime NextSiege(DateTime nowUtc)
        {
            var ukToday = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, Uk).Date;
            for (int ahead = 0; ahead <= 7; ahead++)
            {
                var day = ukToday.AddDays(ahead);
                if (SiegeDays.Contains(day.DayOfWeek) && SiegeOn(day) is var at && at > nowUtc) return at;
            }
            return nowUtc.AddDays(7);
        }

        public static DateTime Start(ChecklistReset reset, DateTime nowUtc) => reset switch
        {
            ChecklistReset.Daily => DailyStart(nowUtc),
            ChecklistReset.Siege => SiegeStart(nowUtc),
            _ => WeeklyStart(nowUtc),
        };

        public static DateTime Next(ChecklistReset reset, DateTime nowUtc) => reset switch
        {
            ChecklistReset.Daily => NextDaily(nowUtc),
            ChecklistReset.Siege => NextSiege(nowUtc),
            _ => NextWeekly(nowUtc),
        };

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

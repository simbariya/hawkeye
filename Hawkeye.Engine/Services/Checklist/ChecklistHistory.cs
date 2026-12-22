namespace Hawkeye.Engine.Services.Checklist
{
    /// <summary>
    /// One game day of the checklist (v0.2.50; owner, 2026-12-01: "make it have a history also, and like % wise day
    /// completions so I can kinda track my effort"): every count set that day (its value at the end of the day, by mark
    /// key) and the characters shown at the time (hidden ones left out), so a later hide or a new alt does not rewrite the past.
    /// </summary>
    public sealed class ChecklistDay
    {
        public Dictionary<string, int> Values { get; set; } = new();
        public List<ChecklistDayCharacter> Characters { get; set; } = new();
    }

    /// <summary>A character shown on the checklist that day, and whether it counted as the main on its server.</summary>
    public sealed class ChecklistDayCharacter
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Server { get; set; }
        public bool Main { get; set; }
    }

    /// <summary>Done of Goal, e.g. 12 of 15.</summary>
    public sealed record ChecklistScore(int Done, int Goal)
    {
        public static readonly ChecklistScore None = new(0, 0);

        /// <summary>Whole percent, rounded down so 100 only shows when everything is done; null when there is nothing to do.</summary>
        public int? Percent => Goal > 0 ? (int)Math.Floor(100.0 * Done / Goal) : null;

        public static ChecklistScore operator +(ChecklistScore a, ChecklistScore b) => new(a.Done + b.Done, a.Goal + b.Goal);
    }

    /// <summary>One activity's count on a day (clamped to its goal).</summary>
    public sealed record ChecklistDayValue(ChecklistActivity Activity, int Value, int Goal);

    /// <summary>A character on a day: its daily activities, and its weekly ones as they stood at the end of the day.</summary>
    public sealed record ChecklistCharacterDay(Guid Id, string Name, ChecklistScore Daily, ChecklistScore Weekly);

    /// <summary>
    /// One game day (07:00 UTC to 07:00 UTC). <paramref name="Known"/>: on or after the first day with a record and not in
    /// the future. Daily: the daily activities done that day. Weekly: the weekly activities as they stood at the end of the
    /// day (they add up through the week). <paramref name="Servers"/>: the server-wide shared counts (Daily Dungeon).
    /// </summary>
    public sealed record ChecklistHistoryDay(DateTime Start, bool Known, bool Today, ChecklistScore Daily, ChecklistScore Weekly,
        IReadOnlyList<ChecklistCharacterDay> Characters, IReadOnlyList<(int Server, ChecklistDayValue Value)> Servers);

    /// <summary>One week (Wednesday 07:00 UTC on), its seven days, and the weekly score where it ended (or stands now).</summary>
    public sealed record ChecklistHistoryWeek(DateTime Start, IReadOnlyList<ChecklistHistoryDay> Days)
    {
        public ChecklistHistoryDay? Last => Days.LastOrDefault(d => d.Known);
        public ChecklistScore Weekly => Last?.Weekly ?? ChecklistScore.None;
        public bool Current => Days.Any(d => d.Today);
    }

    /// <summary>
    /// Scores the saved days. What counts: every daily and weekly activity of each character shown that day (the main's
    /// goals on the main), the server columns once per server on its main, the shared Daily Dungeon once per server.
    /// Left out: Nightmare tickets (a stock, not a task) and the Corridor (it clears at each siege, not with the day or week).
    /// </summary>
    public static class ChecklistHistory
    {
        public static string DayKey(DateTime dayStartUtc) => dayStartUtc.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        private sealed record Slot(string Key, ChecklistActivity Activity, int Goal, Guid? Character, int Server);

        /// <summary>What there was to do with these characters shown, one slot per count.</summary>
        private static List<Slot> Slots(IReadOnlyList<ChecklistDayCharacter> shown)
        {
            var slots = new List<Slot>();
            var seen = new HashSet<string>();
            void Add(Slot s) { if (seen.Add(s.Key)) slots.Add(s); }
            foreach (var c in shown)
            {
                foreach (var a in ChecklistActivities.All)
                {
                    if (a.Reset == ChecklistReset.Siege) continue;
                    bool known = c.Server != 0;
                    switch (a.Scope)
                    {
                        case ChecklistScope.Character:
                            Add(new($"c:{c.Id}:{a.Id}", a, a.GoalFor(c.Main), c.Id, 0));
                            break;
                        case ChecklistScope.Server when c.Main:
                            Add(new(known ? $"s:{c.Server}:{a.Id}" : $"c:{c.Id}:{a.Id}", a, a.Goal, c.Id, 0));
                            break;
                        case ChecklistScope.Shared:
                            Add(known ? new($"s:{c.Server}:{a.Id}", a, a.Goal, null, c.Server) : new($"c:{c.Id}:{a.Id}", a, a.Goal, c.Id, 0));
                            break;
                    }
                }
            }
            return slots;
        }

        /// <summary>
        /// The last <paramref name="weeks"/> weeks up to the one holding <paramref name="nowUtc"/>, newest first, from the
        /// saved days. Weeks wholly before the first saved day are left out.
        /// </summary>
        public static IReadOnlyList<ChecklistHistoryWeek> Weeks(IReadOnlyDictionary<string, ChecklistDay> days, DateTime nowUtc, int weeks)
        {
            var result = new List<ChecklistHistoryWeek>();
            if (days.Count == 0) return result;
            var byStart = days
                .Select(kv => (Ok: DateTime.TryParseExact(kv.Key, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var d), Start: d + ChecklistResets.ResetUtc, Day: kv.Value))
                .Where(x => x.Ok)
                .OrderBy(x => x.Start)
                .ToList();
            if (byStart.Count == 0) return result;
            var first = byStart[0].Start;
            var today = ChecklistResets.DailyStart(nowUtc);

            for (var week = ChecklistResets.WeeklyStart(nowUtc); result.Count < weeks && week.AddDays(7) > first; week = week.AddDays(-7))
            {
                var list = new List<ChecklistHistoryDay>();
                for (int i = 0; i < 7; i++)
                {
                    var start = week.AddDays(i);
                    bool known = start >= first && start <= today;
                    if (!known) { list.Add(new(start, false, false, ChecklistScore.None, ChecklistScore.None, [], [])); continue; }
                    list.Add(Score(byStart.Select(x => (x.Start, x.Day)).ToList(), start, week, start == today));
                }
                result.Add(new ChecklistHistoryWeek(week, list));
            }
            return result;
        }

        private static ChecklistHistoryDay Score(List<(DateTime Start, ChecklistDay Day)> days, DateTime start, DateTime week, bool today)
        {
            // Who was shown: that day's own list, else the last list saved before it.
            var shown = days.LastOrDefault(d => d.Start <= start && d.Day.Characters.Count > 0).Day?.Characters ?? [];
            var own = days.FirstOrDefault(d => d.Start == start).Day;
            var thisWeek = days.Where(d => d.Start >= week && d.Start <= start).ToList();

            int ValueOf(Slot s)
            {
                if (s.Activity.Reset == ChecklistReset.Daily) return own is not null && own.Values.TryGetValue(s.Key, out var v) ? v : 0;
                for (int i = thisWeek.Count - 1; i >= 0; i--)
                    if (thisWeek[i].Day.Values.TryGetValue(s.Key, out var w)) return w;
                return 0;
            }

            var daily = ChecklistScore.None;
            var weekly = ChecklistScore.None;
            var perChar = new Dictionary<Guid, (ChecklistScore D, ChecklistScore W)>();
            var servers = new List<(int, ChecklistDayValue)>();
            foreach (var s in Slots(shown))
            {
                int v = Math.Clamp(ValueOf(s), 0, s.Goal);
                // A percent column (Kinah, v0.2.74) is one box, done at its goal, as it was when it was a tick.
                var score = s.Activity.Percent ? new ChecklistScore(v >= s.Goal ? 1 : 0, 1) : new ChecklistScore(v, s.Goal);
                bool isDaily = s.Activity.Reset == ChecklistReset.Daily;
                if (isDaily) daily += score; else weekly += score;
                if (s.Character is { } id)
                {
                    var (d, w) = perChar.GetValueOrDefault(id, (ChecklistScore.None, ChecklistScore.None));
                    perChar[id] = isDaily ? (d + score, w) : (d, w + score);
                }
                else servers.Add((s.Server, new ChecklistDayValue(s.Activity, v, s.Goal)));
            }
            var chars = shown.Select(c =>
            {
                var (d, w) = perChar.GetValueOrDefault(c.Id, (ChecklistScore.None, ChecklistScore.None));
                return new ChecklistCharacterDay(c.Id, c.Name, d, w);
            }).ToList();
            return new ChecklistHistoryDay(start, true, today, daily, weekly, chars, servers);
        }
    }
}

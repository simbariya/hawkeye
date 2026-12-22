using System.Text.Json;
using Hawkeye.Engine.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hawkeye.Engine.Services.Checklist
{
    /// <summary>One row of the checklist: one of your characters.</summary>
    public sealed class ChecklistCharacter
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Name { get; set; } = string.Empty;
        /// <summary>Global server id (0 until the game's character list has named it).</summary>
        public int Server { get; set; }
        public int Level { get; set; }
        /// <summary>
        /// Starred as your main on that server: the 16 extra Morph and Buy Odyle go to it, and the server's Duty and
        /// command columns show on its row. One per server; with none starred, the server's first row counts as it
        /// (<see cref="WeeklyChecklist.IsMain"/>).
        /// </summary>
        public bool Main { get; set; }
        /// <summary>Hidden by you (a deleted or unplayed character); shown again from the list's "show hidden".</summary>
        public bool Hidden { get; set; }

        public ChecklistCharacter Copy() => (ChecklistCharacter)MemberwiseClone();
    }

    /// <summary>A count and when it was set (UTC). It only counts while no reset has passed since.</summary>
    public sealed class ChecklistMark
    {
        public int Value { get; set; }
        public DateTime At { get; set; }
        /// <summary>Read from the game (Nightmare tickets at a login or switch, v0.2.47), not set by hand.</summary>
        public bool FromGame { get; set; }
    }

    /// <summary>
    /// A character's Nightmare tickets now: <paramref name="Count"/> of the 14 (the last reading or your count, plus 2 per
    /// daily reset since), <paramref name="Extra"/> the blue "+N" from extra content tickets. <paramref name="Estimated"/>:
    /// refills were added since. <paramref name="FromGame"/>: the base was read from the game at <paramref name="At"/>.
    /// </summary>
    public sealed record NightmareState(int Count, int Extra, bool Estimated, bool Known, bool FromGame, DateTime At);

    /// <summary>
    /// The weekly checklist (Extras, v0.2.44; v0.2.45: siege reset, main-only columns): your characters, in the order you drag them to, and a manual count per
    /// activity (<see cref="ChecklistActivities"/>). Characters come from the game's character list at login and at
    /// every switch (<see cref="OnCharacterList"/>), and from the characters Odyle has seen. Counts are stored with the
    /// time they were set and read as 0 once that activity's reset (daily or weekly) has passed, so nothing has to run
    /// at the reset. Saved in %AppData%\Hawkeye\checklist.json.
    /// </summary>
    public sealed class WeeklyChecklist
    {
        private const string NightmareId = "nightmare", NightmareExtraId = "nightmare-extra";
        private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

        public sealed class Data
        {
            public List<ChecklistCharacter> Characters { get; set; } = new();
            public Dictionary<string, ChecklistMark> Marks { get; set; } = new();
            /// <summary>Every game day's counts (v0.2.50), by <see cref="ChecklistHistory.DayKey"/>. Kept a year.</summary>
            public Dictionary<string, ChecklistDay> History { get; set; } = new();
            /// <summary>
            /// Collect Odyle counts to 30 (v0.2.65); before, it was a tick (1 = done). Set once the old ticks were turned
            /// into 30 (<see cref="MigrateCollectLocked"/>).
            /// </summary>
            public bool CollectCounts { get; set; }
            /// <summary>
            /// Kinah counts to 1 million (v0.2.74); before, it was a tick (1 = done). Set once the old ticks were turned
            /// into the full count (<see cref="MigrateKinahLocked"/>).
            /// </summary>
            public bool KinahCounts { get; set; }
        }

        private const int HistoryDays = 400;

        private readonly string path;
        private readonly ILogger logger;
        private readonly Lock gate = new();
        private Data data = new();
        private Task lastSave = Task.CompletedTask;

        public event EventHandler? Changed;

        /// <summary>The time source (UTC); tests set their own.</summary>
        public Func<DateTime> UtcNow { get; init; } = () => DateTime.UtcNow;

        public WeeklyChecklist(ILogger<WeeklyChecklist> logger) : this(Path.Combine(SettingsService.DataDirectory, "checklist.json"), logger) { }

        public WeeklyChecklist(string path, ILogger? logger = null)
        {
            this.path = path;
            this.logger = logger ?? NullLogger.Instance;
            try
            {
                if (File.Exists(path)) data = JsonSerializer.Deserialize<Data>(File.ReadAllText(path)) ?? new();
            }
            catch (Exception ex)
            {
                this.logger.LogWarning(ex, "[CHECKLIST] could not read {Path}; starting an empty checklist", path);
            }
            data.History ??= new();
            if (data.History.Count == 0) SeedHistoryLocked();
            if (!data.CollectCounts) MigrateCollectLocked();
            if (!data.KinahCounts) MigrateKinahLocked();
        }

        /// <summary>A Kinah tick (1, done) saved before v0.2.74 is the full million now, so past days still score as done.</summary>
        private void MigrateKinahLocked()
        {
            const string suffix = ":kinah";
            foreach (var m in data.Marks.Where(kv => kv.Key.EndsWith(suffix, StringComparison.Ordinal) && kv.Value.Value == 1).Select(kv => kv.Value))
                m.Value = BoundKinahParser.DailyCap;
            foreach (var day in data.History.Values)
                foreach (var k in day.Values.Keys.Where(k => k.EndsWith(suffix, StringComparison.Ordinal) && day.Values[k] == 1).ToList())
                    day.Values[k] = BoundKinahParser.DailyCap;
            data.KinahCounts = true;
            if (data.Marks.Count > 0 || data.History.Count > 0) QueueSave();
        }

        /// <summary>A Collect Odyle tick (1, done) saved before v0.2.65 is the full 30 now, so past weeks still score as done.</summary>
        private void MigrateCollectLocked()
        {
            const string suffix = ":collect";
            foreach (var m in data.Marks.Where(kv => kv.Key.EndsWith(suffix, StringComparison.Ordinal) && kv.Value.Value >= 1).Select(kv => kv.Value))
                m.Value = 30;
            foreach (var day in data.History.Values)
                foreach (var k in day.Values.Keys.Where(k => k.EndsWith(suffix, StringComparison.Ordinal) && day.Values[k] >= 1).ToList())
                    day.Values[k] = 30;
            data.CollectCounts = true;
            if (data.Marks.Count > 0 || data.History.Count > 0) QueueSave();
        }

        /// <summary>
        /// First start with history (v0.2.50): each saved count goes to the day it was set, so the week already ticked
        /// shows up straight away. Only the latest value of each count was kept before, so earlier steps are not known.
        /// </summary>
        private void SeedHistoryLocked()
        {
            var shown = ShownLocked();
            foreach (var (key, m) in data.Marks)
            {
                var id = key[(key.LastIndexOf(':') + 1)..];
                if (ChecklistActivities.Find(id) is null || m.At == default) continue;
                var day = DayLocked(ChecklistResets.DailyStart(m.At));
                day.Values[key] = m.Value;
                if (day.Characters.Count == 0) day.Characters = shown;
            }
        }

        private List<ChecklistDayCharacter> ShownLocked() => data.Characters.Where(c => !c.Hidden)
            .Select(c => new ChecklistDayCharacter { Id = c.Id, Name = c.Name, Server = c.Server, Main = IsMainLocked(c) }).ToList();

        private ChecklistDay DayLocked(DateTime dayStartUtc)
        {
            var key = ChecklistHistory.DayKey(dayStartUtc);
            if (!data.History.TryGetValue(key, out var day)) data.History[key] = day = new ChecklistDay();
            return day;
        }

        /// <summary>Today's record, with the characters shown now (called whenever a count, a hide or the main changes).</summary>
        private ChecklistDay TodayLocked(DateTime nowUtc)
        {
            var day = DayLocked(ChecklistResets.DailyStart(nowUtc));
            day.Characters = ShownLocked();
            var oldest = ChecklistHistory.DayKey(ChecklistResets.DailyStart(nowUtc).AddDays(-HistoryDays));
            foreach (var k in data.History.Keys.Where(k => string.CompareOrdinal(k, oldest) < 0).ToList()) data.History.Remove(k);
            return day;
        }

        /// <summary>The last <paramref name="weeks"/> weeks of the checklist, newest first, scored (Extras > History).</summary>
        public IReadOnlyList<ChecklistHistoryWeek> History(int weeks = 8)
        {
            lock (gate) return ChecklistHistory.Weeks(data.History, UtcNow(), weeks);
        }

        /// <summary>Every character in your order, hidden ones included (copies).</summary>
        public IReadOnlyList<ChecklistCharacter> Characters { get { lock (gate) return data.Characters.Select(c => c.Copy()).ToList(); } }

        /// <summary>The game's list of your characters on the server you logged into: new ones are added at the end.</summary>
        public void OnCharacterList(IReadOnlyList<ListedCharacter> list)
        {
            if (list.Count == 0) return;
            bool changed = false;
            lock (gate)
            {
                foreach (var l in list)
                {
                    var c = data.Characters.FirstOrDefault(x => x.Name == l.Name && x.Server == l.Server)
                         ?? data.Characters.FirstOrDefault(x => x.Name == l.Name && x.Server == 0);
                    if (c is null)
                    {
                        data.Characters.Add(new ChecklistCharacter { Name = l.Name, Server = l.Server, Level = l.Level });
                        changed = true;
                    }
                    else if (c.Server != l.Server || c.Level != l.Level)
                    {
                        c.Server = l.Server;
                        c.Level = l.Level;
                        changed = true;
                    }
                }
                if (changed) { TodayLocked(UtcNow()); QueueSave(); }
            }
            logger.LogInformation("[CHECKLIST] character list: {Count} characters on server {Server}", list.Count, list[0].Server);
            if (changed) Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>A character seen some other way (Odyle, logging in): added if new, server unknown until the list names it.</summary>
        public void AddKnown(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.StartsWith("Player_", StringComparison.Ordinal)) return;
            lock (gate)
            {
                if (data.Characters.Any(c => c.Name == name)) return;
                data.Characters.Add(new ChecklistCharacter { Name = name });
                QueueSave();
            }
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private static string Key(ChecklistCharacter c, ChecklistActivity a) =>
            a.Scope != ChecklistScope.Character && c.Server != 0 ? $"s:{c.Server}:{a.Id}" : $"c:{c.Id}:{a.Id}";

        private int ValueLocked(ChecklistCharacter c, ChecklistActivity a, DateTime nowUtc) =>
            data.Marks.TryGetValue(Key(c, a), out var m) && m.At >= ChecklistResets.Start(a.Reset, nowUtc) ? m.Value : 0;

        /// <summary>Your main on its server: starred, or (none starred) the server's first row that is not hidden.</summary>
        public bool IsMain(Guid character)
        {
            lock (gate) return data.Characters.FirstOrDefault(x => x.Id == character) is { } c && IsMainLocked(c);
        }

        private bool IsMainLocked(ChecklistCharacter c) =>
            c.Main || (c.Server != 0 && !data.Characters.Any(x => x.Server == c.Server && x.Main)
                       && data.Characters.FirstOrDefault(x => x.Server == c.Server && !x.Hidden)?.Id == c.Id);

        /// <summary>The count this period (0 once its reset has passed).</summary>
        public int Value(Guid character, ChecklistActivity a)
        {
            lock (gate) return data.Characters.FirstOrDefault(x => x.Id == character) is { } c ? ValueLocked(c, a, UtcNow()) : 0;
        }

        /// <summary>The saved count behind a box (a copy), or null; with <see cref="ChecklistMark.FromGame"/> when the game set it.</summary>
        public ChecklistMark? Mark(Guid character, ChecklistActivity a)
        {
            lock (gate)
                return data.Characters.FirstOrDefault(x => x.Id == character) is { } c && data.Marks.TryGetValue(Key(c, a), out var m)
                    ? new ChecklistMark { Value = m.Value, At = m.At, FromGame = m.FromGame } : null;
        }

        /// <summary>
        /// Quest counters read from the game (v0.2.65; <see cref="QuestProgressParser"/>): each column that follows one
        /// takes its count. The count is kept with the time the game last moved it, so a count from before the reset reads
        /// as 0 (the game may still send last week's number); a quest never started is 0 from now. A server column takes
        /// only the main's reading (v0.2.71). An account counter (v0.2.73, <see cref="ChecklistActivity.AccountQuestId"/>)
        /// is kept once, whichever character read it, and every main's column shows its own count plus the account's.
        /// The character is added if new. Nothing is saved when nothing changed (the list comes at every switch).
        /// </summary>
        public void OnGameQuests(string name, IReadOnlyList<QuestProgress> quests)
        {
            if (string.IsNullOrWhiteSpace(name) || name.StartsWith("Player_", StringComparison.Ordinal)) return;
            bool changed = false;
            var notes = new List<string>();
            lock (gate)
            {
                var c = data.Characters.FirstOrDefault(x => x.Name == name);
                if (c is null) { data.Characters.Add(c = new ChecklistCharacter { Name = name }); changed = true; }
                var now = UtcNow();
                foreach (var q in quests)
                {
                    var at = q.AtUtc ?? now;
                    if (at > now) at = now;
                    foreach (var a in ChecklistActivities.All.Where(a => a.AccountQuestId == q.Id))
                    {
                        // The account's count (the main's 16 extra Odyle): the same on every character, so kept once
                        // and added to each main's own count.
                        if (!KeepGameCountLocked(AccountKey(a), q.Count, at, now, a)) continue;
                        notes.Add($"{a.Id} {q.Count} for the account");
                        changed = true;
                        foreach (var m in data.Characters.Where(IsMainLocked).ToList())
                        {
                            SeedOwnLocked(m, a, now);
                            if (SetFromGameLocked(m, a, MainCountLocked(m, a, now), MainCountAt(m, a, at), now, notes)) changed = true;
                        }
                    }
                    foreach (var a in ChecklistActivities.All.Where(a => a.QuestId == q.Id))
                    {
                        // A server count (Ascension since v0.2.71) is done on the main: the alts' lists carry the same
                        // quest at 0 and would wipe it.
                        if (a.Scope != ChecklistScope.Character && !IsMainLocked(c)) continue;
                        int value = q.Count;
                        var when = at;
                        if (a.AccountQuestId != 0)
                        {
                            KeepGameCountLocked(OwnKey(c, a), q.Count, at, now, a);
                            if (IsMainLocked(c)) { value = MainCountLocked(c, a, now); when = MainCountAt(c, a, at); }
                        }
                        if (SetFromGameLocked(c, a, value, when, now, notes)) changed = true;
                    }
                }
                if (changed) QueueSave();
            }
            if (notes.Count > 0) logger.LogInformation("[CHECKLIST] {Name}: from the game, {Notes}", name, string.Join(", ", notes));
            if (changed) Changed?.Invoke(this, EventArgs.Empty);
        }

        // The game's own counts behind a main's column (v0.2.73): the character's and the account's, each with when the
        // game last moved it. Not columns: the last part of the key is not an activity.
        private static string OwnKey(ChecklistCharacter c, ChecklistActivity a) => $"game:{c.Id}:{a.Id}:own";
        private static string AccountKey(ChecklistActivity a) => $"game:account:{a.Id}:count";

        /// <summary>
        /// A main whose own count was read before v0.2.73 has it only as the column's value (the game's, when it set it
        /// this period): kept as its own count, so the account's is added to it (the purchase list does not come at
        /// every login).
        /// </summary>
        private void SeedOwnLocked(ChecklistCharacter c, ChecklistActivity a, DateTime now)
        {
            if (data.Marks.ContainsKey(OwnKey(c, a)) || !data.Marks.TryGetValue(Key(c, a), out var m)) return;
            if (m.FromGame && m.At >= ChecklistResets.Start(a.Reset, now) && m.Value <= a.Goal)
                data.Marks[OwnKey(c, a)] = new ChecklistMark { Value = m.Value, At = m.At, FromGame = true };
        }

        /// <summary>Keeps one of the game's counts behind a column; false when it was already kept this period.</summary>
        private bool KeepGameCountLocked(string key, int count, DateTime at, DateTime now, ChecklistActivity a)
        {
            var start = ChecklistResets.Start(a.Reset, now);
            if (data.Marks.TryGetValue(key, out var old) && old.Value == count && (old.At == at || (old.At >= start && at >= start))) return false;
            data.Marks[key] = new ChecklistMark { Value = count, At = at, FromGame = true };
            return true;
        }

        private int GameCountLocked(string key, ChecklistActivity a, DateTime now) =>
            data.Marks.TryGetValue(key, out var m) && m.At >= ChecklistResets.Start(a.Reset, now) ? m.Value : 0;

        /// <summary>A main's column: its own count this period plus the account's.</summary>
        private int MainCountLocked(ChecklistCharacter c, ChecklistActivity a, DateTime now) =>
            GameCountLocked(OwnKey(c, a), a, now) + GameCountLocked(AccountKey(a), a, now);

        /// <summary>When a main's column last moved: the later of its two counts (<paramref name="at"/> if neither is kept).</summary>
        private DateTime MainCountAt(ChecklistCharacter c, ChecklistActivity a, DateTime at)
        {
            foreach (var key in new[] { OwnKey(c, a), AccountKey(a) })
                if (data.Marks.TryGetValue(key, out var m) && m.At > at) at = m.At;
            return at;
        }

        /// <summary>Sets a column from the game's count; false when nothing changed.</summary>
        private bool SetFromGameLocked(ChecklistCharacter c, ChecklistActivity a, int count, DateTime at, DateTime now, List<string> notes)
        {
            bool main = IsMainLocked(c);
            int value = Math.Clamp(count, 0, a.GoalFor(main));
            var key = Key(c, a);
            var start = ChecklistResets.Start(a.Reset, now);
            // The main's extra (Morph and Buy: 16 more than the game's 4, v0.2.72): the game's count never lowers what
            // you clicked this period (one done while Hawkeye was off, or an account count not read yet).
            if (main && a.MainGoal > a.Goal && ValueLocked(c, a, now) > value && at >= start) return false;
            // The same count this period: kept as it was (a purchase limit or morph count is read with the time of
            // reading, v0.2.72, and would otherwise be saved again at every list).
            if (data.Marks.TryGetValue(key, out var old) && old.FromGame && old.Value == value
                && (old.At == at || (old.At >= start && at >= start))) return false;
            data.Marks[key] = new ChecklistMark { Value = value, At = at, FromGame = true };
            if (at >= now.AddDays(-HistoryDays))
            {
                var day = DayLocked(ChecklistResets.DailyStart(at));
                day.Values[key] = value;
                if (day.Characters.Count == 0) day.Characters = ShownLocked();
            }
            notes.Add($"{a.Id} {value}" + (main && a.AccountQuestId != 0 ? " on the main" : "") + (at < start ? " (before the reset: 0 now)" : ""));
            return true;
        }

        /// <summary>
        /// Daily Dungeon entries read from the game (counter 101, v0.2.65; owner: "we wanna track only the white, not the
        /// +(blue rechargeable ones)"): the game counts the white entries LEFT, the column counts runs done, so it shows
        /// 14 minus that, as one count for the character's server. The blue extra is only logged.
        /// </summary>
        public void OnGameDailyDungeon(string name, int whiteLeft, int blue, DateTime atUtc)
        {
            if (string.IsNullOrWhiteSpace(name) || name.StartsWith("Player_", StringComparison.Ordinal)) return;
            if (ChecklistActivities.Find(ChecklistActivities.DailyDungeonId) is not { } a) return;
            int done = Math.Clamp(a.Goal - whiteLeft, 0, a.Goal);
            lock (gate)
            {
                var c = data.Characters.FirstOrDefault(x => x.Name == name);
                if (c is null) data.Characters.Add(c = new ChecklistCharacter { Name = name });
                var key = Key(c, a);
                if (data.Marks.TryGetValue(key, out var old) && old.FromGame && old.Value == done && old.At >= ChecklistResets.Start(a.Reset, atUtc)) return;
                data.Marks[key] = new ChecklistMark { Value = done, At = atUtc, FromGame = true };
                TodayLocked(atUtc).Values[key] = done;
                QueueSave();
            }
            logger.LogInformation("[CHECKLIST] {Name}: Daily Dungeon {Done} of {Goal} done from the game ({White} white left, +{Blue} blue)", name, done, a.Goal, whiteLeft, blue);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Daily Duty read from the game's board (v0.2.68, <see cref="DailyDutyParser"/>): the count done today, as one count
        /// for the character's server. A board that has expired (the one sent at login before you open today's: it still
        /// shows yesterday's count) is ignored. The count is never lowered within the day: whether an alt's board shows
        /// the server's count is not known yet, and an alt's 0 must not wipe the main's 5.
        /// </summary>
        public void OnGameDailyDuty(string name, int done, DateTime expiresUtc)
        {
            if (string.IsNullOrWhiteSpace(name) || name.StartsWith("Player_", StringComparison.Ordinal)) return;
            if (ChecklistActivities.Find(ChecklistActivities.DailyDutyId) is not { } a) return;
            int value;
            lock (gate)
            {
                var now = UtcNow();
                if (expiresUtc <= now)
                {
                    logger.LogInformation("[DUTY] {Name}: {Done} done on a board that expired {Expiry:MM-dd HH:mm} UTC: ignored", name, done, expiresUtc);
                    return;
                }
                var c = data.Characters.FirstOrDefault(x => x.Name == name);
                if (c is null) data.Characters.Add(c = new ChecklistCharacter { Name = name });
                value = Math.Clamp(done, 0, a.GoalFor(IsMainLocked(c)));
                if (value <= ValueLocked(c, a, now)) return;
                data.Marks[Key(c, a)] = new ChecklistMark { Value = value, At = now, FromGame = true };
                TodayLocked(now).Values[Key(c, a)] = value;
                QueueSave();
            }
            logger.LogInformation("[CHECKLIST] {Name}: Daily Duty {Done} of {Goal} from the game", name, value, a.Goal);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// One more done, seen in the game (a full Supply Request card's reward, v0.2.65): +1 like a click, marked as from
        /// the game, for the character you are on. Cards done while Hawkeye was not running are not known: clicks fill them.
        /// </summary>
        public void OnGameDelivered(string name, string activityId)
        {
            if (string.IsNullOrWhiteSpace(name) || name.StartsWith("Player_", StringComparison.Ordinal)) return;
            if (ChecklistActivities.Find(activityId) is not { } a) return;
            int next;
            lock (gate)
            {
                var c = data.Characters.FirstOrDefault(x => x.Name == name);
                if (c is null) data.Characters.Add(c = new ChecklistCharacter { Name = name });
                var now = UtcNow();
                next = Math.Clamp(ValueLocked(c, a, now) + 1, 0, a.GoalFor(IsMainLocked(c)));
                data.Marks[Key(c, a)] = new ChecklistMark { Value = next, At = now, FromGame = true };
                TodayLocked(now).Values[Key(c, a)] = next;
                QueueSave();
            }
            logger.LogInformation("[CHECKLIST] {Name}: {Activity} {Value} (a full card handed in)", name, activityId, next);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Adds <paramref name="delta"/> (click +1, right click -1), kept between 0 and the goal.</summary>
        public void Step(Guid character, string activityId, int delta)
        {
            if (ChecklistActivities.Find(activityId) is not { } a) return;
            lock (gate)
            {
                if (data.Characters.FirstOrDefault(x => x.Id == character) is not { } c) return;
                var now = UtcNow();
                int goal = a.GoalFor(IsMainLocked(c));
                // A percent column (Kinah, v0.2.74): a click fills it, a right click clears it.
                if (a.Percent) delta = delta > 0 ? goal : -goal;
                int next = Math.Clamp(ValueLocked(c, a, now) + delta, 0, goal);
                data.Marks[Key(c, a)] = new ChecklistMark { Value = next, At = now };
                TodayLocked(now).Values[Key(c, a)] = next;
                QueueSave();
            }
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Nightmare tickets now: the last reading or your count plus 2 per daily reset since (at most 14), and the blue extra.</summary>
        public NightmareState Nightmare(Guid character)
        {
            lock (gate) return NightmareLocked(character, UtcNow());
        }

        private NightmareState NightmareLocked(Guid character, DateTime now)
        {
            if (!data.Marks.TryGetValue($"c:{character}:{NightmareId}", out var m)) return new(0, 0, false, false, false, default);
            var (count, estimated) = NightmareTickets.Estimate(m.Value, m.At, now);
            int extra = data.Marks.TryGetValue($"c:{character}:{NightmareExtraId}", out var x) ? x.Value : 0;
            return new(count, extra, estimated, true, m.FromGame, m.At);
        }

        private void SetNightmareLocked(Guid character, int count, int extra, DateTime at, bool fromGame)
        {
            data.Marks[$"c:{character}:{NightmareId}"] = new ChecklistMark { Value = Math.Clamp(count, 0, NightmareTickets.Cap), At = at, FromGame = fromGame };
            data.Marks[$"c:{character}:{NightmareExtraId}"] = new ChecklistMark { Value = Math.Max(0, extra), At = at, FromGame = fromGame };
        }

        /// <summary>
        /// By hand (owner, 2026-11-28: "when you do complete nightmare it should deduct from the total ... the game always
        /// uses the main tickets first"): -1 (a run) takes one of the 14 first, then a blue extra one; +1 adds one of the
        /// 14, or a blue extra one once the 14 are full (an extra content ticket).
        /// </summary>
        public void StepNightmare(Guid character, int delta)
        {
            lock (gate)
            {
                var now = UtcNow();
                var n = NightmareLocked(character, now);
                int count = n.Count, extra = n.Extra;
                if (delta < 0) { if (count > 0) count--; else if (extra > 0) extra--; }
                else if (delta > 0) { if (count < NightmareTickets.Cap) count++; else extra++; }
                SetNightmareLocked(character, count, extra, now, fromGame: false);
                QueueSave();
            }
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Tickets read from the game at a login or switch (<see cref="NightmareParser"/>): replace the count. The character is added if new.</summary>
        public void OnGameNightmare(string name, int count, int extra, DateTime atUtc)
        {
            if (string.IsNullOrWhiteSpace(name) || name.StartsWith("Player_", StringComparison.Ordinal)) return;
            lock (gate)
            {
                var c = data.Characters.FirstOrDefault(x => x.Name == name);
                if (c is null) data.Characters.Add(c = new ChecklistCharacter { Name = name });
                SetNightmareLocked(c.Id, count, extra, atUtc, fromGame: true);
                QueueSave();
            }
            logger.LogInformation("[CHECKLIST] {Name}: Nightmare tickets {Count} (+{Extra}) / {Cap}", name, count, extra, NightmareTickets.Cap);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Makes this character the main on its server (or not, if it already was).</summary>
        public void ToggleMain(Guid character)
        {
            lock (gate)
            {
                if (data.Characters.FirstOrDefault(x => x.Id == character) is not { } c) return;
                bool on = !c.Main;
                if (on) foreach (var other in data.Characters.Where(x => x.Server == c.Server)) other.Main = false;
                c.Main = on;
                TodayLocked(UtcNow());
                QueueSave();
            }
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Drag and drop: puts <paramref name="moved"/> where <paramref name="target"/> is (after it when moving down).</summary>
        public void Move(Guid moved, Guid target)
        {
            if (moved == target) return;
            lock (gate)
            {
                int from = data.Characters.FindIndex(x => x.Id == moved), to = data.Characters.FindIndex(x => x.Id == target);
                if (from < 0 || to < 0) return;
                var c = data.Characters[from];
                data.Characters.RemoveAt(from);
                data.Characters.Insert(to, c);   // after the removal, "to" is after the target when moving down
                QueueSave();
            }
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void SetHidden(Guid character, bool hidden)
        {
            lock (gate)
            {
                if (data.Characters.FirstOrDefault(x => x.Id == character) is not { } c || c.Hidden == hidden) return;
                c.Hidden = hidden;
                TodayLocked(UtcNow());
                QueueSave();
            }
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Waits for every save started so far (call before the app exits).</summary>
        public Task FlushAsync() { lock (gate) return lastSave; }

        private void QueueSave()
        {
            var snapshot = JsonSerializer.Serialize(data, Json);
            lastSave = lastSave.ContinueWith(_ => Save(snapshot), TaskScheduler.Default);
        }

        private void Save(string json)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                var tmp = path + ".tmp";
                File.WriteAllText(tmp, json);
                File.Move(tmp, path, overwrite: true);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "[CHECKLIST] could not save {Path}", path);
            }
        }
    }
}

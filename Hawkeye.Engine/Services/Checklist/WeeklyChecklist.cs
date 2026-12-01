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

        /// <summary>Adds <paramref name="delta"/> (click +1, right click -1), kept between 0 and the goal.</summary>
        public void Step(Guid character, string activityId, int delta)
        {
            if (ChecklistActivities.Find(activityId) is not { } a) return;
            lock (gate)
            {
                if (data.Characters.FirstOrDefault(x => x.Id == character) is not { } c) return;
                var now = UtcNow();
                int next = Math.Clamp(ValueLocked(c, a, now) + delta, 0, a.GoalFor(IsMainLocked(c)));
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

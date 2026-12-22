using System.Text.Json;
using Hawkeye.Engine.Services.Checklist;
using Hawkeye.Engine.Services.Entity;
using Hawkeye.Engine.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hawkeye.Engine.Services.Odyle
{
    /// <summary>One character's Odyle as last read from the game.</summary>
    public sealed class CharacterOdyle
    {
        public string Name { get; set; } = string.Empty;
        public int ClassId { get; set; }
        public int Current { get; set; }
        public int Pool { get; set; }
        /// <summary>When Hawkeye last read it from the game (local time).</summary>
        public DateTime VerifiedAt { get; set; }
        /// <summary>Place in your order on the Odyle tab, from 1 (v0.2.50; 0 in files saved before it: sorted by Odyle once).</summary>
        public int Order { get; set; }
        /// <summary>Hidden by you on the Odyle tab (v0.2.50); shown again from "Show hidden".</summary>
        public bool Hidden { get; set; }
    }

    /// <summary>
    /// Remembers every character's Odyle, read when you log in or switch character, in
    /// %AppData%\Hawkeye\characters.json. The game sends the Odyle message about 4 s BEFORE the message that
    /// names the character, so a reading waits (up to <see cref="MatchWindow"/>) for the name; a reading with no
    /// switch after it (a change while playing) belongs to the character you are already on.
    /// </summary>
    public sealed class OdyleTracker
    {
        private static readonly TimeSpan MatchWindow = TimeSpan.FromSeconds(20);
        private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

        private readonly EntityTracker entities;
        private readonly ILogger logger;
        private readonly string path;
        private readonly Lock gate = new();
        private readonly Func<DateTime> now;
        private List<CharacterOdyle> characters = new();
        private (int Current, int Pool, DateTime At, (int Current, int Extra)? Nightmare, (int Current, int Extra)? Dungeon)? pending;
        private (IReadOnlyList<QuestProgress> Quests, DateTime At)? pendingQuests;
        private (DailyDutyBoard Board, DateTime At)? pendingDuty;
        private readonly Timer settleTimer;

        public event EventHandler? Changed;

        /// <summary>
        /// Nightmare tickets read with the Odyle reading (same message, v0.2.47): character name, tickets, blue extra,
        /// when read (UTC). Raised once the reading is matched to a character, off the packet thread.
        /// </summary>
        public event Action<string, int, int, DateTime>? NightmareRead;

        /// <summary>
        /// Daily Dungeon entries read with the Odyle reading or changed by a run (counter 101, v0.2.65): character name,
        /// white entries left, blue extra, when read (UTC). One count for the server; off the packet thread.
        /// </summary>
        public event Action<string, int, int, DateTime>? DailyDungeonRead;

        /// <summary>
        /// Quest counters a checklist column follows (v0.2.65): character name and the counters. The login list (0x5683,
        /// sent with the Odyle reading) is raised once matched to a character like Odyle; a live change (0x5684) at once,
        /// for the character you are on. Raised off the packet thread.
        /// </summary>
        public event Action<string, IReadOnlyList<QuestProgress>>? QuestsRead;

        /// <summary>The Daily Duty board was read (v0.2.68): character name, done today, the board's expiry (UTC).</summary>
        public event Action<string, int, DateTime>? DailyDutyRead;

        public OdyleTracker(EntityTracker entities, ILogger<OdyleTracker> logger)
            : this(entities, Path.Combine(SettingsService.DataDirectory, "characters.json"), logger, null) { }

        public OdyleTracker(EntityTracker entities, string path, ILogger? logger = null, Func<DateTime>? clock = null)
        {
            this.entities = entities;
            this.path = path;
            this.logger = logger ?? NullLogger.Instance;
            now = clock ?? (() => DateTime.Now);
            characters = Load();
            entities.CurrentUserNamed += OnCurrentUserNamed;
            entities.GuessUserName = GuessUserName;
            settleTimer = new Timer(_ => Settle(), null, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5));
        }

        /// <summary>
        /// After a restart mid-game the game does not name you again: take the character you last played (latest
        /// reading) with that class. Null when none of your characters has that class.
        /// </summary>
        private string? GuessUserName(int classId)
        {
            if (classId == 0) return null;
            CharacterOdyle? last;
            lock (gate) last = characters.Where(c => c.ClassId == classId && c.Name.Length > 0).OrderByDescending(c => c.VerifiedAt).FirstOrDefault();
            if (last is null) return null;
            logger.LogInformation("[ME] named you {Name}: your last character of that class (the login message was missed)", last.Name);
            return last.Name;
        }

        /// <summary>
        /// Every character seen, in your order (v0.2.50; owner: "allow to rearrange characters and hide some like in the
        /// tracker"), hidden ones included. New characters go to the end.
        /// </summary>
        public IReadOnlyList<CharacterOdyle> Characters
        {
            get { lock (gate) return characters.Select(Copy).ToList(); }
        }

        /// <summary>Drag on the Odyle tab: puts <paramref name="moved"/> where <paramref name="target"/> is (after it when moving down).</summary>
        public void Move(string moved, string target)
        {
            if (moved == target) return;
            lock (gate)
            {
                int from = characters.FindIndex(x => x.Name == moved), to = characters.FindIndex(x => x.Name == target);
                if (from < 0 || to < 0) return;
                var c = characters[from];
                characters.RemoveAt(from);
                characters.Insert(to, c);
            }
            QueueSave();
            ThreadPool.QueueUserWorkItem(_ => Changed?.Invoke(this, EventArgs.Empty));
        }

        public void SetHidden(string name, bool hidden)
        {
            lock (gate)
            {
                if (characters.FirstOrDefault(x => x.Name == name) is not { } c || c.Hidden == hidden) return;
                c.Hidden = hidden;
            }
            QueueSave();
            ThreadPool.QueueUserWorkItem(_ => Changed?.Invoke(this, EventArgs.Empty));
        }

        /// <summary>The character you are on, if Hawkeye has read its Odyle.</summary>
        public CharacterOdyle? Current
        {
            get
            {
                var name = entities.CurrentUserName;
                lock (gate) return characters.FirstOrDefault(c => c.Name == name) is { } c ? Copy(c) : null;
            }
        }

        /// <summary>Odyle's key, learned from the login message; the default until then.</summary>
        public int OdyleKey { get; private set; } = OdyleParser.DefaultKey;

        /// <summary>
        /// Nightmare tickets changed (0x610C counter 4, e.g. a run just used one; v0.2.48): the character you are on. Goes
        /// to the checklist like a login reading (<see cref="NightmareRead"/>).
        /// </summary>
        public void OnNightmareUpdate(int current, int extra)
        {
            var name = entities.CurrentUserName;
            if (string.IsNullOrEmpty(name) || name.StartsWith("Player_")) return;
            var atUtc = now().ToUniversalTime();
            logger.LogInformation("[NIGHTMARE] {Name}: {Current} (+{Extra}) tickets now", name, current, extra);
            ThreadPool.QueueUserWorkItem(_ => NightmareRead?.Invoke(name, current, extra, atUtc));
        }

        /// <summary>Daily Dungeon entries changed (0x610C counter 101, a run): the character you are on.</summary>
        public void OnDailyDungeonUpdate(int white, int blue)
        {
            var name = entities.CurrentUserName;
            if (string.IsNullOrEmpty(name) || name.StartsWith("Player_")) return;
            var atUtc = now().ToUniversalTime();
            logger.LogInformation("[DUNGEON] {Name}: {White} (+{Blue}) daily dungeon entries now", name, white, blue);
            ThreadPool.QueueUserWorkItem(_ => DailyDungeonRead?.Invoke(name, white, blue, atUtc));
        }

        /// <summary>The quest list at a login or switch (0x5683): waits for the character's name, as the Odyle reading does.</summary>
        public void OnQuestList(IReadOnlyList<QuestProgress> quests)
        {
            lock (gate) pendingQuests = (quests, now());
        }

        /// <summary>
        /// The Daily Duty board (0x8D1C, v0.2.68). During a login or switch (a quest list is waiting, or no name yet) it
        /// waits for the character's name like the quest list, as it comes before the name; otherwise (taking or
        /// completing one) it is the character you are on.
        /// </summary>
        public void OnDailyDutyBoard(DailyDutyBoard board)
        {
            string? name;
            lock (gate)
            {
                name = entities.CurrentUserName;
                if (pendingQuests is not null || string.IsNullOrEmpty(name) || name.StartsWith("Player_"))
                {
                    pendingDuty = (board, now());
                    return;
                }
            }
            RaiseDuty(name, board);
        }

        private void RaiseDuty(string name, DailyDutyBoard board)
        {
            logger.LogInformation("[DUTY] {Name}: {Done} done, {Accepted} accepted, board until {Expiry:MM-dd HH:mm} UTC", name, board.Done, board.Accepted, board.ExpiresUtc);
            ThreadPool.QueueUserWorkItem(_ => DailyDutyRead?.Invoke(name, board.Done, board.ExpiresUtc));
        }

        /// <summary>
        /// Counters that are not quests (v0.2.72): purchase limits (0x568E, <see cref="ShopLimitParser.ToQuests"/>) and
        /// morph counts (0x8D8B / 0x8D8F, <see cref="MorphParser.ToQuests"/>). The purchase limits' list comes a few
        /// seconds after the login's quest list, before the character's name: while that list waits, these join it.
        /// Otherwise (a purchase, a morph, the morph window) they are the character you are on.
        /// </summary>
        public void OnGameCounters(IReadOnlyList<QuestProgress> limits)
        {
            lock (gate)
            {
                if (pendingQuests is { } q)
                {
                    pendingQuests = (q.Quests.Where(x => !limits.Any(l => l.Id == x.Id)).Concat(limits).ToList(), q.At);
                    return;
                }
            }
            OnQuestUpdate(limits);
        }

        // The last bound Kinah percent passed on, per character and game day (v0.2.74).
        private readonly Dictionary<string, (int Percent, DateTime Day)> kinahSent = new();

        /// <summary>
        /// Bound Kinah gained today (0xFFA7, v0.2.74): the character you are on. The game sends it at every gain (once a
        /// second while farming), so it is passed on to the checklist only when its whole percent moves, at the first
        /// reading of the day, and at the cap: the checklist then saves about a hundred times a day, not thousands.
        /// </summary>
        public void OnBoundKinah(long total, DateTime atUtc)
        {
            var name = entities.CurrentUserName ?? "";
            int percent = BoundKinahParser.Percent(total);
            var day = ChecklistResets.DailyStart(atUtc);
            lock (gate)
            {
                if (kinahSent.TryGetValue(name, out var last) && last.Day == day && last.Percent == percent) return;
                kinahSent[name] = (percent, day);
            }
            OnGameCounters([new QuestProgress(ChecklistActivities.Quests.BoundKinah, (int)total, 0, atUtc)]);
        }

        /// <summary>A quest counter moved (0x5684, e.g. an Odyle gathered): the character you are on.</summary>
        public void OnQuestUpdate(IReadOnlyList<QuestProgress> quests)
        {
            var name = entities.CurrentUserName;
            if (string.IsNullOrEmpty(name) || name.StartsWith("Player_")) return;
            RaiseQuests(name, quests);
        }

        private void RaiseQuests(string name, IReadOnlyList<QuestProgress> quests)
        {
            logger.LogInformation("[QUEST] {Name}: {Quests}", name, string.Join(", ", quests.Select(q => $"{q.Id} = {q.Count} ({q.Claimed} claimed)")));
            ThreadPool.QueueUserWorkItem(_ => QuestsRead?.Invoke(name, quests));
        }

        /// <summary>A live change (0x610C, e.g. a cube loot): it is the character you are on, right now.</summary>
        public void OnUpdate(int current, int pool)
        {
            var name = entities.CurrentUserName;
            if (string.IsNullOrEmpty(name) || name.StartsWith("Player_")) return;
            lock (gate) Store(name, current, pool, now());
        }

        /// <summary>The login/switch message (0x610B), with the key that marks Odyle in later updates and the Nightmare tickets in it.</summary>
        public void OnReading(int current, int pool, int key, (int Current, int Extra)? nightmare = null, (int Current, int Extra)? dungeon = null)
        {
            OdyleKey = key;
            OnReading(current, pool, nightmare, dungeon);
        }

        /// <summary>Called by the packet reader with a fresh reading.</summary>
        public void OnReading(int current, int pool, (int Current, int Extra)? nightmare = null, (int Current, int Extra)? dungeon = null)
        {
            lock (gate) pending = (current, pool, now(), nightmare, dungeon);
            logger.LogInformation("[ODYLE] Read {Current} (+{Pool}), waiting for the character name", current, pool);
        }

        private void OnCurrentUserNamed(string name)
        {
            lock (gate)
            {
                if (pending is { } r && now() - r.At <= MatchWindow)
                {
                    Store(name, r.Current, r.Pool, r.At, r.Nightmare, r.Dungeon);
                    pending = null;
                }
                if (pendingQuests is { } q && now() - q.At <= MatchWindow)
                {
                    RaiseQuests(name, q.Quests);
                    pendingQuests = null;
                }
                if (pendingDuty is { } d && now() - d.At <= MatchWindow)
                {
                    RaiseDuty(name, d.Board);
                    pendingDuty = null;
                }
            }
        }

        /// <summary>A reading with no character switch after it belongs to the character you are on.</summary>
        public void Settle()
        {
            FillInClass();
            lock (gate)
            {
                var name = entities.CurrentUserName;
                bool known = !string.IsNullOrEmpty(name) && !name.StartsWith("Player_");
                if (pendingQuests is { } q && now() - q.At > MatchWindow)
                {
                    if (known) RaiseQuests(name!, q.Quests);
                    pendingQuests = null;
                }
                if (pendingDuty is { } d && now() - d.At > MatchWindow)
                {
                    if (known) RaiseDuty(name!, d.Board);
                    pendingDuty = null;
                }
                if (pending is not { } r || now() - r.At <= MatchWindow) return;
                if (known) Store(name!, r.Current, r.Pool, r.At, r.Nightmare, r.Dungeon);
                pending = null;
            }
        }

        /// <summary>
        /// The class is often unknown at the moment of the reading (it is learned a little later), which left
        /// every saved character without its class icon. Fill it in as soon as it is known.
        /// </summary>
        private void FillInClass()
        {
            var name = entities.CurrentUserName;
            int classId = entities.CurrentUserClassId;
            if (classId == 0 || string.IsNullOrEmpty(name)) return;
            lock (gate)
            {
                var c = characters.FirstOrDefault(x => x.Name == name);
                if (c is null || c.ClassId == classId) return;
                c.ClassId = classId;
            }
            QueueSave();
            ThreadPool.QueueUserWorkItem(_ => Changed?.Invoke(this, EventArgs.Empty));
        }

        private void Store(string name, int current, int pool, DateTime at, (int Current, int Extra)? nightmare = null,
            (int Current, int Extra)? dungeon = null)
        {
            if (nightmare is { } n)
            {
                var atUtc = at.ToUniversalTime();
                ThreadPool.QueueUserWorkItem(_ => NightmareRead?.Invoke(name, n.Current, n.Extra, atUtc));
            }
            if (dungeon is { } d)
            {
                var atUtc = at.ToUniversalTime();
                ThreadPool.QueueUserWorkItem(_ => DailyDungeonRead?.Invoke(name, d.Current, d.Extra, atUtc));
            }
            var c = characters.FirstOrDefault(x => x.Name == name);
            if (c is null) characters.Add(c = new CharacterOdyle { Name = name });
            c.Current = current;
            c.Pool = pool;
            c.VerifiedAt = at;
            int classId = entities.CurrentUserClassId;
            if (classId != 0) c.ClassId = classId;
            logger.LogInformation("[ODYLE] {Name}: {Current} (+{Pool}) / {Cap}", name, current, pool, OdyleParser.Cap);
            QueueSave();
            ThreadPool.QueueUserWorkItem(_ => Changed?.Invoke(this, EventArgs.Empty));
        }

        private List<CharacterOdyle> Load()
        {
            try
            {
                var list = File.Exists(path)
                    ? JsonSerializer.Deserialize<List<CharacterOdyle>>(File.ReadAllText(path), Json) ?? new()
                    : new();
                // Saved before v0.2.50 (no order yet): start from the old view, most Odyle first (with refills since).
                return list.All(c => c.Order == 0)
                    ? list.OrderByDescending(c => OdyleRefill.Estimate(c.Current, c.VerifiedAt, DateTime.UtcNow).Current).ToList()
                    : list.OrderBy(c => c.Order == 0 ? int.MaxValue : c.Order).ToList();
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not read {Path}; starting an empty character list", path);
                return new();
            }
        }

        private readonly Lock saveGate = new();
        private Task lastSave = Task.CompletedTask;

        private void QueueSave()
        {
            lock (saveGate) lastSave = lastSave.ContinueWith(_ => Save(), TaskScheduler.Default);
        }

        /// <summary>Waits until the latest save has been written (call before the app exits).</summary>
        public Task FlushAsync()
        {
            lock (saveGate) return lastSave;
        }

        /// <summary>
        /// Writes the LATEST list, one save at a time. (Handing each save its own copy let two quick saves finish
        /// in the wrong order and leave the older list on disk; a test caught it.) Saves run one after another
        /// (QueueSave chains them), so Save takes no save lock of its own: holding one here while taking `gate`
        /// deadlocked against Store, which holds `gate` and queues a save.
        /// </summary>
        private void Save()
        {
            try
            {
                List<CharacterOdyle> list;
                lock (gate) list = characters.Select((c, i) => { var x = Copy(c); x.Order = i + 1; return x; }).ToList();
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                var tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(list, Json));
                File.Move(tmp, path, overwrite: true);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not save {Path}", path);
            }
        }

        private static CharacterOdyle Copy(CharacterOdyle c) => new()
        {
            Name = c.Name, ClassId = c.ClassId, Current = c.Current, Pool = c.Pool, VerifiedAt = c.VerifiedAt,
            Order = c.Order, Hidden = c.Hidden,
        };
    }
}

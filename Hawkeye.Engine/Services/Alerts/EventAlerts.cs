namespace Hawkeye.Engine.Services.Alerts
{
    /// <summary>
    /// The Shugo Event (v0.2.66). Owner, 2026-12-10: "shugo is every hr on the hr, but it gives 3 min to enter it before
    /// game starts"; "add Alerts tab which will include shugo alerts - allowed to enable disable and choose how many
    /// minutes before the event it will appear". Every hour on the UTC hour (the same minute as the UK hour; runs in the
    /// owner's recordings ended at five past 15:00, 16:00, 19:00, 20:00, 21:00 UK time), entry open for 3 minutes.
    /// </summary>
    public static class ShugoSchedule
    {
        public static readonly TimeSpan EntryOpen = TimeSpan.FromMinutes(3);
        public static readonly int[] LeadMinutes = [1, 2, 3, 5, 10];

        public enum Phase { None, Soon, Open }

        /// <summary>
        /// At <paramref name="nowUtc"/>: Soon (counting down, from <paramref name="leadMinutes"/> before the hour) with the
        /// time to the start, Open (the first 3 minutes of the hour) with the entry time left, or None.
        /// </summary>
        public static (Phase Phase, TimeSpan Left) At(DateTime nowUtc, int leadMinutes)
        {
            var hour = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, nowUtc.Hour, 0, 0, DateTimeKind.Utc);
            var sinceHour = nowUtc - hour;
            if (sinceHour < EntryOpen) return (Phase.Open, EntryOpen - sinceHour);
            var next = hour.AddHours(1);
            var toNext = next - nowUtc;
            return toNext <= TimeSpan.FromMinutes(Math.Max(0, leadMinutes)) ? (Phase.Soon, toNext) : (Phase.None, TimeSpan.Zero);
        }
    }

    /// <summary>
    /// Hidden cubes in view (v0.2.66). Owner, 2026-12-10: "let's add cube alerts there, but ditch the whole direction
    /// thing, let's just notify the user that a cube is nearby instead of directions, that way it's fair and equal to the
    /// sound a user hears, just a visual cue". Only what the game itself signals: a cube object coming into view
    /// (0x3634, the moment the game plays its sound), leaving view (0x3635), opened (0x363A, 0x8D6D). No position, no
    /// distance, no direction. Found 2026-11-26 from the owner's recording of finding a cube (protocol skill "Cubes").
    /// </summary>
    public sealed class CubeWatcher
    {
        /// <summary>
        /// The game's object codes for hidden cubes: 1200039 (2026-11-26, five openings in four recordings) and 1200041, a
        /// cube under water (v0.2.67; owner, 2026-12-10: "fix that cubes underwater have not been showing before", then
        /// "near one now, see it underwater": it came into view at 17:36:20, never in any earlier recording).
        /// </summary>
        public static readonly HashSet<uint> CubeCodes = [1200039, 1200041];

        /// <summary>A cube with no "out of view" or "opened" after it (a missed message, a teleport) stops showing after this.</summary>
        public static readonly TimeSpan MaxShown = TimeSpan.FromMinutes(2);

        private readonly Lock gate = new();
        private readonly Dictionary<int, DateTime> inView = new();
        private readonly Func<DateTime> now;

        /// <summary>A cube came into view that was not in view already (raised on the packet thread).</summary>
        public event Action? Appeared;

        public CubeWatcher() : this(null) { }
        public CubeWatcher(Func<DateTime>? clock) => now = clock ?? (() => DateTime.UtcNow);

        public void OnObjectAppeared(int entity, uint code)
        {
            if (!CubeCodes.Contains(code)) return;
            bool fresh;
            lock (gate)
            {
                Expire();
                fresh = inView.Count == 0;
                inView[entity] = now();
            }
            if (fresh) Appeared?.Invoke();
        }

        /// <summary>Out of view, opened, or gone: it stops showing.</summary>
        public void OnObjectGone(int entity)
        {
            lock (gate) inView.Remove(entity);
        }

        /// <summary>How many cubes are in view now.</summary>
        public int InView
        {
            get { lock (gate) { Expire(); return inView.Count; } }
        }

        private void Expire()
        {
            var t = now();
            foreach (var e in inView.Where(kv => t - kv.Value > MaxShown).Select(kv => kv.Key).ToList()) inView.Remove(e);
        }

        /// <summary>
        /// An object appearing (0x3634): [len][op][entity varint][u16 0x0004][u32 object code][f32 x][f32 y][f32 z]...
        /// Null when it is not that layout. The position is not read.
        /// </summary>
        public static (int Entity, uint Code)? ParseAppear(byte[] data)
        {
            int p = SkipHeader(data);
            if (!TryVarint(data, ref p, out int entity) || p + 6 > data.Length) return null;
            if (data[p] != 0x04 || data[p + 1] != 0x00) return null;
            return (entity, BitConverter.ToUInt32(data, p + 2));
        }

        /// <summary>The entity a 0x3635 / 0x363A / 0x8D6D message is about (the first varint after the opcode).</summary>
        public static int? ParseEntity(byte[] data)
        {
            int p = SkipHeader(data);
            return TryVarint(data, ref p, out int entity) ? entity : null;
        }

        private static int SkipHeader(byte[] data)
        {
            int p = 0;
            while (p < data.Length && (data[p] & 0x80) != 0) p++;
            return p + 1 + 2;
        }

        private static bool TryVarint(byte[] d, ref int p, out int value)
        {
            value = 0;
            int shift = 0;
            for (int n = 0; n < 5 && p < d.Length; n++)
            {
                byte b = d[p++];
                value |= (b & 0x7F) << shift;
                if ((b & 0x80) == 0) return true;
                shift += 7;
            }
            return false;
        }
    }
}

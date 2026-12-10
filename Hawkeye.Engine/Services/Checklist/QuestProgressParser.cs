namespace Hawkeye.Engine.Services.Checklist
{
    /// <summary>
    /// One quest counter as the game keeps it: <paramref name="Id"/> the game's number for the quest (e.g. 234211300 =
    /// the weekly "Collect Odyle" quest), <paramref name="Count"/> its progress, <paramref name="Claimed"/> how many of
    /// its reward tiers were claimed, <paramref name="AtUtc"/> when it last moved (null when it never did).
    /// </summary>
    public sealed record QuestProgress(int Id, int Count, int Claimed, DateTime? AtUtc);

    /// <summary>
    /// The game's quest counters (v0.2.65). Found 2026-12-10 with the owner gathering Odyle ("the quest is 14/20 but there
    /// are 3 levels /10 /20 and /30"):
    /// <list type="bullet">
    /// <item>0x5683, the whole list (2,369 counters, ~40 KB), sent at every login and character switch in the same instant
    /// as the Odyle counters 0x610B, just before it.</item>
    /// <item>0x5684, one counter changed, sent the moment it moves (each Odyle gathered: 1, 2, ... 13 in the owner's
    /// 2026-12-06 recording; 14 on 2026-12-10, called out by the owner).</item>
    /// </list>
    /// Both are [len varint][opcode][record count varint] then 17-byte records [u32 quest id][u32 count]
    /// [u64 unix ms of the last change, 0 if never][u8 reward tiers claimed]. On 2026-12-06 the main's list read 10 with
    /// 0 claimed, then 10 with 1 claimed (a tier claimed at 15:05), then 30 with 3 claimed; the alts read 0 with time 0.
    /// The list ends with ~130 bytes not read here.
    /// </summary>
    public static class QuestProgressParser
    {
        private const int RecordSize = 17;
        private const int MaxRecords = 20_000;
        private const long MinMs = 1_577_836_800_000;   // 2020-01-01
        private const long MaxMs = 4_102_444_800_000;   // 2100-01-01

        /// <summary>
        /// The records in a 0x5683 or 0x5684 message; only those <paramref name="keep"/> accepts (all when null). Null when the
        /// message does not have the layout (a record count that does not fit, or a time or count out of range).
        /// </summary>
        public static IReadOnlyList<QuestProgress>? Parse(byte[] data, Func<int, bool>? keep = null)
        {
            int p = 0;
            while (p < data.Length && (data[p] & 0x80) != 0) p++;
            p += 1 + 2;                                          // length varint, opcode
            if (!TryVarint(data, ref p, out int n) || n <= 0 || n > MaxRecords || p + (long)n * RecordSize > data.Length) return null;
            var list = new List<QuestProgress>();
            for (int i = 0; i < n; i++, p += RecordSize)
            {
                int id = BitConverter.ToInt32(data, p);
                int count = BitConverter.ToInt32(data, p + 4);
                long ms = BitConverter.ToInt64(data, p + 8);
                int claimed = data[p + 16];
                if (count < 0 || (ms != 0 && (ms < MinMs || ms > MaxMs))) return null;
                if (keep is not null && !keep(id)) continue;
                list.Add(new QuestProgress(id, count, claimed, ms == 0 ? null : DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime));
            }
            return list;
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

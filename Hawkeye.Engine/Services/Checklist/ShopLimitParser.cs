namespace Hawkeye.Engine.Services.Checklist
{
    /// <summary>
    /// One of the game's purchase limits: <paramref name="Id"/> the game's number for it, <paramref name="Count"/> how many
    /// were bought this period, <paramref name="ResetUtc"/> when the count goes back to 0.
    /// </summary>
    public sealed record ShopLimit(int Id, int Count, DateTime ResetUtc);

    /// <summary>
    /// The game's purchase limits (0x568E, v0.2.72). Found 2026-12-18 with the owner buying Odyle ("just bought 4 character
    /// odyle from the shop"): at 14:07:14 limit 100339 went 0 to 4 in one message, resetting Wednesday 12-23 07:00 UTC
    /// (the weekly reset). The same limit read 4 on other characters that week (bought 4 at a time at other hours) and 0
    /// on the rest: one count per character. Two kinds of message, same layout:
    /// <list type="bullet">
    /// <item>the whole list (13 limits since the Season 2 patch, 10 or 11 before), sent around a login or switch (not at
    /// every one: seen once in three logins on 12-18);</item>
    /// <item>one limit, sent the moment you buy (with 0x568F, the same record, and 0x568C, the number just bought).</item>
    /// </list>
    /// [len varint][opcode][2 bytes, 0 in every one seen][record count varint] then 16-byte records [u32 limit id]
    /// [u32 bought][u64 unix ms of the next reset].
    /// </summary>
    public static class ShopLimitParser
    {
        private const int RecordSize = 16;
        private const int MaxRecords = 1_000;
        private const long MinMs = 1_577_836_800_000;   // 2020-01-01
        private const long MaxMs = 4_133_980_800_000;   // 2101-01-01 (a limit that never resets reads 2099-12-31)

        /// <summary>The limits in a 0x568E message; null when it does not have the layout.</summary>
        public static IReadOnlyList<ShopLimit>? Parse(byte[] data)
        {
            int p = 0;
            while (p < data.Length && (data[p] & 0x80) != 0) p++;
            p += 1 + 2 + 2;                                      // length varint, opcode, the two 0 bytes
            if (!TryVarint(data, ref p, out int n) || n <= 0 || n > MaxRecords || p + (long)n * RecordSize != data.Length) return null;
            var list = new List<ShopLimit>(n);
            for (int i = 0; i < n; i++, p += RecordSize)
            {
                int id = BitConverter.ToInt32(data, p);
                int count = BitConverter.ToInt32(data, p + 4);
                long ms = BitConverter.ToInt64(data, p + 8);
                if (count < 0 || ms < MinMs || ms > MaxMs) return null;
                list.Add(new ShopLimit(id, count, DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime));
            }
            return list;
        }

        /// <summary>
        /// The limits a checklist column follows, as counters for <see cref="WeeklyChecklist.OnGameQuests"/>: the id made
        /// negative (<see cref="ChecklistActivities.ShopLimit"/>) so it never meets a quest's number. A weekly limit counts
        /// from the week before its reset; one whose reset has passed is 0 since then (the game may still send the old
        /// number).
        /// </summary>
        public static IReadOnlyList<QuestProgress> ToQuests(IEnumerable<ShopLimit> limits, DateTime nowUtc) =>
            limits.Where(l => ChecklistActivities.QuestTracked(ChecklistActivities.ShopLimit(l.Id)))
                  .Select(l => l.ResetUtc > nowUtc
                      ? new QuestProgress(ChecklistActivities.ShopLimit(l.Id), l.Count, 0, l.ResetUtc.AddDays(-7))
                      : new QuestProgress(ChecklistActivities.ShopLimit(l.Id), 0, 0, l.ResetUtc))
                  .ToList();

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

namespace Hawkeye.Engine.Services.Checklist
{
    /// <summary>
    /// Morphs (crafts) and their weekly counts (v0.2.72). Found 2026-12-18 with the owner ("just morphed 4 on sorc"): at
    /// 14:42:35 the request 0x8D87 and at 14:42:38 the result 0x8D8B for recipe 31070002, 4 made, 4 this week. The same
    /// recipe, 4 at a time, was morphed at 12-17 23:42 and 12-18 03:13 on two alts, each minutes after their 4 Odyle
    /// were bought; the 0x8D8F list read 31070002 = 4 on a character that had morphed and 0 on one that had not (the
    /// sorcerer at 14:42:32, just before), and 0 on every list after the 12-16 reset until the first morph. Another
    /// recipe's weekly count went 16 then 22 (6 more) across a daily reset (12-17 01:21 and 18:49): weekly.
    /// <list type="bullet">
    /// <item>0x8D8B, a morph done: [len][opcode][u16 0][u8 1][u32 recipe][u16 0x0550][u32 recipe][u32 made][u32 made]
    /// [12 bytes][u32 the account's count this week][u32 the character's count this week] (0 in the slot a recipe does not
    /// use). Found v0.2.73: 31070001, the account's 16 Odyle, made 1 at 16:15:15 on 12-18 read 1 in the first slot and 0
    /// in the second; 31070002, the character's 4, the other way round.</item>
    /// <item>0x8D8F, the counts when the morph window opens: [len][opcode][u32 0][count varint][(u32 recipe, u32 count)
    /// ...][count varint][(u32 recipe, u32 count) ...]: the account's recipes first (31070001), then the character's
    /// (31070002). A 9-byte 0x8D8F (as you pick a
    /// recipe) has no counts.</item>
    /// </list>
    /// </summary>
    public static class MorphParser
    {
        private const int RecordSize = 8;
        private const int MaxRecords = 5_000;

        /// <summary>
        /// The recipe and its counts this week after a morph (0x8D8B): <c>Account</c> for an account-wide recipe, <c>Week</c>
        /// for a character's; null when the message does not have the layout.
        /// </summary>
        public static (int Recipe, int Made, int Account, int Week)? ParseDone(byte[] data)
        {
            int p = Start(data);
            // The request (0x8D87) has the same layout, with the count before it: only the result is read.
            if (p < 3 || data[p - 2] != 0x8B || data[p - 1] != 0x8D) return null;
            if (data.Length - p != 41 || data[p] != 0 || data[p + 1] != 0 || data[p + 2] != 1) return null;
            int recipe = BitConverter.ToInt32(data, p + 3);
            if (BitConverter.ToInt32(data, p + 9) != recipe) return null;
            int made = BitConverter.ToInt32(data, p + 13);
            int account = BitConverter.ToInt32(data, p + 33);
            int week = BitConverter.ToInt32(data, p + 37);
            if (made <= 0 || week < 0 || account < 0) return null;
            return (recipe, made, account, week);
        }

        /// <summary>The count a morph's result gives for its recipe: the account's slot for an account-wide recipe (v0.2.73).</summary>
        public static int DoneCount((int Recipe, int Made, int Account, int Week) done) =>
            ChecklistActivities.AccountCounter(ChecklistActivities.MorphRecipe(done.Recipe)) ? done.Account : done.Week;

        /// <summary>Every recipe's count in a 0x8D8F list; null when the message does not have the layout (the short one included).</summary>
        public static IReadOnlyList<(int Recipe, int Count)>? ParseCounts(byte[] data)
        {
            int p = Start(data);
            if (p + 4 > data.Length || BitConverter.ToInt32(data, p) != 0) return null;
            p += 4;
            var list = new List<(int, int)>();
            for (int part = 0; part < 2; part++)
            {
                if (!TryVarint(data, ref p, out int n) || n < 0 || n > MaxRecords || p + (long)n * RecordSize > data.Length) return null;
                for (int i = 0; i < n; i++, p += RecordSize)
                {
                    int count = BitConverter.ToInt32(data, p + 4);
                    if (count < 0) return null;
                    list.Add((BitConverter.ToInt32(data, p), count));
                }
            }
            return p == data.Length && list.Count > 0 ? list : null;
        }

        /// <summary>
        /// The recipes a checklist column follows, as counters for <see cref="WeeklyChecklist.OnGameQuests"/> (id made
        /// negative, <see cref="ChecklistActivities.MorphRecipe"/>), read at <paramref name="nowUtc"/>.
        /// </summary>
        public static IReadOnlyList<QuestProgress> ToQuests(IEnumerable<(int Recipe, int Count)> counts, DateTime nowUtc) =>
            counts.Where(c => ChecklistActivities.QuestTracked(ChecklistActivities.MorphRecipe(c.Recipe)))
                  .Select(c => new QuestProgress(ChecklistActivities.MorphRecipe(c.Recipe), c.Count, 0, nowUtc))
                  .ToList();

        private static int Start(byte[] data)
        {
            int p = 0;
            while (p < data.Length && (data[p] & 0x80) != 0) p++;
            return p + 1 + 2;                                    // length varint, opcode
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

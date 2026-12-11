namespace Hawkeye.Engine.Services.Checklist
{
    /// <summary>The Daily Duty board as the game sends it: the count completed today and when the board expires.</summary>
    /// <param name="Accepted">The first count (0 to 6 as the owner took 5 dailies, 2026-12-11): not used, only logged.</param>
    /// <param name="Done">Daily Duty quests completed on this board.</param>
    /// <param name="ExpiresUtc">The next daily reset (07:00 UTC); a board from before the reset has this in the past.</param>
    public readonly record struct DailyDutyBoard(int Accepted, int Done, DateTime ExpiresUtc);

    /// <summary>
    /// Daily Duty (v0.2.68). Owner, 2026-12-10: "we can automate daily duty tomorrow"; 2026-12-11, recorded: "ok i took 5
    /// dailies", then "completed one daily now" and "finished one more just now". The board, 0x8D1C (1.4 to 1.7 KB), comes
    /// at login and again after each change: <c>[u32 accepted][u32 done]</c> right after the opcode, and the board's expiry
    /// as a u64 Unix ms time 17 bytes from the end. Seen: login 15:09 "5, 5" expiring 12-11 07:00 (yesterday's board, so
    /// yesterday's 5); taking the dailies 0 to 6 with 0 done, expiring 12-12 07:00; completions at 15:16:03 and 15:17:07
    /// made it 1 and then 2 done (each with a short 0x8D0F naming the quest).
    /// </summary>
    public static class DailyDutyParser
    {
        private static readonly long MinMs = new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
        private static readonly long MaxMs = new DateTimeOffset(2100, 1, 1, 0, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();

        /// <summary>The board, or null when the message does not have the layout.</summary>
        public static DailyDutyBoard? Parse(byte[] data)
        {
            int p = 0;
            while (p < data.Length && (data[p] & 0x80) != 0) p++;
            p += 1 + 2;                                              // length varint, opcode
            if (p + 8 > data.Length || data.Length < 64) return null;
            int accepted = BitConverter.ToInt32(data, p), done = BitConverter.ToInt32(data, p + 4);
            if (accepted is < 0 or > 50 || done is < 0 or > 50) return null;

            // The expiry: 17 bytes from the end in every board seen; else the last whole-hour time in the last 64 bytes.
            long? expiry = WholeHour(data, data.Length - 17);
            for (int i = data.Length - 8; expiry is null && i >= Math.Max(p + 8, data.Length - 64); i--) expiry = WholeHour(data, i);
            return expiry is { } ms ? new DailyDutyBoard(accepted, done, DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime) : null;
        }

        private static long? WholeHour(byte[] data, int at)
        {
            if (at < 0 || at + 8 > data.Length) return null;
            long ms = BitConverter.ToInt64(data, at);
            return ms > MinMs && ms < MaxMs && ms % 3_600_000 == 0 ? ms : null;
        }
    }
}

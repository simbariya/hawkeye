namespace Hawkeye.Engine.Services.Checklist
{
    /// <summary>
    /// The bound Kinah gained today (0xFFA7, v0.2.74), against the game's daily cap of 1 million. Found 2026-12-19 with
    /// the owner ("there is an actual tracker in game for 1mil bound kinah daily gain limit. Right now [the main] is on
    /// 147603/1m"): at 16:27:41 the message read 147603, and 170113 at 16:29:22 as the owner said "it is now at 170113".
    /// Sent at each gain, not at login: 527 of them on 12-18 and 12-19, each total at or above the one before on the same
    /// character, starting again from a few hundred on each character farmed (per character). Layout, 16 bytes after
    /// the opcode in every one seen: [len varint][opcode][u64 total gained today][u64 unix ms of the gain].
    /// </summary>
    public static class BoundKinahParser
    {
        /// <summary>The game's daily cap on bound Kinah gained.</summary>
        public const int DailyCap = 1_000_000;

        private const long MinMs = 1_577_836_800_000;   // 2020-01-01
        private const long MaxMs = 4_133_980_800_000;   // 2101-01-01

        /// <summary>The total gained today and when; null when the message does not have the layout.</summary>
        public static (long Total, DateTime AtUtc)? Parse(byte[] data)
        {
            int p = 0;
            while (p < data.Length && (data[p] & 0x80) != 0) p++;
            p += 1 + 2;                                          // length varint, opcode
            if (data.Length - p != 16) return null;
            long total = BitConverter.ToInt64(data, p);
            long ms = BitConverter.ToInt64(data, p + 8);
            if (total < 0 || total > int.MaxValue || ms < MinMs || ms > MaxMs) return null;
            return (total, DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime);
        }

        /// <summary>The whole percent of the cap (0 to 100) a total reads as.</summary>
        public static int Percent(long total) => (int)Math.Clamp(total * 100 / DailyCap, 0, 100);
    }
}

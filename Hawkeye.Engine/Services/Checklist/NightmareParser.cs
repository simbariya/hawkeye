namespace Hawkeye.Engine.Services.Checklist
{
    /// <summary>
    /// Nightmare tickets from the game's counters message (0x610B, sent at login and at every character switch; Odyle
    /// is read from the same message). Found 2026-11-28 with the owner calling out the Nightmare page: sorcerer
    /// "2(+3)/14" = counter 4 with 2 and extra 3; main "5/14" = 5; cleric "14/14" = 14 (in a 2026-11-26 recording).
    /// Opening the Nightmare page sends nothing new; the count arrives only at a login or switch.
    ///
    /// The message starts with a numbered list right after [len][opcode][count u8]: per counter
    /// [flags][u32 counter no.] then a u64 if flags&amp;1, a u64 if flags&amp;2, a value varint if flags&amp;4, an extra varint
    /// if flags&amp;8. Counter 4: value = tickets (refilled to at most 14), extra = the blue "(+N)" from extra content
    /// tickets (the game spends the 14 first).
    /// </summary>
    public static class NightmareParser
    {
        public const int CounterNo = 4;

        public static (int Current, int Extra)? Parse(byte[] data)
        {
            try
            {
                int p = 0;
                while (p < data.Length && (data[p] & 0x80) != 0) p++;
                p += 1 + 2 + 1;                                  // length varint, opcode, count
                while (p + 5 <= data.Length)
                {
                    byte flags = data[p];
                    if (flags > 0x0F) return null;
                    int no = BitConverter.ToInt32(data, p + 1);
                    if (no < 0 || no > 100_000) return null;
                    p += 5;
                    if ((flags & 1) != 0) p += 8;
                    if ((flags & 2) != 0) p += 8;
                    int value = 0, extra = 0;
                    if ((flags & 4) != 0 && !TryVarint(data, ref p, out value)) return null;
                    if ((flags & 8) != 0 && !TryVarint(data, ref p, out extra)) return null;
                    if (no == CounterNo)
                        return value is >= 0 and <= 1000 && extra is >= 0 and <= 1000 ? (value, extra) : null;
                    if (no > CounterNo) return null;              // numbered in order: 4 was not sent
                }
            }
            catch (ArgumentException) { }
            return null;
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

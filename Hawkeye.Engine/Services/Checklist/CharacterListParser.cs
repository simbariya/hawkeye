using System.Text;

namespace Hawkeye.Engine.Services.Checklist
{
    /// <summary>One character from the game's character list (0x3626).</summary>
    public sealed record ListedCharacter(string Name, int Server, int Level, long CharacterId);

    /// <summary>
    /// Reads the character list the game sends at login and at every character switch (0x3626, about 10 KB): your
    /// characters on the server you are logging into. Found 2026-11-28 on the owner's recordings (two lists, six
    /// entries each, five of them named; the sixth entry ends with the message and has no name, so it is skipped).
    ///
    /// Each entry starts with the 8-byte key also used in the arena, [u32 character id][u16 0][u16 server id], then
    /// [u32 0][u64 ms since 1970]; about 400 bytes later comes [name length][UTF-8 name][u32][0x01][0x01 or 0x02]
    /// [u8 level] (level 45 on the owner's mains, 12 on a new alt). The bytes in between (appearance) vary.
    /// </summary>
    public static class CharacterListParser
    {
        private static readonly UTF8Encoding StrictUtf8 = new(false, true);

        public static IReadOnlyList<ListedCharacter> Parse(byte[] data)
        {
            var keys = new List<(int At, long Id, int Server)>();
            for (int i = 3; i + 20 <= data.Length; i++)
            {
                if (data[i + 4] != 0 || data[i + 5] != 0) continue;
                int server = data[i + 6] | data[i + 7] << 8;
                if (server < 1000 || server > 2999) continue;
                if (BitConverter.ToUInt32(data, i + 8) != 0) continue;
                long ms = BitConverter.ToInt64(data, i + 12);
                if (ms < 1_600_000_000_000 || ms > 2_200_000_000_000) continue;
                uint id = BitConverter.ToUInt32(data, i);
                if (id == 0 || keys.Any(k => k.Id == id)) continue;
                keys.Add((i, id, server));
                i += 19;
            }

            var list = new List<ListedCharacter>();
            for (int k = 0; k < keys.Count; k++)
            {
                int from = keys[k].At + 20, to = k + 1 < keys.Count ? keys[k + 1].At : data.Length;
                if (FindName(data, from, to) is { } found && list.All(c => c.Name != found.Name))
                    list.Add(new ListedCharacter(found.Name, keys[k].Server, found.Level, keys[k].Id));
            }
            return list;
        }

        /// <summary>The first [len][name][u32 small][0x01][0x01|0x02][level] in [from, to).</summary>
        private static (string Name, int Level)? FindName(byte[] data, int from, int to)
        {
            for (int j = from; j < to; j++)
            {
                int len = data[j];
                if (len < 2 || len > 48) continue;
                int end = j + 1 + len;
                if (end + 7 > data.Length || end > to) continue;
                if (data[end + 4] != 0x01 || (data[end + 5] != 0x01 && data[end + 5] != 0x02)) continue;
                if (BitConverter.ToUInt32(data, end) > 1000) continue;
                int level = data[end + 6];
                if (level < 1 || level > 100) continue;
                bool plain = true;
                for (int x = j + 1; x < end; x++) if (data[x] < 0x20 || data[x] == 0x7F) { plain = false; break; }
                if (!plain) continue;
                string name;
                try { name = StrictUtf8.GetString(data, j + 1, len); } catch (DecoderFallbackException) { continue; }
                return (name, level);
            }
            return null;
        }
    }
}

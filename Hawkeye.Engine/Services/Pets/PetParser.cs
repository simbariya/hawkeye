namespace Hawkeye.Engine.Services.Pets
{
    /// <summary>One pet in your collection: level 0 to 3, and souls toward the next level.</summary>
    public readonly record struct PetState(int Level, int Souls);

    /// <summary>One item in a Black Cloud Merchant tab.</summary>
    public sealed record ShopItem(int Listing, int ItemId, int Tier, long ListPrice, long Price);

    /// <summary>One Black Cloud Merchant tab as the game sent it, with the time its list refreshes (UTC).</summary>
    public sealed record ShopTab(int Tab, IReadOnlyList<ShopItem> Items, DateTime RefreshUtc);

    /// <summary>
    /// Pet collection and Black Cloud Merchant messages (found 2026-12-06 in the owner's recording, with his screenshots
    /// of the shop's Pets tab and the Pets window, and two pet purchases as ground truth):
    /// <list type="bullet">
    /// <item><b>0x9000 collection</b> (5.8 KB, at login and every zone change; the same on every character):
    ///   <c>[len][op][4 bytes][varint n] n x [u32 pet][u32 pet][u32 level]</c>, then <c>[varint m] m x [u32 pet][u32 souls]</c>
    ///   (souls toward the next level: "35/75" at level 2 is 35), then more not read.</item>
    /// <item><b>0x900D souls gained</b> <c>[u8 count] count x [u32 pet][u32 souls added]</c> (a purchase: +5).</item>
    /// <item><b>0x900E souls now</b> and <b>0x9010 level now</b> (<c>[u16][u8 count]</c> first): sent when a pet levels up.</item>
    /// <item><b>0x5691 shop tab</b> <c>[len][op][u8 tab][u8 count]</c> then per item <c>[u32 listing][u32 item][u64 quantity]
    ///   [u8 discount tier][u8 0x5D][u64 list price][u64 price]</c>, with one extra byte before some items (0x55, 0x75,
    ///   0x05: not understood, skipped), then <c>[u64 refresh ms since 1970][u32]</c>.</item>
    /// <item><b>0x5695 bought</b> <c>[len][op][u16][u8 tab][u32 listing]</c>.</item>
    /// </list>
    /// A pet item's number is its pet number plus 534,758,999 (both purchases: 534,760,092 gave pet 1093, 534,760,081 pet 1082).
    /// </summary>
    public static class PetParser
    {
        public const int TabSpecial = 0x65;
        public const int TabSkins = 0x67;
        public const int TabPets = 0x68;

        /// <summary>Shop item number minus this is the pet's number.</summary>
        public const int ItemOffset = 534_758_999;

        /// <summary>Souls a pet needs to go from <paramref name="level"/> to the next (owner: level 2 needs 25, level 3 needs 75); 0 at level 3.</summary>
        public static int SoulsToNext(int level) => level switch { 1 => 25, 2 => 75, _ => 0 };

        /// <summary>Souls one purchase gives.</summary>
        public const int SoulsPerPurchase = 5;

        /// <summary>The pet a shop item gives, or null when it is not a pet.</summary>
        public static int? PetFor(int itemId)
        {
            long pet = (long)itemId - ItemOffset;
            return pet is >= 1000 and < 2000 ? (int)pet : null;
        }

        private static int Body(byte[] d)
        {
            int p = 0;
            while (p < d.Length && (d[p] & 0x80) != 0) p++;
            return p + 1 + 2;   // past the length varint and the opcode
        }

        private static bool TryVarint(byte[] d, ref int p, out int value)
        {
            value = 0;
            for (int shift = 0; shift < 35; shift += 7)
            {
                if (p >= d.Length) return false;
                byte b = d[p++];
                value |= (b & 0x7F) << shift;
                if ((b & 0x80) == 0) return true;
            }
            return false;
        }

        /// <summary>The collection message: every pet with its level and souls. Null if it does not read cleanly.</summary>
        public static Dictionary<int, PetState>? ParseCollection(byte[] d)
        {
            int p = Body(d) + 4;
            if (!TryVarint(d, ref p, out int n) || n <= 0 || n > 2000 || p + n * 12 > d.Length) return null;
            var levels = new Dictionary<int, int>(n);
            for (int i = 0; i < n; i++, p += 12)
            {
                int id = BitConverter.ToInt32(d, p);
                int level = BitConverter.ToInt32(d, p + 8);
                if (id != BitConverter.ToInt32(d, p + 4) || id is < 1000 or >= 2000 || level is < 0 or > 3) return null;
                levels[id] = level;
            }
            var pets = levels.ToDictionary(x => x.Key, x => new PetState(x.Value, 0));
            if (!TryVarint(d, ref p, out int m) || m < 0 || m > 2000 || p + m * 8 > d.Length) return pets;
            for (int i = 0; i < m; i++, p += 8)
            {
                int id = BitConverter.ToInt32(d, p);
                int souls = BitConverter.ToInt32(d, p + 4);
                if (id is < 1000 or >= 2000 || souls is < 0 or > 1000) break;
                if (pets.TryGetValue(id, out var s)) pets[id] = s with { Souls = souls };
            }
            return pets;
        }

        /// <summary>0x900D / 0x900E: <c>[u8 count]</c> then (pet, number) pairs.</summary>
        public static List<(int Pet, int Value)> ParsePairs(byte[] d)
        {
            int p = Body(d);
            return Pairs(d, p);
        }

        /// <summary>0x9010: <c>[u16][u8 count]</c> then (pet, level) pairs.</summary>
        public static List<(int Pet, int Value)> ParseLevels(byte[] d) => Pairs(d, Body(d) + 2);

        private static List<(int, int)> Pairs(byte[] d, int p)
        {
            var list = new List<(int, int)>();
            if (p >= d.Length) return list;
            int count = d[p++];
            for (int i = 0; i < count && p + 8 <= d.Length; i++, p += 8)
            {
                int id = BitConverter.ToInt32(d, p);
                if (id is < 1000 or >= 2000) break;
                list.Add((id, BitConverter.ToInt32(d, p + 4)));
            }
            return list;
        }

        /// <summary>A shop tab. Null if it does not read cleanly.</summary>
        public static ShopTab? ParseShop(byte[] d)
        {
            int p = Body(d);
            if (p + 2 + 12 > d.Length) return null;
            int tab = d[p], count = d[p + 1];
            p += 2;
            if (count is 0 or > 50) return null;
            var items = new List<ShopItem>(count);
            for (int i = 0; i < count; i++)
            {
                if (!IsItem(d, p) && IsItem(d, p + 1)) p++;   // the odd extra byte before some items
                if (!IsItem(d, p)) return null;
                items.Add(new ShopItem(BitConverter.ToInt32(d, p), BitConverter.ToInt32(d, p + 4), d[p + 16],
                    BitConverter.ToInt64(d, p + 18), BitConverter.ToInt64(d, p + 26)));
                p += 34;
            }
            if (p + 8 > d.Length) return null;
            long ms = BitConverter.ToInt64(d, p);
            if (ms is < 1_600_000_000_000 or > 4_000_000_000_000) return null;
            return new ShopTab(tab, items, DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime);
        }

        // [u32 listing < 2^24][u32 item][u64 quantity 1..10000][tier][currency][u64 list price][u64 price <= list price]
        private static bool IsItem(byte[] d, int p)
        {
            if (p + 34 > d.Length) return false;
            if (d[p + 3] != 0) return false;
            long qty = BitConverter.ToInt64(d, p + 8);
            long list = BitConverter.ToInt64(d, p + 18), price = BitConverter.ToInt64(d, p + 26);
            return qty is >= 1 and <= 10_000 && list > 0 && price > 0 && price <= list && list < 100_000_000_000;
        }

        /// <summary>A purchase: (tab, listing). Null if it does not read.</summary>
        public static (int Tab, int Listing)? ParsePurchase(byte[] d)
        {
            int p = Body(d) + 2;
            if (p + 5 > d.Length) return null;
            return (d[p], BitConverter.ToInt32(d, p + 1));
        }
    }
}

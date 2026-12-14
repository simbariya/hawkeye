namespace Hawkeye.Engine.Services.Checklist
{
    /// <summary>
    /// Abyss Supply Requests (v0.2.65). Owner, 2026-12-10: "on cleric i am currently at 5/10 done daily and 2/10 done
    /// weekly, i can do 1 of each so you can track that automatically"; "you only get reward with full card".
    /// <list type="bullet">
    /// <item>0xE256, the board, at every login, switch and zone change: four tabs, each
    /// <c>[u32 tab id][u8 place: 1 Emergency (daily), 2 Weekly, 3 Regular: Craft, 4 Regular: Boss][0x68 ...]</c>, then
    /// 12-byte cards <c>[u32 tab id][u32 card][u32 items delivered]</c>. The tab ids change with each period (12-06:
    /// 5402115 / 5402121; 12-10: 5402212 / 5402221), so they are learned from the board. A card's delivered count does
    /// not say whether it is full (cards need 2 to 20 items), so the board alone cannot give the count done.</item>
    /// <item>0xE23F, the reward for a FULL card (no reward for part of one): <c>[u32 tab id][u32 card][u32 0][u8 n]
    /// [n x (u32 item, u32 amount)]</c>. Checked 2026-12-10 against the owner's screenshots: Emergency Blacksmith Weapon
    /// paid 390 / 1,530 ("390 / 1.5K"); the two Weekly cards handed in show Delivery Complete (2/2 and 3/3).</item>
    /// </list>
    /// </summary>
    public static class SupplyRequestParser
    {
        public const int Emergency = 1, Weekly = 2;

        /// <summary>The board's tab ids by place (1 to 4); empty when the message does not have the layout.</summary>
        public static Dictionary<int, int> ParseBoard(byte[] data)
        {
            var tabs = new Dictionary<int, int>();
            for (int i = 0; i + 6 <= data.Length; i++)
            {
                int tab = BitConverter.ToInt32(data, i);
                byte place = data[i + 4];
                if (tab is > 5_000_000 and < 6_000_000 && place is >= 1 and <= 4 && data[i + 5] == 0x68 && !tabs.ContainsKey(place))
                    tabs[place] = tab;
            }
            return tabs.ContainsKey(Emergency) && tabs.ContainsKey(Weekly) ? tabs : new();
        }

        /// <summary>A full card's reward (0xE23F): its tab id and card number.</summary>
        public static (int Tab, int Card)? ParseReward(byte[] data)
        {
            int p = 0;
            while (p < data.Length && (data[p] & 0x80) != 0) p++;
            p += 1 + 2;                                          // length varint, opcode
            if (p + 8 > data.Length) return null;
            int tab = BitConverter.ToInt32(data, p), card = BitConverter.ToInt32(data, p + 4);
            return tab is > 5_000_000 and < 6_000_000 && card > 0 ? (tab, card) : null;
        }
    }

    /// <summary>
    /// Which supply tab is which right now (learned from the board 0xE256), so a full card's reward 0xE23F can count on
    /// the checklist: Emergency = Supply Requests daily, Weekly = weekly. Until a board has been seen (Hawkeye started
    /// after the last zone change) a reward cannot be placed and is only logged. The same card is never counted twice for
    /// the same character. Every character gets the same cards each day (2026-12-14: the owner's chanter handed in five of
    /// the cards his main had at 11:11), so until v0.2.69, when this was remembered for all characters together, an alt's
    /// cards were taken for repeats and not counted.
    /// </summary>
    public sealed class SupplyBoard
    {
        private readonly Lock gate = new();
        private Dictionary<int, int> tabs = new();
        private readonly Queue<(string Who, int Tab, int Card)> counted = new();

        public void OnBoard(Dictionary<int, int> board)
        {
            if (board.Count == 0) return;
            lock (gate) tabs = board;
        }

        /// <summary>
        /// The checklist column a full card of <paramref name="tab"/> counts for on <paramref name="who"/>, or null
        /// (another tab, unknown, or that character's card counted already).
        /// </summary>
        public string? ColumnFor(int tab, int card, string who)
        {
            lock (gate)
            {
                string? column = tabs.GetValueOrDefault(SupplyRequestParser.Emergency) == tab ? "supply-day"
                    : tabs.GetValueOrDefault(SupplyRequestParser.Weekly) == tab ? "supply-week" : null;
                var key = (who.ToLowerInvariant(), tab, card);
                if (column is null || counted.Contains(key)) return null;
                counted.Enqueue(key);
                if (counted.Count > 256) counted.Dequeue();
                return column;
            }
        }

        public bool Known { get { lock (gate) return tabs.Count > 0; } }
    }
}

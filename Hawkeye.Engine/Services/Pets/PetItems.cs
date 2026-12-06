namespace Hawkeye.Engine.Services.Pets
{
    /// <summary>
    /// Which pet a Black Cloud Merchant item gives (v0.2.54). Pet items are numbered 534,760,001 and up, but the game does
    /// not number them in pet order: item minus 534,758,999 is the pet's number for the older pets (checked on 10, up to
    /// Pretor Veil Administrator, 1103), while above that the numbers are shuffled (Parasite Swarm, pet 1159, is item
    /// 534,760,110) and the gaps in the pet numbers belong to other pets. So: the links checked on the owner's screens
    /// and purchases, then the rule for items up to 534,760,102 that land on a real pet, else unknown until learned
    /// (a purchase names the pet; the user can pick it in Extras > Pets).
    /// </summary>
    public static class PetItems
    {
        public const int Offset = 534_758_999;

        /// <summary>
        /// Item: pet, checked (owner's shop screenshots 2026-12-06, his six purchases that day: the souls message names the
        /// pet, his word on Parasite Swarm and Kerubian). Elite Guardite and Parasite Swarm were worked out from the
        /// screenshots first and then confirmed by purchases.
        /// </summary>
        public static readonly IReadOnlyDictionary<int, int> Checked = new Dictionary<int, int>
        {
            [534_760_017] = 1018,   // Varg Berserker
            [534_760_042] = 1043,   // Elite Ursus
            [534_760_053] = 1054,   // Mumu Warrior (bought: +5 souls to 1054)
            [534_760_059] = 1060,   // Starturtle
            [534_760_077] = 1078,   // Urugugu Brawler (bought: +5 souls to 1078)
            [534_760_081] = 1082,   // Ultimate Fire Spirit (bought: +5 souls to 1082)
            [534_760_087] = 1088,   // Pino Worker
            [534_760_091] = 1092,   // Lesser Wind Spirit
            [534_760_092] = 1093,   // Phantasmal Lakshmi (bought: +5 souls to 1093)
            [534_760_102] = 1103,   // Pretor Veil Administrator
            [534_760_110] = 1159,   // Parasite Swarm
            [534_760_114] = 1179,   // Drana Mutant
            [534_760_143] = 1170,   // Kerubian
            [534_760_144] = 1178,   // Spirit King's Bodyguard Warrior
            [534_760_125] = 1166,   // Superior Earth Spirit (owner's screenshot 16:56, Pets bottom 3)
            [534_760_130] = 1167,   // Flame Stone Guardian Statue (owner's pick, then bought 17:02: +5 souls to 1167)
            [534_760_131] = 1191,   // Furious Feruk (pick, then bought 17:02: +5 souls to 1191)
            [534_760_137] = 1172,   // Duduka Worker (screenshot 16:56, Special card 10)
            [534_760_160] = 1129,   // Drana Swarm
            [534_760_165] = 1134,   // Eternal Coradon (screenshot 16:56, Pets bottom 1)
            [534_760_187] = 1217,   // Congealed Drana (owner, correcting his pick of Ashen Dionae)
            [534_760_189] = 1190,   // Elite Poisonous Spore Fungen (pick, then bought 17:02: +5 souls to 1190)
            [534_760_190] = 1196,   // Elite Dratona (bought 16:29: +5 souls to 1196)
            [534_760_200] = 1175,   // Faded Predator (screenshot 16:56, Pets bottom 4)
            [534_760_201] = 1180,   // Faded Mutant (owner's pick, then bought: +5 souls to 1180)
            [534_760_207] = 1206,   // Elite Guardite
            [534_760_214] = 1208,   // Ashen Agrint (pick, then bought 17:02: +5 souls to 1208)
        };

        /// <summary>A pet item (whether or not its pet is known).</summary>
        public static bool IsPetItem(int item) => (long)item - Offset is >= 1000 and < 2000;

        /// <summary>The pet this item gives when known from the table or the rule; null when unknown.</summary>
        public static int? Known(int item)
        {
            if (Checked.TryGetValue(item, out int pet)) return pet;
            long n = (long)item - Offset;
            return n is >= 1000 and <= 1103 && PetCatalog.All.ContainsKey((int)n) ? (int)n : null;
        }
    }
}

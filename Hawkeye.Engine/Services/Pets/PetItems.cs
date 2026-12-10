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
            [534_760_114] = 1179,   // Drana Mutant (screenshot 12-06; 534_760_204 is Drana Mutant too, by a purchase 2026-12-10:
                                    // the only pet with two items so far, they differ in tier)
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
            // v0.2.66: folded in from the owner's Hawkeye (pets.json, 2026-12-10; owner: "check if i mostly filled all the
            // pets, so others get my list instead of having unknown"). "bought" = learned from a purchase (the souls
            // message named the pet), "pick" = the owner chose it on Extras > Pets.
            [534_760_003] = 1004,   // Fossa (bought)
            [534_760_007] = 1008,   // Baby Odyle Spider (bought)
            [534_760_008] = 1009,   // Kernon (bought)
            [534_760_019] = 1114,   // Ashen Spider (bought)
            [534_760_023] = 1116,   // Withered Branch Spider (bought)
            [534_760_031] = 1032,   // Elite Keneire (bought)
            [534_760_040] = 1041,   // Cave Bat (bought)
            [534_760_043] = 1044,   // Aultross's Doppelganger (bought)
            [534_760_045] = 1046,   // Armadon (bought)
            [534_760_054] = 1055,   // Grave Rat (bought)
            [534_760_056] = 1057,   // Coradon (bought)
            [534_760_058] = 1059,   // Giant Bee (bought)
            [534_760_060] = 1061,   // Slime (bought)
            [534_760_062] = 1063,   // Vigilant Oculazen (bought)
            [534_760_067] = 1068,   // Krao Test Subject (bought)
            [534_760_070] = 1071,   // Cadaver Insectoid (bought)
            [534_760_071] = 1072,   // Tog (bought)
            [534_760_075] = 1115,   // Kuru Overseer (pick)
            [534_760_078] = 1079,   // Ultimate Wind Spirit (bought)
            [534_760_079] = 1080,   // Sentinel K'nash (bought)
            [534_760_080] = 1081,   // Dionae (bought)
            [534_760_084] = 1117,   // Unstable Spider (pick)
            [534_760_089] = 1090,   // Ultimate Water Spirit (bought)
            [534_760_098] = 1099,   // Elite Karnif (bought)
            [534_760_099] = 1100,   // Ultimate Earth Spirit (bought)
            [534_760_101] = 1102,   // Dried Up Forest Guardian (bought)
            [534_760_103] = 1104,   // Manduri Trebuchet Worker (pick)
            [534_760_104] = 1105,   // Biruta Herbalist (bought)
            [534_760_105] = 1106,   // Tayga (pick)
            [534_760_106] = 1107,   // Krao Seal Guardian (bought)
            [534_760_107] = 1108,   // Enhanced Krall Combatant (pick)
            [534_760_108] = 1109,   // Enhanced Krall Sentry (pick)
            [534_760_109] = 1110,   // Blue Kalgolem (pick)
            [534_760_111] = 1209,   // Thin Agrint (pick)
            [534_760_112] = 1140,   // Forest Monster (pick)
            [534_760_113] = 1214,   // Black Spirit (pick)
            [534_760_115] = 1219,   // Zelophi (pick)
            [534_760_116] = 1215,   // Predator Saraswati (bought)
            [534_760_117] = 1200,   // Naga Elite Priest (pick)
            [534_760_118] = 1146,   // Gatekeeper Pinopi (bought)
            [534_760_119] = 1124,   // Zaif (pick)
            [534_760_120] = 1168,   // Lesser Water Spirit (pick)
            [534_760_121] = 1169,   // Intermediate Water Spirit (pick)
            [534_760_122] = 1155,   // Superior Water Spirit (pick)
            [534_760_124] = 1165,   // Intermediate Earth Spirit (pick)
            [534_760_126] = 1213,   // Lesser Fire Spirit (pick)
            [534_760_127] = 1187,   // Intermediate Fire Spirit (pick)
            [534_760_129] = 1199,   // Flame Barghest (bought)
            [534_760_132] = 1188,   // Vivel (pick)
            [534_760_133] = 1147,   // Dratona (pick)
            [534_760_134] = 1163,   // Basilisk (bought)
            [534_760_136] = 1182,   // Elite Soulless Corpse Gnat (bought)
            [534_760_138] = 1173,   // Duduka Trebuchet Worker (pick)
            [534_760_139] = 1194,   // Guardite (pick)
            [534_760_140] = 1184,   // Drakan Watcher (pick)
            [534_760_141] = 1195,   // Dracuni Herbalist (pick)
            [534_760_142] = 1162,   // Kerubar (pick)
            [534_760_147] = 1216,   // Dark Spirit (pick)
            [534_760_149] = 1118,   // Aberrant Bee (pick)
            [534_760_150] = 1119,   // Aberrant Coradon (pick)
            [534_760_151] = 1120,   // Young Kailin (pick)
            [534_760_152] = 1121,   // Young Slink (pick)
            [534_760_153] = 1122,   // Young Tog (bought)
            [534_760_154] = 1123,   // Young Ursus (pick)
            [534_760_156] = 1125,   // Aberrant Zaif (bought)
            [534_760_157] = 1126,   // Aberrant Tog (pick)
            [534_760_158] = 1127,   // Odyle Stone Spirit (bought)
            [534_760_161] = 1130,   // Mutated Cadaver Insectoid (pick)
            [534_760_162] = 1131,   // Drana Spore (pick)
            [534_760_163] = 1132,   // Ashen Lupyllini (pick)
            [534_760_164] = 1133,   // Forest Dionae (bought)
            [534_760_166] = 1135,   // Ashen Dionae (bought)
            [534_760_167] = 1136,   // Rafflesia (pick)
            [534_760_168] = 1137,   // Mumu Worker (pick)
            [534_760_169] = 1138,   // Mumu Overseer (bought)
            [534_760_170] = 1139,   // Swamp Monster (bought)
            [534_760_172] = 1141,   // Marsh Targon (pick)
            [534_760_173] = 1142,   // Distorted Mutant (bought)
            [534_760_174] = 1143,   // Mutated Ursus (bought)
            [534_760_175] = 1144,   // Mutated Forest Guardian (bought)
            [534_760_176] = 1145,   // Mutated Insectoid Valka (bought)
            [534_760_179] = 1148,   // Drakana Kalgolem (bought)
            [534_760_184] = 1177,   // Ancient Spirit (bought)
            [534_760_185] = 1186,   // Poison Blood (bought)
            [534_760_186] = 1160,   // Drana Contaminant (bought)
            [534_760_188] = 1157,   // Cadaver Cleaner (bought)
            [534_760_191] = 1156,   // Elite Klaw (bought)
            [534_760_192] = 1158,   // Venomous Insect Sram (bought)
            [534_760_197] = 1181,   // Brax (pick)
            [534_760_198] = 1201,   // Modified Lupyllini (pick)
            [534_760_199] = 1174,   // Drana Predator (pick)
            [534_760_202] = 1154,   // Faded Mutant Brute (bought)
            [534_760_203] = 1161,   // Faded Floater (bought)
            [534_760_204] = 1179,   // Drana Mutant (bought)
            [534_760_206] = 1193,   // Addicted Shulak Cart Worker (bought)
            [534_760_208] = 1197,   // Watcher Guardite (pick)
            [534_760_209] = 1171,   // Kerubiel (pick)
            [534_760_211] = 1202,   // Decomposed Lupyllini (pick)
            [534_760_212] = 1218,   // Faded Drana (bought)
            [534_760_213] = 1176,   // Mudthorn (bought)
            [534_760_215] = 1198,   // Ashen Basilisk (bought)
            [534_760_216] = 1203,   // Tamed Karnif (bought)
            [534_760_217] = 1185,   // Dratona Tinkerer (bought)
            [534_760_221] = 1183,   // Soulless Corpse Gnat (bought)
            [534_760_222] = 1210,   // Dry Leaf Agrint (pick)
            [534_760_223] = 1189,   // Tamed Zaif (bought)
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

using System.Text.Json.Serialization;

namespace Hawkeye.Engine.Settings
{
    /// <summary>What a tracked skill icon follows.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum TrackMode
    {
        /// <summary>Bright when ready, dark with a countdown while on cooldown.</summary>
        Cooldown,

        /// <summary>Bright with a countdown while the buff is up, dim with a red frame when it has run out.</summary>
        Buff,
    }

    /// <summary>The overall look, chosen in Settings (owner picked these three on 2026-11-21).</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum Look
    {
        /// <summary>Black glass slab, hairline bars, big thin numerals. The default.</summary>
        Monolith,
        /// <summary>Deep glass, bars fading to a glowing edge, a light drifting along the top.</summary>
        Aurora,
        /// <summary>Charcoal, hairline rules, vermilion accent, serif numerals.</summary>
        Graphite,
    }

    /// <summary>How a fight on a training dummy is measured.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    /// <summary>Where Theostone alerts show (v0.2.19): their own window you can drag anywhere, or over the meter.</summary>
    public enum TheostonePlace
    {
        Screen,
        Meter,
    }

    public enum DummyMode
    {
        /// <summary>Starts on your first hit and stops by itself after DummyMinutes.</summary>
        Timed,

        /// <summary>You press Start on the meter; it counts from your next hit until you press Stop.</summary>
        StartStop,
    }

    public sealed class TrackedSkill
    {
        public int SkillId { get; set; }
        public TrackMode Mode { get; set; } = TrackMode.Cooldown;

        /// <summary>
        /// The character this icon belongs to (v0.2.71; owner, 2026-12-18: "per char layout for skill tracker ... when i
        /// switch to alts i dont see all the chosen skills on my ranger when im on a cleric"). "" = tracked before
        /// v0.2.71 (or before any character was known): <see cref="Services.Timed.TrackerLayouts"/> hands it to the
        /// first character of the skill's class.
        /// </summary>
        public string Character { get; set; } = "";

        /// <summary>
        /// Unticked: no icon and no timers, but it stays in the list with its mode and position (owner, 2026-11-21:
        /// switch skills off on another character instead of deleting them). Older settings files load as active.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// Pop up (v0.2.38; owner, 2026-11-26: "it only appears when x seconds left until buff expires or cd almost
        /// ready"): 0 = always on screen; otherwise the icon shows only from this many seconds before the cooldown ends
        /// or the buff runs out, and a moment after. Steps since v0.2.51: 2, 3, 5, 10 (owner, 2026-12-05); the old 15
        /// step loads as 10.
        /// </summary>
        public int PopUpSeconds { get => popUpSeconds; set => popUpSeconds = value > 10 ? 10 : value; }
        private int popUpSeconds;

        /// <summary>Play the "skill ready" sound for this skill (v0.2.51), when that sound is switched on.</summary>
        public bool Sound { get; set; } = true;

        /// <summary>Screen position of the icon (null = not placed yet).</summary>
        public double? Left { get; set; }
        public double? Top { get; set; }
    }

    /// <summary>One sound alert (v0.2.51): off by default; a built-in sound's id, or "file" for <see cref="File"/>.</summary>
    public sealed class SoundAlert
    {
        public bool On { get; set; }
        public string Sound { get; set; } = "chime";
        /// <summary>Your own sound file (wav, mp3, wma), used when <see cref="Sound"/> is "file".</summary>
        public string File { get; set; } = "";
    }

    /// <summary>
    /// Everything Hawkeye remembers between runs. Saved as JSON in %AppData%\Hawkeye\settings.json.
    /// </summary>
    public sealed class HawkeyeSettings
    {
        // ---- meter window ----
        public double Opacity { get; set; } = 0.92;
        public Look Look { get; set; } = Look.Monolith;
        public double? WindowLeft { get; set; }
        public double? WindowTop { get; set; }
        public double? WindowWidth { get; set; }
        public double? WindowHeight { get; set; }
        /// <summary>
        /// The lock button (v0.2.58): the meter stays put and clicks go through it to the game. Alt + click on the lock
        /// unlocks it.
        /// </summary>
        public bool MeterLocked { get; set; }

        // ---- ping in the header; FPS, CPU and RAM in a small tab under the meter's right corner (v0.2.61) ----
        public bool ShowPing { get; set; } = true;
        // Off for new installs since v0.2.61 (owner: "by default only ping is displayed"); saved choices are kept.
        public bool ShowFps { get; set; }
        public bool ShowCpu { get; set; }
        public bool ShowRam { get; set; }

        // ---- meter rows ----
        /// <summary>Meter height follows your group: room for every member, up to 5 rows. Off: resize it yourself.</summary>
        public bool AutoHeight { get; set; } = true;
        /// <summary>Show each player's total damage next to their DPS.</summary>
        public bool ShowTotalDamage { get; set; } = false;
        /// <summary>Show how many times each player died on this boss (all pulls since its last kill).</summary>
        public bool ShowDeaths { get; set; } = true;
        /// <summary>Show combat power after each name (you and your group: the game sends it for no one else; v0.2.35).</summary>
        public bool ShowCombatPower { get; set; } = true;
        /// <summary>A thin boss HP line under the meter's header: HP left, total and percent (v0.2.69).</summary>
        public bool ShowBossHp { get; set; } = true;

        /// <summary>Flash a small alert on the meter when your Theostone procs (v0.2.17).</summary>
        public bool TheostoneAlertsYours { get; set; } = true;

        /// <summary>Flash a small red alert on the meter when someone's Theostone hits you (v0.2.17).</summary>
        public bool TheostoneAlertsOnYou { get; set; } = true;

        /// <summary>
        /// Debuffs on you (v0.2.38; owner, 2026-11-26: "if you have something negative on you, like blind, heal reduction
        /// or whatever it shows it"): anything put on you by someone outside your group, in the Theostone alert box.
        /// </summary>
        public bool DebuffAlerts { get; set; } = true;

        /// <summary>Theostone alerts in their own draggable window (default) or over the meter (v0.2.19).</summary>
        public TheostonePlace TheostonePlace { get; set; } = TheostonePlace.Screen;

        /// <summary>Where the alert window sits (dragged while Settings is open); null = default spot.</summary>
        public double? TheostoneLeft { get; set; }
        public double? TheostoneTop { get; set; }

        /// <summary>Alert size: 0.85, 1, 1.25 or 1.5.</summary>
        public double TheostoneScale { get; set; } = 1.0;

        /// <summary>How long a plain proc alert stays, seconds. Debuffs on you stay until they end.</summary>
        public double TheostoneSeconds { get; set; } = 3.5;

        // ---- arena: enemy Defiance alert (v0.2.27) ----

        /// <summary>The enemy's Defiance in its own draggable box during an arena match, Theostone style.</summary>
        public bool DefianceAlert { get; set; } = true;

        /// <summary>Where the Defiance box sits (dragged while Settings is open); null = default spot.</summary>
        public double? DefianceLeft { get; set; }
        public double? DefianceTop { get; set; }

        /// <summary>Defiance box size: 0.85, 1, 1.25 or 1.5.</summary>
        public double DefianceScale { get; set; } = 1.0;

        // ---- sounds (v0.2.51; owner, 2026-12-05: "a sound feature ... enemy uses defiance, your godstone or their
        // godstone procs, buff or cooldown is ready ... a small library of sounds ... preview ... our own sound") ----

        /// <summary>Sound volume, 0 to 1.</summary>
        public double SoundVolume { get; set; } = 0.7;
        public SoundAlert SoundDefiance { get; set; } = new() { Sound = "alert" };
        public SoundAlert SoundTheostoneYours { get; set; } = new() { Sound = "ping" };
        public SoundAlert SoundTheostoneOnYou { get; set; } = new() { Sound = "drop" };
        public SoundAlert SoundSkillReady { get; set; } = new() { Sound = "chime" };
        /// <summary>Black Cloud Merchant has a pet you still need (v0.2.53; owner, 2026-12-06).</summary>
        public SoundAlert SoundPetShop { get; set; } = new() { Sound = "bell" };
        /// <summary>The Shugo Event alert came up (v0.2.66).</summary>
        public SoundAlert SoundShugo { get; set; } = new() { Sound = "bell" };
        /// <summary>A hidden cube came into view (v0.2.66).</summary>
        public SoundAlert SoundCube { get; set; } = new() { Sound = "ping" };

        // ---- event alerts (v0.2.66; owner, 2026-12-10: "add Alerts tab which will include shugo alerts - allowed to
        // enable disable and choose how many minutes before the event it will appear. And let's add cube alerts there,
        // but ditch the whole direction thing") ----

        /// <summary>A tile counting down to the Shugo Event (every hour on the hour), then while entry is open.</summary>
        public bool ShugoAlert { get; set; } = true;
        /// <summary>How many minutes before the hour the Shugo tile appears: 1, 2, 3, 5 or 10.</summary>
        public int ShugoAlertMinutes { get; set; } = 3;
        /// <summary>A "Cube nearby" tile while a hidden cube is in view.</summary>
        public bool CubeAlert { get; set; } = true;
        /// <summary>Where the event alert box sits (dragged on the Alerts tab); null = default spot.</summary>
        public double? EventAlertLeft { get; set; }
        public double? EventAlertTop { get; set; }
        /// <summary>Event alert box size: 0.85, 1, 1.25 or 1.5.</summary>
        public double EventAlertScale { get; set; } = 1.0;

        // ---- Black Cloud Merchant card labels (v0.2.56; owner, 2026-12-06: "can we make an overlay on the screen ... so
        // when on that page it displays over each one?") ----

        /// <summary>Labels over the shop's pet cards while a tab is open.</summary>
        public bool ShopOverlay { get; set; } = true;
        /// <summary>The game sends nothing when the shop closes: the labels go this many seconds after the last tab opened.</summary>
        public int ShopOverlaySeconds { get; set; } = 30;
        /// <summary>Where the card frame sits and how wide it is (moved and sized while Settings is open); null = fitted to the main screen.</summary>
        public double? ShopOverlayLeft { get; set; }
        public double? ShopOverlayTop { get; set; }
        public double? ShopOverlayWidth { get; set; }

        // ---- window sizes (v0.2.34) ----

        /// <summary>Size of each resizable window (combat analysis, compare, history), by page name: [width, height].</summary>
        public Dictionary<string, double[]> WindowSizes { get; set; } = new();

        // ---- training dummy ----
        public DummyMode DummyMode { get; set; } = DummyMode.Timed;
        /// <summary>Length of a Timed dummy run: 1, 2 or 3 minutes.</summary>
        public int DummyMinutes { get; set; } = 1;

        // ---- skill / buff tracker ----
        public bool TrackerEnabled { get; set; } = true;
        public double TrackerIconSize { get; set; } = 56;
        /// <summary>False (default): icons show only during a boss or dummy fight (and while Settings is open). True: always.</summary>
        public bool TrackerAlwaysVisible { get; set; } = false;
        public List<TrackedSkill> TrackedSkills { get; set; } = new();

        /// <summary>
        /// The character whose skills the tracker shows (v0.2.71): the last one you were on, kept so the right icons show
        /// at start-up before the game names you. "" until a character is known.
        /// </summary>
        public string TrackerCharacter { get; set; } = "";

        /// <summary>
        /// "Always show" per character (v0.2.74; owner, 2026-12-21: "can the always show skill tracker be also per alt so
        /// i have it always on for some chars and not for others?"). A character not in here follows
        /// <see cref="TrackerAlwaysVisible"/>, the one switch of before, so nothing changes until a character is set.
        /// </summary>
        public Dictionary<string, bool> TrackerAlwaysShowFor { get; set; } = new();

        /// <summary>Whether <paramref name="character"/>'s icons are always on screen (see <see cref="TrackerAlwaysShowFor"/>).</summary>
        public bool AlwaysShowFor(string character) =>
            character.Length > 0 && TrackerAlwaysShowFor.TryGetValue(character, out var on) ? on : TrackerAlwaysVisible;

        /// <summary>The skills <paramref name="character"/> tracks (each character has its own, v0.2.71).</summary>
        public IEnumerable<TrackedSkill> TrackedFor(string character) => TrackedSkills.Where(t => t.Character == character);

        /// <summary><paramref name="character"/>'s entry for <paramref name="skillId"/>, or null.</summary>
        public TrackedSkill? FindTracked(string character, int skillId) =>
            TrackedSkills.FirstOrDefault(t => t.Character == character && t.SkillId == skillId);

        /// <summary>
        /// The server you fight in PvP, as typed ("Triniel EU"); turns into shugo.gg profile links for players whose
        /// server id Hawkeye does not know yet (see ShugoLinks).
        /// </summary>
        public string PvpEnemyServer { get; set; } = "";

        /// <summary>Download new releases from GitHub and install them when Hawkeye closes (or on click).</summary>
        public bool AutoUpdate { get; set; } = true;

        // ---- streamer mode (an OBS Browser Source page served by Hawkeye on this PC) ----
        public bool StreamerMode { get; set; } = false;
        /// <summary>http://localhost:{StreamerPort}/ (file only; change it if 7777 is taken).</summary>
        public int StreamerPort { get; set; } = 7777;
        public bool StreamShowMeter { get; set; } = true;
        public bool StreamShowIcons { get; set; } = true;
        /// <summary>Mirror the combat analysis window on stream while it is open.</summary>
        public bool StreamShowDetails { get; set; } = true;
        /// <summary>
        /// Which alerts go on stream (v0.2.68; owner: "let the stream select what he wants to display on his overlay,
        /// just switches in that section"). Theostones and the pet shop labels were always on stream before; the Shugo
        /// and cube tiles are new there. Each shows on stream only while it shows on your screen. Enemy Defiance never
        /// goes on stream (v0.2.45, "a grey area").
        /// </summary>
        public bool StreamShowTheostones { get; set; } = true;
        public bool StreamShowShop { get; set; } = true;
        public bool StreamShowShugo { get; set; } = true;
        public bool StreamShowCube { get; set; } = true;

        // ---- engine behaviour (no UI; edit the file if you ever need to) ----
        /// <summary>Only open a fight for bosses / training dummies, not trash mobs.</summary>
        public bool BossOnlyCapture { get; set; } = true;
        /// <summary>Count pet and summon damage as the owner's.</summary>
        public bool GroupSummonDamage { get; set; } = true;
        /// <summary>Save raw game traffic to the Packets folder, for testing the decoder offline.</summary>
        public bool RecordPackets { get; set; } = false;
    }
}

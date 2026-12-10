namespace Hawkeye.Engine.Services.Sounds
{
    /// <summary>What a sound alert is for (v0.2.51).</summary>
    public enum SoundEvent
    {
        /// <summary>An enemy used Defiance in an arena match.</summary>
        EnemyDefiance,
        /// <summary>Your Theostone procced.</summary>
        TheostoneYours,
        /// <summary>Someone's Theostone hit you.</summary>
        TheostoneOnYou,
        /// <summary>A tracked skill's cooldown ended, or its buff ran out.</summary>
        SkillReady,
        /// <summary>A Black Cloud Merchant tab you opened has a pet you still need (v0.2.53).</summary>
        PetInShop,
        /// <summary>The Shugo Event alert came up (v0.2.66).</summary>
        ShugoEvent,
        /// <summary>A hidden cube came into view (v0.2.66).</summary>
        CubeNearby,
    }

    /// <summary>
    /// The built-in sounds (v0.2.51; owner, 2026-12-05: "a small library of sounds (like 3-5)"). Made here as short WAV
    /// files from plain tones, so there are no sound files to ship or license. <see cref="Wav"/> gives the bytes.
    /// </summary>
    public static class SoundLibrary
    {
        public sealed record Entry(string Id, string Name);

        /// <summary>"file" in a <c>SoundAlert</c> means the user's own file.</summary>
        public const string FileId = "file";

        public static readonly IReadOnlyList<Entry> All =
        [
            new("chime", "Chime"),
            new("ping", "Ping"),
            new("bell", "Bell"),
            new("alert", "Alert"),
            new("drop", "Drop"),
        ];

        public static bool IsBuiltIn(string id) => All.Any(e => e.Id == id);

        private const int Rate = 44100;

        /// <summary>The sound as a 16-bit mono WAV file; null for an unknown id.</summary>
        public static byte[]? Wav(string id)
        {
            float[]? samples = id switch
            {
                // Two rising notes, soft attack and a ringing tail: "ready".
                "chime" => Mix(Note(880, 0.00, 0.55, 6), Note(1318.5, 0.11, 0.65, 5)),
                // One short high note.
                "ping" => Mix(Note(1760, 0.00, 0.30, 14)),
                // A bell: a few partials that are not whole multiples, long decay.
                "bell" => Mix(Note(660, 0, 1.1, 3.5, 0.6), Note(660 * 2.76, 0, 0.8, 5, 0.25), Note(660 * 5.40, 0, 0.5, 8, 0.12),
                              Note(660 * 2.0, 0, 0.9, 4, 0.2)),
                // Two quick square-ish beeps: urgent.
                "alert" => Mix(Beep(1046.5, 0.00, 0.09), Beep(1046.5, 0.14, 0.09), Beep(1396.9, 0.28, 0.12)),
                // A falling note: "something hit you".
                "drop" => Mix(Sweep(900, 260, 0.0, 0.32)),
                _ => null,
            };
            return samples is null ? null : Encode(samples);
        }

        private readonly record struct Part(int Start, float[] Data);

        // A sine note starting at `at` seconds, lasting `length`, with a short attack and an exponential decay.
        private static Part Note(double hz, double at, double length, double decay, double gain = 0.5)
        {
            int n = (int)(length * Rate);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Rate;
                double env = Math.Min(1, t / 0.005) * Math.Exp(-decay * t);
                d[i] = (float)(gain * env * Math.Sin(2 * Math.PI * hz * t));
            }
            return new Part((int)(at * Rate), d);
        }

        // A beep with a few odd harmonics (brighter than a sine), flat with quick edges.
        private static Part Beep(double hz, double at, double length)
        {
            int n = (int)(length * Rate);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Rate;
                double env = Math.Min(1, Math.Min(t, length - t) / 0.006);
                double w = 2 * Math.PI * hz * t;
                d[i] = (float)(0.32 * env * (Math.Sin(w) + Math.Sin(3 * w) / 3 + Math.Sin(5 * w) / 5));
            }
            return new Part((int)(at * Rate), d);
        }

        // A tone sliding from one pitch to another, fading out.
        private static Part Sweep(double fromHz, double toHz, double at, double length)
        {
            int n = (int)(length * Rate);
            var d = new float[n];
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Rate;
                double hz = fromHz * Math.Pow(toHz / fromHz, t / length);
                phase += 2 * Math.PI * hz / Rate;
                double env = Math.Min(1, t / 0.004) * (1 - t / length);
                d[i] = (float)(0.55 * env * Math.Sin(phase));
            }
            return new Part((int)(at * Rate), d);
        }

        private static float[] Mix(params Part[] parts)
        {
            int n = parts.Max(p => p.Start + p.Data.Length) + Rate / 50;   // 20 ms of silence at the end
            var mix = new float[n];
            foreach (var p in parts)
                for (int i = 0; i < p.Data.Length; i++) mix[p.Start + i] += p.Data[i];
            float peak = mix.Max(Math.Abs);
            if (peak > 0.9f) for (int i = 0; i < n; i++) mix[i] *= 0.9f / peak;
            return mix;
        }

        private static byte[] Encode(float[] samples)
        {
            int dataBytes = samples.Length * 2;
            using var ms = new MemoryStream(44 + dataBytes);
            using var w = new BinaryWriter(ms);
            w.Write("RIFF"u8);
            w.Write(36 + dataBytes);
            w.Write("WAVE"u8);
            w.Write("fmt "u8);
            w.Write(16);              // fmt chunk size
            w.Write((short)1);        // PCM
            w.Write((short)1);        // mono
            w.Write(Rate);
            w.Write(Rate * 2);        // bytes per second
            w.Write((short)2);        // block align
            w.Write((short)16);       // bits per sample
            w.Write("data"u8);
            w.Write(dataBytes);
            foreach (var s in samples) w.Write((short)Math.Clamp(Math.Round(s * short.MaxValue), short.MinValue, short.MaxValue));
            w.Flush();
            return ms.ToArray();
        }
    }
}

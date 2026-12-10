using System.IO;
using System.Windows;
using System.Windows.Media;
using Hawkeye.Engine.Services.Sounds;
using Hawkeye.Engine.Settings;
using Microsoft.Extensions.Logging;

namespace Hawkeye.App.Services
{
    /// <summary>
    /// Sound alerts (v0.2.51; owner, 2026-12-05). Plays a built-in sound (<see cref="SoundLibrary"/>, written once to
    /// %LocalAppData%\Hawkeye\sounds) or the user's own file, with WPF's MediaPlayer (wav, mp3, wma) on the UI thread.
    /// Safe to call from any thread. Each alert is off until switched on in Settings > Sounds.
    /// </summary>
    public sealed class SoundService(ISettingsService settings, ILogger<SoundService> logger)
    {
        private static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Hawkeye", "sounds");

        // The same alert again within this time plays once (a multi-hit Theostone, several skills ready together).
        private static readonly Dictionary<SoundEvent, TimeSpan> Gap = new()
        {
            [SoundEvent.EnemyDefiance] = TimeSpan.FromSeconds(0.5),
            [SoundEvent.TheostoneYours] = Hawkeye.Engine.Services.Theostone.TheostoneAlerts.MergeWithin,
            [SoundEvent.TheostoneOnYou] = Hawkeye.Engine.Services.Theostone.TheostoneAlerts.MergeWithin,
            [SoundEvent.SkillReady] = TimeSpan.FromSeconds(0.4),
            [SoundEvent.PetInShop] = TimeSpan.FromSeconds(2),
            [SoundEvent.ShugoEvent] = TimeSpan.FromSeconds(30),
            [SoundEvent.CubeNearby] = TimeSpan.FromSeconds(5),
        };

        private readonly Dictionary<SoundEvent, DateTime> lastPlayed = new();
        private readonly List<MediaPlayer> playing = new();   // kept until they finish, or the GC may cut them off
        private readonly object gate = new();
        private readonly HashSet<string> written = new();      // built-in sounds already written out this run

        public static SoundAlert AlertFor(HawkeyeSettings s, SoundEvent e) => e switch
        {
            SoundEvent.EnemyDefiance => s.SoundDefiance,
            SoundEvent.TheostoneYours => s.SoundTheostoneYours,
            SoundEvent.TheostoneOnYou => s.SoundTheostoneOnYou,
            SoundEvent.PetInShop => s.SoundPetShop,
            SoundEvent.ShugoEvent => s.SoundShugo,
            SoundEvent.CubeNearby => s.SoundCube,
            _ => s.SoundSkillReady,
        };

        /// <summary>Plays the alert's sound if it is switched on (and not just played).</summary>
        public void Play(SoundEvent e)
        {
            var alert = AlertFor(settings.Current, e);
            if (!alert.On) return;
            lock (gate)
            {
                var now = DateTime.UtcNow;
                if (lastPlayed.TryGetValue(e, out var last) && now - last < Gap[e]) return;
                lastPlayed[e] = now;
            }
            PlaySound(alert.Sound, alert.File);
        }

        /// <summary>Plays a sound now, whatever is switched on (the Settings preview button).</summary>
        public void Preview(string sound, string file) => PlaySound(sound, file);

        private void PlaySound(string sound, string file)
        {
            string? path = PathFor(sound, file);
            if (path is null) return;
            double volume = Math.Clamp(settings.Current.SoundVolume, 0, 1);
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is null) return;
            dispatcher.BeginInvoke(() =>
            {
                try
                {
                    var player = new MediaPlayer { Volume = volume };
                    player.MediaEnded += (_, _) => Done(player);
                    player.MediaFailed += (_, a) =>
                    {
                        logger.LogWarning("[SOUND] could not play {Path}: {Error}", path, a.ErrorException?.Message);
                        Done(player);
                    };
                    playing.Add(player);
                    player.Open(new Uri(path));
                    player.Play();
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "[SOUND] could not play {Path}", path);
                }
            });
        }

        private void Done(MediaPlayer player)
        {
            playing.Remove(player);
            player.Close();
        }

        /// <summary>The file to play: the user's own (if it exists), else the built-in sound, written out if needed.</summary>
        private string? PathFor(string sound, string file)
        {
            if (sound == SoundLibrary.FileId)
            {
                if (!string.IsNullOrWhiteSpace(file) && File.Exists(file)) return file;
                logger.LogWarning("[SOUND] your sound file is missing ({File}), playing Chime instead", file);
                sound = "chime";
            }
            if (!SoundLibrary.IsBuiltIn(sound)) sound = "chime";
            string path = Path.Combine(Folder, sound + ".wav");
            lock (gate) if (written.Contains(sound) && File.Exists(path)) return path;
            try
            {
                var bytes = SoundLibrary.Wav(sound)!;
                // Written again if missing or changed (a new version may tune a sound).
                if (!File.Exists(path) || new FileInfo(path).Length != bytes.Length)
                {
                    Directory.CreateDirectory(Folder);
                    File.WriteAllBytes(path, bytes);
                }
                lock (gate) written.Add(sound);
                return path;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "[SOUND] could not write {Path}", path);
                return File.Exists(path) ? path : null;
            }
        }

        /// <summary>Lets you pick your own sound file; null if cancelled. UI thread only.</summary>
        public static string? PickFile(string current)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Choose a sound",
                Filter = "Sounds (*.wav;*.mp3;*.wma;*.m4a)|*.wav;*.mp3;*.wma;*.m4a|All files (*.*)|*.*",
                CheckFileExists = true,
            };
            if (!string.IsNullOrWhiteSpace(current) && Path.GetDirectoryName(current) is { } dir && Directory.Exists(dir))
                dialog.InitialDirectory = dir;
            var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);
            bool ok = owner is not null ? dialog.ShowDialog(owner) == true : dialog.ShowDialog() == true;
            return ok ? dialog.FileName : null;
        }
    }
}

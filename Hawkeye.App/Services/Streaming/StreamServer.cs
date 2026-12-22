using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Hawkeye.App.Services.Windowing;
using Hawkeye.App.ViewModels;
using Hawkeye.Core.GameData.Services;
using Hawkeye.Engine.Services.Timed;
using Hawkeye.Engine.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hawkeye.App.Services.Streaming
{
    /// <summary>
    /// Streamer mode: serves a transparent page at http://localhost:{port}/ for an OBS Browser Source. The page
    /// draws the meter and the skill icons where they are on your screen, in the same style, and polls
    /// /state ten times a second.
    ///
    /// Threading: the state is built on the UI thread (it reads WPF windows) by a 100 ms timer and kept as a
    /// ready JSON string; the HTTP thread only hands that string out. Only listens on localhost.
    /// Page files are embedded in the exe (wwwroot\stream and wwwroot\images), so they work in every build.
    /// </summary>
    public sealed class StreamServer : IDisposable
    {
        private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        private readonly ISettingsService settings;
        private readonly MeterSource meter;
        private readonly SystemStatsService stats;
        private readonly OverlayManager overlays;
        private readonly ITimedEventTracker cooldowns;
        private readonly ITimedEventTracker buffs;
        private readonly SkillCharges charges;
        private readonly ILogger<StreamServer> logger;
        private readonly Hawkeye.Engine.Services.Pvp.PvpTracker pvp;
        private readonly Hawkeye.Engine.Services.Arena.ArenaTracker arena;
        private readonly DispatcherTimer timer;
        private readonly DispatcherTimer captureTimer;

        private HttpListener? listener;
        private int runningPort;
        private volatile string stateJson = "{}";

        /// <summary>
        /// Different every time Hawkeye starts. The page reloads itself when it changes, because OBS keeps the page
        /// it first loaded: after an update it would otherwise go on running the old page (owner hit this in 0.1.7).
        /// </summary>
        private static readonly string Instance = Guid.NewGuid().ToString("N");

        /// <summary>The arena view for the stream page: the same as the meter's (v0.2.26).</summary>
        private object BuildArena()
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var m = arena.Match;
            return new
            {
                score = m is null ? "" : $"{m.OurKills} - {m.TheirKills}",
                result = m?.Won switch { true => "Won", false => "Lost", _ => "" },
                wins = arena.Wins,
                losses = arena.Losses,
                change = (arena.RatingChange > 0 ? "+" : "") + arena.RatingChange.ToString("N0", ci),
                rating = arena.Rating?.ToString("N0", ci) ?? "-",
                time = (DateTime.Now - (m is { Won: null } ? m.At : arena.StartedAt)).ToString(@"mm\:ss"),
                // A battlefield (v0.2.51): your kills and deaths there instead of the score and the roster's two players.
                battlefield = m is { IsBattlefield: true }
                    ? new { label = m.Over ? "Battlefield over" : "Battlefield", kills = m.YouKilled, deaths = m.YouDied }
                    : null,
                // Names and ratings only: enemy Defiance timers stay off the stream (v0.2.45; owner: "move out the
                // defiance arena feature out of the streamer overlay as it is a grey area and do not want trouble").
                foes = m is null ? [] : m.Enemies.Select(e => new
                {
                    name = e.Name,
                    rating = e.Rating > 0 ? e.Rating.ToString("N0", ci) : "",
                }).ToList(),
            };
        }

        /// <summary>Shown in Settings: "Running", or why it is not.</summary>
        public string Status { get; private set; } = "Off";
        public string Url => $"http://localhost:{settings.Current.StreamerPort}/";
        public event EventHandler? StatusChanged;

        public StreamServer(ISettingsService settings, MeterSource meter, SystemStatsService stats, OverlayManager overlays,
            [FromKeyedServices(TimerKeys.Cooldowns)] ITimedEventTracker cooldowns,
            [FromKeyedServices(TimerKeys.Buffs)] ITimedEventTracker buffs,
            Hawkeye.Engine.Services.Pvp.PvpTracker pvp,
            Hawkeye.Engine.Services.Arena.ArenaTracker arena,
            ILogger<StreamServer> logger,
            SkillCharges charges)
        {
            this.charges = charges;
            this.pvp = pvp;
            this.arena = arena;
            this.settings = settings;
            this.meter = meter;
            this.stats = stats;
            this.overlays = overlays;
            this.cooldowns = cooldowns;
            this.buffs = buffs;
            this.logger = logger;
            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            timer.Tick += (_, _) => BuildState();
            captureTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            captureTimer.Tick += (_, _) => CaptureWindows();
            settings.Changed += (_, _) => Application.Current?.Dispatcher.BeginInvoke(Apply);
        }

        /// <summary>Call once on the UI thread after the windows exist.</summary>
        public void Start() => Apply();

        private void Apply()
        {
            var s = settings.Current;
            if (s.StreamerMode && listener is not null && runningPort == s.StreamerPort) return;
            StopListener();
            if (!s.StreamerMode)
            {
                timer.Stop();
                captureTimer.Stop();
                SetStatus("Off");
                return;
            }

            try
            {
                var l = new HttpListener();
                l.Prefixes.Add($"http://localhost:{s.StreamerPort}/");
                l.Prefixes.Add($"http://127.0.0.1:{s.StreamerPort}/");
                l.Start();
                listener = l;
                runningPort = s.StreamerPort;
                _ = Task.Run(() => ServeAsync(l));
                timer.Start();
                captureTimer.Start();
                BuildState();
                SetStatus("Running");
                logger.LogInformation("[STREAM] Streamer mode on at {Url}", Url);
            }
            catch (Exception ex)
            {
                listener = null;
                timer.Stop();
                SetStatus($"Could not start on port {s.StreamerPort}: {ex.Message}");
                logger.LogWarning(ex, "[STREAM] Could not start streamer mode on port {Port}", s.StreamerPort);
            }
        }

        private void SetStatus(string status)
        {
            Status = status;
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }

        private void StopListener()
        {
            var l = listener;
            listener = null;
            if (l is null) return;
            try { l.Stop(); l.Close(); } catch { /* already gone */ }
        }

        // ------------------------------------------------------------------ HTTP

        private async Task ServeAsync(HttpListener l)
        {
            while (l.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = await l.GetContextAsync(); }
                catch { return; } // stopped

                try { Handle(ctx); }
                catch (Exception ex) { logger.LogDebug(ex, "[STREAM] request failed"); }
                finally { try { ctx.Response.Close(); } catch { } }
            }
        }

        private void Handle(HttpListenerContext ctx)
        {
            var path = ctx.Request.Url?.AbsolutePath ?? "/";
            var res = ctx.Response;
            res.Headers["Cache-Control"] = "no-store";

            if (path.StartsWith("/window/") && path.EndsWith(".png"))
            {
                var id = path["/window/".Length..^".png".Length];
                if (shots.TryGetValue(id, out var shot)) Write(res, "image/png", shot.Png);
                else res.StatusCode = 404;
                return;
            }

            if (path == "/state")
            {
                Write(res, "application/json", Encoding.UTF8.GetBytes(stateJson));
                return;
            }

            // "/" is the page; everything else is a file from wwwroot (stream page files, logo, class icons).
            var file = path == "/" ? "stream/index.html" : path.TrimStart('/');
            var bytes = ReadEmbedded(file);
            if (bytes is null)
            {
                res.StatusCode = 404;
                return;
            }
            Write(res, ContentType(file), bytes);
        }

        private static void Write(HttpListenerResponse res, string type, byte[] body)
        {
            res.ContentType = type;
            res.ContentLength64 = body.Length;
            res.OutputStream.Write(body, 0, body.Length);
        }

        private static byte[]? ReadEmbedded(string relativePath)
        {
            if (relativePath.Contains("..")) return null;
            // Embedded as "hawkeye-web/<path with \ separators>" (see Hawkeye.App.csproj).
            var name = "hawkeye-web/" + relativePath.Replace('/', '\\');
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            if (stream is null) return null;
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            return ms.ToArray();
        }

        private static string ContentType(string file) => Path.GetExtension(file).ToLowerInvariant() switch
        {
            ".html" => "text/html; charset=utf-8",
            ".css" => "text/css; charset=utf-8",
            ".js" => "text/javascript; charset=utf-8",
            ".png" => "image/png",
            ".svg" => "image/svg+xml",
            _ => "application/octet-stream",
        };

        // ------------------------------------------------------------------ state (UI thread)

        private void BuildState()
        {
            try
            {
                var s = settings.Current;
                var main = Application.Current?.MainWindow;
                var data = meter.Read();
                var top = data.Rows.Count > 0 ? data.Rows.Max(r => r.TotalDamage) : 0;

                var state = new
                {
                    screen = new { width = SystemParameters.PrimaryScreenWidth, height = SystemParameters.PrimaryScreenHeight },
                    version = Branding.Version,
                    instance = Instance,
                    // Minimised (v0.2.40): off the screen, so off the stream page too.
                    meter = !s.StreamShowMeter || main is null || main.WindowState == WindowState.Minimized ? null : new
                    {
                        left = main.Left,
                        top = main.Top,
                        width = main.ActualWidth,
                        opacity = s.Opacity,
                        look = Looks.ClassFor(s.Look),
                        arena = !arena.Showing ? null : BuildArena(),
                        pvp = !pvp.Active ? null : new
                        {
                            kills = pvp.Kills,
                            deaths = pvp.Deaths,
                            assists = pvp.Assists,
                            ap = (pvp.ApGained > 0 ? "+" : "") + pvp.ApGained.ToString("N0", System.Globalization.CultureInfo.InvariantCulture),
                            rank = (pvp.RankGained > 0 ? "+" : "") + pvp.RankGained.ToString("N0", System.Globalization.CultureInfo.InvariantCulture),
                            time = (DateTime.Now - pvp.StartedAt).ToString(@"mm\:ss"),
                            standing = Hawkeye.Engine.Services.Pvp.RankWords.Line(pvp.Standing, pvp.ClassName, DateTime.Now).Left,
                            toNext = Hawkeye.Engine.Services.Pvp.RankWords.Line(pvp.Standing, pvp.ClassName, DateTime.Now).Right,
                        },
                        target = data.Target,
                        duration = data.Duration.ToString(@"mm\:ss"),
                        fromHistory = data.Shown is not null,
                        showTotals = s.ShowTotalDamage,
                        showCp = s.ShowCombatPower,
                        status = MeterViewModel.BuildStatusItems(s, stats).Select(i => new { text = i.Text, css = i.Css }),
                        rows = data.Rows.Select(r => new
                        {
                            id = r.PlayerId,
                            me = r.IsUser,
                            classId = r.ClassId,
                            name = r.Name,
                            dps = MeterViewModel.Compact((long)Math.Round(r.Dps), shortThousands: true),
                            total = MeterViewModel.Compact(r.TotalDamage),
                            deaths = r.Deaths,
                            cp = r.CombatPower > 0 ? MeterViewModel.Compact(r.CombatPower, shortThousands: true) : "",
                            bar = top > 0 ? Math.Round(100.0 * r.TotalDamage / top, 2) : 0,
                        }),
                    },
                    windows = BuildWindows(s),
                    theo = s.StreamShowTheostones ? BuildTheostones(s) : null,
                    shop = s.StreamShowShop ? BuildShop() : null,
                    events = BuildEvents(s),
                    icons = !s.StreamShowIcons || !overlays.IconsVisible ? Array.Empty<object>() : overlays.IconWindows.Where(w => w.IsVisible).Select(object (w) =>   // pop-up icons only while up (v0.2.38)

                    {
                        var tracked = s.FindTracked(w.Character, w.SkillId);
                        var mode = tracked?.Mode ?? TrackMode.Cooldown;
                        var skill = GameDataProvider.Instance.GetSkillOrDefault(w.SkillId);
                        var timerState = (mode == TrackMode.Buff ? buffs : cooldowns).Get(unchecked((uint)w.SkillId));
                        var charged = mode == TrackMode.Cooldown ? charges.Get(w.SkillId) : null;
                        return new
                        {
                            id = w.SkillId,
                            name = skill.Name,
                            icon = skill.Icon,
                            buff = mode == TrackMode.Buff,
                            left = w.IconLeft,
                            top = w.IconTop,
                            size = w.IconSize,
                            leftMs = timerState is null ? 0 : timerState.TimeLeft.TotalMilliseconds,
                            totalMs = timerState is null ? 0 : timerState.Duration.TotalMilliseconds,
                            // A skill with charges (v0.2.74): pips along the bottom, as on the tracker icon.
                            charges = charged is { } c ? new
                            {
                                max = c.Max,
                                have = c.Available,
                                nextMs = c.NextIn.TotalMilliseconds,
                                rechargeMs = c.Recharge.TotalMilliseconds,
                            } : null,
                        };
                    }).ToArray(),
                };
                stateJson = JsonSerializer.Serialize(state, Json);
            }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "[STREAM] could not build state");
            }
        }

        // ------------------------------------------------------------------ window pictures (UI thread)

        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, (byte[] Png, int Ver)> shots = new();
        private bool capturing;

        /// <summary>
        /// Pictures of every open Hawkeye window (Settings, History, Extras, combat analysis) about 4 times a second,
        /// so the stream shows them exactly as on screen, scroll position included. Unchanged pictures keep their
        /// version, so the page only reloads what changed.
        /// </summary>
        private async void CaptureWindows()
        {
            if (capturing) return;
            capturing = true;
            try
            {
                var open = settings.Current.StreamShowDetails ? overlays.OpenPageWindows : [];
                foreach (var id in shots.Keys.Where(k => open.All(o => o.Id != k)).ToList()) shots.TryRemove(id, out _);
                foreach (var (id, window) in open)
                {
                    var png = await window.CaptureAsync();
                    if (png is null) continue;
                    if (shots.TryGetValue(id, out var old) && old.Png.AsSpan().SequenceEqual(png)) continue;
                    shots[id] = (png, old.Ver + 1);
                }
            }
            finally { capturing = false; }
        }

        /// <summary>
        /// Theostone alerts for the stream (v0.2.19): where they are (their own box, or over the meter) and what
        /// they say, so the page draws them crisp at the same spot. Null when none is showing.
        /// </summary>
        private object? BuildTheostones(HawkeyeSettings s)
        {
            if (overlays.TheostoneWindow is not { } w) return null;
            var alerts = w.Alerts;
            var list = alerts.Showing;
            if (list.Count == 0) return null;
            bool screen = s.TheostonePlace == TheostonePlace.Screen;
            var now = DateTime.Now;
            return new
            {
                where = screen ? "screen" : "meter",
                left = w.ContentLeft,
                top = w.ContentTop,

                scale = screen ? w.Scale : 1.0,
                items = list.Select(p => new
                {
                    yours = p.Yours,
                    tag = Hawkeye.App.Views.TheostoneAlertWindow.TagText(p),
                    name = p.Word,
                    grade = p.Grade,
                    flags = p.Flags,
                    amount = Hawkeye.App.Views.TheostoneAlertWindow.MainText(p, alerts.TimeLeft(p)),
                    sub = Hawkeye.App.Views.TheostoneAlertWindow.SubText(p),
                    bar = p.IsDebuff && p.Duration.TotalMilliseconds > 0
                        ? Math.Round(100 * alerts.TimeLeft(p).TotalMilliseconds / p.Duration.TotalMilliseconds, 1) : -1,
                    fade = p.IsDebuff ? 1 : Math.Round(Math.Clamp((alerts.ShowFor - (now - p.At)).TotalSeconds / 0.5, 0, 1), 2),
                }).ToArray(),
            };
        }

        /// <summary>
        /// The Black Cloud Merchant card labels (v0.2.57; owner: "also make it part of the stream overlay"): each label's
        /// place on the screen and its two lines, drawn by the page in the same style. Null when none is showing.
        /// </summary>
        private object? BuildShop()
        {
            if (overlays.ShopWindow is not { } w || w.Shown.Count == 0) return null;
            return new
            {
                scale = w.LabelScale,
                cards = w.Shown.Select(c => new { left = c.Box.Left, top = c.Box.Top, width = c.Box.Width, name = c.Name, line = c.Line, kind = c.Kind }).ToArray(),
            };
        }

        /// <summary>
        /// The event alert tiles (v0.2.68; owner: "let the stream select what he wants to display on his overlay"): the
        /// Shugo Event and Cube nearby, each only with its stream switch on, where they are on screen. Null when none.
        /// </summary>
        private object? BuildEvents(HawkeyeSettings s)
        {
            if (overlays.EventWindow is not { } w) return null;
            var tiles = w.Showing.Where(t => t.Kind == "shugo" ? s.StreamShowShugo : t.Kind == "cube" && s.StreamShowCube).ToArray();
            if (tiles.Length == 0) return null;
            return new
            {
                left = w.ContentLeft,
                top = w.ContentTop,
                scale = w.Scale,
                items = tiles.Select(t => new
                {
                    kind = t.Kind,
                    tag = t.Tag,
                    word = t.Word,
                    main = t.Main,
                    colour = t.Colour is System.Windows.Media.SolidColorBrush b ? $"#{b.Color.R:X2}{b.Color.G:X2}{b.Color.B:X2}" : "#FFFFFF",
                    fraction = Math.Round(t.Fraction, 3),
                    glyph = t.Glyph,
                }).ToArray(),
            };
        }

        // The enemy Defiance box was sent to the stream from v0.2.27 to v0.2.44; removed in v0.2.45 (owner: "a grey area").
        // It shows only on your own screen now.

        private object[] BuildWindows(HawkeyeSettings s)
        {
            if (!s.StreamShowDetails) return [];
            return overlays.OpenPageWindows
                .Where(o => o.Window.IsVisible && shots.ContainsKey(o.Id))
                .Select(o => (object)new
                {
                    id = o.Id,
                    left = o.Window.CaptureBounds.Left,
                    top = o.Window.CaptureBounds.Top,
                    width = o.Window.CaptureBounds.Width,
                    height = o.Window.CaptureBounds.Height,
                    ver = shots[o.Id].Ver,
                })
                .ToArray();
        }

        public void Dispose()
        {
            timer.Stop();
            captureTimer.Stop();
            StopListener();
        }
    }
}

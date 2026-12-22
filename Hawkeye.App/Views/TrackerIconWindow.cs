using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Hawkeye.App.Services.Windowing;
using Hawkeye.Core.Data;
using Hawkeye.Core.GameData.Services;
using Hawkeye.Engine.Services.Timed;
using Hawkeye.Engine.Settings;

namespace Hawkeye.App.Views
{
    /// <summary>
    /// One tracked skill on screen: its own small, square, always-on-top window.
    ///
    /// Cooldown mode
    ///   ready       full-colour icon, thin light frame; a short orange flash when it comes off cooldown
    ///   cooling     dark clock sweep over the icon + countdown (yellow for the last 2 seconds)
    /// Buff mode (told apart from a cooldown at a glance since v0.2.74; owner, 2026-12-21: "Can cd and buff be somehow
    /// distinguished so i dont get confused which one im tracking is a cd and which one a buff. But still needs to be
    /// stylish"). Square corners stay (house rule), so the difference is in the marks: a cooldown fills in from the middle
    /// (clock sweep), a buff wears a green corner and runs down around its edge.
    ///   always      a cut corner, top right, in the buff's colour (green, yellow at the end, red when down)
    ///   up          full-colour icon, countdown, the frame drains clockwise from 12 o'clock over a faint track
    ///               (frame, corner and text turn yellow for the last 3 seconds)
    ///   down        darkened icon with a pulsing red frame: time to reapply
    /// A skill with charges, in cooldown mode (v0.2.74; owner, 2026-12-22, Focused Block: "i want to see how many uses
    /// there is left ... and needs to track cooldown of each use as well intuitively"):
    ///   pips        one small square per charge along the bottom: lit = a use you have, dark = used; the one coming
    ///               back fills from the left as it recharges
    ///   some left   the icon stays bright (you can press it), a light sweep and the seconds to the next charge
    ///   none left   the normal cooldown look (dark sweep, countdown) until the first charge is back
    ///   every charge back flashes orange; the sound plays when it is usable again (0 to 1)
    ///
    /// While Settings is open (edit mode) it shows a dashed outline and a CD/BUFF tag, and can be dragged;
    /// the spot is saved in settings.json. Otherwise it is click-through and never steals focus.
    /// Plain WPF (no web view) so ten icons cost next to nothing.
    /// </summary>
    public sealed class TrackerIconWindow : Window
    {
        private const double Pad = 6; // room around the icon for the glow
        private static readonly TimeSpan ReadyFlashLength = TimeSpan.FromMilliseconds(700);

        private static readonly Color Orange = Color.FromRgb(0xDE, 0x89, 0x3A);
        private static readonly Color Green = Color.FromRgb(0x58, 0xFF, 0x77);
        private static readonly Color Yellow = Color.FromRgb(0xFF, 0xD1, 0x66);
        private static readonly Color Red = Color.FromRgb(0xFF, 0x4D, 0x4D);

        private static readonly Brush ReadyFrame = Frozen(new SolidColorBrush(Color.FromArgb(0x90, 0xFF, 0xFF, 0xFF)));
        private static readonly Brush CoolingFrame = Frozen(new SolidColorBrush(Color.FromArgb(0x50, 0xFF, 0xFF, 0xFF)));
        private static readonly Brush GreenBrush = Frozen(new SolidColorBrush(Green));
        private static readonly Brush YellowBrush = Frozen(new SolidColorBrush(Yellow));
        private static readonly Brush RedBrush = Frozen(new SolidColorBrush(Red));
        private static readonly Brush SweepBrush = Frozen(new SolidColorBrush(Color.FromArgb(0xB4, 0, 0, 0)));
        private static readonly Brush DimBrush = Frozen(new SolidColorBrush(Color.FromArgb(0xA0, 0, 0, 0)));
        private static readonly Brush GreenTrack = Frozen(new SolidColorBrush(Color.FromArgb(0x48, 0x58, 0xFF, 0x77)));
        private static readonly Brush YellowTrack = Frozen(new SolidColorBrush(Color.FromArgb(0x48, 0xFF, 0xD1, 0x66)));
        private static readonly Brush CornerEdge = Frozen(new SolidColorBrush(Color.FromArgb(0xB0, 0, 0, 0)));
        private static readonly Brush LightSweepBrush = Frozen(new SolidColorBrush(Color.FromArgb(0x50, 0, 0, 0)));
        private static readonly Brush PipOn = Frozen(new SolidColorBrush(Orange));
        private static readonly Brush PipFilling = Frozen(new SolidColorBrush(Color.FromArgb(0xB0, 0xDE, 0x89, 0x3A)));
        private static readonly Brush PipOff = Frozen(new SolidColorBrush(Color.FromArgb(0xC0, 0x0A, 0x0C, 0x14)));
        private static readonly Brush PipRim = Frozen(new SolidColorBrush(Color.FromArgb(0xE0, 0, 0, 0)));

        private readonly int skillId;
        /// <summary>Whose layout this icon is in (v0.2.71): its mode, timing, sound and spot are that character's.</summary>
        private readonly string character;
        public string Character => character;
        private readonly string skillName;
        private readonly int defaultSlot;
        private readonly ISettingsService settings;
        private readonly ITimedEventTracker cooldowns;
        private readonly ITimedEventTracker buffs;
        private readonly SkillCharges? charges;
        private readonly DispatcherTimer timer;

        private readonly Grid iconArea;
        private readonly Image image;
        private readonly TextBlock fallbackLetter;
        private readonly Path sweep;
        private readonly Rectangle dim;
        private readonly Path drain;          // buff: the time left, running round the frame
        private readonly Polygon corner;      // buff: the cut corner, top right
        private readonly Polygon cornerEdge;  // a dark rim under it, so it reads on bright icons
        private readonly OutlinedText countdown;
        private readonly Canvas pips;         // charges: one square per charge along the bottom
        private int pipCount = -1;
        private double pipSize = -1;
        private int lastAvailable = -1;
        private readonly Border frame;
        private readonly Rectangle editOutline;
        private readonly Border modeTag;
        private readonly TextBlock modeTagText;
        private readonly DropShadowEffect glow;

        private double iconSize;

        // For streamer mode: where the icon itself (not the glow margin) is on screen, in WPF units.
        public int SkillId => skillId;
        public double IconLeft => Left + Pad;
        public double IconTop => Top + Pad;
        public double IconSize => iconSize;
        private bool isEditMode;
        private bool wasActive;
        private TrackMode lastMode;
        private DateTime flashUntilUtc = DateTime.MinValue;

        /// <summary>A tracked skill's cooldown ended or its buff ran out (skill id; UI thread). For the sound alert.</summary>
        public static event Action<int>? Ready;

        public TrackerIconWindow(int skillId, int defaultSlot, string character, ISettingsService settings,
            ITimedEventTracker cooldowns, ITimedEventTracker buffs, SkillCharges? charges = null)
        {
            this.charges = charges;
            this.skillId = skillId;
            this.character = character;
            this.defaultSlot = defaultSlot;
            this.settings = settings;
            this.cooldowns = cooldowns;
            this.buffs = buffs;

            var skill = GameDataProvider.Instance.GetSkillOrDefault(skillId);
            skillName = skill.Name;

            Title = $"Hawkeye - {skillName}";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.Manual;

            image = new Image { Stretch = Stretch.UniformToFill };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);

            fallbackLetter = new TextBlock
            {
                Text = skillName.Length > 0 ? skillName[0].ToString().ToUpperInvariant() : "?",
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };

            sweep = new Path { Fill = SweepBrush, IsHitTestVisible = false };
            dim = new Rectangle { Fill = DimBrush, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
            drain = new Path
            {
                Stroke = GreenBrush,
                StrokeThickness = 2,
                StrokeLineJoin = PenLineJoin.Miter,
                StrokeStartLineCap = PenLineCap.Flat,
                StrokeEndLineCap = PenLineCap.Flat,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
            };
            cornerEdge = new Polygon { Fill = CornerEdge, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
            corner = new Polygon { Fill = GreenBrush, IsHitTestVisible = false, Visibility = Visibility.Collapsed };

            countdown = new OutlinedText
            {
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
            };

            iconArea = new Grid { Background = Frozen(new SolidColorBrush(Color.FromRgb(0x14, 0x18, 0x27))), ClipToBounds = true };
            iconArea.Children.Add(fallbackLetter);
            iconArea.Children.Add(image);
            iconArea.Children.Add(dim);
            iconArea.Children.Add(sweep);
            iconArea.Children.Add(cornerEdge);
            iconArea.Children.Add(corner);
            pips = new Canvas { IsHitTestVisible = false, Visibility = Visibility.Collapsed };
            iconArea.Children.Add(pips);
            iconArea.Children.Add(countdown);

            glow = new DropShadowEffect { Color = Orange, BlurRadius = 12, ShadowDepth = 0, Opacity = 0 };
            frame = new Border { BorderThickness = new Thickness(2), IsHitTestVisible = false, Effect = glow };

            editOutline = new Rectangle
            {
                Stroke = Brushes.White,
                StrokeThickness = 1,
                StrokeDashArray = new DoubleCollection { 3, 2 },
                Margin = new Thickness(-3),
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
            };

            modeTagText = new TextBlock { FontSize = 9, FontWeight = FontWeights.Bold, Foreground = Brushes.Black, Margin = new Thickness(3, 0, 3, 0) };
            modeTag = new Border
            {
                Child = modeTagText,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
            };

            var root = new Grid
            {
                Margin = new Thickness(Pad),
                // Near-transparent fill so the whole square can be grabbed in edit mode.
                Background = Frozen(new SolidColorBrush(Color.FromArgb(0x01, 0, 0, 0))),
            };
            root.Children.Add(iconArea);
            root.Children.Add(frame);
            root.Children.Add(drain);
            root.Children.Add(editOutline);
            root.Children.Add(modeTag);
            Content = root;

            ApplySize();
            LoadIcon(skill.Icon);
            RestorePosition();

            MouseLeftButtonDown += OnMouseLeftButtonDown;
            settings.Changed += OnSettingsChanged;

            timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(50) };
            timer.Tick += (_, _) => Refresh();
            timer.Start();

            Closed += (_, _) =>
            {
                timer.Stop();
                settings.Changed -= OnSettingsChanged;
            };

            Refresh();
        }

        private TrackMode Mode =>
            settings.Current.FindTracked(character, skillId)?.Mode ?? TrackMode.Cooldown;

        private DateTime lastActiveUtc = DateTime.MinValue;   // last time a timer was running on this icon

        /// <summary>Whether the icon should be on screen now (<see cref="PopUp.OnScreen"/>).</summary>
        public bool WantsShown(DateTime nowUtc, bool settingsOpen, bool fightOrAlways)
        {
            int popUp = settings.Current.FindTracked(character, skillId)?.PopUpSeconds ?? 0;
            var left = Mode == TrackMode.Cooldown && Charges() is { } c
                ? (c.Recharging ? c.NextIn : (TimeSpan?)null)
                : (Mode == TrackMode.Buff ? buffs : cooldowns).Get(unchecked((uint)skillId))?.TimeLeft;
            return PopUp.OnScreen(settingsOpen, fightOrAlways, popUp, left, lastActiveUtc, nowUtc);
        }

        /// <summary>Edit mode = Settings is open: draggable, outlined, raised above everything.</summary>
        public void SetEditMode(bool editMode)
        {
            isEditMode = editMode;
            editOutline.Visibility = editMode ? Visibility.Visible : Visibility.Collapsed;
            modeTag.Visibility = editMode ? Visibility.Visible : Visibility.Collapsed;
            Cursor = editMode ? Cursors.SizeAll : null;
            ToolTip = editMode ? $"{skillName} (drag to move)" : null;
            ClickThrough.Set(this, !editMode);
            if (editMode) BringToFront();
        }

        /// <summary>Puts this icon on top of every other always-on-top window without taking focus.</summary>
        public void BringToFront()
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
                SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        private SkillCharges.State? Charges() => charges?.Get(skillId);

        private void Refresh()
        {
            var mode = Mode;
            if (mode == TrackMode.Cooldown && Charges() is { } charged)
            {
                RefreshCharges(charged, DateTime.UtcNow);
                return;
            }
            pips.Visibility = Visibility.Collapsed;
            lastAvailable = -1;
            var timers = mode == TrackMode.Buff ? buffs : cooldowns;
            var state = timers.Get(unchecked((uint)skillId));
            bool active = state is not null && state.TimeLeft > TimeSpan.FromMilliseconds(50);
            var now = DateTime.UtcNow;

            modeTag.Background = mode == TrackMode.Buff ? GreenBrush : ReadyFrame;
            modeTagText.Text = mode == TrackMode.Buff ? "BUFF" : "CD";

            if (active) lastActiveUtc = now;
            if (mode == TrackMode.Cooldown) RefreshCooldown(state, active, now);
            else RefreshBuff(state, active, now);

            // The cooldown just ended or the buff just ran out: the "skill ready" sound (v0.2.51), if this skill has it on.
            if (wasActive && !active && mode == lastMode
                && settings.Current.FindTracked(character, skillId)?.Sound != false)
                Ready?.Invoke(skillId);
            wasActive = active;
            lastMode = mode;
        }

        private void RefreshCooldown(TimedItemState? state, bool onCooldown, DateTime now)
        {
            dim.Visibility = Visibility.Collapsed;
            drain.Visibility = Visibility.Collapsed;
            corner.Visibility = cornerEdge.Visibility = Visibility.Collapsed;

            if (wasActive && !onCooldown) flashUntilUtc = now + ReadyFlashLength;

            if (onCooldown)
            {
                sweep.Fill = SweepBrush;
                sweep.Data = BuildSweep(Fraction(state!), iconSize);
                sweep.Visibility = Visibility.Visible;
                ShowCountdown(state!.TimeLeft, state.TimeLeft <= TimeSpan.FromSeconds(2));
                frame.BorderBrush = CoolingFrame;
                glow.Opacity = 0;
            }
            else
            {
                sweep.Visibility = Visibility.Collapsed;
                countdown.Visibility = Visibility.Collapsed;
                frame.BorderBrush = ReadyFrame;
                glow.Color = Orange;
                var flashLeft = (flashUntilUtc - now).TotalMilliseconds;
                glow.Opacity = flashLeft > 0 ? flashLeft / ReadyFlashLength.TotalMilliseconds : 0;
            }
        }

        /// <summary>A skill with charges (see the class summary).</summary>
        private void RefreshCharges(SkillCharges.State c, DateTime now)
        {
            modeTag.Background = ReadyFrame;
            modeTagText.Text = "CD";
            dim.Visibility = Visibility.Collapsed;
            drain.Visibility = Visibility.Collapsed;
            corner.Visibility = cornerEdge.Visibility = Visibility.Collapsed;

            if (lastAvailable >= 0 && c.Available > lastAvailable) flashUntilUtc = now + ReadyFlashLength;
            // Usable again: the "skill ready" sound, as when a cooldown ends.
            if (lastAvailable == 0 && c.Available > 0 && lastMode == TrackMode.Cooldown
                && settings.Current.FindTracked(character, skillId)?.Sound != false)
                Ready?.Invoke(skillId);
            lastAvailable = c.Available;
            wasActive = false;
            lastMode = TrackMode.Cooldown;
            if (c.Recharging) lastActiveUtc = now;

            DrawPips(c);

            if (c.Recharging)
            {
                bool none = c.Available == 0;
                sweep.Fill = none ? SweepBrush : LightSweepBrush;
                sweep.Data = BuildSweep(1 - c.Progress, iconSize);
                sweep.Visibility = Visibility.Visible;
                ShowCountdown(c.NextIn, none && c.NextIn <= TimeSpan.FromSeconds(2));
                frame.BorderBrush = none ? CoolingFrame : ReadyFrame;
            }
            else
            {
                sweep.Visibility = Visibility.Collapsed;
                countdown.Visibility = Visibility.Collapsed;
                frame.BorderBrush = ReadyFrame;
            }
            glow.Color = Orange;
            var flashLeft = (flashUntilUtc - now).TotalMilliseconds;
            glow.Opacity = flashLeft > 0 ? flashLeft / ReadyFlashLength.TotalMilliseconds : 0;
        }

        /// <summary>
        /// The charges as square pips along the bottom of the icon: lit for each use you have, dark for each used,
        /// the one coming back filling from the left.
        /// </summary>
        private void DrawPips(SkillCharges.State c)
        {
            int n = Math.Clamp(c.Max, 1, 8);
            if (n != pipCount || iconSize != pipSize)
            {
                pipCount = n;
                pipSize = iconSize;
                pips.Children.Clear();
                double m = Math.Max(2, Math.Round(iconSize * 0.06)), h = Math.Max(5, Math.Round(iconSize * 0.14)), gap = 2;
                double w = (iconSize - 2 * m - (n - 1) * gap) / n, y = iconSize - m - h;
                for (int i = 0; i < n; i++)
                {
                    double x = m + i * (w + gap);
                    var back = new Rectangle { Width = w, Height = h, Fill = PipOff, Stroke = PipRim, StrokeThickness = 1 };
                    var fill = new Rectangle { Width = 0, Height = h - 2, Fill = PipOn };
                    Canvas.SetLeft(back, x); Canvas.SetTop(back, y);
                    Canvas.SetLeft(fill, x + 1); Canvas.SetTop(fill, y + 1);
                    pips.Children.Add(back);
                    pips.Children.Add(fill);
                }
            }
            double inner = Math.Max(0, ((Rectangle)pips.Children[0]).Width - 2);
            for (int i = 0; i < n; i++)
            {
                var fill = (Rectangle)pips.Children[i * 2 + 1];
                if (i < c.Available) { fill.Width = inner; fill.Fill = PipOn; }
                else if (i == c.Available && c.Recharging) { fill.Width = inner * c.Progress; fill.Fill = PipFilling; }
                else fill.Width = 0;
            }
            pips.Visibility = Visibility.Visible;
        }

        private void RefreshBuff(TimedItemState? state, bool up, DateTime now)
        {
            sweep.Visibility = Visibility.Collapsed;
            corner.Visibility = cornerEdge.Visibility = Visibility.Visible;

            if (up)
            {
                bool ending = state!.TimeLeft <= TimeSpan.FromSeconds(3);
                var colour = ending ? YellowBrush : GreenBrush;
                dim.Visibility = Visibility.Collapsed;
                drain.Visibility = Visibility.Visible;
                drain.Data = BuildDrain(Fraction(state), iconSize);
                drain.Stroke = colour;
                corner.Fill = colour;
                ShowCountdown(state.TimeLeft, ending);
                frame.BorderBrush = ending ? YellowTrack : GreenTrack;
                glow.Opacity = 0;
            }
            else
            {
                // Down: dim the icon and pulse a red frame until it's reapplied.
                dim.Visibility = Visibility.Visible;
                drain.Visibility = Visibility.Collapsed;
                corner.Fill = RedBrush;
                countdown.Visibility = Visibility.Collapsed;
                frame.BorderBrush = RedBrush;
                glow.Color = Red;
                glow.Opacity = 0.35 + 0.65 * (0.5 + 0.5 * Math.Sin(now.TimeOfDay.TotalSeconds * Math.PI * 2));
            }
        }

        private void ShowCountdown(TimeSpan left, bool warn)
        {
            countdown.Text = FormatTimeLeft(left);
            countdown.Foreground = warn ? YellowBrush : Brushes.White;
            countdown.Visibility = Visibility.Visible;
        }

        private static double Fraction(TimedItemState s) =>
            s.Duration.TotalMilliseconds > 0 ? Math.Clamp(s.TimeLeft.TotalMilliseconds / s.Duration.TotalMilliseconds, 0, 1) : 0;

        /// <summary>
        /// Dark pie over the part of the cooldown still remaining (clockwise from 12 o'clock back to 12),
        /// so the bright part grows clockwise as the cooldown runs down.
        /// </summary>
        private static Geometry BuildSweep(double remaining, double size)
        {
            if (remaining >= 0.999) return new RectangleGeometry(new Rect(0, 0, size, size));
            if (remaining <= 0.001) return Geometry.Empty;

            double c = size / 2, r = size; // radius past the corners so the square is fully covered
            double a = (1 - remaining) * 2 * Math.PI;
            var figure = new PathFigure { StartPoint = new Point(c, c), IsClosed = true, IsFilled = true };
            figure.Segments.Add(new LineSegment(new Point(c + r * Math.Sin(a), c - r * Math.Cos(a)), false));
            figure.Segments.Add(new ArcSegment(new Point(c, c - r), new Size(r, r), 0, remaining > 0.5, SweepDirection.Clockwise, false));
            var g = new PathGeometry(new[] { figure });
            g.Freeze();
            return g;
        }

        /// <summary>
        /// A buff's time left as a line round the frame (v0.2.74): from 12 o'clock clockwise, as long as the share of the
        /// buff still to go, so it shrinks back towards 12 as the buff runs down. Drawn over the 2 px frame.
        /// </summary>
        private static Geometry BuildDrain(double remaining, double size)
        {
            if (remaining <= 0.001) return Geometry.Empty;
            double lo = 1, hi = size - 1, c = size / 2, side = hi - lo;
            var corners = new[] { new Point(hi, lo), new Point(hi, hi), new Point(lo, hi), new Point(lo, lo), new Point(c, lo) };
            double left = Math.Min(1, remaining) * side * 4;
            var at = new Point(c, lo);
            var figure = new PathFigure { StartPoint = at, IsClosed = false, IsFilled = false };
            foreach (var next in corners)
            {
                double leg = (next - at).Length;
                if (left >= leg)
                {
                    figure.Segments.Add(new LineSegment(next, true));
                    left -= leg;
                    at = next;
                    continue;
                }
                var dir = (next - at) / leg;
                figure.Segments.Add(new LineSegment(at + dir * left, true));
                break;
            }
            var g = new PathGeometry(new[] { figure });
            g.Freeze();
            return g;
        }

        private static string FormatTimeLeft(TimeSpan timeLeft)
        {
            var s = Math.Max(0, timeLeft.TotalSeconds);
            if (s >= 60) return $"{Math.Ceiling(s / 60).ToString(CultureInfo.InvariantCulture)}m";
            // Whole seconds, like the game's own buff bar; one decimal only in the last 2 seconds (owner, 2026-11-21).
            if (s >= 2) return Math.Ceiling(s).ToString(CultureInfo.InvariantCulture);
            return s.ToString("0.0", CultureInfo.InvariantCulture);
        }

        private void ApplySize()
        {
            iconSize = Math.Clamp(settings.Current.TrackerIconSize, 24, 96);
            iconArea.Width = iconArea.Height = iconSize;
            countdown.FontSize = Math.Max(10, iconSize * 0.36);
            fallbackLetter.FontSize = Math.Max(10, iconSize * 0.45);

            // The buff's cut corner: about a quarter of the icon, with a 1.5 px dark rim along its edge.
            double t = Math.Round(Math.Max(7, iconSize * 0.24)), s = iconSize, r = 1.5;
            corner.Points = new PointCollection { new(s - t, 0), new(s, 0), new(s, t) };
            cornerEdge.Points = new PointCollection { new(s - t - r * 1.42, 0), new(s, 0), new(s, t + r * 1.42) };
        }

        private void LoadIcon(string? url)
        {
            if (string.IsNullOrWhiteSpace(url)) return;

            var localPath = SkillIconCache.Instance.GetLocalPathOrStartDownload(
                url, onDownloaded: () => Dispatcher.BeginInvoke(() => LoadIcon(url)));
            if (localPath is null) return; // downloading; called again when it lands

            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad; // don't keep the cache file locked
                bitmap.UriSource = new Uri(localPath, UriKind.Absolute);
                bitmap.EndInit();
                bitmap.Freeze();
                image.Source = bitmap;
                fallbackLetter.Visibility = Visibility.Collapsed;
            }
            catch
            {
                // Broken cache file: keep the letter fallback.
            }
        }

        private void RestorePosition()
        {
            double outer = iconSize + Pad * 2;
            var saved = settings.Current.FindTracked(character, skillId);

            if (saved?.Left is double left && saved.Top is double top && IsOnScreen(left, top, outer))
            {
                Left = left;
                Top = top;
                return;
            }

            // Not placed yet (or its monitor is gone): line up a little below the screen centre.
            Left = SystemParameters.PrimaryScreenWidth / 2 - outer / 2 + (defaultSlot - 2) * (outer + 8);
            Top = SystemParameters.PrimaryScreenHeight / 2 + 120;
        }

        private static bool IsOnScreen(double left, double top, double size) =>
            left + size > SystemParameters.VirtualScreenLeft
            && top + size > SystemParameters.VirtualScreenTop
            && left < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth
            && top < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight;

        private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!isEditMode) return;

            OverlayManager.TryDragMove(this); // returns when the button is released

            double left = Left, top = Top;
            settings.Update(s =>
            {
                var entry = s.FindTracked(character, skillId);
                if (entry is null) return;
                entry.Left = left;
                entry.Top = top;
            });
        }

        private void OnSettingsChanged(object? sender, EventArgs e) =>
            Dispatcher.BeginInvoke(() =>
            {
                if (Math.Abs(Math.Clamp(settings.Current.TrackerIconSize, 24, 96) - iconSize) > 0.1) ApplySize();
            });

        private static T Frozen<T>(T freezable) where T : Freezable
        {
            freezable.Freeze();
            return freezable;
        }

        private static readonly IntPtr HWND_TOPMOST = new(-1);
        private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOACTIVATE = 0x0010;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);
    }
}

using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Hawkeye.App.Services;
using Hawkeye.App.Services.Windowing;
using Hawkeye.Engine.Services.Alerts;
using Hawkeye.Engine.Services.Sounds;
using Hawkeye.Engine.Settings;

namespace Hawkeye.App.Views
{
    /// <summary>
    /// Event alerts (v0.2.66) in their own small always-on-top box, in the Theostone "Scope" style: the Shugo Event
    /// counting down from the minutes you chose before the hour, then green while entry is open (3 minutes); and
    /// "Cube nearby" while a hidden cube is in view (only that: no distance or direction; owner: "just a visual cue").
    /// Click-through; on Settings > Alerts it shows a dashed box with samples and can be dragged.
    /// </summary>
    public sealed class EventAlertWindow : Window
    {
        private const double ItemWidth = TheostoneAlertWindow.ItemWidth;
        private const double RingSize = TheostoneAlertWindow.RingSize;
        private const double ItemGap = TheostoneAlertWindow.ItemGap;
        private const double Pad = 6;
        private const double LabelRoom = 14;

        private static readonly Brush SoonBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xFF, 0xB5, 0x47)));
        private static readonly Brush OpenBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x5F, 0xD0, 0x68)));
        private static readonly Brush CubeBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x4F, 0xC3, 0xF7)));
        private static readonly Brush Faint = Frozen(new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF)));
        private static readonly Brush Text = Frozen(new SolidColorBrush(Color.FromRgb(0xE6, 0xE8, 0xEC)));
        private static readonly Brush Shade = Frozen(new LinearGradientBrush(new GradientStopCollection
        {
            new(Color.FromArgb(0xE6, 10, 12, 14), 0), new(Color.FromArgb(0xBF, 10, 12, 14), 0.6), new(Color.FromArgb(0, 10, 12, 14), 1),
        }, new Point(0, 0), new Point(1, 0)));
        private static readonly FontFamily Font = new("Segoe UI");

        private readonly ISettingsService settings;
        private readonly CubeWatcher cubes;
        private readonly SoundService sounds;
        private readonly StackPanel rows;
        private readonly Rectangle editOutline;
        private readonly TextBlock editLabel;
        private readonly DispatcherTimer timer;
        private bool isEditMode;
        private string lastKey = "";
        private ShugoSchedule.Phase lastShugo = ShugoSchedule.Phase.None;

        /// <summary>One tile. <paramref name="Fraction"/>: how much of the ring is drawn.</summary>
        public readonly record struct Tile(string Kind, string Tag, string Word, string Main, Brush Colour, double Fraction, string Glyph);

        /// <summary>The tiles showing for real (not the Settings samples), for the stream page (v0.2.68).</summary>
        public IReadOnlyList<Tile> Showing { get; private set; } = [];
        public double ContentLeft => Left + Pad;
        public double ContentTop => Top + Pad + LabelRoom;
        public double Scale => Math.Clamp(settings.Current.EventAlertScale, 0.6, 2);

        public EventAlertWindow(ISettingsService settings, CubeWatcher cubes, SoundService sounds)
        {
            this.settings = settings;
            this.cubes = cubes;
            this.sounds = sounds;

            Title = "Hawkeye - Alerts";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.Manual;

            rows = new StackPanel { Orientation = Orientation.Horizontal };
            editOutline = new Rectangle
            {
                Stroke = Brushes.White, StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 3, 2 },
                Margin = new Thickness(-3), IsHitTestVisible = false, Visibility = Visibility.Collapsed,
            };
            editLabel = new TextBlock
            {
                Text = "EVENT ALERTS  (drag to move)", FontFamily = Font, FontSize = 9, Foreground = Brushes.White,
                Margin = new Thickness(0, -16, 0, 0), VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
            };
            var root = new Grid
            {
                Margin = new Thickness(Pad, Pad + LabelRoom, Pad, Pad),
                Background = Frozen(new SolidColorBrush(Color.FromArgb(0x01, 0, 0, 0))),
            };
            root.Children.Add(rows);
            root.Children.Add(editOutline);
            root.Children.Add(editLabel);
            Content = root;

            RestorePosition();
            MouseLeftButtonDown += OnMouseLeftButtonDown;
            SourceInitialized += (_, _) => ClickThrough.Set(this, !isEditMode);

            timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(250) };
            timer.Tick += (_, _) => Refresh();
            timer.Start();
            Closed += (_, _) => timer.Stop();
        }

        public void SetEditMode(bool editMode)
        {
            isEditMode = editMode;
            editOutline.Visibility = editLabel.Visibility = editMode ? Visibility.Visible : Visibility.Collapsed;
            Cursor = editMode ? Cursors.SizeAll : null;
            ClickThrough.Set(this, !editMode);
            lastKey = "";
            if (editMode) BringToFront();
            Refresh();
        }

        public void BringToFront()
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero) SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        }

        /// <summary>The Shugo tile at <paramref name="nowUtc"/>, or null.</summary>
        public static Tile? ShugoTile(DateTime nowUtc, int leadMinutes)
        {
            var (phase, left) = ShugoSchedule.At(nowUtc, leadMinutes);
            string clock = $"{(int)left.TotalMinutes}:{left.Seconds:00}";
            return phase switch
            {
                ShugoSchedule.Phase.Soon => new Tile("shugo", "SHUGO EVENT", "Starts in", clock, SoonBrush,
                    Math.Clamp(left.TotalSeconds / Math.Max(60, leadMinutes * 60.0), 0, 1), "S"),
                ShugoSchedule.Phase.Open => new Tile("shugo", "SHUGO EVENT", "Open now", $"{clock} to enter", OpenBrush,
                    Math.Clamp(left / ShugoSchedule.EntryOpen, 0, 1), "S"),
                _ => null,
            };
        }

        private DateTime gameCheckedAt = DateTime.MinValue;
        private bool gameUp;

        /// <summary>Whether the game (AION2) is running, looked up at most every 5 seconds.</summary>
        private bool GameRunning(DateTime nowUtc)
        {
            if (nowUtc - gameCheckedAt < TimeSpan.FromSeconds(5)) return gameUp;
            gameCheckedAt = nowUtc;
            var found = System.Diagnostics.Process.GetProcessesByName(SystemStatsService.GameProcessName);
            gameUp = found.Length > 0;
            foreach (var p in found) p.Dispose();
            return gameUp;
        }

        private static Tile CubeTile() =>new("cube", "NEARBY", "Hidden cube", "Look around", CubeBrush, 1, "◆");

        private void Refresh()
        {
            var s = settings.Current;
            var nowUtc = DateTime.UtcNow;
            var list = new List<Tile>();

            // The sound comes as the tile first appears, whether or not the tile itself is switched on. Neither comes while
            // the game is not running (v0.2.70; owner, 2026-12-16: it showed on the stream "while not in the game").
            bool game = GameRunning(nowUtc);
            var phase = game ? ShugoSchedule.At(nowUtc, s.ShugoAlertMinutes).Phase : ShugoSchedule.Phase.None;
            if (phase == ShugoSchedule.Phase.Soon && lastShugo == ShugoSchedule.Phase.None) sounds.Play(SoundEvent.ShugoEvent);
            lastShugo = phase;

            if (game && s.ShugoAlert && ShugoTile(nowUtc, s.ShugoAlertMinutes) is { } shugo) list.Add(shugo);
            if (s.CubeAlert && cubes.InView > 0) list.Add(CubeTile());
            Showing = list.ToArray();
            if (list.Count == 0 && isEditMode)
                list = [ShugoTile(nowUtc.Date.AddHours(nowUtc.Hour + 1).AddMinutes(-2).AddSeconds(-41), 3)!.Value, CubeTile()];

            double scale = Math.Clamp(s.EventAlertScale, 0.6, 2);
            var key = string.Join("|", list.Select(t => t.Kind + t.Word)) + scale;
            if (key != lastKey)
            {
                lastKey = key;
                rows.Children.Clear();
                foreach (var t in list) rows.Children.Add(BuildRow(t, scale));
            }
            for (int i = 0; i < rows.Children.Count && i < list.Count; i++)
            {
                var parts = (RowParts)((Border)rows.Children[i]).Tag;
                parts.Main.Text = list[i].Main;
                parts.Arc.Data = Arc(list[i].Fraction, RingSize * scale);
            }
        }

        private sealed record RowParts(TextBlock Main, Path Arc);

        private static Geometry Arc(double fraction, double size)
        {
            double r = size * 20 / 44, c = size / 2;
            if (fraction >= 0.999) return new EllipseGeometry(new Point(c, c), r, r);
            if (fraction <= 0.001) return Geometry.Empty;
            double a = fraction * 2 * Math.PI;
            var end = new Point(c + r * Math.Sin(a), c - r * Math.Cos(a));
            var fig = new PathFigure { StartPoint = new Point(c, c - r), IsClosed = false };
            fig.Segments.Add(new ArcSegment(end, new Size(r, r), 0, fraction > 0.5, SweepDirection.Clockwise, true));
            var g = new PathGeometry();
            g.Figures.Add(fig);
            g.Freeze();
            return g;
        }

        private static Border BuildRow(Tile t, double scale)
        {
            TextBlock Line(string text, double size, Brush brush, FontWeight weight) => new()
            {
                Text = text, FontFamily = Font, FontSize = size * scale, Foreground = brush, FontWeight = weight,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };

            double ring = RingSize * scale;
            var ringGrid = new Grid { Width = ring, Height = ring, VerticalAlignment = VerticalAlignment.Center };
            ringGrid.Children.Add(new Ellipse { Stroke = Faint, StrokeThickness = 3 * scale, Margin = new Thickness(0.5 * scale) });
            var arc = new Path { Stroke = t.Colour, StrokeThickness = 3 * scale, Data = Arc(t.Fraction, ring) };
            ringGrid.Children.Add(arc);
            ringGrid.Children.Add(new TextBlock
            {
                Text = t.Glyph, FontFamily = Font, FontSize = 15 * scale, FontWeight = FontWeights.Bold, Foreground = t.Colour,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            });

            var main = Line(t.Main, 16, t.Colour, FontWeights.Bold);
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8 * scale, 0, 0, 0) };
            text.Children.Add(Line(t.Tag, 9, t.Colour, FontWeights.SemiBold));
            text.Children.Add(Line(t.Word, 14, Text, FontWeights.SemiBold));
            text.Children.Add(main);

            var line = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(ringGrid, Dock.Left);
            line.Children.Add(ringGrid);
            line.Children.Add(text);
            return new Border
            {
                Width = ItemWidth * scale,
                Background = Shade,
                Padding = new Thickness(6 * scale, 5 * scale, 14 * scale, 5 * scale),
                Margin = new Thickness(0, 0, ItemGap * scale, 0),
                Child = line,
                Tag = new RowParts(main, arc),
            };
        }

        private void RestorePosition()
        {
            var s = settings.Current;
            if (s.EventAlertLeft is double left && s.EventAlertTop is double top
                && left + 50 > SystemParameters.VirtualScreenLeft && top + 20 > SystemParameters.VirtualScreenTop
                && left < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth
                && top < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight)
            {
                Left = left;
                Top = top;
                return;
            }
            // Not placed yet: above where the Theostone alerts start.
            Left = SystemParameters.PrimaryScreenWidth / 2 - ItemWidth - Pad;
            Top = SystemParameters.PrimaryScreenHeight * 0.28 - 90;
        }

        private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!isEditMode) return;
            OverlayManager.TryDragMove(this);
            double left = Left, top = Top;
            settings.Update(s => { s.EventAlertLeft = left; s.EventAlertTop = top; });
        }

        private static T Frozen<T>(T freezable) where T : Freezable
        {
            freezable.Freeze();
            return freezable;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);
    }
}

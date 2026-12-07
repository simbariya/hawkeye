using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Hawkeye.App.Services.Windowing;
using Hawkeye.Engine.Services.Pets;
using Hawkeye.Engine.Settings;

namespace Hawkeye.App.Views
{
    /// <summary>
    /// Labels over the Black Cloud Merchant's pet cards (v0.2.56; owner, 2026-12-06: "can we make an overlay on the screen,
    /// since you can tell positions top/bottom 1-6 etc so when on that page it displays over each one?"). The game lays
    /// the ten cards out in listing order, six on top and four below, in the same arc on every tab (owner's screenshots,
    /// 16:56: Special and Pets). Card rectangles below are measured on those screenshots (2000 x 1125, the whole 16:9
    /// screen) relative to the frame's top left (270, 250). Shown while a tab was opened in the last
    /// <see cref="HawkeyeSettings.ShopOverlaySeconds"/> (closing the shop sends nothing). Click-through; while Settings is
    /// open it shows the ten card outlines to drag onto the cards, with a corner grip to size them.
    /// </summary>
    public sealed class ShopOverlayWindow : Window
    {
        public const double FrameWidth = 1460, FrameHeight = 650;
        private const double ScreenshotHeight = 1125, ScreenshotCentre = 1000, FrameX = 270, FrameY = 250;

        /// <summary>Card n (from 1) in frame units: left, top, width, height.</summary>
        private static readonly Rect[] Cards =
        [
            new(5, 8, 175, 267), new(260, 66, 175, 269), new(515, 87, 175, 268), new(770, 87, 175, 268),
            new(1025, 66, 175, 269), new(1280, 8, 175, 267),
            new(53, 327, 175, 268), new(308, 373, 175, 270), new(975, 373, 175, 270), new(1230, 327, 175, 268),
        ];

        private static readonly Brush Need = Frozen(new SolidColorBrush(Color.FromRgb(0x5F, 0xD0, 0x68)));
        private static readonly Brush Max = Frozen(new SolidColorBrush(Color.FromRgb(0xDE, 0x89, 0x3A)));
        private static readonly Brush Dim = Frozen(new SolidColorBrush(Color.FromRgb(0x8A, 0x8F, 0x9C)));
        private static readonly Brush Text = Frozen(new SolidColorBrush(Color.FromRgb(0xE6, 0xE8, 0xEC)));
        private static readonly Brush Back = Frozen(new SolidColorBrush(Color.FromArgb(0xE0, 10, 12, 14)));
        private static readonly FontFamily Font = new("Segoe UI");

        private readonly ISettingsService settings;
        private readonly PetTracker pets;
        private readonly Canvas canvas;
        private readonly Thumb grip;
        private readonly DispatcherTimer timer;
        private bool isEditMode;
        private string lastKey = "";

        public ShopOverlayWindow(ISettingsService settings, PetTracker pets)
        {
            this.settings = settings;
            this.pets = pets;

            Title = "Hawkeye - Shop cards";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;

            canvas = new Canvas { Background = Frozen(new SolidColorBrush(Color.FromArgb(0x01, 0, 0, 0))) };
            grip = new Thumb { Width = 18, Height = 18, Cursor = Cursors.SizeNWSE, Visibility = Visibility.Collapsed, Background = Max };
            grip.DragDelta += (_, e) => Resize(Width + e.HorizontalChange);
            grip.DragCompleted += (_, _) => SavePlace();
            var root = new Grid();
            root.Children.Add(canvas);
            root.Children.Add(new Border { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Child = grip });
            Content = root;

            Place();
            MouseLeftButtonDown += OnMouseLeftButtonDown;
            SourceInitialized += (_, _) => ClickThrough.Set(this, !isEditMode);

            timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(250) };
            timer.Tick += (_, _) => Refresh();
            timer.Start();
            Closed += (_, _) => timer.Stop();
        }

        private double Scale => Width / FrameWidth;

        /// <summary>Saved place, or fitted to the main screen as on the owner's screenshots (the game's UI scales with height).</summary>
        private void Place()
        {
            var s = settings.Current;
            double h = SystemParameters.PrimaryScreenHeight, w = SystemParameters.PrimaryScreenWidth;
            double width = s.ShopOverlayWidth is double sw && sw >= 200 ? sw : FrameWidth * h / ScreenshotHeight;
            Width = width;
            Height = width * FrameHeight / FrameWidth;
            if (s.ShopOverlayLeft is double left && s.ShopOverlayTop is double top
                && left + 50 > SystemParameters.VirtualScreenLeft && top + 20 > SystemParameters.VirtualScreenTop
                && left < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth
                && top < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight)
            {
                Left = left;
                Top = top;
            }
            else
            {
                Left = w / 2 + (FrameX - ScreenshotCentre) * h / ScreenshotHeight;
                Top = FrameY * h / ScreenshotHeight;
            }
        }

        private void Resize(double width)
        {
            width = Math.Clamp(width, 300, SystemParameters.VirtualScreenWidth);
            Width = width;
            Height = width * FrameHeight / FrameWidth;
            lastKey = "";
            Refresh();
        }

        private void SavePlace()
        {
            double left = Left, top = Top, width = Width;
            settings.Update(s => { s.ShopOverlayLeft = left; s.ShopOverlayTop = top; s.ShopOverlayWidth = width; });
        }

        public void SetEditMode(bool editMode)
        {
            isEditMode = editMode;
            grip.Visibility = editMode ? Visibility.Visible : Visibility.Collapsed;
            Cursor = editMode ? Cursors.SizeAll : null;
            ClickThrough.Set(this, !editMode);
            lastKey = "";
            Refresh();
            if (editMode) BringToFront();
        }

        public void BringToFront()
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero) SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        }

        /// <summary>The pet offers of the tab opened last, each with its card place.</summary>
        private IReadOnlyList<PetOffer> Open()
        {
            if (!settings.Current.ShopOverlay || pets.LastTab is not { } open) return [];
            var shop = pets.Shops.FirstOrDefault(x => x.Name == open.Shop);
            return shop is null ? [] : shop.Pets.Where(o => o.Tab == open.Tab && o.Slot is >= 1 and <= 10 && o.Count == 10).ToList();
        }

        // ---- is the shop still open? (v0.2.57; owner: "can cards stay while the page open and close when i close it?")
        // The game sends nothing when the shop closes. As a tab opens, Hawkeye keeps a brightness grid of the static
        // "Product list will refresh in" text above the cards (screenshot 850..1050 x 163..188, so frame 580, -87, 200 x 25;
        // the timer digits beside it are left out). While the screen there still matches it, the shop is open. If the
        // screen cannot be read (a black or flat capture), the old timer (ShopOverlaySeconds) decides instead.
        private static readonly Rect Strip = new(580, -87, 200, 25);
        private const double SameBelow = 18, TextAbove = 10, ReopenWithin = 15;
        private DateTime sessionAt, referenceDue, nextSample, lastMatch, closedAt;
        private byte[]? reference, candidate;
        private int referenceTries, misses, hits;
        private bool useTimer, matched;

        /// <summary>Labels on screen now, for the stream page (v0.2.57): where (screen units) and what.</summary>
        public IReadOnlyList<(Rect Box, string Name, string Line, string Kind)> Shown { get; private set; } = [];

        private bool ShopStillOpen()
        {
            if (pets.LastTab is not { } open) return false;
            var now = DateTime.UtcNow;
            if (open.AtUtc != sessionAt)
            {
                // A tab opened (or a purchase): a new look at the strip once the page has drawn.
                sessionAt = open.AtUtc;
                reference = candidate = null;
                referenceDue = now.AddSeconds(1.2);
                referenceTries = misses = hits = 0;
                useTimer = false;
                matched = true;
                lastMatch = now;
            }
            if (useTimer) return now - open.AtUtc <= TimeSpan.FromSeconds(Math.Clamp(settings.Current.ShopOverlaySeconds, 5, 600));
            if (now - lastMatch > TimeSpan.FromMinutes(15)) return false;
            if (now < nextSample) return matched;
            nextSample = now.AddMilliseconds(500);

            if (reference is null)
            {
                if (now < referenceDue) return true;
                var grid = SampleStrip();
                // Two readings a moment apart that agree, with text in them: the page is drawn and the screen can be read.
                if (grid is not null && candidate is not null && ScreenSample.Difference(grid, candidate) < SameBelow
                    && ScreenSample.Contrast(grid) > TextAbove)
                {
                    reference = grid;
                    lastMatch = now;
                    return matched = true;
                }
                candidate = grid;
                if (++referenceTries > 12) useTimer = true;   // about 6 s without a usable reading
                return true;
            }

            // Closed for a while: stays closed until the next tab opens or purchase (v0.2.64; owner: "its randomly
            // appearing on screen every few sec": a game scene behind the strip passed for the shop text now and then).
            if (!matched && now - closedAt > TimeSpan.FromSeconds(ReopenWithin)) return false;

            var sample = SampleStrip();
            double diff = sample is null ? double.MaxValue : ScreenSample.Difference(sample, reference);
            if (diff < SameBelow)
            {
                // After a close, only a firm match twice in a row brings it back (a cancelled purchase pop-up).
                if (!matched && (diff >= SameBelow / 2 || ++hits < 2)) return false;
                hits = misses = 0;
                lastMatch = now;
                return matched = true;
            }
            hits = 0;
            // Two misses in a row (1 s): closed, or covered (a purchase pop-up).
            if (++misses >= 2 && matched)
            {
                matched = false;
                closedAt = now;
            }
            return matched;
        }

        /// <summary>The strip in device pixels, read from the screen.</summary>
        private byte[]? SampleStrip()
        {
            double k = Scale;
            var dpi = VisualTreeHelper.GetDpi(this);
            int x = (int)Math.Round((Left + Strip.X * k) * dpi.DpiScaleX), y = (int)Math.Round((Top + Strip.Y * k) * dpi.DpiScaleY);
            int w = (int)Math.Round(Strip.Width * k * dpi.DpiScaleX), h = (int)Math.Round(Strip.Height * k * dpi.DpiScaleY);
            return ScreenSample.Grab(x, y, w, h);
        }

        private void Refresh()
        {
            var open = Open();
            bool show = isEditMode || (open.Count > 0 && ShopStillOpen());
            Shown = show && !isEditMode ? Labels(open) : [];
            if (!show)
            {
                if (IsVisible) Hide();
                lastKey = "";
                return;
            }

            var key = isEditMode + "|" + Width + "|" + string.Join(",", open.Select(o => $"{o.Slot}:{o.Pet}:{o.Bought}:{Line2(o)}"));
            if (key != lastKey)
            {
                lastKey = key;
                Build(open);
            }
            if (!IsVisible)
            {
                Show();
                BringToFront();
            }
        }

        private void Build(IReadOnlyList<PetOffer> open)
        {
            canvas.Children.Clear();
            double k = Scale;
            if (isEditMode)
            {
                for (int i = 0; i < Cards.Length; i++)
                {
                    var r = Cards[i];
                    var box = new Rectangle
                    {
                        Width = r.Width * k, Height = r.Height * k, Stroke = Brushes.White, StrokeThickness = 1,
                        StrokeDashArray = new DoubleCollection { 3, 2 }, IsHitTestVisible = false,
                    };
                    Canvas.SetLeft(box, r.X * k);
                    Canvas.SetTop(box, r.Y * k);
                    canvas.Children.Add(box);
                    var n = new TextBlock { Text = (i < 6 ? $"top {i + 1}" : $"bottom {i - 5}"), Foreground = Brushes.White, FontFamily = Font, FontSize = 11, IsHitTestVisible = false };
                    Canvas.SetLeft(n, r.X * k + 4);
                    Canvas.SetTop(n, r.Y * k + 2);
                    canvas.Children.Add(n);
                }
                var title = new TextBlock
                {
                    Text = "BLACK CLOUD MERCHANT CARDS: drag onto the shop's cards, corner to size", Foreground = Brushes.White,
                    FontFamily = Font, FontSize = 12, FontWeight = FontWeights.SemiBold, IsHitTestVisible = false,
                };
                Canvas.SetLeft(title, 440 * k);
                Canvas.SetTop(title, 0);
                canvas.Children.Add(title);
            }
            foreach (var o in open)
            {
                var r = Cards[o.Slot - 1];
                var label = Label(o, k);
                label.Width = (r.Width - 16) * k;
                Canvas.SetLeft(label, (r.X + 8) * k);
                Canvas.SetTop(label, (r.Y + 142) * k);
                canvas.Children.Add(label);
            }
        }

        /// <summary>The labels as data for the stream page: box in screen units, two lines, and the colour kind.</summary>
        private List<(Rect, string, string, string)> Labels(IReadOnlyList<PetOffer> open)
        {
            double k = Scale;
            return open.Select(o =>
            {
                var r = Cards[o.Slot - 1];
                var box = new Rect(Left + (r.X + 8) * k, Top + (r.Y + 142) * k, (r.Width - 16) * k, 0);
                return (box, o.Pet == 0 ? "Unknown pet" : PetTracker.NameOf(o.Pet), Line2(o), Kind(o));
            }).ToList();
        }

        /// <summary>need, max (one buy to max), done (maxed or bought), unknown.</summary>
        private string Kind(PetOffer o)
        {
            if (o.Pet == 0) return "unknown";
            var st = pets.StateOf(o.Pet);
            if (o.Bought || st.Level >= 3) return "done";
            return st.Level == 2 && st.Souls + PetParser.SoulsPerPurchase >= PetParser.SoulsToNext(2) ? "max" : "need";
        }

        /// <summary>Label scale for the stream page.</summary>
        public double LabelScale => Scale;

        private Border Label(PetOffer o, double k)
        {
            bool unknown = o.Pet == 0;
            var st = unknown ? default : pets.StateOf(o.Pet);
            bool maxed = !unknown && st.Level >= 3;
            bool oneBuy = !unknown && st.Level == 2 && st.Souls + PetParser.SoulsPerPurchase >= PetParser.SoulsToNext(2);
            var edge = unknown || maxed || o.Bought ? Dim : oneBuy ? Max : Need;

            var name = new TextBlock
            {
                Text = unknown ? "Unknown pet" : PetTracker.NameOf(o.Pet), FontFamily = Font, FontSize = 12.5 * k * 1.25,
                FontWeight = FontWeights.SemiBold, Foreground = maxed || o.Bought ? Dim : Text,
                TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center,
            };
            var line = new TextBlock
            {
                Text = Line2(o), FontFamily = Font, FontSize = 11 * k * 1.25, FontWeight = FontWeights.Bold,
                Foreground = edge, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            };
            var stack = new StackPanel();
            stack.Children.Add(name);
            stack.Children.Add(line);
            return new Border
            {
                Background = Back, BorderBrush = edge, BorderThickness = new Thickness(Math.Max(1, 2 * k)),
                Padding = new Thickness(4 * k, 2 * k, 4 * k, 3 * k), Child = stack, IsHitTestVisible = false,
                Opacity = maxed || o.Bought ? 0.8 : 1,
            };
        }

        private string Line2(PetOffer o)
        {
            if (o.Pet == 0) return "pick it in Extras";
            if (o.Bought) return "bought";
            var st = pets.StateOf(o.Pet);
            if (st.Level >= 3) return "MAX";
            if (st.Level == 0) return "NEW: not owned";
            int need = PetParser.SoulsToNext(st.Level);
            return st.Level == 2 && st.Souls + PetParser.SoulsPerPurchase >= need
                ? $"Lv 2, {st.Souls}/{need}: ONE BUY TO MAX"
                : $"NEED: Lv {st.Level}, {st.Souls}/{need}";
        }

        private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!isEditMode || e.OriginalSource is Thumb) return;
            OverlayManager.TryDragMove(this);
            SavePlace();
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

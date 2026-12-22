using System.Windows;
using System.Windows.Threading;
using Hawkeye.App.Pages;
using Hawkeye.App.Views;
using Hawkeye.Core.GameData.Services;
using Hawkeye.Engine.Services.Session;
using Hawkeye.Engine.Services.Timed;
using Hawkeye.Engine.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace Hawkeye.App.Services.Windowing
{
    /// <summary>
    /// Owns every window Hawkeye shows besides the meter: the Settings window and one small icon window per
    /// tracked skill. "Edit mode" = Settings is open: icons can be dragged; otherwise they're click-through.
    /// All methods must be called on the UI thread (Blazor event handlers already run there).
    /// </summary>
    public sealed class OverlayManager
    {
        private readonly IServiceProvider services;
        private readonly ISettingsService settings;
        private readonly ITimedEventTracker cooldowns;
        private readonly ITimedEventTracker buffs;
        private readonly SkillCharges charges;
        private readonly Dictionary<int, TrackerIconWindow> icons = new();
        private Window? settingsWindow;

        public bool IsEditMode => settingsWindow is not null;

        /// <summary>
        /// Which overlays Settings is placing (v0.2.63, owner: "settings show all overlay including the pet cards, let
        /// those appear only if specific tab is selected for those areas instead of all at once"): the tab open in
        /// Settings picks one; the others stay as in play. Alerts (v0.2.66, was Pvp): the Theostone, Defiance and event
        /// alert boxes, all on Settings > Alerts.
        /// </summary>
        public enum EditArea { None, Tracker, Alerts, Shop }
        private EditArea editArea = EditArea.None;

        private bool Editing(EditArea area) => IsEditMode && editArea == area;

        /// <summary>The Settings page calls this when it opens and on every tab change.</summary>
        public void SetEditArea(EditArea area)
        {
            if (area == editArea) return;
            editArea = area;
            if (!IsEditMode) return;
            SetIconsEditMode(true);
            UpdateIconVisibility();
        }

        /// <summary>Quits Hawkeye (Settings' "Close Hawkeye", v0.2.63), after the click has finished (I8).</summary>
        public static void QuitApp() =>
            Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Background, () => Application.Current.Shutdown());

        private readonly CombatSessionManager sessions;
        private readonly DispatcherTimer visibilityTimer;
        private bool iconsShown = true;

        /// <summary>Whether the tracker icons are on screen right now (streamer mode mirrors this).</summary>
        public bool IconsVisible => settings.Current.TrackerEnabled;   // which icons are up: each window's own IsVisible

        /// <summary>The icon windows, for streamer mode. UI thread only.</summary>
        public IReadOnlyCollection<TrackerIconWindow> IconWindows => icons.Values;

        /// <summary>Whose layout the icons show (v0.2.71). UI thread only.</summary>
        private string? iconsCharacter;

        /// <summary>The Theostone alert window (v0.2.19), for streamer mode. UI thread only.</summary>
        public TheostoneAlertWindow? TheostoneWindow { get; private set; }
        public DefianceAlertWindow? DefianceWindow { get; private set; }
        public EventAlertWindow? EventWindow { get; private set; }
        /// <summary>Labels over the Black Cloud Merchant's cards (v0.2.56).</summary>
        public ShopOverlayWindow? ShopWindow { get; private set; }

        public OverlayManager(
            IServiceProvider services,
            ISettingsService settings,
            CombatSessionManager sessions,
            [FromKeyedServices(TimerKeys.Cooldowns)] ITimedEventTracker cooldowns,
            [FromKeyedServices(TimerKeys.Buffs)] ITimedEventTracker buffs,
            SkillCharges charges)
        {
            this.charges = charges;
            this.services = services;
            this.settings = settings;
            this.sessions = sessions;
            this.cooldowns = cooldowns;
            this.buffs = buffs;
            settings.Changed += (_, _) => RunOnUi(SyncIcons);
            visibilityTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            visibilityTimer.Tick += (_, _) => UpdateIconVisibility();
        }

        public void Start()
        {
            TheostoneWindow = new TheostoneAlertWindow(settings, services.GetRequiredService<Hawkeye.Engine.Services.Theostone.TheostoneAlerts>());
            TheostoneWindow.Show();
            DefianceWindow = new DefianceAlertWindow(settings, services.GetRequiredService<Hawkeye.Engine.Services.Arena.ArenaTracker>());
            DefianceWindow.Show();
            EventWindow = new EventAlertWindow(settings, services.GetRequiredService<Hawkeye.Engine.Services.Alerts.CubeWatcher>(),
                services.GetRequiredService<Hawkeye.App.Services.SoundService>());
            EventWindow.Show();
            // Hidden until a shop tab opens (it shows and hides itself).
            ShopWindow = new ShopOverlayWindow(settings, services.GetRequiredService<Hawkeye.Engine.Services.Pets.PetTracker>());
            SyncIcons();
            visibilityTimer.Start();
        }

        /// <summary>
        /// By default the icons only show during a boss or dummy fight (owner, 2026-11-21). They always show
        /// while Settings is open (to place them) and when "Always show" is on for the character you are on (v0.2.74).
        /// </summary>
        private void UpdateIconVisibility()
        {
            var s = settings.Current;
            bool show = Editing(EditArea.Tracker) || s.AlwaysShowFor(s.TrackerCharacter) || sessions.IsInBossFight(DateTime.Now);
            iconsShown = show;
            var nowUtc = DateTime.UtcNow;
            foreach (var icon in icons.Values)
            {
                // Pop-up icons come and go on their own timing, fight or not (v0.2.42); all show while Settings is open.
                bool want = icon.WantsShown(nowUtc, Editing(EditArea.Tracker), show);
                if (want == icon.IsVisible) continue;
                if (want) { icon.Show(); icon.BringToFront(); }
                else icon.Hide();
            }
        }

        // ------------------------------------------------------------------ settings window

        public void OpenSettings()
        {
            if (settingsWindow is not null)
            {
                settingsWindow.Activate();
                return;
            }

            var main = Application.Current.MainWindow;
            settingsWindow = new BlazorWindow(services, typeof(SettingsPage)) { Width = 420, Height = 640 };
            if (main is not null)
            {
                settingsWindow.Owner = main;
                PlaceBeside(settingsWindow, main);
            }
            // Clicking into Settings raises it; push the icons back above it so they stay grabbable.
            settingsWindow.Activated += (_, _) =>
            {
                foreach (var icon in icons.Values) icon.BringToFront();
                TheostoneWindow?.BringToFront();
                DefianceWindow?.BringToFront();
                EventWindow?.BringToFront();
                ShopWindow?.BringToFront();
            };
            settingsWindow.Closed += (_, _) =>
            {
                settingsWindow = null;
                SetIconsEditMode(false);
            };
            settingsWindow.Show();

            // Icons go above the Settings window so none of them end up hidden behind it.
            UpdateIconVisibility();
            SetIconsEditMode(true);
        }

        /// <summary>
        /// Closes Settings AFTER the current click has finished. The ✕ button lives inside the window's own
        /// web view; closing synchronously destroyed the web view mid-click, the page's follow-up redraw then
        /// hit a disposed control and took the whole app down (hawkeye-failure-archaeology I8).
        /// </summary>
        public void CloseSettings()
        {
            var window = settingsWindow;
            window?.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () => window.Close());
        }

        public void DragSettings() => TryDragMove(settingsWindow);

        // ------------------------------------------------------------------ details and history windows

        private readonly Dictionary<Type, Window> pageWindows = new();

        /// <summary>Combat analysis for whatever <see cref="DetailsState"/> holds (set it first).</summary>
        public void OpenDetails() => OpenPage(typeof(DetailsPage), 900, 640, resizable: true);

        /// <summary>Fights side by side, your skills and their levels in each (set CompareState first).</summary>
        public void OpenCompare() => OpenPage(typeof(ComparePage), 820, 620, resizable: true);

        /// <summary>The last 50 fights and the ones kept forever.</summary>
        public void OpenHistory() => OpenPage(typeof(HistoryPage), 520, 600, resizable: true);

        /// <summary>Who your PvP kills, deaths and assists were about (live or from history; set PvpView first).</summary>
        public void OpenPvp() => OpenPage(typeof(PvpPage), 460, 420);

        private ProfileWindow? profileWindow;

        /// <summary>A player's shugo.gg profile in a popup inside the overlay; one window, reused.</summary>
        public void OpenProfile(string url, string name)
        {
            if (profileWindow is { } open)
            {
                open.Show(url, name);
                open.Activate();
                return;
            }
            profileWindow = new ProfileWindow(url, name);
            var main = Application.Current.MainWindow;
            if (main is not null) PlaceBeside(profileWindow, main);
            profileWindow.Closed += (_, _) => profileWindow = null;
            profileWindow.Show();
        }

        /// <summary>Extras: the weekly checklist, its history and pets. Resizable since v0.2.44 (the checklist is wide).</summary>
        public void OpenExtras() => OpenPage(typeof(ExtrasPage), 1240, 420, resizable: true);   // v0.2.71: Odyle column out, Field Bosses in

        public void ClosePage(Type page)
        {
            // Deferred for the same reason as CloseSettings (I8).
            if (pageWindows.TryGetValue(page, out var window))
                window.Dispatcher.BeginInvoke(DispatcherPriority.Background, () => window.Close());
        }

        public void DragPage(Type page) => TryDragMove(pageWindows.GetValueOrDefault(page));

        /// <summary>
        /// Resizes a page window from one of its invisible edges ("right", "bottom", "corner"; <c>ResizeEdges</c>),
        /// then remembers the size for next time. The resize runs to the end inside TryResize (Windows' own loop).
        /// </summary>
        public void ResizePage(Type page, string edge)
        {
            if (pageWindows.GetValueOrDefault(page) is not { } window) return;
            TryResize(window, edge);
            double w = Math.Round(window.ActualWidth), h = Math.Round(window.ActualHeight);
            settings.Update(s => s.WindowSizes[page.Name] = [w, h]);
        }

        /// <summary>Every open Hawkeye window besides the meter and icons, with a short id. Streamer mode mirrors them. UI thread only.</summary>
        public IReadOnlyList<(string Id, ICapturableWindow Window)> OpenPageWindows
        {
            get
            {
                var list = new List<(string, ICapturableWindow)>();
                if (settingsWindow is BlazorWindow s) list.Add(("settings", s));
                foreach (var (type, w) in pageWindows)
                    if (w is BlazorWindow b) list.Add((type.Name.Replace("Page", "").ToLowerInvariant(), b));
                if (profileWindow is { } profile) list.Add(("profile", profile));
                return list;
            }
        }

        private void OpenPage(Type page, double width, double height, bool resizable = false)
        {
            if (pageWindows.TryGetValue(page, out var existing))
            {
                existing.Activate();
                return;
            }

            var window = new BlazorWindow(services, page) { Width = width, Height = height };
            if (resizable)
            {
                // Resized from invisible edges on the page (ResizeEdges), like the meter; the last size is kept.
                window.ResizeMode = ResizeMode.CanResize;
                window.MinWidth = 380;
                window.MinHeight = 240;
                if (settings.Current.WindowSizes.TryGetValue(page.Name, out var size) && size is [var w, var h])
                {
                    var area = SystemParameters.WorkArea;
                    window.Width = Math.Clamp(w, window.MinWidth, Math.Max(window.MinWidth, area.Width));
                    window.Height = Math.Clamp(h, window.MinHeight, Math.Max(window.MinHeight, area.Height));
                }
            }
            var main = Application.Current.MainWindow;
            if (main is not null) PlaceBeside(window, main);
            window.Closed += (_, _) => pageWindows.Remove(page);
            pageWindows[page] = window;
            window.Show();
        }

        // ------------------------------------------------------------------ tracker icons

        /// <summary>Fakes a timer on every tracked skill (4s, 7s, 10s, ...) to check the look without fighting.</summary>
        public void PreviewTimers()
        {
            var tracked = settings.Current.TrackedFor(settings.Current.TrackerCharacter).Where(t => t.Active).ToList();
            for (int i = 0; i < tracked.Count; i++)
            {
                var skill = GameDataProvider.Instance.GetSkillOrDefault(tracked[i].SkillId);
                // A skill with charges (v0.2.74) previews its charges: two used, the first on its way back.
                if (tracked[i].Mode == TrackMode.Cooldown && (charges.Has(tracked[i].SkillId) || SkillCharges.KnownMax(tracked[i].SkillId, null) is not null))
                {
                    charges.Preview(tracked[i].SkillId, SkillCharges.KnownMax(tracked[i].SkillId, null) ?? 2, TimeSpan.FromSeconds(4 + i * 3));
                    continue;
                }
                var timers = tracked[i].Mode == TrackMode.Buff ? buffs : cooldowns;
                timers.Register(new TimedEvent
                {
                    Id = unchecked((uint)tracked[i].SkillId),
                    Name = skill.Name,
                    IconUrl = skill.Icon ?? string.Empty,
                    Duration = TimeSpan.FromSeconds(4 + i * 3),
                });
            }
        }

        /// <summary>Opens icons for newly tracked skills and closes the ones no longer tracked.</summary>
        private void SyncIcons()
        {
            var current = settings.Current;
            // Each character has its own skills and spots (v0.2.71, TrackerLayouts): a switch rebuilds every icon.
            var character = current.TrackerCharacter;
            if (character != iconsCharacter)
            {
                foreach (var old in icons.Values.ToList()) old.Close();
                icons.Clear();
                iconsCharacter = character;
            }
            var wanted = current.TrackerEnabled
                ? current.TrackedFor(character).Where(t => t.Active).Select(t => t.SkillId).Distinct().ToList()
                : new List<int>();

            foreach (var id in icons.Keys.Where(id => !wanted.Contains(id)).ToList())
            {
                var stale = icons[id];
                icons.Remove(id);
                stale.Close();
            }

            for (int slot = 0; slot < wanted.Count; slot++)
            {
                var id = wanted[slot];
                if (icons.ContainsKey(id)) continue;

                var icon = new TrackerIconWindow(id, slot, character, settings, cooldowns, buffs, charges);
                icons[id] = icon;
                icon.Show();
                icon.SetEditMode(Editing(EditArea.Tracker));
                if (!icon.WantsShown(DateTime.UtcNow, Editing(EditArea.Tracker), iconsShown)) icon.Hide();
            }
        }

        /// <summary>Settings opened (true) or closed (false): only the overlays of the open tab's area go into edit mode.</summary>
        private void SetIconsEditMode(bool editMode)
        {
            foreach (var icon in icons.Values) icon.SetEditMode(editMode && editArea == EditArea.Tracker);
            TheostoneWindow?.SetEditMode(editMode && editArea == EditArea.Alerts);
            DefianceWindow?.SetEditMode(editMode && editArea == EditArea.Alerts);
            EventWindow?.SetEditMode(editMode && editArea == EditArea.Alerts);
            ShopWindow?.SetEditMode(editMode && editArea == EditArea.Shop);
        }

        // ------------------------------------------------------------------ helpers

        public static void TryDragMove(Window? window)
        {
            if (window is null) return;
            try { window.DragMove(); }
            catch (InvalidOperationException) { /* mouse already released */ }
        }

        /// <summary>
        /// Starts a Windows resize from an invisible edge on the page ("right", "bottom" or "corner"),
        /// the same way DragMove starts a move. Replaces the visible resize grip.
        /// </summary>
        public static void TryResize(Window? window, string edge)
        {
            if (window is null) return;
            int code = edge switch { "right" => 2, "bottom" => 6, _ => 8 }; // WMSZ_RIGHT, WMSZ_BOTTOM, WMSZ_BOTTOMRIGHT
            var hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            NativeResize.ReleaseCapture();
            NativeResize.SendMessage(hwnd, 0x0112 /* WM_SYSCOMMAND */, (IntPtr)(0xF000 /* SC_SIZE */ + code), IntPtr.Zero);
        }

        private static class NativeResize
        {
            [System.Runtime.InteropServices.DllImport("user32.dll")]
            public static extern bool ReleaseCapture();

            [System.Runtime.InteropServices.DllImport("user32.dll")]
            public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        }

        private static void PlaceBeside(Window window, Window anchor)
        {
            var area = SystemParameters.WorkArea;
            double left = anchor.Left + anchor.ActualWidth + 8;
            if (left + window.Width > area.Right) left = Math.Max(area.Left, anchor.Left - window.Width - 8);
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = left;
            window.Top = Math.Clamp(anchor.Top, area.Top, Math.Max(area.Top, area.Bottom - window.Height));
        }

        private static void RunOnUi(Action action)
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is null) return;
            if (dispatcher.CheckAccess()) action();
            else dispatcher.BeginInvoke(action);
        }
    }
}

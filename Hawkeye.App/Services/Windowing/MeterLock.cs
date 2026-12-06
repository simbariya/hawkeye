using System.Runtime.InteropServices;

namespace Hawkeye.App.Services.Windowing
{
    /// <summary>
    /// The meter's lock (v0.2.58, owner: "locks onto aion 2 and becomes click through ... to unlock hold alt + click on
    /// the lock"). Locked, the meter window ignores the mouse, so a click lands in the game. While Alt is held the window
    /// takes clicks again (only the lock button answers them) and the meter shows the "Alt + click the lock" tip.
    /// Alt is read with GetAsyncKeyState because the game has the keyboard, so the page's own Alt flag would be false.
    /// MainWindow polls it while locked.
    /// </summary>
    public static class MeterLock
    {
        private const int VK_MENU = 0x12;

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        /// <summary>Alt is down right now (either Alt key), whichever program has the keyboard.</summary>
        public static bool AltDown() => (GetAsyncKeyState(VK_MENU) & 0x8000) != 0;

        /// <summary>Locked and Alt held, as of MainWindow's last check (every 50 ms while locked).</summary>
        public static volatile bool AltHeld;
    }
}
